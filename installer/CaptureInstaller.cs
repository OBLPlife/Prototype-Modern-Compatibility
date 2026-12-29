using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace PrototypeModern {
    internal sealed class CaptureRecord {
        public int schema=1;
        public Dictionary<string,string> files;
        public string iniHash;
    }

    // A pre-existing INI belongs to the player or their development setup.
    // A clean install gets the same bounded collector with a private Python runtime.
    internal sealed class CaptureInstaller {
        readonly string folder, ini, journal;
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        Dictionary<string,byte[]> payload;

        public CaptureInstaller(string root) {
            folder=Path.Combine(root,"PrototypeModern.Capture");
            ini=Path.Combine(root,"PrototypeModern.Performance.ini");
            journal=Path.Combine(root,"PrototypeModern.Backup","capture-manifest.json");
        }
        Dictionary<string,byte[]> Payload(ReportInstallProgress progress) {
            if(payload!=null)return payload;
            progress(InstallPhase.Unpack);
            var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            using(var zip=new ZipArchive(new MemoryStream(Installer.Resource("captureRuntime")))) {
                long extracted=0,total=zip.Entries.Sum(entry=>entry.Length);
                foreach(var entry in zip.Entries) {
                    if(entry.Name!=entry.FullName || String.IsNullOrEmpty(entry.Name))throw new InvalidDataException(InstallerText.CaptureArchive);
                    using(var source=entry.Open())using(var bytes=new MemoryStream()) {
                        var block=new byte[262144];int length;
                        while((length=source.Read(block,0,block.Length))>0) {
                            bytes.Write(block,0,length);
                            progress(InstallPhase.Unpack,extracted+bytes.Length,total);
                        }
                        if(bytes.Length!=entry.Length)throw new InvalidDataException(InstallerText.CaptureArchive);
                        files.Add(entry.Name,bytes.ToArray());
                    }
                    extracted+=entry.Length;
                    progress(InstallPhase.Unpack,extracted,total);
                }
            }
            files.Add("auto_capture.ps1",Installer.Resource("captureBootstrap"));
            files.Add("capture_text.py",Installer.Resource("captureText"));
            files.Add("capture_engine.py",Installer.Resource("captureEngine"));
            payload=files;
            return files;
        }
        byte[] Config() {
            string value="[Capture]\r\nEnabled=1\r\nBootstrap="+Path.Combine(folder,"auto_capture.ps1")+"\r\n";
            return Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(value)).ToArray();
        }
        CaptureRecord Read() {
            foreach(string path in new[]{ini,folder,journal,Path.GetDirectoryName(journal)})Installer.RejectReparse(path);
            if(!File.Exists(journal))return null;
            var item=json.Deserialize<CaptureRecord>(File.ReadAllText(journal,Encoding.UTF8));
            if(item==null || item.schema!=1 || item.files==null || !Digest(item.iniHash) ||
                !item.files.ContainsKey("auto_capture.ps1"))throw new InvalidDataException(InstallerText.CaptureRecord);
            foreach(var file in item.files) {
                if(String.IsNullOrWhiteSpace(file.Key)||file.Key=="."||file.Key==".."||
                    file.Key.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Path.GetFileName(file.Key)!=file.Key||
                    !Digest(file.Value))throw new InvalidDataException(InstallerText.CaptureRecord);
            }
            return item;
        }
        static bool Digest(string value) {
            return value!=null&&value.Length==64&&value.All(c=>(c>='0'&&c<='9')||(c>='a'&&c<='f'));
        }
        static void VerifyFile(string path,string hash,bool required) {
            Installer.RejectReparse(path);
            if(required&&!File.Exists(path))throw new IOException(InstallerText.InstallVerifyFailed+" "+Path.GetFileName(path));
            if(Directory.Exists(path)||(File.Exists(path)&&PatchImage.Hash(File.ReadAllBytes(path))!=hash))
                throw new IOException(InstallerText.CaptureModified+Path.GetFileName(path));
        }
        void Verify(CaptureRecord item,Action<string> verified=null,bool required=false) {
            VerifyFile(ini,item.iniHash,required);
            foreach(var file in item.files) {
                VerifyFile(Path.Combine(folder,file.Key),file.Value,required);
                if(verified!=null)verified(file.Key);
            }
        }
        public void CheckInstall() {
            var item=Read();
            if(item!=null){Verify(item);return;}
            if(!Environment.Is64BitOperatingSystem||File.Exists(ini))return;
            if(File.Exists(folder)||Directory.Exists(folder)||Directory.Exists(ini))throw new IOException(InstallerText.CaptureConflict);
        }
        internal bool WouldAdd() {return Environment.Is64BitOperatingSystem&&!File.Exists(journal)&&!File.Exists(ini);}
        internal bool HasWork() {return File.Exists(journal)||WouldAdd();}
        internal bool IsComplete() {
            var r=Read();
            if(r==null||!File.Exists(ini)||!r.files.Keys.All(n=>File.Exists(Path.Combine(folder,n))))return false;
            var expected=Payload(delegate{});
            return r.iniHash==PatchImage.Hash(Config())&&r.files.Count==expected.Count&&
                expected.All(e=>r.files.ContainsKey(e.Key)&&r.files[e.Key]==PatchImage.Hash(e.Value));
        }
        internal void VerifyInstalled() {
            if(!IsComplete())throw new IOException(InstallerText.InstallVerifyFailed);
            Verify(Read(),null,true);
        }
        public bool Install(ReportInstallProgress progress) {
            var item=Read();
            if(item==null&&(!Environment.Is64BitOperatingSystem||File.Exists(ini)))return false;
            CheckInstall();
            var files=Payload(progress);byte[] config=Config();
            var hashes=files.ToDictionary(f=>f.Key,f=>PatchImage.Hash(f.Value));
            bool fresh=item==null;
            if(fresh) {
                item=new CaptureRecord{files=hashes,iniHash=PatchImage.Hash(config)};
                Directory.CreateDirectory(Path.GetDirectoryName(journal));
                Installer.AtomicWrite(journal,Encoding.UTF8.GetBytes(json.Serialize(item)));
            } else if(item.iniHash!=PatchImage.Hash(config)||item.files.Count!=hashes.Count||
                    hashes.Any(f=>!item.files.ContainsKey(f.Key)||item.files[f.Key]!=f.Value))
                throw new IOException(InstallerText.CaptureDifferent);
            try {
                Directory.CreateDirectory(folder);
                long done=0,total=files.Where(f=>!File.Exists(Path.Combine(folder,f.Key))).Sum(f=>f.Value.LongLength);
                foreach(var file in files) {
                    string path=Path.Combine(folder,file.Key);
                    if(!File.Exists(path)) {
                        progress(InstallPhase.Copy,done,total);
                        Installer.AtomicWrite(path,file.Value,n=>progress(InstallPhase.Copy,done+n,total));
                        progress(InstallPhase.Copy,done+file.Value.LongLength,total);
                        done+=file.Value.LongLength;
                    }
                }
                if(!File.Exists(ini))Installer.AtomicWrite(ini,config);
                progress(InstallPhase.Verify);
                done=0;total=files.Values.Sum(bytes=>bytes.LongLength);
                Verify(item,name=>{
                    done+=files[name].LongLength;
                    progress(InstallPhase.Verify,done,total);
                },true);
                return fresh;
            } catch {
                if(fresh) {
                    progress(InstallPhase.Rollback);
                    Restore();
                }
                throw;
            }
        }
        public void CheckRestore() {var item=Read();if(item!=null)Verify(item);}
        public void Restore(ReportRestoreProgress report=null,RestoreLedger ledger=null) {
            var item=Read();if(item==null)return;
            int done=0,total=item.files.Count*2+2;
            Verify(item,name=>{if(report!=null)report(RestorePhase.Components,++done,total);});
            if(File.Exists(ini)) {
                if(ledger!=null)ledger.ChangeFile(ini,null,item.iniHash);else File.Delete(ini);
            }
            if(report!=null)report(RestorePhase.Components,++done,total);
            foreach(var name in item.files.Keys) {
                string path=Path.Combine(folder,name);
                if(File.Exists(path)) {
                    if(ledger!=null)ledger.ChangeFile(path,null,item.files[name]);else File.Delete(path);
                }
                if(File.Exists(path))throw new IOException(InstallerText.RestoreVerifyFailed);
                if(report!=null)report(RestorePhase.Components,++done,total);
            }
            if(Directory.Exists(folder)&&Directory.GetFileSystemEntries(folder).Length==0)Directory.Delete(folder);
            if(File.Exists(ini))throw new IOException(InstallerText.RestoreVerifyFailed);
            if(ledger!=null)ledger.ChangeFile(journal,null,PatchImage.Hash(File.ReadAllBytes(journal)));
            else File.Delete(journal);
            if(File.Exists(journal))throw new IOException(InstallerText.RestoreVerifyFailed);
            if(report!=null)report(RestorePhase.Components,total,total);
        }
    }
}
