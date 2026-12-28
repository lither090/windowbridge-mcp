using System;
using System.Windows.Forms;
using System.Threading;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
class SafeForm: Form {
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000;return c;}}
    public SafeForm(string name,int x){
        Text="BridgeLab "+name;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        Size=new Size(560,400);Location=new Point(x,SystemInformation.VirtualScreen.Top-900);
        Font=new Font("Malgun Gothic",11); BackColor=Color.FromArgb(225,242,241);
        var state=new Label{Name="Outcome",Text=name+" READY",Bounds=new Rectangle(30,20,430,38)};
        var edit=new TextBox{Name="Input",AccessibleName="Test input",Text="Initial "+name,Bounds=new Rectangle(30,72,382,32)};
        var tick=new CheckBox{Name="Option",Text="Preview option",Bounds=new Rectangle(30,142,270,35)};
        var b=new Button{Name="Counter",Text="Count",Bounds=new Rectangle(30,190,120,36)};
        var pw=new TextBox{Name="Sensitive",UseSystemPasswordChar=true,Text="DO_NOT_DISPLAY_DUMMY",Bounds=new Rectangle(30,240,380,35)};
        var slow=new Button{Name="Delayed",Text="Delay",Bounds=new Rectangle(180,190,110,36)};
        slow.Click+=(s,e)=>Thread.Sleep(1050);
        var edit2=new TextBox{Name="Other",AccessibleName="Second edit",Text="",Bounds=new Rectangle(330,139,155,32)};
        var rename=new Button{Name="Rename",Text="Rename",Bounds=new Rectangle(332,190,120,36)};
        rename.Click+=(s,e)=>{Text="BridgeLab Renamed "+name;};
        int count=0;b.Click+=(s,e)=>{state.Text=name+" COUNT "+(++count);};
        Controls.AddRange(new Control[]{state,edit,tick,b,pw,slow,edit2,rename});
    }
}
class Lab {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread]static void Main(string[] args){
        if(args.Length!=1||args[0]!="--test-only")return;
        SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var a=new SafeForm("A",-4000);var b=new SafeForm("B",-4750);var cover=new SafeForm("COVER",-4000);
        var t=new System.Windows.Forms.Timer{Interval=55000};t.Tick+=(s,e)=>Application.Exit();t.Start();
        a.Show();b.Show();cover.Show();
        Application.Run();
    }
}
