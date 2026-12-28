using System;
using System.Reflection;
using System.IO;

// Test the yield rule without sending input or activating a real window.
internal static class Timing {
    static int Main(){
        Environment.SetEnvironmentVariable("TSWB_ALLOW","BridgeLab|77");
        Environment.SetEnvironmentVariable("TSWB_SESSION",new string('a',32));
        string dll=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WindowBridge.Agent.exe");
        var engine=Assembly.LoadFrom(dll).GetType("Bridge.Engine");
        var f=engine.GetMethod("ShouldYield",BindingFlags.Static|BindingFlags.NonPublic);
        Func<bool,bool,uint,uint,bool> yieldToUser=(owner,known,now,last)=>
            (bool)f.Invoke(null,new object[]{owner,known,now,last});
        if(!yieldToUser(true,true,5000u,4999u))return 2;
        if(!yieldToUser(true,true,5000u,2001u))return 3;
        if(yieldToUser(true,true,5000u,2000u))return 4;
        if(yieldToUser(false,true,5000u,4999u))return 5;
        if(!yieldToUser(true,false,5000u,0u))return 6;
        if(!yieldToUser(true,true,3u,uint.MaxValue-1u))return 7;
        if(!yieldToUser(true,true,3u,5u))return 8;
        var g=engine.GetMethod("YieldForAction",BindingFlags.Static|BindingFlags.NonPublic);
        Func<bool,string,bool,bool> yields=(active,op,focused)=>
            (bool)g.Invoke(null,new object[]{active,op,focused});
        if(!yields(true,"set",true)||yields(true,"set",false))return 9;
        foreach(string op in new[]{"invoke","press","select","toggle","expand","collapse","up","down"})
            if(!yields(true,op,false)||yields(false,op,true))return 10;
        var visible=engine.Assembly.GetType("Bridge.Shared").GetMethod("CanSee",BindingFlags.Public|BindingFlags.Static);
        Func<string,int,bool> allows=(app,pid)=>(bool)visible.Invoke(null,new object[]{app,pid});
        if(!allows("bridgelab",8)||!allows("Different",77)||allows("BridgeLabExtra",18)||
            allows("Bridge",60)||allows("77",52)||allows("Other",7))return 11;
        Console.WriteLine("PASS  Process names match exactly, case-insensitively. Numeric entries match PIDs only");
        Console.WriteLine("PASS  Active input leaves a separate edit available and protects focus-changing actions");
        Console.WriteLine("PASS  Foreground timing rule with synthetic timestamps and wraparound");
        return 0;
    }
}
