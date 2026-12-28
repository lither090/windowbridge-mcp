using System;
using System.Reflection;
using System.IO;
using System.Collections;
using System.Collections.Generic;

internal static class BoardCheck {
    [STAThread] static int Main(){
        string marker=Environment.GetEnvironmentVariable("TSWB_TEST");
        if(marker==null||marker.Length!=32)return 2;
        var exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WindowBridge.Board.exe");
        var api=Assembly.LoadFrom(exe);
        var snapshot=api.GetType("Bridge.Engine").GetMethod("BoardRows",BindingFlags.NonPublic|BindingFlags.Static);
        var data=(IEnumerable)snapshot.Invoke(null,new object[]{false});
        var observed=new HashSet<string>();
        string sameWindow=null;
        foreach(object row in data) {
            Func<string,string> value=k=>(string)row.GetType().GetField(k,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(row);
            if(value("operation")!="set")continue;
            if(!value("window").StartsWith("BridgeLab")||value("window").Contains("BridgeLab A"))return 3;
            if(sameWindow==null)sameWindow=value("window");
            if(sameWindow!=value("window"))return 4;
            observed.Add(value("agent").Split('#')[0]);
        }
        if(!observed.SetEquals(new[]{"north","south"}))return 5;
        var withTitles=(IEnumerable)snapshot.Invoke(null,new object[]{true});
        foreach(object row in withTitles) {
            if((string)row.GetType().GetField("window",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(row)=="BridgeLab A"){
                Console.WriteLine("PASS  Live activity panel data, two editors and optional local titles");
                return 0;
            }
        }
        return 6;
    }
}
