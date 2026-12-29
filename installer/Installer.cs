using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly:AssemblyTitle(PrototypeModern.Installer.ProductName)]
[assembly:AssemblyProduct(PrototypeModern.Installer.EnglishName)]
[assembly:AssemblyDescription(PrototypeModern.InstallerText.Description)]
[assembly:AssemblyVersion("0.3.4.0")]
[assembly:AssemblyFileVersion("0.3.4")]
[assembly:AssemblyInformationalVersion("0.3.4")]

namespace PrototypeModern {
    internal enum InstallPhase { Checking, Backup, Engine, Unpack, Copy, Verify, Finalize, Complete, Rollback }
    internal delegate void ReportInstallProgress(InstallPhase phase,long completed=0,long total=1);
    internal enum RestorePhase { Checking, Startup, Components, Files, Verify, Finalize, Complete, Rollback }
    internal delegate void ReportRestoreProgress(RestorePhase phase,long completed=0,long total=1);

    public class Journal {
        public int schema=1;
        public string version="0.1.0", state, originalHash, patchedHash, moduleHash, previousModuleHash, details;
    }
    public sealed class Installer {
        public const string ProductName=InstallerText.Title;
        public const string EnglishName="Prototype Modern Compatibility Patch";
        public const string EngineName="prototypeenginef.dll", ModuleName="PrototypeModern.dll";
        readonly string root, engine, module, backup, journalPath, originalPath;
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        readonly byte[] payload;
        readonly BuildProfile profile;
        readonly StartupInstaller startup;
        readonly EarlyInstaller early;
        readonly BridgeInstaller bridge;
        readonly CaptureInstaller capture;
        readonly ResourceInstaller resources;
        public event Action<int,string> ProgressChanged;
        void NotifyProgress(int percent,string label) {
            var notify=ProgressChanged;
            if(notify==null)return;
            foreach(Action<int,string> callback in notify.GetInvocationList()) {
                try{callback(percent,label);}catch(Exception e){Debug.WriteLine(InstallerText.Failure(e));}
            }
        }
        void ReportStage(int index,int stages,string stage,long completed,long total) {
            // One share per stage. Only the post-commit notification may reach 100.
            long within=total>0?100L*Math.Min(Math.Max(0L,completed),total)/total:0;
            NotifyProgress(index==stages?100:(int)Math.Min(99L,(100L*index+within)/stages),stage);
        }
        bool includeComponents=true;
        void ReportProgress(InstallPhase phase,long completed=0,long total=1) {
            string label=InstallerText.InstallPhases[(int)phase];
            if(phase==InstallPhase.Rollback) {
                NotifyProgress(-1,label+(total>0?" ("+completed+"/"+total+")":""));
                return;
            }
            if(!includeComponents&&phase!=InstallPhase.Checking) {
                int index=phase>=InstallPhase.Finalize?(int)phase-3:(int)phase;
                ReportStage(index,(int)InstallPhase.Complete-3,label,completed,total);
            } else ReportStage((int)phase,(int)InstallPhase.Complete,label,completed,total);
        }
        void ReportRestore(RestorePhase phase,long completed=0,long total=1) {
            if(phase==RestorePhase.Rollback) {NotifyProgress(-1,InstallerText.RestoreUndo+" ("+completed+"/"+total+")");return;}
            ReportStage((int)phase,(int)RestorePhase.Complete,InstallerText.RestorePhases[(int)phase],completed,total);
        }
        public string Version { get { return profile.version; } }
        public Installer(string directory) {
            root=Path.GetFullPath(directory); engine=Path.Combine(root,EngineName); module=Path.Combine(root,ModuleName);
            backup=Path.Combine(root,"PrototypeModern.Backup");
            journalPath=Path.Combine(backup,"manifest.json"); originalPath=Path.Combine(backup,"prototypeenginef.dll.original");
            payload=Resource("module"); profile=json.Deserialize<BuildProfile>(Encoding.UTF8.GetString(Resource("profile")));
            startup=new StartupInstaller(root,new byte[0]);
            early=new EarlyInstaller(root,new byte[0]);
            byte[] helper=Resource("startupBridge");
            bridge=new BridgeInstaller(root,helper);
            capture=new CaptureInstaller(root);
            resources=new ResourceInstaller(root,bridge,capture,payload,helper);
        }
        internal static byte[] Resource(string name) {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
                if(stream==null) throw new InvalidDataException(InstallerText.MissingResource+name);
                using(var memory=new MemoryStream()) { stream.CopyTo(memory); return memory.ToArray(); }
            }
        }
        internal static void RejectReparse(string path) {
            if((File.Exists(path)||Directory.Exists(path)) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException(InstallerText.Reparse+path);
        }
        void CheckEnvironment() {
            foreach(string path in new[]{root,engine,module,backup,originalPath,journalPath,Path.Combine(root,"prototypef.exe"),Path.Combine(root,"PrototypeModern.Install.log")}) RejectReparse(path);
            if(!File.Exists(engine)&&!File.Exists(Path.Combine(root,"prototypef.exe")))
                throw new IOException(InstallerText.GameLocation+EngineName+" / prototypef.exe");
            foreach(var process in Process.GetProcessesByName("prototypef")) {
                using(process) {
                    string image;
                    try {image=BridgeInstaller.ProcessPath(process);}catch {if(process.HasExited)continue;throw new IOException(InstallerText.GameProcessPath);}
                    if(String.Equals(Path.GetFullPath(image),Path.Combine(root,"prototypef.exe"),StringComparison.OrdinalIgnoreCase))
                        throw new IOException(InstallerText.CloseGame);
                }
            }
        }
        static string HashFile(string file) { return PatchImage.Hash(File.ReadAllBytes(file)); }
        internal static void AtomicWrite(string path,byte[] bytes,Action<long> staged=null) {
            string temporary=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName()); RejectReparse(path);
            bool created=false;
            try {
                using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    created=true;
                    for(int offset=0;offset<bytes.Length;) {
                        int n=Math.Min(524288,bytes.Length-offset);
                        stream.Write(bytes,offset,n);offset+=n;
                        if(staged!=null&&offset<bytes.Length)staged(offset);
                    }
                    stream.Flush(true);
                }
                if(File.Exists(path)) File.Replace(temporary,path,null); else File.Move(temporary,path);
                created=false;
            } finally {if(created&&File.Exists(temporary))File.Delete(temporary);}
        }
        void Save(Journal record) { AtomicWrite(journalPath,Encoding.UTF8.GetBytes(json.Serialize(record))); }
        Journal Read() {
            string readable=File.Exists(journalPath)?journalPath:journalPath+".tmp";
            if(!File.Exists(readable)) return null;
            RejectReparse(readable);
            Journal record=json.Deserialize<Journal>(File.ReadAllText(readable,Encoding.UTF8));
            if(record==null||record.schema!=1||record.version!="0.1.0"||
                !ValidHash(record.originalHash)||!ValidHash(record.patchedHash)||!ValidHash(record.moduleHash)||
                (record.previousModuleHash!=null&&(!ValidHash(record.previousModuleHash)||(record.state!="prepared"&&!FieldInstallation(record))))||
                (record.state!="prepared"&&record.state!="installed"&&record.state!="restored"))
                throw new InvalidDataException(InstallerText.JournalInvalid);
            return record;
        }
        // One development deployment updated the DLL directly after saving this journal.
        // Accept only its recorded fingerprint and the exact module we shipped from it.
        static bool FieldInstallation(Journal record) {
            return record.state=="installed" &&
                record.moduleHash=="a0d8447b10017c249f4b366b76568e4d57fa9d63cf9079f99278035ac2e07aae" &&
                record.previousModuleHash=="c69a92acafc0281994fd218b38692a4a7292205621c19b5647f5b5ed1671de6d";
        }
        static bool ValidHash(string hash) {
            if(hash==null||hash.Length!=64) return false;
            foreach(char c in hash) if(!((c>='0'&&c<='9')||(c>='a'&&c<='f'))) return false;
            return true;
        }
        void VerifyBackup(Journal record) {
            if(!File.Exists(originalPath)||HashFile(originalPath)!=record.originalHash)
                throw new IOException(InstallerText.MissingBackup);
        }
        void VerifyOwnedModule(Journal record) {
            if(File.Exists(module)) {
                string actual=HashFile(module);
                if(actual!=record.moduleHash&&(record.state!="prepared"||actual!=record.previousModuleHash)&&
                    !(FieldInstallation(record)&&actual=="78a30d809d710a5c28f564011a7bf91f6eede4dc7c24612dc87428def2545c08"))
                    throw new IOException(InstallerText.ForeignModule);
            }
        }
        IDisposable Lock() {
            string name="Local\\PrototypeModern-"+PatchImage.Hash(Encoding.UTF8.GetBytes(root.ToUpperInvariant()));
            var mutex=new Mutex(false,name);
            bool acquired;
            try { acquired=mutex.WaitOne(0); } catch(AbandonedMutexException) { acquired=true; }
            if(!acquired) {mutex.Dispose();throw new IOException(InstallerText.Busy);}
            return new OwnedMutex(mutex);
        }
        sealed class OwnedMutex:IDisposable {
            readonly Mutex mutex; public OwnedMutex(Mutex value){mutex=value;}
            public void Dispose(){mutex.ReleaseMutex();mutex.Dispose();}
        }
        bool RecordOperation(string action,string phase,string detail) {
            try {
                File.AppendAllText(Path.Combine(root,"PrototypeModern.Install.log"),
                    json.Serialize(new {time=DateTimeOffset.Now.ToString("o"),version=profile.version,
                        action=action,phase=phase,detail=detail})+Environment.NewLine,new UTF8Encoding(false));
                return true;
            } catch(IOException error) {Debug.WriteLine(InstallerText.Failure(error));return false;}
              catch(UnauthorizedAccessException error) {Debug.WriteLine(InstallerText.Failure(error));return false;}
        }
        internal enum Outcome { Working, Complete, Partial, Unchanged, Failed }
        internal Outcome LastOutcome {get;private set;}
        string RunRecorded(string action,Func<string> operation) {
            LastOutcome=Outcome.Working;
            CheckEnvironment(); // Invalid targets must not even acquire an on-disk log.
            bool recorded=RecordOperation(action,"begin","");
            try {
                string result=operation();
                if(LastOutcome==Outcome.Working)LastOutcome=Outcome.Complete;
                string state=LastOutcome==Outcome.Partial?"partial":LastOutcome==Outcome.Unchanged?"unchanged":"completed";
                recorded=RecordOperation(action,state,result)&&recorded;
                return recorded?result:result+InstallerText.LogFailed;
            } catch(Exception error) {LastOutcome=Outcome.Failed;RecordOperation(action,"failed",InstallerText.Failure(error));throw;}
        }
        static bool ResourceError(Exception error) {
            return error is IOException||error is InvalidDataException||error is OverflowException||
                error is ArgumentException||error is InvalidOperationException||
                error is IndexOutOfRangeException||error is FormatException;
        }
        public InstallReview PrepareInstall() {return ReviewFiles(0);}
        InstallReview ReviewFiles(int completedChecks) {
            // Preview and the locked recheck each complete the same three checks.
            const int totalChecks=6;
            ReportProgress(InstallPhase.Checking,completedChecks,totalChecks);
            using(Lock()) {
                CheckEnvironment();
                var plan=new InstallReview{Root=root,Capture=true};
                var file=new FileInfo(engine);
                plan.EngineLength=file.Exists?file.Length:-1;
                plan.EngineWriteTime=file.Exists?file.LastWriteTimeUtc.Ticks:0;
                byte[] current=file.Exists?File.ReadAllBytes(engine):null,baseline=current;
                plan.EngineInput=current;
                bool variant=resources.HasRecord;
                Journal record=null;
                try {
                    record=Read();
                    if(record!=null) {
                        VerifyBackup(record);
                        string localState=current==null?null:PatchImage.Hash(current);
                        if(localState==record.patchedHash)baseline=File.ReadAllBytes(originalPath);
                        else if(localState!=record.originalHash) {
                            variant=true;
                            if(current!=null)baseline=PatchImage.BeforeOwnBootstrap(File.ReadAllBytes(originalPath),current,profile)??current;
                        }
                        VerifyOwnedModule(record);
                    } else if((File.Exists(module)&&!resources.Owns(ModuleName))||
                              (!variant&&Directory.Exists(backup)&&Directory.GetFileSystemEntries(backup).Length!=0))
                        plan.NeedsWarning=true;
                } catch(Exception error){if(!ResourceError(error))throw;plan.NeedsWarning=true;}
                if(variant) {
                    byte[] prior=resources.EngineBaseline(profile);if(prior!=null)baseline=prior;
                    if(resources.HasChanges())plan.NeedsWarning=true;
                }
                ReportProgress(InstallPhase.Checking,completedChecks+1,totalChecks);
                string launcherPath=Path.Combine(root,"prototypef.exe");
                bool launcher=File.Exists(launcherPath);
                if(launcher) {
                    try{if(!LauncherPatch.HasStartupReceive(File.ReadAllBytes(launcherPath)))plan.NeedsWarning=true;}
                    catch(Exception error){if(!ResourceError(error))throw;plan.NeedsWarning=true;}
                }
                plan.Steam=launcher&&bridge.IsSteamLocation()&&!(variant&&resources.HasShortcut);
                if(plan.Steam) {
                    try {bridge.CheckInstall();}
                    catch(Exception error){
                        if(!ResourceError(error))throw;
                        plan.Steam=false;
                        if(InstallerText.Failure(error)!=InstallerText.CloseSteam&&InstallerText.Failure(error)!=InstallerText.SteamRunningUnknown)plan.NeedsWarning=true;
                    }
                }
                else if(!launcher)plan.NeedsWarning=true;
                try{capture.CheckInstall();}catch(Exception error){if(!ResourceError(error))throw;plan.Capture=false;plan.NeedsWarning=true;}
                try{startup.CheckRestore();early.CheckRestore();}catch(Exception error){if(!ResourceError(error))throw;plan.NeedsWarning=true;}
                ReportProgress(InstallPhase.Checking,completedChecks+2,totalChecks);
                if(baseline!=null) {
                    try {
                        var pe=new PeImage(baseline);
                        if(pe.Sections.Any(s=>s.Name==".pmc")) {
                            plan.NeedsWarning=true;
                        } else {
                            if(PatchImage.ResourcesDiffer(baseline,profile))plan.NeedsWarning=true;
                            string details;
                            plan.EngineOutput=PatchImage.CreateVariant(baseline,profile,out details);
                            plan.HasEntry=true;
                        }
                    } catch(Exception error){if(!ResourceError(error))throw;plan.NeedsWarning=true;}
                } else plan.NeedsWarning=true;
                plan.Helper=launcher&&plan.HasEntry;
                if(!plan.HasEntry)plan.Steam=false;
                if(!plan.Steam&&plan.Helper) {
                    foreach(string name in new[]{BridgeInstaller.ModuleName,ResourceInstaller.Shortcut}) {
                        if(File.Exists(Path.Combine(root,name))&&!resources.Owns(name))plan.NeedsWarning=true;
                    }
                }
                plan.Variant=variant||!plan.Steam||plan.NeedsWarning;
                ReportProgress(InstallPhase.Checking,completedChecks+3,totalChecks);
                return plan;
            }
        }
        public string Install() {return InstallReviewed(PrepareInstall());}
        public string InstallReviewed(InstallReview plan) {
            if(plan==null||plan.Root!=root)throw new ArgumentException(InstallerText.ReviewAgain);
            string result=RunRecorded("install",delegate {
                using(Lock()) {
                    var now=ReviewFiles(3);
                    if(plan.EngineLength!=now.EngineLength||plan.EngineWriteTime!=now.EngineWriteTime||
                        plan.Variant!=now.Variant||plan.Steam!=now.Steam||
                        plan.NeedsWarning!=now.NeedsWarning||plan.Capture!=now.Capture||plan.HasEntry!=now.HasEntry)
                        throw new IOException(InstallerText.ReviewAgain);
                    includeComponents=now.Capture&&capture.HasWork();
                    string applied=now.Variant?resources.Install(now,ReportProgress):InstallCore();
                    if(!now.HasEntry||!now.Capture||!now.Helper||now.NeedsWarning)LastOutcome=Outcome.Partial;
                    else if(applied==InstallerText.NoChange)LastOutcome=Outcome.Unchanged;
                    if(LastOutcome==Outcome.Partial&&now.HasEntry)applied=InstallerText.Partial;
                    return applied;
                }
            });
            if(LastOutcome==Outcome.Complete)ReportProgress(InstallPhase.Complete);
            return result;
        }
        public string Restore() {
            ReportRestore(RestorePhase.Checking);
            string result=RunRecorded("restore",delegate {
                string restored=RestoreCore();
                if(restored==InstallerText.NoRecord)LastOutcome=Outcome.Unchanged;
                return restored;
            });
            if(LastOutcome==Outcome.Complete)ReportRestore(RestorePhase.Complete);
            return result;
        }
        string InstallCore() {
            using(Lock()) {
                CheckEnvironment();startup.CheckRestore();early.CheckRestore();
                capture.CheckInstall();
                startup.Restore();bridge.CheckInstall();early.Restore();
                Journal previous=Read();bool engineAlreadyInstalled=previous!=null&&HashFile(engine)==previous.patchedHash;
                if(engineAlreadyInstalled&&previous.state=="installed"&&File.Exists(module)&&HashFile(module)==PatchImage.Hash(payload)&&
                    previous.moduleHash==PatchImage.Hash(payload)&&bridge.IsCurrent()&&(!capture.HasWork()||capture.IsComplete()))
                    return InstallerText.NoChange;
                byte[] previousModule=engineAlreadyInstalled&&File.Exists(module)?File.ReadAllBytes(module):null;
                InstallEngine();
                bool addedCapture=false;
                try {
                    addedCapture=capture.Install(ReportProgress);
                    ReportProgress(InstallPhase.Finalize);
                    bridge.Install();
                    ReportProgress(InstallPhase.Finalize,1,1);
                    if(includeComponents)capture.VerifyInstalled();
                    Journal committed=Read();
                    if(committed==null||committed.state!="installed"||HashFile(engine)!=committed.patchedHash||
                        HashFile(module)!=PatchImage.Hash(payload)||!bridge.IsCurrent())
                        throw new IOException(InstallerText.InstallVerifyFailed);
                }
                catch(Exception error) {
                    ReportProgress(InstallPhase.Rollback);
                    string recovery;
                    try {
                        if(addedCapture)capture.Restore();
                        if(engineAlreadyInstalled) {
                            if(previousModule!=null)AtomicWrite(module,previousModule);else if(File.Exists(module))File.Delete(module);
                            Save(previous);recovery=InstallerText.PreviousRestored;
                        } else {bridge.Restore();recovery=RestoreEngine();}
                    }
                    catch(Exception rollback){recovery=InstallerText.RollbackIncomplete+InstallerText.Failure(rollback);}
                    throw new IOException(InstallerText.Failure(error)+Environment.NewLine+recovery,error);
                }
                return InstallerText.Installed;
            }
        }
        string InstallEngine() {
            using(Lock()) {
                ReportProgress(InstallPhase.Backup);
                CheckEnvironment();
                byte[] current=File.ReadAllBytes(engine); string currentHash=PatchImage.Hash(current);
                Journal record=Read();
                if(record!=null) {
                    VerifyOwnedModule(record);
                    if(record.moduleHash!=PatchImage.Hash(payload)) {
                        VerifyBackup(record);string upgradeDetails;
                        byte[] checkedImage=PatchImage.Create(File.ReadAllBytes(originalPath),profile,out upgradeDetails);
                        if(PatchImage.Hash(checkedImage)!=record.patchedHash||
                            (currentHash!=record.patchedHash&&currentHash!=record.originalHash))
                            throw new IOException(InstallerText.LayoutChanged);
                        record.previousModuleHash=File.Exists(module)?HashFile(module):record.moduleHash;record.moduleHash=PatchImage.Hash(payload);
                        record.details=upgradeDetails;record.state="prepared";Save(record);
                    }
                    if(currentHash==record.patchedHash) {
                        VerifyBackup(record);
                        ReportProgress(InstallPhase.Engine);
                        if(!File.Exists(module)||HashFile(module)!=record.moduleHash) AtomicWrite(module,payload);
                        if(HashFile(module)!=record.moduleHash)throw new IOException(InstallerText.InstallVerifyFailed);
                        record.previousModuleHash=null;record.state="installed";Save(record);
                        return InstallerText.AlreadyInstalled;
                    }
                    if(currentHash!=record.originalHash)
                        throw new IOException(InstallerText.ForeignEngine);
                } else {
                    if(File.Exists(module)) throw new IOException(InstallerText.UnownedModule);
                    if(Directory.Exists(backup)&&Directory.GetFileSystemEntries(backup).Length!=0)
                        throw new IOException(InstallerText.UnownedBackup);
                }
                string details;
                byte[] patched=PatchImage.Create(current,profile,out details);
                // Compatibility uses independent function fingerprints,
                // an export relationship and actual import slots, not full-file hash alone.
                if(record==null) {
                    record=new Journal {state="prepared",originalHash=currentHash,
                        patchedHash=PatchImage.Hash(patched),moduleHash=PatchImage.Hash(payload),details=details};
                    Directory.CreateDirectory(backup); Save(record);
                } else {
                    if(record.patchedHash!=PatchImage.Hash(patched)) throw new IOException(InstallerText.RebuildMismatch);
                    record.state="prepared"; Save(record);
                }
                try {
                    if(!File.Exists(originalPath)) AtomicWrite(originalPath,current);
                    VerifyBackup(record);
                    ReportProgress(InstallPhase.Engine);
                    string staged=Path.Combine(backup,"engine.staged");
                    AtomicWrite(staged,patched,n=>ReportProgress(InstallPhase.Engine,n,3L*patched.LongLength));
                    if(HashFile(staged)!=record.patchedHash) throw new IOException(InstallerText.StagingFailed);
                    ReportProgress(InstallPhase.Engine,1,3);
                    if(!File.Exists(module)||HashFile(module)!=record.moduleHash) AtomicWrite(module,payload);
                    VerifyOwnedModule(record);
                    ReportProgress(InstallPhase.Engine,2,3);
                    CheckEnvironment();
                    if(HashFile(engine)!=record.originalHash) throw new IOException(InstallerText.EngineWriteConflict);
                    File.Replace(staged,engine,null);
                    if(HashFile(engine)!=record.patchedHash) throw new IOException(InstallerText.InstallVerifyFailed);
                    ReportProgress(InstallPhase.Engine,3,3);
                    record.previousModuleHash=null;record.state="installed"; Save(record);
                    return InstallerText.EngineInstalled;
                } catch(Exception failure) {
                    ReportProgress(InstallPhase.Rollback);
                    string rollback="";
                    try {
                        VerifyBackup(record); VerifyOwnedModule(record);
                        string actual=HashFile(engine);
                        if(actual==record.patchedHash) AtomicWrite(engine,File.ReadAllBytes(originalPath));
                        else if(actual!=record.originalHash) throw new IOException(InstallerText.EngineRollbackConflict);
                        if(File.Exists(module)) File.Delete(module);
                        record.previousModuleHash=null;record.state="restored"; Save(record);
                        rollback=InstallerText.EngineRestored;
                    } catch(Exception recovery) { rollback=InstallerText.RecordKept+InstallerText.Failure(recovery)+InstallerText.Retry; }
                    throw new IOException(InstallerText.Failure(failure)+Environment.NewLine+rollback,failure);
                }
            }
        }
        string RestoreCore() {
            using(Lock()) {
                var ledger=new RestoreLedger(root,ReportRestore);
                try {return RestoreChecked(ledger);}
                catch(Exception error){throw ledger.Fail(error);}
            }
        }
        string RestoreChecked(RestoreLedger ledger) {
                CheckEnvironment();
                if(resources.HasRecord)return resources.Restore(ReportRestore,ledger);
                if(!new[]{"manifest.json","manifest.json.tmp","early-manifest.json","startup-manifest.json","bridge-manifest.json","capture-manifest.json"}
                    .Any(name=>File.Exists(Path.Combine(backup,name))))return InstallerText.NoRecord;
                startup.CheckRestore();early.CheckRestore();bridge.CheckRestore();
                ReportRestore(RestorePhase.Checking,1,3);
                capture.CheckRestore();
                ReportRestore(RestorePhase.Checking,2,3);
                Journal record=Read();
                if(record!=null) {
                    VerifyBackup(record);VerifyOwnedModule(record);
                    string hash=HashFile(engine);
                    if(hash!=record.originalHash&&hash!=record.patchedHash)
                        throw new IOException(InstallerText.RestoreConflict);
                }
                ReportRestore(RestorePhase.Startup);
                ledger.External=bridge.InstalledBefore()||File.Exists(Path.Combine(backup,"startup-manifest.json"))||
                    File.Exists(Path.Combine(backup,"early-manifest.json"));
                bridge.Restore();ReportRestore(RestorePhase.Startup,1,3);
                early.Restore();ReportRestore(RestorePhase.Startup,2,3);
                startup.Restore();
                ReportRestore(RestorePhase.Components);
                capture.Restore(ReportRestore,ledger);
                ReportRestore(RestorePhase.Files);
                RestoreEngine(ReportRestore,ledger);
                ReportRestore(RestorePhase.Finalize,1,1);
                return InstallerText.Restored;
        }
        string RestoreEngine(ReportRestoreProgress report=null,RestoreLedger ledger=null) {
            using(Lock()) {
                CheckEnvironment(); Journal record=Read();
                if(record==null) return InstallerText.NoRecord;
                VerifyBackup(record); VerifyOwnedModule(record);
                string current=HashFile(engine);
                if(current!=record.originalHash&&current!=record.patchedHash)
                    throw new IOException(InstallerText.EngineOtherPatch);
                if(current==record.patchedHash) {
                    if(ledger!=null)ledger.ChangeFile(engine,File.ReadAllBytes(originalPath),current);
                    else AtomicWrite(engine,File.ReadAllBytes(originalPath));
                }
                if(report!=null)report(RestorePhase.Verify);
                if(HashFile(engine)!=record.originalHash) throw new IOException(InstallerText.RestoreVerifyFailed);
                if(File.Exists(module)) {
                    VerifyOwnedModule(record);
                    if(ledger!=null)ledger.ChangeFile(module,null,HashFile(module));else File.Delete(module);
                }
                if(File.Exists(module))throw new IOException(InstallerText.RestoreVerifyFailed);
                if(report!=null)report(RestorePhase.Finalize);
                record.previousModuleHash=null;record.state="restored";
                if(ledger!=null)ledger.UpdateRecord(journalPath,Encoding.UTF8.GetBytes(json.Serialize(record)));else Save(record);
                if(Read().state!="restored")throw new IOException(InstallerText.RestoreVerifyFailed);
                return InstallerText.OriginalRestored;
            }
        }
        public string Inspect(string input,string stagedOutput) {
            if(String.Equals(Path.GetExtension(input),".exe",StringComparison.OrdinalIgnoreCase)||
                String.Equals(Path.GetFileName(input),"prototypef.exe.original",StringComparison.OrdinalIgnoreCase))
                return bridge.Inspect(input,stagedOutput);
            string details; byte[] original=File.ReadAllBytes(input);
            byte[] staged=PatchImage.Create(original,profile,out details);
            var pe=new PeImage(staged);
            if(stagedOutput!=null) {
                if(String.Equals(Path.GetFullPath(input),Path.GetFullPath(stagedOutput),StringComparison.OrdinalIgnoreCase))
                    throw new IOException(InstallerText.InspectInput);
                AtomicWrite(stagedOutput,staged);
            }
            return json.Serialize(new {version=profile.version,mode="static-only",gameLaunched=false,
                originalSha256=PatchImage.Hash(original),patchedSha256=PatchImage.Hash(staged),
                moduleSha256=PatchImage.Hash(payload), originalSize=original.Length,patchedSize=staged.Length,
                sectionCount=pe.Count,details=details,runtimeVerification="not performed; user owns game testing"});
        }
    }

    internal sealed class InstallProgressWindow:Form {
        readonly Label phaseText=new Label();
        readonly Label percentText=new Label();
        readonly ProgressBar progressBar=new ProgressBar();
        readonly Installer installer;
        readonly bool restoring;
        readonly MainWindow main;
        string result;
        Exception failure;
        bool installing;

        internal InstallProgressWindow(MainWindow owner,Installer installer,bool restore) {
            this.installer=installer;
            main=owner;restoring=restore;
            Text=owner.Text; Font=SystemFonts.MessageBoxFont;
            AutoScaleDimensions=new SizeF(96F,96F); AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(380,84); FormBorderStyle=FormBorderStyle.FixedDialog;
            ControlBox=false; ShowInTaskbar=false; StartPosition=FormStartPosition.CenterParent;
            phaseText.Name="OperationStage";phaseText.SetBounds(14,4,352,22);
            phaseText.TextAlign=ContentAlignment.MiddleLeft;phaseText.UseMnemonic=false;
            progressBar.Name="InstallProgress"; progressBar.SetBounds(14,29,290,26);
            progressBar.Style=ProgressBarStyle.Continuous; progressBar.TabStop=false;
            if(!SystemInformation.HighContrast)progressBar.ForeColor=Color.FromArgb(6,176,37);
            percentText.Name="InstallPercent"; percentText.SetBounds(312,29,54,26);
            percentText.TextAlign=ContentAlignment.MiddleRight; percentText.UseMnemonic=false;
            Controls.AddRange(new Control[]{progressBar,percentText,phaseText});
            ShowInstallProgress(0,restore?InstallerText.RestorePhases[0]:InstallerText.InstallPhases[0]);
            installer.ProgressChanged+=ShowInstallProgress;
        }
        protected override void Dispose(bool disposing) {
            if(disposing&&installer!=null)installer.ProgressChanged-=ShowInstallProgress;
            base.Dispose(disposing);
        }
        internal static string Run(MainWindow owner,Installer installer,bool restore) {
            using(var dialog=new InstallProgressWindow(owner,installer,restore)) {
                owner.PrepareDialog(dialog);
                dialog.ShowDialog(owner);
                if(dialog.failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(dialog.failure).Throw();
                return dialog.result;
            }
        }
        void ShowInstallProgress(int percent,string stage) {
            if(InvokeRequired) {
                Invoke(new Action<int,string>(ShowInstallProgress),percent,stage);
                return;
            }
            if(percent>=0) {
                progressBar.Value=percent;
                percentText.Text=percent.ToString(System.Globalization.CultureInfo.InvariantCulture)+"%";
            }
            phaseText.Text=stage;
            progressBar.AccessibleName=stage;
            if(percent==100)Refresh();
        }
        protected override async void OnShown(EventArgs e) {
            installing=true;
            base.OnShown(e);
            try {
                if(restoring) {
                    result=await Task.Run(()=>installer.Restore());
                    return;
                }
                var plan=await Task.Run(()=>installer.PrepareInstall());
                if(plan.NeedsWarning) {
                    ShowInstallProgress(-1,InstallerText.AwaitingConfirmation);
                    if(main.Notify(this,plan.WarningText,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                }
                result=await Task.Run(()=>installer.InstallReviewed(plan));
            } catch(Exception error) {
                failure=new IOException(phaseText.Text+Environment.NewLine+InstallerText.Failure(error),error);
            }
            finally {
                installer.ProgressChanged-=ShowInstallProgress;
                installing=false;
                DialogResult=result==null?DialogResult.Cancel:DialogResult.OK;
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(installing && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
            base.OnFormClosing(e);
        }
    }

    public sealed class MainWindow:Form {
        internal int ResultCode {get;private set;}
        readonly Button install=new Button(),restore=new Button();
        readonly Installer installer;
        readonly Action<Form> prepare;
        readonly Func<Form,string,MessageBoxIcon,DialogResult> display;
        internal void PrepareDialog(Form dialog) {if(prepare!=null)prepare(dialog);}
        internal DialogResult Notify(Form owner,string text,MessageBoxIcon icon) {
            if(display!=null)return display(owner,text,icon);
            return icon==MessageBoxIcon.Warning
                ?MessageBox.Show(owner,text,Text,MessageBoxButtons.YesNo,icon,MessageBoxDefaultButton.Button2)
                :MessageBox.Show(owner,text,Text,MessageBoxButtons.OK,icon);
        }
        public MainWindow():this(null,null) {}
        internal MainWindow(Action<Form> prepare,Func<Form,string,MessageBoxIcon,DialogResult> display) {
            this.prepare=prepare;this.display=display;
            installer=new Installer(Path.GetDirectoryName(typeof(Installer).Assembly.Location));
            Text=String.Format(InstallerText.WindowTitleFormat,installer.Version);
            Font=new Font("Microsoft YaHei UI",10F);
            AutoScaleDimensions=new SizeF(96F,96F); AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(380,84); FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false; MinimizeBox=false; StartPosition=FormStartPosition.CenterScreen;
            install.Name="InstallButton"; install.Text=InstallerText.Install; install.SetBounds(60,22,120,40);
            restore.Name="RestoreButton"; restore.Text=InstallerText.Restore; restore.SetBounds(200,22,120,40);
            install.Click+=(s,e)=>Run(false); restore.Click+=(s,e)=>Run(true);
            Controls.AddRange(new Control[]{install,restore});
        }
        void Run(bool restoreMode) {
            string result;
            var icon=MessageBoxIcon.Information;
            install.Enabled=restore.Enabled=false; UseWaitCursor=true;
            try {
                result=InstallProgressWindow.Run(this,installer,restoreMode);
                if(result==null)ResultCode=3;
                else if(installer.LastOutcome==Installer.Outcome.Partial) {ResultCode=4;icon=MessageBoxIcon.Error;}
                else ResultCode=0;
            } catch(Exception error) {
                result=InstallerText.Failure(error); icon=MessageBoxIcon.Error;ResultCode=1;
            } finally {
                install.Enabled=restore.Enabled=true; UseWaitCursor=false;
            }
            if(result!=null)Notify(this,result,icon);
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(!install.Enabled) {e.Cancel=true;return;} base.OnFormClosing(e);
        }
    }
    static class Program {
        [STAThread] static int Main(string[] args) {
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture =
                System.Globalization.CultureInfo.GetCultureInfo(InstallerText.Locale);
#if PM_AUTHORING
            // File-writing diagnostics are only compiled into the internal authoring tool.
            if(args.Length>=1&&args[0]=="--inspect") {
                if(args.Length<3||args.Length>4) return 2;
                string inputPath=Path.GetFullPath(args[1]);
                string reportPath=Path.GetFullPath(args[2]);
                if(!String.Equals(Path.GetExtension(reportPath),".json",StringComparison.OrdinalIgnoreCase)||
                    String.Equals(inputPath,reportPath,StringComparison.OrdinalIgnoreCase)) return 2;
                if(args.Length==4 && (String.Equals(Path.GetFullPath(args[3]),inputPath,StringComparison.OrdinalIgnoreCase)||
                    String.Equals(Path.GetFullPath(args[3]),reportPath,StringComparison.OrdinalIgnoreCase))) return 2;
                try {
                    var installer=new Installer(Path.GetDirectoryName(inputPath));
                    string report=installer.Inspect(inputPath,args.Length==4?args[3]:null);
                    File.WriteAllText(reportPath,report,Encoding.UTF8);return 0;
                } catch(Exception error) {File.WriteAllText(reportPath,error.ToString(),Encoding.UTF8);return 1;}
            }
#endif
            if(args.Length!=0) return 2;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using(var window=new MainWindow()) {Application.Run(window);return window.ResultCode;}
        }
    }
}
