using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Windows.Media;
class WpfLab {
    [STAThread] public static void Main(string[] args){
        if(args.Length!=1||args[0]!="--test-only")return;
        var app=new Application();
        var win=new Window{Title="BridgeLab WPF",ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-3400,Top=SystemParameters.VirtualScreenTop-1200,Width=500,Height=390};
        var box=new StackPanel{Margin=new Thickness(12)};
        var label=new TextBlock{Text="WPF Ready",Height=26};
        var edit=new TextBox{Text="WPF start",Height=38};AutomationProperties.SetName(edit,"WPF Test");
        var toggle=new CheckBox{Content="WPF check",Height=24};
        var button=new Button{Content="WPF button",Height=36};button.Click+=(s,e)=>label.Text="WPF clicked";
        var pw=new PasswordBox{Password="DO_NOT_DISPLAY_DUMMY",Height=26};
        foreach(var el in new UIElement[]{label,edit,toggle,button,pw})box.Children.Add(el);
        var more=new ListBox{Height=118};for(int i=0;i<25;i++)more.Items.Add("Item "+i);box.Children.Add(more);
        win.Content=box;
        win.Loaded+=(s,e)=>{
            var dialog=new Window{Owner=win,Title="BridgeLab Dialog",ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-3950,Top=SystemParameters.VirtualScreenTop-1200,Width=360,Height=140};
            var other=new TextBox{Text="Synthetic dialog sample"};
            AutomationProperties.SetName(other,"Only in dialog");
            dialog.Content=other;
            dialog.Show();
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(75)};timer.Tick+=(s,e)=>app.Shutdown();timer.Start();app.Run(win);
    }
}
