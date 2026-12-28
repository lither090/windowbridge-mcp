using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Automation;

namespace Bridge {
public class Request {
    public string op, target, id, text, filter, button, handoff;
    public bool replace;
    public int[] crop;
}
public class Target {
    public string token {get;set;}
    public string owner {get;set;}
    public string app {get;set;}
    public string title {get;set;}
    public int pid {get;set;}
    public override string ToString(){return app+"   ·   "+title+"    ["+pid+"]";}
}
public class Row {
    public string id {get;set;}
    public string kind {get;set;}
    public string label {get;set;}
    public string value {get;set;}
    public string state {get;set;}
    public string aid {get;set;}
    public string[] actions {get;set;}
    public string source {get;set;}
    public string busy {get;set;}
    public bool enabled {get;set;}
    public string available {get{return String.Join("  ",actions.Select(Shared.ActionName));}}
}
public class Reply {
    public bool ok, paused, focusChanged, truncated;
    public string code, message, image, method, phase, hresult, slot, handoff, holder;
    public string[] activity;
    public int[] sample;
    public List<Target> windows;
    public Target now;
    // Report only whether this very window was foreground, never the identity of another app.
    public bool? targetForeground;
    public string focusBefore,focusAfter;
    public List<Row> items;
    public static Reply Good(string m){return new Reply{ok=true,code="OK",message=m};}
    public static Reply Fail(string c,string m){return new Reply{code=c,message=m};}
}
public static class Shared {
    public static readonly Encoding Utf=new UTF8Encoding(false);
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=33554432};}
    // A public copy never reads the private development install's state.
    // These are process-local settings inherited only by the helper processes.
    static string Setting(string key){return Environment.GetEnvironmentVariable("TSWB_"+key)??"";}
    static string State(){
        // MSIX hosts can get private views of newly created AppData files.
        // A pause or handoff has to reach a second host under the same user.
        string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(String.IsNullOrWhiteSpace(profile)||!Path.IsPathRooted(profile))
            throw new InvalidOperationException("No local user profile.");
        var dir=Path.Combine(profile,".teamsilver","WindowBridge");
        string test=Setting("TEST");
        if(System.Text.RegularExpressions.Regex.IsMatch(test,@"\A[a-f0-9]{32}\z"))
            return Path.Combine(Path.GetTempPath(),"teamsilver-test-"+test);
        return dir;
    }
    public static readonly string Home=State();
    static string Flag {get{return Path.Combine(Home,"status.txt");}}
    public static readonly string Client=Setting("SESSION");
    public static readonly string Title=Setting("TITLE");
    static readonly string[] Allowed=Setting("ALLOW").Split('|');
    public static bool CanSee(string name,int pid){
        return System.Text.RegularExpressions.Regex.IsMatch(Client,@"\A[a-f0-9]{32}\z") &&
            Allowed.Any(x=>!String.IsNullOrWhiteSpace(x)&&(x.All(Char.IsDigit)?x==pid.ToString():String.Equals(name,x,StringComparison.OrdinalIgnoreCase)));
    }
    public static bool CanAct {get{return Setting("ACTIONS")=="1";}}
    public static bool CanCapture {get{return Setting("IMAGES")=="1";}}
    public static string Generation {get{return File.GetLastWriteTimeUtc(Flag).Ticks.ToString();}}
    // Panel reads must never prevent another host from saving its status.
    public static string ReadShared(string f){
        using(var input=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(input.Length>1024)throw new IOException();
            using(var r=new StreamReader(input,Utf))return r.ReadToEnd();
        }
    }
    public static void WriteShared(string f,string text){
        if((File.GetAttributes(Path.GetDirectoryName(f))&FileAttributes.ReparsePoint)!=0)throw new IOException();
        var temp=f+"."+Guid.NewGuid().ToString("N")+".tmp";
        var data=Utf.GetBytes(text);
        using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            stream.Write(data,0,data.Length);
        }
        try{
            for(int i=0;;i++){
                try{
                    if(File.Exists(f)){
                        if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                        File.Replace(temp,f,null);
                    }else File.Move(temp,f);
                    return;
                }catch(IOException){if(i>=8)throw;Thread.Sleep(12);}
            }
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static bool Paused(){
        try{return File.Exists(Flag) && ReadShared(Flag).Trim()!="ready";}catch{return true;}
    }
    public static Reply Status(string op){
        if(op=="pause"||op=="resume"){
            Directory.CreateDirectory(Home);
            WriteShared(Flag,op=="pause"?"paused":"ready");
        }
        bool p=Paused();
        var r=Reply.Good(p?"일시 중지됨 · 새 작업 차단":"준비됨 · 물리 입력 사용 안 함");r.paused=p;return r;
    }
    public static string ActionName(string a){
        switch(a){case "invoke":return "실행";case "press":return "기본 동작";case "select":return "선택";case "toggle":return "전환";case "set":return "값 설정";case "down":return "아래로";case "up":return "위로";case "expand":return "펼치기";case "collapse":return "접기";default:return a;}
    }
    public static Reply Run(Request q){
        Reply r;
        try {
            if(q.op=="status"||q.op=="pause"||q.op=="resume")r=Status(q.op);
            else if(Paused())r=Reply.Fail("PAUSED","일시 중지 상태입니다. 사용자가 재개한 뒤 다시 시도하세요.");
            // Window enumeration only uses Win32 metadata. Retain a disposable worker
            // for every provider read, capture and action that could hang.
            else if(q.op=="list"){
                r=Engine.Work(q);
                if(Paused())r=Reply.Fail("PAUSED","창을 찾는 중 일시 중지되었습니다.");
            }
            else r=Worker(q);
        }catch(Exception e){r=Reply.Fail("LOCAL","요청을 처리하지 못했습니다. "+e.GetType().Name);}
        r.paused=Paused();return r;
    }
    static Reply Worker(Request q){
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WindowBridge.Agent.exe");
        var start=new ProcessStartInfo(path,"--worker"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Utf,StandardErrorEncoding=Utf};
        using(var p=Process.Start(start)){
            var line=Utf.GetBytes(Json().Serialize(q)+"\n");
            var output=p.StandardOutput.ReadToEndAsync();
            var err=p.StandardError.ReadToEndAsync();
            p.StandardInput.BaseStream.Write(line,0,line.Length); p.StandardInput.BaseStream.Flush();p.StandardInput.Close();
            if(!p.WaitForExit(11000)){
                try {p.Kill();} catch{}
                return Reply.Fail("TIMEOUT","대상 응답 시간 초과. 이미 전달됐을 수 있어요. 다시 실행하기 전에 결과를 확인하세요.");
            }
            if(p.ExitCode!=0 || String.IsNullOrEmpty(output.Result))return Reply.Fail("UNCERTAIN","작업 프로세스 응답 없음. 대상 상태를 다시 확인하세요.");
            return Json().Deserialize<Reply>(output.Result);
        }
    }
}
public static partial class Engine {
    delegate bool EnumProc(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr l);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder sb,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder sb,int n);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flags);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr root,IntPtr child);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int n);
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr SendTimed(IntPtr h,int msg,IntPtr w,string s,int flags,int ms,out IntPtr result);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    // Measure only the target's client image. A page can be empty while a toolbar
    // or controls at the edges are visible. Distinguish that case from an empty capture.
    static int Detail(Bitmap bmp){
        int w=bmp.Width,h=bmp.Height,x0=w/12,y0=h/12;
        int sx=Math.Max(1,w/120),sy=Math.Max(1,h/100);
        var colors=new HashSet<int>();
        for(int x=x0;x<w-x0;x+=sx)
            for(int y=y0;y<h-y0;y+=sy)
                if(colors.Add(bmp.GetPixel(x,y).ToArgb()) && colors.Count>=5)return 2;
        for(int y=0;y<y0;y+=Math.Max(1,y0/32))
            for(int x=0;x<w;x+=Math.Max(1,sx/2)){
                colors.Add(bmp.GetPixel(x,y).ToArgb());
                colors.Add(bmp.GetPixel(x,h-1-y).ToArgb());
                if(colors.Count>=5)return 1;
            }
        for(int x=0;x<x0;x+=Math.Max(1,x0/24))
            for(int y=y0;y<h-y0;y+=sy){
                colors.Add(bmp.GetPixel(x,y).ToArgb());
                colors.Add(bmp.GetPixel(w-1-x,y).ToArgb());
                if(colors.Count>=5)return 1;
            }
        return 0;
    }
    // Ask Windows for one timestamp only. Never install hooks or inspect keys.
    [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint cbSize,dwTime;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput last);
    internal static bool ShouldYield(bool sameOwner,bool known,uint now,uint last){
        if(!sameOwner)return false;
        int delta=unchecked((int)(now-last));
        return !known||delta<3000;
    }
    public static bool ActiveUser(IntPtr h){
        IntPtr fg=GetForegroundWindow();
        if(fg==IntPtr.Zero)return true;
        IntPtr owner=GetAncestor(h,3);
        if(owner==IntPtr.Zero)return true;
        if(GetAncestor(fg,3)!=owner)return false;
        var data=new LastInput{cbSize=(uint)Marshal.SizeOf(typeof(LastInput))};
        bool known=GetLastInputInfo(ref data);
        return ShouldYield(true,known,unchecked((uint)Environment.TickCount),data.dwTime);
    }
    internal static bool YieldForAction(bool recent,string op,bool focused){
        // A distinct edit can be filled without changing the current selection or tab.
        return recent&&(op!="set"||focused);
    }
    public static bool PersonFirst(IntPtr h,string op,bool focused){
        return YieldForAction(ActiveUser(h),op,focused);
    }
    static Reply GiveWay(){
        var r=Reply.Fail("USER_ACTIVE","The target window is active. Give the person room to finish, then read again.");
        r.phase="before";return r;
    }
    public static int PidForCheck(IntPtr h){return PID(h);}
    public static bool IsEdge(IntPtr h){return Describe(h,"msedge")!=null;}
    static int PID(IntPtr h){int pid; GetWindowThreadProcessId(h,out pid);return pid;}
    // Never expose another window's title, process, handle, or token as a side effect of a call.
    static string FocusScope(IntPtr window,IntPtr owner){
        if(window==IntPtr.Zero)return "unknown";
        if(window==owner)return "target";
        if(GetWindow(window,4)==owner && PID(window)==PID(owner))return "ownedPopup";
        return "outside";
    }
    static string ClassName(IntPtr h){var b=new StringBuilder(256);GetClassName(h,b,256);return b.ToString();}
    static string Cut(string text,int n){return String.IsNullOrEmpty(text)?"":text.Length<=n?text:text.Substring(0,n-1)+"…";}
    static string Hash(string v){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(Shared.Utf.GetBytes(v)),0,12).Replace("-","").ToLowerInvariant();}
    static int session=Process.GetCurrentProcess().SessionId;
    static Target Describe(IntPtr h,string filter){
        if(h==IntPtr.Zero || !IsWindowVisible(h)||GetAncestor(h,2)!=h)return null;
        int pid=PID(h);
        try {
            using(var p=Process.GetProcessById(pid)){
                if(p.SessionId!=session)return null;
                string name=p.ProcessName;
                if(!Shared.CanSee(name,pid))return null;
                if(!String.IsNullOrWhiteSpace(filter) && !String.Equals(filter,name,StringComparison.OrdinalIgnoreCase) && pid.ToString()!=filter)return null;
                if(new[]{"WindowBridge","WindowBridge.Agent","WindowBridge.Board","LockApp","CredentialUIBroker","consent","LogonUI","winlogon"}
                    .Contains(name,StringComparer.OrdinalIgnoreCase))return null;
                var b=new StringBuilder(4096);int count=GetWindowText(h,b,4096);
                string title=b.ToString(),ownerToken=null;
                if(String.IsNullOrWhiteSpace(title)){
                    // A Chromium toolbar flyout is a separate, usually untitled, top-level
                    // window. Never return an anonymous desktop window or cross a PID.
                    if(!String.Equals(name,"msedge",StringComparison.OrdinalIgnoreCase) ||
                       ClassName(h)!="Chrome_WidgetWin_1")return null;
                    IntPtr owner=GetWindow(h,4);
                    if(owner==IntPtr.Zero||owner==h||PID(owner)!=pid||GetAncestor(h,3)!=owner||
                       !IsWindowVisible(owner)||ClassName(owner)!="Chrome_WidgetWin_1"||
                       GetAncestor(owner,3)!=owner||GetWindow(owner,4)!=IntPtr.Zero)return null;
                    var tOwner=Describe(owner,filter);
                    if(tOwner==null||tOwner.owner!=null)return null;
                    ownerToken=tOwner.token; title="[Edge popup] "+owner.ToInt64().ToString("X");
                }
                if(Shared.Title!=""&&title!=Shared.Title)return null;
                if(count==4095)return null;
                // First half: this window for as long as it lives. Second half: its current title.
                string life=p.StartTime.ToUniversalTime().Ticks+"|"+ClassName(h)+"|"+Anchor(ownerToken)+"|"+Shared.Client+"|"+Shared.Generation;
                string t=h.ToInt64().ToString("X")+"-"+pid+"-"+Hash(life).Substring(0,12)+Hash(life+"|"+title+"|"+ownerToken).Substring(0,12);
                return new Target{token=t,title=Cut(title,400),app=name,pid=pid,owner=ownerToken};
            }
        }catch{return null;}
    }
    static Reply ListWindows(string filter){
        var r=Reply.Good("대상 창을 선택하세요.");r.windows=new List<Target>();
        // Prefilter HWNDs by PID only as a hint. Describe still validates the live
        // process, session, visibility, owner, title and client-specific identity.
        HashSet<int> candidates=null;
        int requested;
        if(Int32.TryParse(filter,out requested)&&requested>0&&requested.ToString()==filter)
            candidates=new HashSet<int>{requested};
        else if(String.Equals(filter,"msedge",StringComparison.OrdinalIgnoreCase)){
            try{
                var procs=Process.GetProcessesByName("msedge");
                try{candidates=new HashSet<int>(procs.Select(p=>p.Id));}
                finally{foreach(var p in procs)p.Dispose();}
            }catch{candidates=null;}
        }
        EnumWindows((h,l)=>{
            if(candidates!=null&&!candidates.Contains(PID(h)))return true;
            var t=Describe(h,filter);if(t!=null)r.windows.Add(t);return true;
        },IntPtr.Zero);
        return r;
    }
    public static bool Matches(IntPtr h,string token){var t=Describe(h,null);return t!=null && t.token==token;}
    static string Anchor(string token){return token==null||token.Length<=12?"":token.Substring(0,token.Length-12);}
    // The same live window under any title, or null.
    static Target Same(IntPtr h,string token){
        var t=Describe(h,null);
        return t!=null && t.token.Length==token.Length && Anchor(t.token)==Anchor(token)?t:null;
    }
    static Target Renamed(IntPtr h,string token){var t=Same(h,token);return t!=null && t.token!=token?t:null;}
    static Reply Stale(IntPtr h,string token,string message){
        var r=Reply.Fail("STALE_WINDOW",message);r.now=Renamed(h,token);
        if(r.now!=null)r.message="같은 창의 제목이 바뀌었습니다. now의 제목을 확인하고 그 토큰으로 이어 가세요.";
        return r;
    }
    // A loading page renames its tab and window at any moment. Selecting an exact tab stays valid
    // meanwhile. Every other action needs the title that was read.
    public static bool Live(IntPtr h,Request q,bool tab){
        var t=Same(h,q.target);
        return t!=null && (t.token==q.target || (tab && q.op=="select"));
    }
    static bool PaintClient(IntPtr h,Bitmap bmp,uint flags){
        using(var g=Graphics.FromImage(bmp)){
            g.Clear(Color.Black);
            var dc=g.GetHdc();
            try{return PrintWindow(h,dc,flags);}finally{g.ReleaseHdc(dc);}
        }
    }
    static Reply Capture(IntPtr h,Request q){
        Rect rect;
        if(IsIconic(h)||!GetClientRect(h,out rect))return Reply.Fail("NOT_VISIBLE","최소화 상태이거나 창 영역을 확인할 수 없어요.");
        int w=rect.right-rect.left,ht=rect.bottom-rect.top;
        if(w<2||ht<2||w>8192||ht>8192||(long)w*ht>14000000)return Reply.Fail("SIZE","창 크기가 미리 보기 범위를 벗어났어요.");
        int[] c=q.crop;
        if(c!=null && (c.Length!=4||c[0]<0||c[1]<0||c[2]<1||c[3]<1||c[2]>w||c[3]>ht||c[0]>w-c[2]||c[1]>ht-c[3]))
            return Reply.Fail("CROP","미리 보기 범위는 원본 "+w+"x"+ht+" 안에 있어야 합니다.");
        using(var bmp=new Bitmap(w,ht,PixelFormat.Format24bppRgb)){
            uint flags=ClassName(h).StartsWith("WindowsForms",StringComparison.OrdinalIgnoreCase)?1u:3u;
            if(!PaintClient(h,bmp,flags))return Reply.Fail("NO_IMAGE","이 창은 직접 캡처에 응답하지 않아요.");
            int detail=Detail(bmp);
            if(detail==0 && flags!=1){
                if(!Matches(h,q.target))return Stale(h,q.target,"창이 바뀌었습니다.");
                if(Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
                if(PaintClient(h,bmp,1))detail=Detail(bmp);
            }
            if(detail==0)return Reply.Fail("BLANK","색상 변화가 거의 없어요. 화면이 비었거나 캡처가 제한될 수 있습니다. inspect로 확인하세요.");
            if(IsIconic(h)||!GetClientRect(h,out rect)||w!=rect.right-rect.left||ht!=rect.bottom-rect.top)
                return Reply.Fail("STALE_SIZE","창 크기가 바뀌었습니다. 다시 확인하세요.");
            // Crop before encoding or sending bytes across either process boundary.
            using(var clipped=c==null?null:bmp.Clone(new Rectangle(c[0],c[1],c[2],c[3]),PixelFormat.Format24bppRgb))
            using(var ms=new MemoryStream()){
                (clipped??bmp).Save(ms,ImageFormat.Png);
                if(ms.Length>16000000)return Reply.Fail("SIZE","미리 보기 크기가 너무 큽니다.");
                var r=Reply.Good("대상 창만 요청했습니다. 앱에 따라 일부가 비거나 이전 화면일 수 있어요.");
                if(detail==1){
                    r.method="ClientMargins.v1";
                    r.message="가장자리에 내용이 있지만 중앙은 거의 단색입니다. 본문은 inspect로도 확인하세요.";
                }
                if(c!=null)r.sample=new int[]{w,ht,c[0],c[1],c[2],c[3]};
                r.image=Convert.ToBase64String(ms.GetBuffer(),0,(int)ms.Length);return r;
            }
        }
    }
    class Node {
        public AutomationElement e, parent;
        public Node leftLabel, rightLabel;
        public IntPtr native;
        public Row row;
        public bool edit, button, tab;
        public string expand, scroll, toggleState, actionBasis;
        public T Pattern<T>(AutomationPattern p) where T:class {object obj;return e.TryGetCurrentPattern(p,out obj)?obj as T:null;}
    }
    static Node DescribeNode(AutomationElement el,IntPtr root,string token,bool browserChrome=false){
        var c=el.Current;
        if(c.ProcessId!=PID(root)||c.IsPassword)return null;
        IntPtr h=new IntPtr(c.NativeWindowHandle);
        if(h!=IntPtr.Zero && (PID(h)!=c.ProcessId || (h!=root && !IsChild(root,h))))return null;
        string klass=h==IntPtr.Zero?"":ClassName(h).ToUpperInvariant();
        bool edit=klass=="EDIT"||klass.StartsWith("WINDOWSFORMS10.EDIT.");
        bool button=klass=="BUTTON"||klass.StartsWith("WINDOWSFORMS10.BUTTON.");
        int style=h==IntPtr.Zero?0:GetWindowLong(h,-16);
        if(edit && (style&0x20)!=0)return null;
        string kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
        var row=new Row{kind=kind,label=Cut(c.Name,150),aid=Cut(c.AutomationId,100),enabled=c.IsEnabled,value="",source="UIA"};
        var n=new Node{row=row,e=el,native=h};
        var a=new List<string>();
        var val=n.Pattern<ValuePattern>(ValuePattern.Pattern);
        string raw="";
        if(val!=null && kind=="Edit"){raw=val.Current.Value??"";row.value=Cut(raw,320);}
        var toggle=n.Pattern<TogglePattern>(TogglePattern.Pattern);
        var sel=n.Pattern<SelectionItemPattern>(SelectionItemPattern.Pattern);
        var expand=n.Pattern<ExpandCollapsePattern>(ExpandCollapsePattern.Pattern);
        if(toggle!=null)n.toggleState=toggle.Current.ToggleState.ToString();
        if(kind!="Edit" && toggle!=null)row.value=n.toggleState;
        else if(kind!="Edit" && sel!=null)row.value=sel.Current.IsSelected?"Selected":"";
        if(expand!=null)n.expand=expand.Current.ExpandCollapseState.ToString();
        // An edit keeps its text in value. Its expand or scroll state is reported separately.
        if(kind=="Edit")row.state=n.expand;
        else if(expand!=null && toggle==null && sel==null)row.value=n.expand;
        if(c.IsEnabled && !IsIconic(root) && (h!=IntPtr.Zero ? IsWindowVisible(h) : !c.IsOffscreen)){
            // Actions use a separate UIA3 client with auto focus disabled.
            if(kind=="Edit" && (val==null?edit:!val.Current.IsReadOnly) && (!edit||(style&0x800)==0)){
                n.edit=edit; a.Add("set");
            }
            if(toggle!=null)a.Add("toggle");
            if(sel!=null)a.Add("select");
            if(expand!=null && expand.Current.ExpandCollapseState!=ExpandCollapseState.LeafNode)
                a.Add(expand.Current.ExpandCollapseState==ExpandCollapseState.Expanded?"collapse":"expand");
            n.button=button && ((kind=="Button" && ((style&15)<=1 || (style&15)==11)) || (kind=="CheckBox" && toggle!=null));
            if((n.button||n.Pattern<InvokePattern>(InvokePattern.Pattern)!=null) && toggle==null && sel==null && kind!="Edit")a.Add("invoke");
            // Only explicit press requests can trigger a provider default action.
            if(h==IntPtr.Zero && toggle==null && !a.Contains("invoke") &&
               (kind=="Button"||kind=="MenuItem"||kind=="SplitButton"||
                (kind=="ListItem" && row.label.Length>0 && c.Name.Length<=150 && sel!=null)))a.Add("press");
            var sp=n.Pattern<ScrollPattern>(ScrollPattern.Pattern);
            if(sp!=null&&sp.Current.VerticallyScrollable){a.Add("down");a.Add("up");n.scroll=sp.Current.VerticalScrollPercent.ToString("F1")+"%";if(kind=="Edit")row.state=(n.expand==null?"":n.expand+" ")+n.scroll;else row.value=n.scroll;}
        }
        if(n.edit||n.button)row.source="Win32";
        // Include the hidden tail of long native edits in the element identity.
        // If complete validation is impossible, refuse writes to that edit.
        if(n.edit&&val!=null&&raw.Length>=2000){
            string whole;
            if(ReadComparisonValue(n,root,val,out whole))raw=whole;
            else a.Remove("set");
        }
        row.actions=a.ToArray();
        if(a.Count==0 && row.label=="" && row.value=="" && row.aid=="")return null;
        // Edge gives each tab its own runtime ID, while its name holds the page title and memory use.
        // Other tab controls may reuse an ID by position, so they keep the full check.
        n.tab=browserChrome && kind=="TabItem" && h==IntPtr.Zero && sel!=null && (c.AutomationId??"").StartsWith("view_",StringComparison.Ordinal);
        row.id=n.tab?Hash(Anchor(token)+"|edge-tab|"+String.Join(".",el.GetRuntimeId())+"|"+c.AutomationId):
            Hash(token+"|"+String.Join(".",el.GetRuntimeId())+"|"+h+"|"+kind+"|"+c.AutomationId+"|"+c.Name+"|"+raw+"|"+row.value+"|"+row.state);
        return n;
    }
    // Opt-in read-only text stream. Do not create a Node, expose ValuePattern,
    // or issue actionable element IDs. Standard inspect/action matching is unchanged.
    // Ask the provider for a visible document without enumerating toolbar controls.
    // UIA may not have exposed the renderer on the first inspection of a tab.
    // After a tab switch Edge may expose both documents as "visible", with the old one first.
    // Compare only top-level documents (frames stay in their document) and never use ordering
    // to resolve two competing pages. The result also gates traversal for ordinary controls.
    static AutomationElement EdgeDocument(IntPtr root,AutomationElement window,out bool ambiguous){
        ambiguous=false;
        int pid=PID(root);
        var all=window.FindAll(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new PropertyCondition(AutomationElement.IsPasswordProperty,false),
            new PropertyCondition(AutomationElement.ProcessIdProperty,pid)));
        if(all.Count==0)return null;
        if(all.Count==1)return all[0];
        if(all.Count>80){ambiguous=true;return null;}
        var tops=new List<AutomationElement>();var walker=TreeWalker.ControlViewWalker;
        var rootId=window.GetRuntimeId();
        foreach(AutomationElement element in all){
            var p=walker.GetParent(element);
            for(int i=0;p!=null && i<64;i++){
                if(p.GetRuntimeId().SequenceEqual(rootId)){tops.Add(element);break;}
                if(p.Current.ControlType==ControlType.Document || p.Current.ProcessId!=pid || p.Current.IsPassword)break;
                p=walker.GetParent(p);
            }
        }
        if(tops.Count==1)return tops[0];
        var active=Describe(root,"msedge");if(active==null){ambiguous=true;return null;}
        var title=active.title.Trim();
        var match=tops.Where(d=>{
            var s=(d.Current.Name??"").Trim();
            return s.Length>0 && (title==s || title.StartsWith(s+" - ",StringComparison.Ordinal) ||
                title.StartsWith(s+" 외 페이지 ",StringComparison.Ordinal) ||
                title.StartsWith(s+" and ",StringComparison.Ordinal));
        }).ToList();
        if(match.Count==1)return match[0];
        ambiguous=true;return null;
    }
    static bool ActiveTop(AutomationElement doc,AutomationElement expected){
        return expected!=null && doc.GetRuntimeId().SequenceEqual(expected.GetRuntimeId()) &&
            !doc.Current.IsPassword && !doc.Current.IsOffscreen;
    }
    static bool WithinWindow(IntPtr root,AutomationElement window,AutomationElement el){
        var id=window.GetRuntimeId();
        var tree=TreeWalker.ControlViewWalker;
        int pid=PID(root);
        for(int i=0;el!=null&&i<80;i++){
            if(id.SequenceEqual(el.GetRuntimeId()))return true;
            var c=el.Current;
            var h=new IntPtr(c.NativeWindowHandle);
            if(c.IsPassword||c.ProcessId!=pid||
               (h!=IntPtr.Zero&&h!=root&&(!IsChild(root,h)||PID(h)!=pid)))break;
            el=tree.GetParent(el);
        }
        return false;
    }
    static Reply DocumentText(IntPtr root,string token){
        var window=AutomationElement.FromHandle(root);
        int pid=PID(root);
        bool edge=IsEdge(root),ambiguous=false;
        var docCondition=new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new PropertyCondition(AutomationElement.IsPasswordProperty,false),
            new PropertyCondition(AutomationElement.ProcessIdProperty,pid));
        for(int attempt=0;attempt<3;attempt++){
            if(attempt!=0)Thread.Sleep(attempt*170);
            if(!Matches(root,token))return Stale(root,token,"창이 바뀌었습니다.");
            if(Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
            var doc=edge?EdgeDocument(root,window,out ambiguous):window.FindFirst(TreeScope.Descendants,docCondition);
            if(ambiguous)return Reply.Fail("AMBIGUOUS_DOCUMENT","현재 탭의 문서를 하나로 구별할 수 없습니다.");
            if(doc==null)continue;
            var d=doc.Current;var native=new IntPtr(d.NativeWindowHandle);
            if(d.ProcessId!=pid || d.IsPassword || d.IsOffscreen || !WithinWindow(root,window,doc) ||
               (native!=IntPtr.Zero && (PID(native)!=pid || (native!=root&&!IsChild(root,native)))))
                return Reply.Fail("NO_DOCUMENT","대상 창 안에서 읽을 문서를 확인하지 못했습니다.");
            var r=PlainText(root,token,doc);
            if(!r.ok)return r;
            if(r.items.Count==0&&!r.truncated&&attempt==0)continue;
            if(Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
            var finalDoc=edge?EdgeDocument(root,window,out ambiguous):window.FindFirst(TreeScope.Descendants,docCondition);
            if(ambiguous)return Reply.Fail("AMBIGUOUS_DOCUMENT","조회 중 현재 탭의 문서가 모호해졌습니다.");
            if(finalDoc==null||doc.Current.IsOffscreen||doc.Current.IsPassword||
               !doc.GetRuntimeId().SequenceEqual(finalDoc.GetRuntimeId())||!WithinWindow(root,window,finalDoc)||
               !Matches(root,token))return Stale(root,token,"읽는 동안 문서가 바뀌었습니다.");
            r.method="DocumentText.v1";return r;
        }
        return Reply.Fail("NO_DOCUMENT","표시 중인 문서를 확인하지 못했습니다. 현재 탭과 창 제목을 다시 확인하세요.");
    }
    static Reply PlainText(IntPtr root,string token,AutomationElement doc=null){
        var r=Reply.Good("본문 읽기");r.method="StaticText.v1"; r.items=new List<Row>();
        var timer=Stopwatch.StartNew();int count=0,chars=0,process=PID(root);
        var tree=TreeWalker.ControlViewWalker;
        var nodes=new Stack<AutomationElement>();
        nodes.Push(doc??AutomationElement.FromHandle(root));
        var outside=new Stack<bool>();bool edge=doc==null && IsEdge(root);outside.Push(edge);
        AutomationElement active=null;
        if(edge){
            bool ambiguous;active=EdgeDocument(root,nodes.Peek(),out ambiguous);
            if(ambiguous)return Reply.Fail("AMBIGUOUS_DOCUMENT","현재 탭의 문서를 하나로 구별할 수 없습니다.");
        }
        while(nodes.Count!=0){
            var parent=nodes.Pop();bool browser=outside.Pop();
            var children=new List<AutomationElement>();
            try{
                if(parent!=null&&count>0){
                    var c=parent.Current;
                    if(c.ProcessId!=process||c.IsPassword)continue;
                    var h=new IntPtr(c.NativeWindowHandle);
                    if(h!=IntPtr.Zero&&(PID(h)!=process||(h!=root&&!IsChild(root,h))))continue;
                    var kind=c.ControlType;
                    if(browser && kind==ControlType.Document){
                        if(!ActiveTop(parent,active))continue;
                        browser=false;
                    }
                    if(kind==ControlType.TitleBar||kind==ControlType.Edit||kind==ControlType.ComboBox||
                       kind==ControlType.Menu||kind==ControlType.MenuBar||kind==ControlType.ToolBar||
                       kind==ControlType.ListItem&&h!=IntPtr.Zero)continue;
                    if(h!=IntPtr.Zero){
                        var cls=ClassName(h).ToUpperInvariant();
                        if(cls=="EDIT"||cls.StartsWith("WINDOWSFORMS10.EDIT.")||cls.StartsWith("RICHEDIT"))continue;
                    }
                    if(kind==ControlType.Button||kind==ControlType.CheckBox||kind==ControlType.RadioButton)continue;
                    object exp;
                    if(kind!=ControlType.Text && parent.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out exp)
                       && ((ExpandCollapsePattern)exp).Current.ExpandCollapseState==ExpandCollapseState.Collapsed)continue;
                    if(kind==ControlType.Text||kind==ControlType.Hyperlink||kind==ControlType.ListItem){
                        string label=(c.Name??"").Trim();
                        if(label.Length>0){
                            var row=new Row{kind=kind.ProgrammaticName.Replace("ControlType.",""),label=Cut(label,4096),enabled=false,actions=new string[0],source="StaticText"};
                            row.id="read-"+Hash(token+"|read|"+String.Join(".",parent.GetRuntimeId())+"|"+label);
                            r.items.Add(row); chars+=row.label.Length;
                            if(chars>=300000||r.items.Count>=1800){r.truncated=true;break;}
                            // UIA list names often repeat their child text verbatim.
                            if(kind==ControlType.ListItem)continue;
                        }
                    }
                }
                var e=tree.GetFirstChild(parent);
                while(e!=null){
                    if(++count>4200||timer.ElapsedMilliseconds>6900){r.truncated=true;break;}
                    children.Add(e); e=tree.GetNextSibling(e);
                }
            }catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(COMException){}
            if(r.truncated||timer.ElapsedMilliseconds>7000){r.truncated=true;break;}
            for(int i=children.Count-1;i>=0;i--){nodes.Push(children[i]);outside.Push(browser);}
        }
        if(!Matches(root,token))return Stale(root,token,"조회 도중 창이 바뀌었어요.");
        if(r.truncated)r.message="본문이 길어 일부만 읽었습니다.";
        return r;
    }
    static List<Node> Nodes(IntPtr root,string token,out bool limited,bool edge,bool addressOnly){
        var nodes=new List<Node>(); int count=0;var timer=Stopwatch.StartNew();
        var tree=TreeWalker.ControlViewWalker;
        var q=new Queue<AutomationElement>();q.Enqueue(AutomationElement.FromHandle(root));
        // Keep document tabs and list items separate from browser chrome, even if their names match.
        var chrome=new Queue<bool>();chrome.Enqueue(edge);
        int pid=PID(root);
        AutomationElement active=null;
        if(edge&&!addressOnly){
            bool ambiguous;
            try {active=EdgeDocument(root,q.Peek(),out ambiguous);}
            catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(COMException){}
        }
        limited=false;
        while(q.Count!=0){
            var parent=q.Dequeue();bool outside=chrome.Dequeue();
            try {
                var e=tree.GetFirstChild(parent);
                while(e!=null){
                    if(++count>540||timer.ElapsedMilliseconds>7000){limited=true;return nodes;}
                    try{
                        var c=e.Current;var kind=c.ControlType;
                        // An owned dialog can sit inside the owner's UIA tree. Do not walk
                        // through it or expose its handle-less descendants under the owner.
                        var wh=new IntPtr(c.NativeWindowHandle);
                        if(c.ProcessId==pid && !c.IsPassword && kind!=ControlType.TitleBar &&
                           (wh==IntPtr.Zero||wh==root||(PID(wh)==pid&&IsChild(root,wh)))){
                            bool browserChrome=outside && kind!=ControlType.Document;
                            bool inScope=!outside||browserChrome||(!addressOnly && ActiveTop(e,active));
                            if(inScope && (!addressOnly || browserChrome)){
                                q.Enqueue(e);chrome.Enqueue(browserChrome);
                                if(!addressOnly || kind==ControlType.ListItem || (kind==ControlType.Edit && c.AutomationId=="view_1017")){
                                    var n=DescribeNode(e,root,token,browserChrome);if(n!=null){n.parent=parent;nodes.Add(n);}
                                }
                            }
                        }
                    }catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(COMException){}
                    e=tree.GetNextSibling(e);
                }
            }catch(ElementNotAvailableException){}catch(COMException){}
        }
        return nodes;
    }

    static Reply Apply(Node n,IntPtr h,Request q){
        if(!n.row.actions.Contains(q.op))return Reply.Fail("UNSUPPORTED","요청한 동작을 이 요소에서 지원하지 않아요.");
        var check=DescribeNode(n.e,h,q.target,n.tab);
        if(check==null||check.row.id!=(n.actionBasis??q.id)||!check.row.actions.Contains(q.op)||!Live(h,q,n.tab)||!IsWindowEnabled(h)){
            var old=Reply.Fail("STALE","창이나 요소 상태가 달라졌습니다. 다시 읽으세요.");old.now=Renamed(h,q.target);return old;
        }
        if(Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
        if(PersonFirst(h,q.op,Focused(n)))return GiveWay();
        string seen=null;
        if(q.op=="set"){
            var input=n.Pattern<ValuePattern>(ValuePattern.Pattern);
            string current;
            if(input==null||!ReadComparisonValue(n,h,input,out current)){
                var err=Reply.Fail("EDIT_UNAVAILABLE","Cannot check the current edit safely.");err.phase="before";return err;
            }
            if(current==q.text){
                var same=Reply.Good("The same value is already present. No action was sent.");
                same.phase="before";same.code="UNCHANGED";return same;
            }
            if(current.Length>0&&!q.replace){
                var err=Reply.Fail("DRAFT_PRESENT","This edit already contains text. Only replace a draft you are authorized to change.");
                err.phase="before";return err;
            }
            seen=current;
        }
        var r=Reply.Good("요청 전달 · 대상에서 결과를 확인하세요.");r.code="DISPATCHED";r.method=n.row.source+"."+q.op;
        if(q.op=="set" && (q.text==null||q.text.Length>8192||q.text.Contains("\0")))return Reply.Fail("TEXT","입력 문구는 8,192자 이하로 설정하세요.");
        if(((q.op=="invoke"||q.op=="toggle")&&n.button)||(q.op=="set"&&n.edit)){
            IntPtr result;
            if(!Shared.CanAct||Shared.Paused()||!Matches(h,q.target)||!IsWindowEnabled(n.native)||!IsChild(h,n.native)||PID(n.native)!=PID(h))return Reply.Fail("UNAVAILABLE","사용할 수 없는 컨트롤입니다.");
            if(PersonFirst(h,q.op,Focused(n)))return GiveWay();
            if(n.edit){
                string live;
                var input=n.Pattern<ValuePattern>(ValuePattern.Pattern);
                if(input==null||!ReadComparisonValue(n,h,input,out live)||live!=seen)
                    return Before("STALE_ELEMENT","The text changed. Check it again.");
                if(PersonFirst(h,q.op,Focused(n)))return GiveWay();
                if(Shared.Paused())return Before("PAUSED","Paused.");
            }
            IntPtr rc=SendTimed(n.native,n.edit?12:245,IntPtr.Zero,n.edit?q.text:null,0x22,1600,out result);
            if(rc==IntPtr.Zero || (n.edit&&result==IntPtr.Zero))return Reply.Fail("UNCERTAIN","응답을 확인할 수 없어요. 같은 동작을 중복 실행하지 마세요.");
        }else {
            var env=new Envelope{q=q,hwnd=h.ToInt64(),rid=n.e.GetRuntimeId(),name=n.e.Current.Name??"",id=n.e.Current.AutomationId??"",kind=n.e.Current.ControlType.Id,tab=n.tab};
            if(q.op=="toggle")env.value=((int)n.Pattern<TogglePattern>(TogglePattern.Pattern).Current.ToggleState).ToString();
            if(q.op=="set")env.value=seen;
            try {
                if(!NoFocus.Dispatch(env)){
                    var fail=Reply.Fail("STALE_ELEMENT","실행 전 요소를 확인하지 못했습니다. 다시 읽으세요.");
                    fail.phase="before";fail.now=Renamed(h,q.target);return fail;
                }
            }catch(NativeError err){
                bool rejected=err.Hr==unchecked((int)0x80131509)||err.Hr==unchecked((int)0x80040200)||
                    err.Hr==unchecked((int)0x80040204)||err.Hr==unchecked((int)0x80131515);
                string hr="0x"+err.Hr.ToString("X8");
                var fail=Reply.Fail(!err.Started?"NOT_SENT":rejected?"REJECTED":"UNCERTAIN",
                    !err.Started?"실행 전에 동작을 확인하지 못했습니다. 요소와 지원 동작을 다시 읽으세요.":
                    rejected?"앱이 동작을 거절했습니다. 상태를 다시 읽고 지원 동작을 확인하세요.":
                    "실행을 요청했으나 결과가 불확실합니다. 반복하지 말고 상태를 확인하세요.");
                fail.phase=err.Started?"provider":"before";fail.hresult=hr;fail.method="UIA."+q.op;return fail;
            }catch(TimeoutException){
                var fail=Reply.Fail("UNCERTAIN","응답 시간 초과. 실행 여부를 먼저 확인하세요.");
                fail.phase="unknown";return fail;
            }
        }
        Thread.Sleep(110);
        try{
            bool confirmed=false;
            switch(q.op){
                case "set":{
                    string finalValue;
                    confirmed=ReadComparisonValue(n,h,n.Pattern<ValuePattern>(ValuePattern.Pattern),out finalValue)&&finalValue==q.text;
                    break;
                }
                case "toggle":confirmed=n.Pattern<TogglePattern>(TogglePattern.Pattern).Current.ToggleState.ToString()!=n.toggleState;break;
                case "select":confirmed=n.Pattern<SelectionItemPattern>(SelectionItemPattern.Pattern).Current.IsSelected;break;
                case "expand":case "collapse":case "press":
                    var ep=n.Pattern<ExpandCollapsePattern>(ExpandCollapsePattern.Pattern);
                    if(ep!=null && (n.expand=="Collapsed"||n.expand=="Expanded")){
                        string current=ep.Current.ExpandCollapseState.ToString();
                        confirmed=(current=="Expanded"&&n.expand=="Collapsed")||(current=="Collapsed"&&n.expand=="Expanded");
                    }
                    break;
                case "down":case "up":confirmed=n.Pattern<ScrollPattern>(ScrollPattern.Pattern).Current.VerticalScrollPercent.ToString("F1")+"%"!=n.scroll;break;
            }
            if(confirmed){
                r.message=q.op=="set"?"입력란 값만 확인했습니다. 앱의 수락 여부는 별도 확인하세요.":"변경된 상태를 다시 읽어 확인했습니다.";
                r.code="VERIFIED";
            }
        }catch{}
        return r;
    }
    // Compare a known draft only. Never return contents or actionable IDs.
    internal static string EditProof(string raw,string expected){
        if(String.Equals(raw,expected,StringComparison.Ordinal))return "MATCH";
        string a=raw.Replace("\r\n","\n").Replace('\r','\n');
        string b=expected.Replace("\r\n","\n").Replace('\r','\n');
        if(String.Equals(a,b,StringComparison.Ordinal))return "LINEBREAKS";
        if(a==b+"\n" && !b.EndsWith("\n",StringComparison.Ordinal))return "TERMINAL_EOL";
        if(a=="" || a=="\n")return "EMPTY";
        return "DIFFERENT";
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr ReadTextTimed(IntPtr h,int msg,IntPtr cap,[Out] StringBuilder text,int flags,int ms,out IntPtr length);
    // A Windows Forms value provider may return only the first 2,000 UTF-16 units.
    // Only for a previously identified, non-password native Edit. The string stays here.
    static bool SameNativeEdit(Node n,IntPtr root){
        if(!n.edit||n.native==IntPtr.Zero||!IsChild(root,n.native)||PID(n.native)!=PID(root))return false;
        string c=ClassName(n.native);
        return (c.Equals("EDIT",StringComparison.OrdinalIgnoreCase)||c.StartsWith("WindowsForms10.EDIT.",StringComparison.OrdinalIgnoreCase))&&
               (GetWindowLong(n.native,-16)&0x820)==0&&!n.e.Current.IsPassword&&
               n.e.Current.NativeWindowHandle==n.native.ToInt32()&&!Shared.Paused();
    }
    static bool ReadComparisonValue(Node n,IntPtr root,ValuePattern v,out string value){
        value=v.Current.Value??"";
        if(!n.edit||value.Length<2000)return true;
        if(!SameNativeEdit(n,root))return false;
        IntPtr len;
        if(SendTimed(n.native,14,IntPtr.Zero,null,0x22,180,out len)==IntPtr.Zero||
           len.ToInt64()<value.Length||len.ToInt64()>8192)return false;
        if(len.ToInt64()==value.Length)return SameNativeEdit(n,root);
        if(!SameNativeEdit(n,root))return false;
        var sb=new StringBuilder(8194);IntPtr copied;
        if(ReadTextTimed(n.native,13,new IntPtr(8194),sb,0x22,180,out copied)==IntPtr.Zero||
           copied!=len||sb.Length!=len.ToInt64()||!SameNativeEdit(n,root))return false;
        string full=sb.ToString();
        if(!full.StartsWith(value,StringComparison.Ordinal))return false;
        value=full;
        return true;
    }
    // One snapshot, two separate observations. UIA cannot prove application acceptance.
    // Only exact, unambiguous labels qualify. No fallback input and no button ID.
    static Reply ButtonObservation(IntPtr h,Request q,List<Node> nodes,out string state){
        state=null;
        if(String.IsNullOrWhiteSpace(q.button)||q.button.Length>144||
           q.button.IndexOfAny(new[]{'\r','\n','\0'})>=0)
            return Reply.Fail("CHECK_QUERY","확인할 버튼의 정확한 이름을 지정하세요.");
        var candidates=nodes.Where(x=>x.row.kind=="Button" && x.row.label==q.button).Take(2).ToList();
        if(candidates.Count==0){state="MISSING";return null;}
        if(candidates.Count!=1){state="AMBIGUOUS";return null;}
        var n=candidates[0];
        var now=DescribeNode(n.e,h,q.target);
        if(now==null||now.row.id!=n.row.id||now.row.enabled!=n.row.enabled||
           n.e.Current.Name!=q.button||!n.row.actions.SequenceEqual(now.row.actions))
           return Reply.Fail("STALE_ELEMENT","확인 중 버튼이 바뀌었습니다. 다시 읽으세요.");
        state=!now.row.enabled?"DISABLED":
            (now.row.actions.Contains("invoke")||now.row.actions.Contains("press"))?"ENABLED":"UNAVAILABLE";
        return null;
    }
    static Reply VerifyEdit(IntPtr h,Request q,List<Node> nodes,bool limited){
        bool byId=q.filter=="wb-check-form-id-v1";
        bool form=q.filter=="wb-check-form-v1"||byId;
        if(limited)return Reply.Fail("CHECK_TRUNCATED","창 전체를 확인하지 못해 확인을 보류합니다.");
        if(String.IsNullOrWhiteSpace(q.id)||q.id.Length>144||q.id.IndexOfAny(new[]{'\r','\n','\0'})>=0||
           q.text==null||q.text.Length>8192||q.text.Contains("\0"))
            return Reply.Fail("CHECK_QUERY","편집란의 정확한 이름과 확인할 내용을 지정하세요.");
        if(byId && (q.id.Length!=24||!q.id.All(ch=>"0123456789abcdef".IndexOf(ch)>=0)))
            return Reply.Fail("CHECK_QUERY","최신 입력란 ID를 지정하세요.");
        var matches=nodes.Where(x=>x.row.kind=="Edit" && (byId?x.row.id:x.row.label)==q.id).Take(2).ToList();
        if(byId && matches.Count==0)return Reply.Fail("STALE_ELEMENT","입력란 ID가 바뀌었습니다.");
        if(matches.Count!=1)return Reply.Fail(matches.Count==0?"NO_MATCH":"AMBIGUOUS","편집란을 하나로 식별하지 못했습니다.");
        var n=matches[0];
        var again=DescribeNode(n.e,h,q.target);
        if(again==null||again.row.id!=n.row.id||!again.row.actions.Contains("set")||
           (!byId && n.e.Current.Name!=q.id)||n.e.Current.IsPassword||!IsWindowEnabled(h))
           return Reply.Fail("STALE_ELEMENT","편집란을 새로 확인하세요.");
        var v=n.Pattern<ValuePattern>(ValuePattern.Pattern);
        if(v==null||v.Current.IsReadOnly)return Reply.Fail("UNSUPPORTED","확인할 수 있는 편집란이 아닙니다.");
        string observed;
        if(!ReadComparisonValue(n,h,v,out observed))return Reply.Fail("CHECK_TRUNCATED","입력란 전체를 검증할 수 없습니다.");
        string state=EditProof(observed,q.text);
        string buttonState=null;
        if(form){
            var problem=ButtonObservation(h,q,nodes,out buttonState);
            if(problem!=null)return problem;
            string current;
            if(n.e.Current.IsPassword||(!byId && n.e.Current.Name!=q.id)||!n.e.Current.IsEnabled||
               v.Current.IsReadOnly||!ReadComparisonValue(n,h,v,out current)||current!=observed||!IsWindowEnabled(h))
                return Reply.Fail("STALE_ELEMENT","확인 중 입력란이 바뀌었습니다. 다시 읽으세요.");
        }
        if(Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
        if(!Matches(h,q.target))return Stale(h,q.target,"창이 바뀌었습니다.");
        var r=Reply.Good("입력란 비교 결과입니다. 실행하거나 전송하지 않았습니다.");
        r.method=form?"FormCheck.v1":"EditCheck.v1";
        r.items=new List<Row>{new Row{kind="Comparison",value=state,state=buttonState,actions=new string[0]}};
        return r;
    }

    public static void SetDpi(){
        try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{SetProcessDPIAware();}
    }
    public static Reply Work(Request q){
        SetDpi();
        if(Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
        if(q.op=="list")return ListWindows(q.filter);
        if(q.op=="preview"&&(!Shared.CanCapture||q.crop==null))return Reply.Fail("NO_PREVIEW","A preview needs --images and a crop.");
        if(q.op!="activity"&&q.op!="inspect"&&q.op!="preview"&&!Shared.CanAct)return Reply.Fail("READ_ONLY","Read-only session.");
        long raw;
        if(String.IsNullOrEmpty(q.target)||!Int64.TryParse(q.target.Split('-')[0],System.Globalization.NumberStyles.HexNumber,null,out raw))return Reply.Fail("TARGET","창을 먼저 선택하세요.");
        IntPtr h=new IntPtr(raw);
        var guardRoot=h;
        var desc=Describe(h,null);
        // Which control was meant is known only after the lookup below, where Live decides again.
        bool edge=desc!=null && desc.owner==null && String.Equals(desc.app,"msedge",StringComparison.OrdinalIgnoreCase);
        if(desc==null||(desc.token!=q.target && !Live(h,q,edge)))
            return Stale(h,q.target,"창 제목 또는 브리지 인스턴스가 바뀌었습니다. list를 다시 읽으세요.");
        if(desc.owner!=null)guardRoot=GetWindow(h,4);
        if(guardRoot==IntPtr.Zero)return Reply.Fail("STALE_WINDOW","창 소유자가 바뀌었습니다.");
        string win=WindowKey(guardRoot);
        if(q.op=="activity")return Activity(h,win,q);
        using(var view=new Reading(win,q.op)){
            var fg=GetForegroundWindow();
            Reply r;
            if(q.op=="preview")r=Capture(h,q);
            else if(q.op=="inspect"&&q.filter=="wb-document-text-v1") {
                try {r=DocumentText(h,q.target);}
                catch(ElementNotAvailableException){return Reply.Fail("STALE_WINDOW","문서가 바뀌었습니다.");}
                catch(COMException){return Reply.Fail("NO_DOCUMENT","문서에 접근할 수 없습니다.");}
            }
            else if(q.op=="inspect"&&q.filter=="wb-static-text-v1")r=PlainText(h,q.target);
            else{
                bool limited;
                bool address=q.op=="inspect" && q.filter=="wb-edge-address-v1";
                if(address&&!edge)return Reply.Fail("NOT_EDGE","Edge 기본 창의 주소 표시줄만 조회할 수 있습니다.");
                List<Node> nodes=Nodes(h,q.target,out limited,edge,address);
                if(!Live(h,q,edge))return Stale(h,q.target,"조회 도중 창이 바뀌었어요.");
                if(address){
                    if(limited)return Reply.Fail("ADDRESS_TRUNCATED","주소 제안을 모두 확인할 수 없습니다.");
                    var edits=nodes.Where(n=>n.row.kind=="Edit"&&n.row.aid=="view_1017").ToList();
                    if(edits.Count!=1)return Reply.Fail("ADDRESS_UNAVAILABLE","주소 표시줄을 하나로 구분할 수 없습니다.");
                    var bar=edits[0];var value=bar.row.value;
                    r=Reply.Good("Edge 주소 표시줄과 일치하는 제안을 확인했습니다.");
                    r.method="EdgeAddress.v1";r.items=new List<Row>{bar.row};
                    if(!String.IsNullOrWhiteSpace(value)&&value.Length<=150 && bar.expand=="Expanded"){
                        var exact=nodes.Where(n=>n.row.kind=="ListItem" && n.row.label==value).ToList();
                        if(exact.Count==1 && exact[0].row.actions.Contains("press"))r.items.Add(exact[0].row);
                    }
                }
                else if(q.op=="inspect"&&(q.filter=="wb-check-edit-v1"||q.filter=="wb-check-form-v1"||q.filter=="wb-check-form-id-v1")){
                    try {r=VerifyEdit(h,q,nodes,limited);}
                    catch(ElementNotAvailableException){return Reply.Fail("STALE_ELEMENT","비교 중 요소가 사라졌습니다.");}
                    catch(InvalidOperationException){return Reply.Fail("STALE_ELEMENT","비교 중 요소가 바뀌었습니다.");}
                    catch(COMException){return Reply.Fail("CHECK_UNAVAILABLE","상태를 확인할 수 없습니다.");}
                }
                else if(q.op=="inspect"){
                    r=Reply.Good(nodes.Count==0?"노출된 요소가 없습니다. 미리 보기만 가능할 수 있어요.":nodes.Count+"개 요소를 읽었습니다."+(limited?" 일부만 표시합니다.":""));
                    BindButtons(nodes);
                    var peers=Recent(win);
                    AddHints(h,win,nodes,peers);
                    r.activity=peers.Where(x=>x.owner!=Identity).Select(x=>x.Summary()).Take(3).ToArray();
                    r.items=nodes.Select(x=>x.row).ToList();r.truncated=limited;
                }else{
                    var formEdits=BindButtons(nodes);
                    var matches=nodes.Where(x=>x.row.id==q.id).ToList();
                    if(!Live(h,q,matches.Count==1 && matches[0].tab))return Stale(h,q.target,"창이 바뀌었습니다.");
                    if(matches.Count!=1)return Reply.Fail("STALE_ELEMENT","요소를 정확히 하나 찾을 수 없습니다. 다시 읽으세요.");
                    if(!matches[0].row.actions.Contains(q.op))return Reply.Fail("UNSUPPORTED","이 요소에서 지원하지 않는 동작입니다.");
                    r=Coordinated(matches[0],h,q,win,formEdits);
                    if(fg!=IntPtr.Zero && edge && q.op=="set" && matches[0].row.aid=="view_1017")r.targetForeground=(fg==h);
                    // Selecting a tab or opening a page usually renames the window. Hand over the next token.
                    if(r.ok)r.now=Renamed(h,q.target);
                }
            }
            if((q.op=="preview"||q.op=="inspect")&&Shared.Paused())return Reply.Fail("PAUSED","중지 상태입니다.");
            if((q.op=="preview"||q.op=="inspect")&&!Matches(h,q.target))return Stale(h,q.target,"조회 중 창이 바뀌었습니다.");
            if(fg!=IntPtr.Zero && edge && q.op=="inspect")r.targetForeground=(fg==h);
            var end=GetForegroundWindow();
            r.focusChanged=fg!=end;
            if(r.focusChanged){
                r.focusBefore=FocusScope(fg,guardRoot);r.focusAfter=FocusScope(end,guardRoot);
                r.message+=" · 작업 중 전경 창 변경 감지";
            }
            return r;
        }
    }
}
}
