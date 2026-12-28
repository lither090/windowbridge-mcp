using System;
using System.Drawing;
using System.Windows.Forms;

class FormLab : Form {
    protected override bool ShowWithoutActivation {get {return true;}}
    protected override CreateParams CreateParams {get {var c=base.CreateParams;c.ExStyle|=0x08000000;return c;}}
    FormLab(string who,int x) {
        Text="FormLab "+who;
        StartPosition=FormStartPosition.Manual;
        Bounds=new Rectangle(x,SystemInformation.VirtualScreen.Top-1200,600,590);
        ShowInTaskbar=false;
        var status=new Label{Text=who+" UNTOUCHED",Bounds=new Rectangle(20,15,300,25)};
        var note=new TextBox{AccessibleName="Partner note",Name="Note",Text="",Bounds=new Rectangle(335,10,195,28)};
        var draft=new TextBox{AccessibleName="Public draft",Name="Draft",Text="Initial "+who,Bounds=new Rectangle(20,45,460,70)};
        var money=new Button{Name="Send",Text="Send draft",Enabled=false,Bounds=new Rectangle(20,130,200,30)};
        var review=new Button{Name="Review",Text="Preview draft",Enabled=true,Bounds=new Rectangle(230,130,200,30)};
        var twice=new Button{Text="Duplicate",Bounds=new Rectangle(20,175,150,30)};
        var twice2=new Button{Text="Duplicate",Bounds=new Rectangle(250,175,150,30)};
        var foo=new TextBox{AccessibleName="Maybe",Bounds=new Rectangle(20,225,200,30)};
        var bar=new TextBox{AccessibleName="Maybe",Bounds=new Rectangle(230,225,200,30)};
        var secret=new TextBox{AccessibleName="Private input",Text="SYNTHETIC_DO_NOT_PRINT",UseSystemPasswordChar=true,Bounds=new Rectangle(20,270,310,28)};
        var large=new TextBox{AccessibleName="Large",Text=new string('o',8192),Bounds=new Rectangle(20,315,450,45)};
        var multiline=new TextBox{AccessibleName="Lines",Text="row 1\r\nrow 2",Bounds=new Rectangle(20,380,380,55)};
        var ro=new TextBox{AccessibleName="Read only",Text="read only",ReadOnly=true,Bounds=new Rectangle(20,440,260,27)};
        foreach(var a in new Button[]{money,review,twice,twice2}) a.Click+=(s,e)=>{status.Text=who+" ERROR CLICKED";};
        var longLabel=new TextBox{AccessibleName="Long label "+new string('L',184),Text="Long field example",Bounds=new Rectangle(300,440,210,27)};
        var recipient=new Label{Text="First recipient",Bounds=new Rectangle(20,480,180,25)};
        var previewRecipient=new Button{Text="Preview recipient",Bounds=new Rectangle(220,480,150,30)};
        var change=new Button{Text="Change recipient",Bounds=new Rectangle(380,480,150,30)};
        previewRecipient.Click+=(s,e)=>{status.Text=who+" ERROR CLICKED";};
        change.Click+=(s,e)=>{recipient.Text="Second recipient";};
        Controls.AddRange(new Control[]{status,draft,money,review,twice,twice2,foo,bar,secret,large,multiline,ro,longLabel,recipient,previewRecipient,change,note});
    }
    [STAThread] static void Main(string[] a) {
        if(a.Length!=1||a[0]!="--test-only")return;
        Application.EnableVisualStyles();
        var fa=new FormLab("A",-5600);
        var fb=new FormLab("B",-6350);
        var timer=new Timer{Interval=150000};
        timer.Tick+=(s,e)=>Application.Exit();
        fa.Show();fb.Show();timer.Start();
        Application.Run();
    }
}
