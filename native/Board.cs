using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Automation;

namespace Bridge {
internal class ViewItem {
    internal string agent,window,operation,control;
    internal int age;
    internal bool active,human;
}
public static partial class Engine {
    // The optional local view maps only live, matching window hashes to app names.
    // It has no MCP method, and never writes those names or titles to disk.
    internal static List<ViewItem> BoardRows(bool titles){
        var list=new List<ViewItem>();
        var notices=Recent();
        if(notices.Count==0)return list;
        var groups=notices.GroupBy(n=>n.window).ToDictionary(g=>g.Key);
        EnumWindows((h,unused)=>{
            try{
                if(!IsWindowVisible(h))return true;
                var key=WindowKey(h);
                if(!groups.ContainsKey(key))return true;
                string caption;
                using(var p=Process.GetProcessById(PID(h))){
                    caption=p.ProcessName+"  ·  "+key.Substring(0,6);
                }
                if(titles){
                    var s=new StringBuilder(240);
                    if(GetWindowText(h,s,240)>0)caption=s.ToString();
                }
                if(WindowKey(h)!=key)return true;
                bool human=ActiveUser(h);
                foreach(var n in groups[key]){
                    list.Add(new ViewItem{agent=n.label,window=caption,operation=n.kind,
                        control=n.part=="-"?"":"#"+n.part.Substring(0,4),
                        active=n.state=="active",human=human,
                        age=Math.Max(0,(int)(DateTime.UtcNow-n.stamp).TotalSeconds)});
                }
            }catch{}
            return true;
        },IntPtr.Zero);
        return list.OrderByDescending(x=>x.active).ThenBy(x=>x.age).ToList();
    }
}
internal class Board {
    readonly bool ko;
    readonly StackPanel rows=new StackPanel();
    readonly CheckBox titles=new CheckBox();
    readonly TextBlock state=new TextBlock();
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(900)};
    readonly Grid layout=new Grid();
    string cached="";
    readonly Brush bg=Ink(10,18,34),line=Ink(47,65,94),panel=Ink(17,31,53),pale=Ink(172,193,217),
        white=Ink(236,242,255),mint=Ink(134,230,211),amber=Ink(255,198,126);
    static SolidColorBrush Ink(byte r,byte g,byte b){
        var c=new SolidColorBrush(Color.FromRgb(r,g,b));c.Freeze();return c;
    }
    string T(string k,string e){return ko?k:e;}
    TextBlock Text(string s,double size,Brush b,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=b,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    void Section(UIElement v,int row){
        layout.RowDefinitions.Add(new RowDefinition{Height=row==3?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        Grid.SetRow(v,row);layout.Children.Add(v);
    }
    Grid Columns(){
        var grid=new Grid();
        foreach(double weight in new[]{1.65,2.40,1.60,1.28})
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
        return grid;
    }
    void Column(Grid g,FrameworkElement e,int i){
        Grid.SetColumn(e,i);e.Margin=new Thickness(0,0,10,0);g.Children.Add(e);
    }
    Border Bar(UIElement c){
        return new Border{BorderThickness=new Thickness(0,0,0,1),BorderBrush=line,Child=c};
    }
    internal Board(bool korean){
        ko=korean;
        layout.Background=bg;
        var head=new Grid{Margin=new Thickness(24,19,24,12)};
        var left=new StackPanel();
        left.Children.Add(Text("TEAMSILVER    /    WINDOWBRIDGE",11,mint,true));
        var h=Text(T("지금 함께 쓰는 창","Shared windows"),25,white,true);h.Margin=new Thickness(0,5,0,0);
        left.Children.Add(h);head.Children.Add(left);
        state.FontSize=13;state.FontWeight=FontWeights.SemiBold;state.VerticalAlignment=VerticalAlignment.Center;
        var chip=new Border{Background=panel,CornerRadius=new CornerRadius(16),Padding=new Thickness(15,7,15,7),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Child=state};
        head.Children.Add(chip);
        Section(head,0);
        var note=Text(T("최근 12초간의 활동입니다. 같은 창에서도 서로 다른 칸은 함께 쓸 수 있어요.",
            "Activity in the past 12 seconds. Two assistants can work in different fields in one window."),13,pale);
        note.Margin=new Thickness(24,0,24,17);Section(Bar(note),1);
        var headings=Columns();headings.Margin=new Thickness(26,13,17,11);
        int col=0;
        foreach(var label in new[]{T("연결","Connection"),T("앱과 창","Window"),T("작업과 요소","Control"),T("시점","When")})
            Column(headings,Text(label,12,pale,true),col++);
        Section(headings,2);
        Section(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},3);
        var foot=new StackPanel{Margin=new Thickness(24,15,24,17)};
        titles.Foreground=white;titles.FontSize=13;titles.Content=T("이 화면에만 창 제목 표시","Show window titles here only");
        titles.Checked+=(s,e)=>Refresh();titles.Unchecked+=(s,e)=>Refresh();
        foot.Children.Add(titles);
        var help=Text(T("최근 입력은 앞 창의 입력 시각으로 추정합니다. 키나 문장 내용은 기록하지 않아요.",
            "Recent input uses a timestamp for the foreground group. No keys or draft text are recorded."),12,pale);
        help.Margin=new Thickness(0,9,0,0);foot.Children.Add(help);
        Section(new Border{BorderThickness=new Thickness(0,1,0,0),BorderBrush=line,Child=foot},4);
        timer.Tick+=(s,e)=>Refresh();
    }
    void ShowRows(List<ViewItem> list,bool paused){
        string key=paused.ToString()+String.Join("|",list.Select(r=>r.agent+r.window+r.operation+r.control+r.active+r.age+r.human));
        if(key==cached)return;cached=key;
        state.Text=paused?T("Ⅱ  일시 중지","Ⅱ  Paused"):T("●  확인 중","●  Live");
        state.Foreground=paused?amber:mint;
        rows.Children.Clear();
        if(list.Count==0){
            var none=new StackPanel{Margin=new Thickness(26,32,24,24)};
            none.Children.Add(Text(T("최근에 사용한 창이 없습니다.","No recent activity."),17,white,true));
            var sub=Text(T("AI가 창을 읽거나 조작하면 연결 이름이 여기에 표시됩니다.",
                "Connection names will appear when an assistant reads or changes a window."),13,pale);
            sub.Margin=new Thickness(0,9,0,0);none.Children.Add(sub);rows.Children.Add(none);
        }
        foreach(var v in list){
            var g=Columns();g.Margin=new Thickness(26,13,12,13);
            Column(g,Text(v.agent,14,white,true),0);
            var where=new StackPanel();where.Children.Add(Text(v.window,13.5,white));
            if(v.human)where.Children.Add(Text(T("최근 입력 감지","Recent input"),11.5,amber));
            Column(g,where,1);
            string kind=v.operation=="read"?T("읽기","Read"):v.operation=="preview"?T("영역 보기","Preview"):
                v.operation=="set"?T("입력","Set"):v.operation;
            Column(g,Text(kind+"  "+v.control,13.5,v.control==""?pale:mint),2);
            Column(g,Text(v.active?T("진행 중","In progress"):v.age.ToString()+T("초 전","s ago"),13,v.active?mint:pale),3);
            var row=Bar(g);row.Background=panel;rows.Children.Add(row);
        }
    }
    void Refresh(){
        try{ShowRows(Engine.BoardRows(titles.IsChecked==true),Shared.Paused());}
        catch{cached="";rows.Children.Clear();state.Text=T("조회 보류","Unavailable");state.Foreground=amber;}
    }
    void Run(){
        var app=new Application();
        var win=new Window{Title=T("WindowBridge · 함께 쓰는 창","WindowBridge · Shared windows"),
            Content=layout,Background=bg,Width=810,Height=456,MinWidth=690,MinHeight=365,
            ShowActivated=false,FontFamily=new FontFamily("Segoe UI, Malgun Gothic"),
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        win.Loaded+=(s,e)=>{Refresh();timer.Start();};
        win.Closed+=(s,e)=>timer.Stop();
        app.Run(win);
    }
    // Render synthetic examples only. This path never queries other windows.
    void Example(){
        ShowRows(new List<ViewItem>{
            new ViewItem{agent="north#19bf",window="FormLab  ·  ab8120",operation="read",active=true,human=true,control=""},
            new ViewItem{agent="south#20b3",window="FormLab  ·  ab8120",operation="set",age=2,human=true,control="#14ae"},
            new ViewItem{agent="north#19bf",window="FormLab  ·  b32209",operation="set",age=5,control="#b4ca"}
        },false);
        state.Text=T("예시","Example");
        var size=new Size(810,448);
        layout.Measure(size);layout.Arrange(new Rect(size));layout.UpdateLayout();
        var image=new RenderTargetBitmap(810,448,96,96,PixelFormats.Pbgra32);image.Render(layout);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));using(var buffer=new MemoryStream()){
            enc.Save(buffer);buffer.Position=0;buffer.CopyTo(Console.OpenStandardOutput());
        }
    }
    [STAThread] static void Main(string[] args){
        Engine.SetDpi();
        bool ko=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ko";
        if(args.Length==1&&(args[0]=="--example-ko"||args[0]=="--example-en")){
            try{new Board(args[0]=="--example-ko").Example();}
            catch(Exception e){
                using(var t=new StreamWriter(Console.OpenStandardError()))t.WriteLine(e.GetType().Name);
                Environment.ExitCode=2;
            }
            return;
        }
        if(args.Length==0)new Board(ko).Run();
    }
}
}
