using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;
using System.Threading;
using System.Security.Cryptography;
class Probe {
    static string exe,root,lang,mode;
    static object inst;
    static Form main,dlg;
    static int max, warnings,notices,events,pumps;
    static bool rollback=false,disposed,locked=false;
    static FileStream held;
    static string info="",icon="";
    static List<string> errors=new List<string>();
    static List<object> trace=new List<object>();
    static string P(string n){return Path.Combine(root,n);}
    static void Assert(bool ok,string note){if(!ok)errors.Add(note);}
    static object Field(object o,string k){return o.GetType().GetField(k,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);}
    static void Progress(int pct,string stage) {
        try {
            Assert(Thread.CurrentThread.ManagedThreadId!=ui,"work ran on UI thread");
            dlg.Invoke(new Action(delegate{
                var pg=(ProgressBar)dlg.Controls["InstallProgress"];
                Label lab=(Label)dlg.Controls["OperationStage"];
                Label num=(Label)dlg.Controls["InstallPercent"];
                if(lang=="EN")Assert(!System.Text.RegularExpressions.Regex.IsMatch(stage,@"[\u3400-\u9fff]"),"non-English stage");
                Assert(pg.IsHandleCreated&&pg.Visible&&num.Visible&&lab.Visible,"native handles or visibility");
                Assert(pg.GetType()==typeof(ProgressBar)&&pg.Style==ProgressBarStyle.Continuous&&pg.Minimum==0&&pg.Maximum==100,"progress type");
                Assert(pg.ForeColor.G>pg.ForeColor.R||SystemInformation.HighContrast,"native green normal");
                Assert(lab.Text==stage&&lab.Text.Length>0&&pg.AccessibleName==stage,"label");
                Assert(!lab.Bounds.IntersectsWith(pg.Bounds)&&!num.Bounds.IntersectsWith(pg.Bounds)&&lab.Bottom<=pg.Top,"overlap");
                Assert(!main.Controls["InstallButton"].Enabled&&!main.Controls["RestoreButton"].Enabled,"operation lock");
                if(pct<0)rollback=true;
                else {Assert(pct>=max&&pct<=100&&!rollback,"percent order");max=pct;}
                Assert(pg.Value==max&&num.Text==max+"%","bar mismatch");
                Assert(pct!=100||events==0||max==100,"bad completion");
                ++events;trace.Add(new {pct,stage,bar=pg.Value,label=num.Text});
                if(events%5==1)dlg.BeginInvoke(new Action(delegate{++pumps;}));
            }));
            bool installation=stage.Contains("安装补丁文件")||stage.Contains("Installing patch files");
            bool restoring=stage.Contains("还原游戏文件")||stage.Contains("Restoring game files");
            if(!locked&&mode=="verify-fail"&&(stage.Contains("正在校验组件")||stage.Contains("Verifying components"))) {
                string target=P(@"PrototypeModern.Capture\capture_text.py");
                Assert(File.Exists(target),"component initially written");
                File.Delete(target);
                locked=true;
            }
            if(!locked&&((installation&&mode=="install-fail")||(restoring&&mode=="restore-fail"))) {
                locked=true;
                if(installation)Directory.CreateDirectory(P("PrototypeModern.dll"));
                else held=File.Open(P("prototypeenginef.dll"),FileMode.Open,FileAccess.Read,FileShare.Read);
            }
            if(!locked&&mode=="rollback-conflict"&&installation&&new FileInfo(P("prototypeenginef.dll")).Length!=20205568) {
                locked=true;
                held=File.Open(P("prototypeenginef.dll"),FileMode.Open,FileAccess.Read,FileShare.Read);
                Directory.CreateDirectory(P("PrototypeModern.dll"));
            }
        } catch(Exception e){errors.Add(e.Message);}
    }
    static int ui;
    static void Prepare(Form form){
        dlg=form;
        form.Opacity=0;form.ShowInTaskbar=false;
        Assert(form.Text==main.Text&&form.ClientSize.Width==380&&form.ClientSize.Height==84,"dialog dimensions");
        form.Disposed+=(s,e)=>disposed=true;
        inst.GetType().GetEvent("ProgressChanged").AddEventHandler(inst,new Action<int,string>(Progress));
    }
    static DialogResult Display(Form owner,string result,MessageBoxIcon type){
        if(lang=="EN")Assert(!System.Text.RegularExpressions.Regex.IsMatch(result,@"[\u3400-\u9fff]"),"non-English message");
        if(type==MessageBoxIcon.Warning) {
            warnings++;
            Assert(owner==dlg&&max<100,"warning phase");
            Assert(mode=="cancel"||mode=="partial","unexpected resource warning");
            return mode=="partial"?DialogResult.Yes:DialogResult.No;
        }
        notices++;info=result;icon=type.ToString();
        Assert(owner==main&&disposed&&dlg.IsDisposed,"notice before dispose");
        return DialogResult.OK;
    }
    static void Click(){
        try{
            bool restore=mode.StartsWith("restore");
            var ib=(Button)main.Controls["InstallButton"];
            var rb=(Button)main.Controls["RestoreButton"];
            Assert(ib.Text==(lang=="CN"?"安装":"Install")&&rb.Text==(lang=="CN"?"还原":"Restore"),"language");
            Assert(main.Controls.Count==2&&ib.Bounds==new Rectangle(60,22,120,40)&&rb.Bounds==new Rectangle(200,22,120,40),"layout");
            Assert(main.Text==(lang=="CN"?"虐杀原形现代化兼容补丁v0.3.4":"Prototype Modern Compatibility Patch v0.3.4"),"title");
            (restore?rb:ib).PerformClick();
            int code=(int)main.GetType().GetProperty("ResultCode",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(main,null);
            Assert(code==(mode=="cancel"?3:mode=="partial"?4:icon==MessageBoxIcon.Error.ToString()?1:0),"result code");
            Assert(main.Visible&&ib.Enabled&&rb.Enabled&&disposed&&dlg.IsDisposed,"main retry");
            if(mode=="cancel")Assert(warnings==1&&notices==0,"cancel");
            else Assert(notices==1,"notice");
            if(mode=="install"||mode=="restore")Assert(max==100&&events>=10&&pumps>0&&icon==MessageBoxIcon.Information.ToString(),"normal completion");
            else Assert(max<100,"100 on failure/non-commit");
            if(mode.Contains("fail")||mode.Contains("wrong")||mode.Contains("conflict")||mode.Contains("busy"))
                Assert(icon==MessageBoxIcon.Error.ToString(),"error dialog");
            if(mode=="install-fail"||mode=="rollback-conflict")Assert(locked&&rollback,"install rollback");
            if(mode=="restore-fail")Assert(locked&&rollback,"restore failure injection");
            if(mode=="verify-fail")Assert(locked&&rollback,"missing file rejected");
            if(mode=="partial")Assert(warnings==1&&icon==MessageBoxIcon.Error.ToString()&&info.Contains(lang=="CN"?"仅部分":"Only part"),"partial state");
        }catch(Exception e){errors.Add(e.ToString());}finally{if(held!=null)held.Dispose();main.Close();}
    }
    [STAThread] public static int Main(string[] a){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        ui=Thread.CurrentThread.ManagedThreadId;
        exe=Path.GetFullPath(a[0]);root=Path.GetDirectoryName(exe);mode=a[1];lang=a[2];
        if(!root.StartsWith(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cases"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return 81;
        Assembly x=Assembly.LoadFile(exe);
        Type t=x.GetType("PrototypeModern.MainWindow",true);
        main=(Form)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.NonPublic,null,
           new object[]{new Action<Form>(Prepare),new Func<Form,string,MessageBoxIcon,DialogResult>(Display)},null);
        inst=Field(main,"installer");
        main.Opacity=0;main.ShowInTaskbar=false;main.StartPosition=FormStartPosition.Manual;main.Location=new Point(-30000,-30000);
        Assert(main.ClientSize==new Size(380,84),"initial size");
        main.Shown+=(s,e)=>main.BeginInvoke(new Action(Click));
        Application.Run(main);
        var data=new {lang,mode,max,events,pumps,rollback,disposed,warnings,notices,icon,info,errors,trace,
            processResult=(int)main.GetType().GetProperty("ResultCode",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(main,null)};
        File.WriteAllText(a[3],new JavaScriptSerializer().Serialize(data),new System.Text.UTF8Encoding(false));
        Console.WriteLine("{0} {1} events={2} max={3} warnings={4} rollback={5} errors={6} {7}",lang,mode,events,max,warnings,rollback,errors.Count,String.Join(",",errors.Distinct()));
        return errors.Count>0?2:0;
    }
}
