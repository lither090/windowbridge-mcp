using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading;
using N=NativeBridge;
namespace Bridge {
public class Envelope {
    public Request q;
    public long hwnd,expires;
    public int[] rid;
    public string name, id, value;
    public int kind;
    public bool tab;
}
internal sealed class NativeError:Exception {
    internal readonly int Hr;
    internal readonly bool Started;
    internal NativeError(int hr,bool started){Hr=hr;Started=started;}
}
internal static class NoFocus {
    // Every --native worker is a single fresh process. Mark the exact boundary
    // between lookup/validation and entering an operation with side effects.
    internal static bool Started;
    static T GetPattern<T>(N.IUIAutomationElement item,int id) where T:class {
        var p=item.GetCurrentPattern(id) as T;
        if(p==null)throw new NotSupportedException();
        return p;
    }
    static void Start(Envelope e,N.IUIAutomationElement item){
        if(DateTime.UtcNow.Ticks>e.expires || Shared.Paused() || Engine.PersonFirst(new IntPtr(e.hwnd),e.q.op,item.CurrentHasKeyboardFocus!=0) ||
           !Engine.Live(new IntPtr(e.hwnd),e.q,e.tab))throw new InvalidOperationException();
        Started=true;
    }
    [System.Runtime.InteropServices.DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid iid,
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Interface)] out N.IAccessible obj);
    [System.Runtime.InteropServices.DllImport("oleacc.dll")]
    static extern int WindowFromAccessibleObject([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Interface)] N.IAccessible obj,out IntPtr hwnd);
    // Resolve only in the client accessibility tree of the exact, validated HWND.
    // accHitTest is a query on this object, not a physical pointer operation.
    static bool ClientDefault(N.IUIAutomationElement item,Envelope e){
        var box=item.CurrentBoundingRectangle;
        int x=box.left+(box.right-box.left)/2, y=box.top+(box.bottom-box.top)/2;
        if(box.right<=box.left || box.bottom<=box.top || String.IsNullOrEmpty(e.name))return false;
        Guid iid=typeof(N.IAccessible).GUID;N.IAccessible acc;
        var hwnd=new IntPtr(e.hwnd);
        if(AccessibleObjectFromWindow(hwnd,0xfffffffc,ref iid,out acc)!=0||acc==null)return false;
        object part=0;
        for(int k=0;k<16;k++){
            object hit=acc.accHitTest(x,y);
            if(hit is int){part=hit;break;}
            var sub=hit as N.IAccessible;
            if(sub==null || sub==acc)break;
            acc=sub;
        }
        IntPtr actual;
        if(WindowFromAccessibleObject(acc,out actual)!=0||actual!=hwnd)return false;
        int l,t,w,h; acc.accLocation(out l,out t,out w,out h,part);
        if(Math.Abs(l-box.left)>2 || Math.Abs(t-box.top)>2 || Math.Abs(l+w-box.right)>2 || Math.Abs(t+h-box.bottom)>2)
            return false;
        int state=Convert.ToInt32(acc.get_accState(part));
        if((state&(1|0x8000|0x10000|0x20000000))!=0||acc.get_accName(part)!=e.name||
           Convert.ToUInt32(acc.get_accRole(part))!=GetPattern<N.IUIAutomationLegacyIAccessiblePattern>(item,10018).CurrentRole||
           String.IsNullOrWhiteSpace(acc.get_accDefaultAction(part))||item.CurrentName!=e.name||
           item.CurrentIsPassword!=0||item.CurrentIsOffscreen!=0||item.CurrentIsEnabled==0||
           !item.GetRuntimeId().SequenceEqual(e.rid))return false;
        var finalBox=item.CurrentBoundingRectangle;
        if(finalBox.left!=box.left||finalBox.top!=box.top||finalBox.right!=box.right||finalBox.bottom!=box.bottom||
           item.CurrentAutomationId!=e.id || item.CurrentControlType!=e.kind || item.CurrentProcessId!=Engine.PidForCheck(hwnd))
            return false;
        Start(e,item);acc.accDoDefaultAction(part);return true;
    }
    // Do not use the managed UIA client in this process, not even to read controls.
    public static bool Perform(Envelope e){
        Engine.SetDpi();
        if(!Shared.CanAct || Shared.Paused() || DateTime.UtcNow.Ticks>e.expires)return false;
        var q=e.q;var hwnd=new IntPtr(e.hwnd);
        // Only an Edge tab may be found without its name, and only to select it.
        if(e.tab&&(q.op!="select"||e.kind!=50019||!Engine.IsEdge(hwnd)))return false;
        if(!Engine.Live(hwnd,q,e.tab))return false;
        var u=(N.IUIAutomation2)new N.CUIAutomation8();
        u.AutoSetFocus=0;
        if(u.AutoSetFocus!=0)return false;
        var root=u.ElementFromHandle(hwnd);
        var item=root.FindFirst((N.TreeScope)4,u.CreatePropertyCondition(30000,e.rid));
        if(item==null||!e.rid.SequenceEqual(item.GetRuntimeId()) || item.CurrentProcessId!=root.CurrentProcessId ||
           item.CurrentIsPassword!=0 || item.CurrentIsEnabled==0 || item.CurrentControlType!=e.kind ||
           (!e.tab && (item.CurrentName??"")!=e.name) || (item.CurrentAutomationId??"")!=e.id ||
           DateTime.UtcNow.Ticks>e.expires || !Engine.Live(hwnd,q,e.tab)||Shared.Paused())return false;
        // UIAutomationClient.h pattern and scroll constants. Never synthesize keys or mouse input.
        switch(q.op){
            case "invoke":
                var inv=GetPattern<N.IUIAutomationInvokePattern>(item,10000);
                Start(e,item);inv.Invoke();break;
            case "press":
                // Invoke an explicitly chosen suggestion, never the address edit itself.
                if(item.CurrentIsOffscreen!=0)return false;
                if(e.kind==50007){
                    var choose=item.GetCurrentPattern(10000) as N.IUIAutomationInvokePattern;
                    if(choose!=null){Start(e,item);choose.Invoke();break;}
                }else if(e.kind!=50000&&e.kind!=50011&&e.kind!=50031)return false;
                var legacy=GetPattern<N.IUIAutomationLegacyIAccessiblePattern>(item,10018);
                if(String.IsNullOrWhiteSpace(legacy.CurrentDefaultAction))throw new NotSupportedException();
                if(e.kind==50000 && e.id.StartsWith("view_",StringComparison.Ordinal) &&
                   Engine.IsEdge(hwnd)){
                    if(!ClientDefault(item,e))throw new NotSupportedException();
                }else{Start(e,item);legacy.DoDefaultAction();}
                break;
            case "set":
                if(e.kind!=50004||q.text==null||q.text.Length>8192)return false;
                var v=GetPattern<N.IUIAutomationValuePattern>(item,10002);
                if(v.CurrentIsReadOnly!=0 || (v.CurrentValue??"")!=e.value)return false;
                Start(e,item);v.SetValue(q.text);break;
            case "toggle":
                var t=GetPattern<N.IUIAutomationTogglePattern>(item,10015);
                if(((int)t.CurrentToggleState).ToString()!=e.value)return false;
                Start(e,item);t.Toggle();break;
            case "select":
                var sel=GetPattern<N.IUIAutomationSelectionItemPattern>(item,10010);
                Start(e,item);sel.Select();break;
            case "expand":case "collapse":
                var ex=GetPattern<N.IUIAutomationExpandCollapsePattern>(item,10005);
                Start(e,item);if(q.op=="expand")ex.Expand();else ex.Collapse();break;
            case "up":case "down":
                var scroll=GetPattern<N.IUIAutomationScrollPattern>(item,10004);
                Start(e,item);scroll.Scroll((N.ScrollAmount)2,(N.ScrollAmount)(q.op=="down"?4:1));break;
            default:return false;
        }
        GC.KeepAlive(u);return true;
    }
    public static bool Dispatch(Envelope e){
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WindowBridge.Agent.exe");
        var start=new ProcessStartInfo(path,"--native"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Shared.Utf,StandardErrorEncoding=Shared.Utf};
        e.expires=DateTime.UtcNow.AddSeconds(2.8).Ticks;
        using(var child=Process.Start(start)){
            byte[] data=Shared.Utf.GetBytes(Shared.Json().Serialize(e)+"\n");
            child.StandardInput.BaseStream.Write(data,0,data.Length);child.StandardInput.BaseStream.Flush();child.StandardInput.Close();
            if(!child.WaitForExit(3400)){try{child.Kill();}catch{}throw new TimeoutException();}
            if(child.ExitCode==3)return false;
            int hr;
            if((child.ExitCode==5||child.ExitCode==6) && Int32.TryParse(child.StandardOutput.ReadToEnd().Trim(),out hr))
                throw new NativeError(hr,child.ExitCode==5);
            if(child.ExitCode!=0)throw new InvalidOperationException("No confirmed response");
            return true;
        }
    }
}
}
