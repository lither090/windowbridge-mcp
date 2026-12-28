using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Bridge {
// Internal worker protocol. The public MCP transport lives in server.cjs.
// No shell, HTTP listener, access tokens, or automatic retry.
internal class Agent {
    public class ReadLineRequest {
        public int id;
        public Request request;
    }
    static readonly string[] Actions={"invoke","set","select","toggle","up","down","expand","collapse","press"};
    static Reply Run(Request q,bool reader) {
        if(q==null || q.op==null)return Reply.Fail("REQUEST","Missing request.");
        if(q.op=="status"||q.op=="list"||q.op=="inspect"||q.op=="activity")return Shared.Run(q);
        if(reader)return Reply.Fail("OP","This transport is read-only.");
        if(q.op=="pause" || q.op=="preview" || Actions.Contains(q.op))return Shared.Run(q);
        return Reply.Fail("OP","Unknown operation.");
    }
    [MTAThread] static int Main(string[] args) {
        using(var input=new StreamReader(Console.OpenStandardInput(),Shared.Utf,true))
        using(var output=new StreamWriter(Console.OpenStandardOutput(),Shared.Utf){AutoFlush=true}) {
            string op=args.Length==1?args[0]:"";
            if(op=="--native"){
                try{return NoFocus.Perform(Shared.Json().Deserialize<Envelope>(input.ReadLine()))?0:3;}
                catch(Exception e){
                    output.WriteLine(Marshal.GetHRForException(e));
                    return NoFocus.Started?5:6;
                }
            }
            if(op=="--read"){
                Engine.Prune();
                string line;
                while((line=input.ReadLine())!=null) {
                    try{
                        var item=Shared.Json().Deserialize<ReadLineRequest>(line);
                        var result=Run(item.request,true);
                        output.WriteLine(Shared.Json().Serialize(new{id=item.id,reply=result}));
                    }catch{output.WriteLine("{}");return 2;}
                }
                return 0;
            }
            Reply reply;
            try {
                if(op=="--worker")reply=Engine.Work(Shared.Json().Deserialize<Request>(input.ReadLine()));
                else if(op=="json")reply=Run(Shared.Json().Deserialize<Request>(input.ReadToEnd()),false);
                else if(op=="status"||op=="pause"||op=="resume")reply=Shared.Status(op);
                else reply=Reply.Fail("OP","Use node server.cjs to start WindowBridge.");
            }catch{reply=Reply.Fail("UNCERTAIN","Verify the target before doing anything else.");}
            output.WriteLine(Shared.Json().Serialize(reply));return reply.ok||op=="--worker"?0:2;
        }
    }
}
}
