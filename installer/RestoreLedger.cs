using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace PrototypeModern {
    // Only files actually touched by this restore are journaled in memory.
    // Permanent recovery material is kept independently by the original installers.
    internal sealed class RestoreLedger {
        sealed class Change {
            internal string path,after;
            internal byte[] before;
        }
        readonly List<Change> changed=new List<Change>();
        readonly ReportRestoreProgress report;
        readonly string root;
        internal bool External;
        internal RestoreLedger(string root,ReportRestoreProgress progress) {
            this.root=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            report=progress;
        }
        static string Digest(byte[] value) {return value==null?null:PatchImage.Hash(value);}
        byte[] Read(string p) {
            string path=Path.GetFullPath(p);
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Directory.Exists(path))
                throw new IOException(InstallerText.ResourceConflict+Path.GetFileName(p));
            for(string parent=Path.GetDirectoryName(path);parent!=null&&parent.Length>=root.Length-1;parent=Path.GetDirectoryName(parent))
                Installer.RejectReparse(parent);
            Installer.RejectReparse(path);
            return File.Exists(path)?File.ReadAllBytes(path):null;
        }
        void Set(string path,byte[] value) {
            if(value==null)File.Delete(path);
            else {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Installer.AtomicWrite(path,value);
            }
        }
        internal void ChangeFile(string path,byte[] next,string expected) {
            var data=Read(path);string actual=Digest(data),after=Digest(next);
            if(actual==after)return;
            if(actual!=expected)throw new IOException(InstallerText.ResourceConflict+Path.GetFileName(path));
            var change=new Change{path=path,before=data,after=after};
            Set(path,next);
            changed.Add(change);
            if(Digest(Read(path))!=after)throw new IOException(InstallerText.RestoreVerifyFailed+" "+Path.GetFileName(path));
        }
        internal void UpdateRecord(string path,byte[] bytes) {
            ChangeFile(path,bytes,Digest(Read(path)));
        }
        internal Exception Fail(Exception error) {
            var failures=new List<string>();
            var reason=InstallerText.Failure(error)+Environment.NewLine;
            if(changed.Count==0)return new IOException(reason+(External?InstallerText.RestoreInterrupted:InstallerText.Unchanged),error);
            int reverted=0;
            report(RestorePhase.Rollback,0,changed.Count);
            for(int i=changed.Count-1;i>=0;--i) {
                var item=changed[i];
                try {
                    var current=Digest(Read(item.path));var before=Digest(item.before);
                    if(current!=before) {
                        if(current!=item.after)throw new IOException(InstallerText.ResourceConflict+Path.GetFileName(item.path));
                        Set(item.path,item.before);
                        if(Digest(Read(item.path))!=before)throw new IOException(InstallerText.RestoreVerifyFailed);
                    }
                    report(RestorePhase.Rollback,++reverted,changed.Count);
                } catch(Exception e){failures.Add(Path.GetFileName(item.path)+" — "+InstallerText.Failure(e));}
            }
            if(External)failures.Add(InstallerText.RestoreInterrupted);
            return new IOException(reason+(failures.Count==0?InstallerText.Reverted:
                InstallerText.RollbackIncomplete+String.Join(Environment.NewLine,failures)+Environment.NewLine+InstallerText.RecoveryLocation),error);
        }
    }
}
