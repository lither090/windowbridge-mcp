using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Bridge {
public static partial class Engine {
    // A connection is unique even when two clients choose the same display label.
    // A control's cross-client key excludes its text, name and changing value.
    const int GuardMs=12000;
    static readonly string Room=Path.Combine(Shared.Home,"coordination");
    static readonly string Identity=Hash(Shared.Client);
    static string Label(){
        string s=Environment.GetEnvironmentVariable("TSWB_LABEL")??"";
        return (Regex.IsMatch(s,@"\A[a-zA-Z0-9_-]{1,48}\z")?s:"assistant")+"#"+Identity.Substring(0,4);
    }
    static string WindowKey(IntPtr h){
        int pid=PID(h);
        using(var p=Process.GetProcessById(pid)){
            return Hash(h.ToInt64()+"|"+pid+"|"+p.StartTime.ToUniversalTime().Ticks);
        }
    }
    static string FileFor(string key,string suffix){
        if(!Regex.IsMatch(key,@"\A[a-f0-9]{24}\z"))throw new ArgumentException();
        Directory.CreateDirectory(Room);
        if((File.GetAttributes(Room)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        string file=Path.Combine(Room,key+suffix);
        if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        return file;
    }
    // Small records only. No titles, window or control handles, drafts, keystrokes or screenshots.
    sealed class Notice {
        public string owner,label,window,part,kind,state,nonce;
        public DateTime stamp;
        public string Data {get{return String.Join("|","TSWB1",owner,label,window,part,kind,state,nonce);}}
        public static Notice New(string win,string part,string kind){
            return new Notice{owner=Identity,label=Label(),window=win,part=part,kind=kind,
                state="active",nonce=Guid.NewGuid().ToString("N"),stamp=DateTime.UtcNow};
        }
        public void Save(string f){
            Shared.WriteShared(f,Data);
        }
        public static Notice Load(string f,bool old=false){
            var info=new FileInfo(f);
            if(!info.Exists)return null;
            if(!old&&DateTime.UtcNow-info.LastWriteTimeUtc>=TimeSpan.FromMilliseconds(GuardMs))return null;
            if(info.Length>400||(info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
            var a=Shared.ReadShared(f).Split('|');
            if(a.Length!=8||a[0]!="TSWB1"||!Regex.IsMatch(a[1],@"\A[a-f0-9]{24}\z")||
               !Regex.IsMatch(a[2],@"\A[A-Za-z0-9_-]{1,48}#[a-f0-9]{4}\z")||
               !Regex.IsMatch(a[3],@"\A[a-f0-9]{24}\z")||!Regex.IsMatch(a[4],@"\A(?:-|[a-f0-9]{24})\z")||
               !Regex.IsMatch(a[5],@"\A(read|preview|set|toggle|select|invoke|expand|collapse|press|up|down)\z")||
               !Regex.IsMatch(a[6],@"\A(active|recent)\z")||!Regex.IsMatch(a[7],@"\A[a-f0-9]{32}\z"))
                throw new IOException();
            return new Notice{owner=a[1],label=a[2],window=a[3],part=a[4],kind=a[5],state=a[6],nonce=a[7],stamp=info.LastWriteTimeUtc};
        }
        public string Summary(){
            return label+" "+state+" "+kind+(part=="-"?"":" #"+part.Substring(0,4));
        }
    }
    static List<Notice> Recent(string win=null){
        var all=new List<Notice>();
        try{
            if(!Directory.Exists(Room)||(File.GetAttributes(Room)&FileAttributes.ReparsePoint)!=0)return all;
            foreach(string file in Directory.EnumerateFiles(Room)){
                if(!Regex.IsMatch(Path.GetFileName(file),@"\A[a-f0-9]{24}\.(lock|view)\z"))continue;
                try{
                    var n=Notice.Load(file);
                    if(n!=null&&(win==null||n.window==win))all.Add(n);
                }catch{}
            }
        }catch{}
        return all.OrderByDescending(n=>n.stamp).ToList();
    }
    public static void Prune(){
        // Only age out our own validated records. Ignore unknown files and links.
        try{
            if(!Directory.Exists(Room)||(File.GetAttributes(Room)&FileAttributes.ReparsePoint)!=0)return;
            foreach(string path in Directory.EnumerateFiles(Room)){
                try{
                    string f=Path.GetFileName(path);
                    if(!Regex.IsMatch(f,@"\A[a-f0-9]{24}\.(lock|view)\z")||
                       File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddDays(-1))continue;
                    using(var gate=new Mutex(false,@"Local\TeamSilver.WB."+f.Substring(0,24))){
                        bool owned;
                        try{owned=gate.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
                        if(!owned)continue;
                        try{
                            var n=Notice.Load(path,true);
                            if(n==null||n.stamp>DateTime.UtcNow.AddDays(-1))continue;
                            string key=f.EndsWith(".view")?n.owner:n.part;
                            if(key==f.Substring(0,24)&&path==FileFor(key,Path.GetExtension(f)))File.Delete(path);
                        }finally{gate.ReleaseMutex();}
                    }
                }catch{}
            }
        }catch{}
    }
    sealed class Reading : IDisposable {
        Notice record;
        string path;
        public Reading(string win,string op){
            if(op!="inspect"&&op!="preview")return;
            try{
                record=Notice.New(win,"-",op=="preview"?"preview":"read");
                path=FileFor(Identity,".view");record.Save(path);
            }catch{record=null;}
        }
        public void Dispose(){
            if(record!=null)try{record.state="recent";record.Save(path);}catch{}
        }
    }
    static bool Focused(Node n){
        try{return n.e.Current.HasKeyboardFocus;}catch{return true;}
    }
    static string ElementKey(string win,Node n){
        return Hash(win+"|"+n.native.ToInt64()+"|"+n.row.kind+"|"+String.Join(".",n.e.GetRuntimeId())+"|"+n.row.aid);
    }
    static void AddHints(IntPtr h,string win,List<Node> nodes,List<Notice> peers){
        bool human=ActiveUser(h);
        foreach(var node in nodes){
            if(node.row.actions.Length==0)continue;
            if(human&&(!node.row.actions.Contains("set")||Focused(node))){node.row.busy="recent input";continue;}
            if(!peers.Any(n=>n.owner!=Identity&&n.part!="-"))continue;
            string key=ElementKey(win,node);
            var owner=peers.FirstOrDefault(n=>n.owner!=Identity&&n.part==key);
            if(owner!=null)node.row.busy=owner.label;
        }
    }
    static Reply Before(string code,string message){
        var r=Reply.Fail(code,message);r.phase="before";return r;
    }
    static Node Adjacent(List<Node> nodes,int index,Node button){
        if(index<0||index>=nodes.Count)return null;
        var label=nodes[index];
        if(!Object.ReferenceEquals(button.parent,label.parent))return null;
        return (label.row.kind=="Text"||label.row.kind=="Header"||label.row.kind=="HeaderItem")?label:null;
    }
    static bool SameLabel(Node label,IntPtr h,string token){
        if(label==null)return true;
        var current=DescribeNode(label.e,h,token);
        return current!=null&&current.row.id==label.row.id;
    }
    static List<Node> BindButtons(List<Node> nodes){
        // Button identity includes the visible, writable edits in this snapshot.
        // Do not hash sibling drafts into edit IDs. Distinct writers stay independent.
        var fields=nodes.Where(n=>n.row.kind=="Edit"&&n.row.actions.Contains("set")).ToList();
        string context=Hash(String.Join(",",fields.Select(n=>n.row.id).OrderBy(id=>id,StringComparer.Ordinal)));
        for(int i=0;i<nodes.Count;i++){
            var n=nodes[i];
            if((n.row.kind=="Button"||n.row.kind=="SplitButton")&&
                    (n.row.actions.Contains("invoke")||n.row.actions.Contains("press"))){
                // A repeated row can keep the same button while its recipient changes.
                n.leftLabel=Adjacent(nodes,i-1,n);
                n.rightLabel=Adjacent(nodes,i+1,n);
                if(n.leftLabel==null&&n.rightLabel==null&&fields.Count==0)continue;
                n.actionBasis=n.row.id;
                n.row.id=Hash(n.actionBasis+"|edits|"+context+"|"+
                    (n.leftLabel==null?"":n.leftLabel.row.id)+"|"+(n.rightLabel==null?"":n.rightLabel.row.id));
            }
        }
        return fields;
    }
    sealed class ControlsInUse:IDisposable {
        readonly List<Mutex> gates=new List<Mutex>();
        public bool Take(string key){
            var gate=new Mutex(false,@"Local\TeamSilver.WB."+key);
            bool owned;
            try{owned=gate.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
            if(!owned){gate.Dispose();return false;}
            gates.Add(gate);return true;
        }
        public void Dispose(){
            foreach(var gate in gates){gate.ReleaseMutex();gate.Dispose();}
        }
    }
    static Reply Coordinated(Node n,IntPtr h,Request q,string win,List<Node> edits){
        if(PersonFirst(h,q.op,Focused(n)))return GiveWay();
        string slot=ElementKey(win,n);
        bool button=n.actionBasis!=null&&(q.op=="invoke"||q.op=="press");
        using(var inUse=new ControlsInUse()){
            if(!inUse.Take(slot))return Before("BUSY","This control is in use. Read it again after the current action.");
            var drafts=new List<Notice>();
            if(button){
                // Another connection may have changed an edit after this button was read.
                // Hold the edit locks only for this call, never for the notice interval.
                try{
                    if(!SameLabel(n.leftLabel,h,q.target)||!SameLabel(n.rightLabel,h,q.target))
                        return Before("STALE_ELEMENT","A label next to this button changed. Inspect it again.");
                    foreach(var edit in edits){
                        string field=ElementKey(win,edit);
                        if(!inUse.Take(field))return Before("BUSY","A field in this window is changing. Re-read the draft.");
                        if(ActiveUser(h)&&Focused(edit))return GiveWay();
                        var current=DescribeNode(edit.e,h,q.target);
                        if(current==null||current.row.id!=edit.row.id||!current.row.actions.Contains("set"))
                            return Before("STALE_ELEMENT","The form changed. Inspect the fields and button again.");
                        var prior=Notice.Load(FileFor(field,".lock"));
                        if(prior!=null&&prior.kind=="set"&&prior.owner!=Identity)drafts.Add(prior);
                    }
                }catch{return Before("CHECK_UNAVAILABLE","Could not confirm the form. Inspect it again.");}
            }
            string file;
            Notice previous;
            Notice use;
            try{
                file=FileFor(slot,".lock");
                previous=Notice.Load(file);
                if(previous!=null&&(previous.window!=win||previous.part!=slot))throw new IOException();
                bool other=previous!=null&&previous.owner!=Identity;
                if(other||drafts.Count!=0){
                    var evidence=drafts.Select(x=>x.nonce).OrderBy(x=>x,StringComparer.Ordinal).ToList();
                    if(previous!=null)evidence.Add(previous.nonce);
                    string ticket=Hash(String.Join(",",evidence)+"|"+slot+"|"+Identity+"|"+q.id+"|"+q.op);
                    if(q.handoff!=ticket){
                        var conflict=drafts.Count==0?
                            Before("OTHER_CLIENT_BUSY","Another connection just used this control. Check the effect before deciding whether to take over."):
                            Before("REVIEW_DRAFT","Another connection recently edited this window. Check whose work this action may submit.");
                        conflict.holder=drafts.Count==0?previous.label:drafts[0].label;
                        conflict.handoff=ticket;return conflict;
                    }
                }else if(!String.IsNullOrEmpty(q.handoff)){
                    return Before("HANDOFF_STALE","That observation expired. Inspect the control again.");
                }
                use=Notice.New(win,slot,q.op);
                use.Save(file);
            }catch{return Before("GUARD_UNAVAILABLE","The control's coordination state could not be confirmed.");}
            var r=Apply(n,h,q);
            // A rejected draft or unchanged value must not occupy a control.
            // After uncertain dispatch retain the mark, even if the provider failed.
            try{
                if(r.phase=="before"||r.code=="STALE"||r.code=="UNAVAILABLE"||r.code=="TEXT"||
                    r.code=="UNSUPPORTED"||r.code=="PAUSED"||r.code=="UNCHANGED"){
                    if(previous==null)File.Delete(file);
                    else{previous.Save(file);File.SetLastWriteTimeUtc(file,previous.stamp);}
                }else{use.state="recent";use.Save(file);}
            }catch{r.message+=" Check the coordination state.";}
            return r;
        }
    }
    static Reply Activity(IntPtr h,string win,Request q){
        var r=Reply.Good("Local activity in the last 12 seconds.");
        r.slot=win.Substring(0,6);
        var lines=Recent(win).Select(n=>(n.owner==Identity?"self ":"")+n.Summary()).Take(12).ToList();
        if(ActiveUser(h))lines.Insert(0,"foreground group: recent input or unknown");
        r.activity=lines.ToArray();
        if(Shared.Paused()||!Matches(h,q.target))return Before("STALE_WINDOW","Read this window again.");
        return r;
    }
}
}
