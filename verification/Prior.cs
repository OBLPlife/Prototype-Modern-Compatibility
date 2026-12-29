using System;
using System.Reflection;
using System.IO;
class Prior {
 [STAThread] static int Main(string[] a) {
    Console.OutputEncoding=new System.Text.UTF8Encoding(false);
    var root=Path.GetDirectoryName(Path.GetFullPath(a[0]));
    if(!root.StartsWith(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cases"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return 81;
    var asm=Assembly.LoadFile(Path.GetFullPath(a[0]));
    var t=asm.GetType("PrototypeModern.Installer",true);
    object p=Activator.CreateInstance(t,root);
    int max=0;
    t.GetEvent("ProgressChanged").AddEventHandler(p,new Action<int,string>((pct,stage)=>{max=Math.Max(max,pct);}));
    if(a[1]!="Install"&&a[1]!="Restore")return 82;
    Console.WriteLine(t.GetMethod(a[1]).Invoke(p,null));
    Console.WriteLine("maximum="+max);
    return 0;
 }
}
