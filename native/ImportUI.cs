using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.IO;
class ImportUI:ITypeLibImporterNotifySink {
    [DllImport("oleaut32.dll", CharSet=CharSet.Unicode, PreserveSig=false)]
    static extern void LoadTypeLibEx(string path,int mode,out ITypeLib tl);
    public void ReportEvent(ImporterEventKind code,int n,string s){}
    public Assembly ResolveRef(object typeLib){throw new Exception("External typelib");}
    public static void Main(){try{Run();}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.HResult);try{Console.WriteLine(ex.Message+" "+ex.StackTrace);}catch{} Environment.ExitCode=1;}}
    static void Run(){
        ITypeLib tl;
        LoadTypeLibEx(Path.Combine(Environment.SystemDirectory,"UIAutomationCore.dll"),2,out tl);
        var converter=new TypeLibConverter();
        var assembly=converter.ConvertTypeLibToAssembly(tl,"NativeBridge.dll",TypeLibImporterFlags.None,new ImportUI(),null,null,"NativeBridge",null);
        assembly.Save("NativeBridge.dll");
    }
}
