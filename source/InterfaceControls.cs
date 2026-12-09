using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GateControl {
 public partial class Controller {
  static readonly Brush GoodState=new SolidColorBrush(Color.FromRgb(137,225,166));
  static readonly Brush ErrorState=new SolidColorBrush(Color.FromRgb(250,152,142));

  void WireInterface(){
   Window.KeyDown+=(s,e)=>{
    if(e.Key==Key.Escape&&saveWait!=null&&!e.Handled){saveWait.Cancel();e.Handled=true;}
   };
   K("FollowLogBox").Checked+=(s,e)=>Guard(RefreshLogs);
   C<ComboBox>("TaskBox").SelectionChanged+=(s,e)=>UpdateScheduleOptions();
   UpdateScheduleOptions();
   T("RootBox").LostKeyboardFocus+=(s,e)=>RefreshOverview();
   T("NameBox").LostKeyboardFocus+=(s,e)=>RefreshOverview();
  }

  void UpdateScheduleOptions(){
   bool canRepeat=C<ComboBox>("TaskBox").SelectedIndex==1;
   K("RepeatBox").IsEnabled=canRepeat;
   if(!canRepeat)K("RepeatBox").IsChecked=false;
  }

  void UpdateServerHeader(bool alive){
   bool bad=alive&&runner.Health.SaveCorrupt;
   bool ready=alive&&runner.Health.Ready&&!bad;
   L("StatusBadge").Text=saveWait!=null?"等待存档":runner.Stopping?"正在停服":busy?"正在处理":bad?"存档错误":ready?"世界已加载":alive?"正在加载世界":"未启动";
   C<Ellipse>("StatusDot").Fill=bad?ErrorState:ready&&!busy?GoodState:(alive||busy)?(Brush)Window.FindResource("ThemeAccent"):(Brush)Window.FindResource("TextMuted");
   var active=runner.RunningProfile;
   if(bad)L("HeroDetail").Text="世界存档校验未通过。停服后检查存档目录。";
   else if(alive&&active!=null)L("HeroDetail").Text="世界「"+active.World+"」  ·  UDP "+active.Port+"  ·  PID "+runner.Process.Id;
   else L("HeroDetail").Text=String.IsNullOrWhiteSpace(T("RootBox").Text)?"先选择专用服务器目录，再启动世界。":"核对服务器设置后即可启动世界。";
  }

  // Explicit action labels and a safe default for the two decisions that may stop the game.
  int ChooseOperation(string title,string detail,string first,string second,string cancel,bool firstIsRisky){
   var dialog=new Window{Owner=Window,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Width=530,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
    FontFamily=Window.FontFamily,FontSize=Window.FontSize,Background=(Brush)Window.FindResource("SideBg"),Foreground=Window.Foreground};
   var body=new StackPanel{Margin=new Thickness(24)};
   body.Children.Add(new TextBlock{Text=title,FontSize=22,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap});
   body.Children.Add(new TextBlock{Text=detail,TextWrapping=TextWrapping.Wrap,LineHeight=23,Foreground=(Brush)Window.FindResource("TextMuted"),Margin=new Thickness(0,10,0,20)});
   var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
   int result=0;
   var back=new Button{Content=cancel,IsCancel=true,IsDefault=true,Margin=new Thickness(8,0,0,6),Style=(Style)Window.FindResource(typeof(Button))};
   buttons.Children.Add(back);
   if(second!=null){var keep=new Button{Content=second,Margin=new Thickness(8,0,0,6),Style=back.Style};keep.Click+=(s,e)=>{result=2;dialog.DialogResult=true;};buttons.Children.Add(keep);}
   var confirm=new Button{Content=first,Margin=new Thickness(8,0,0,6),Style=back.Style};
   confirm.Foreground=firstIsRisky?ErrorState:(Brush)Window.FindResource("ThemeAccent");
   confirm.Click+=(s,e)=>{result=1;dialog.DialogResult=true;};buttons.Children.Add(confirm);
   body.Children.Add(buttons);dialog.Content=body;
   // Styles resolve their theme brushes in the dialog's resource scope.
   foreach(var key in new[]{"ButtonBg","LineBg","TextMain","ThemeAccent"})dialog.Resources[key]=Window.FindResource(key);
   dialog.Loaded+=(s,e)=>back.Focus();
   return dialog.ShowDialog()==true?result:0;
  }
 }
}
