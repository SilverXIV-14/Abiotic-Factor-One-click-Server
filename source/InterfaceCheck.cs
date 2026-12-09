using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace GateControl {
 internal static class InterfaceCheck {
  public static int Run(string report){
   var lines=new List<string>();
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   try{
    var controller=new Controller(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"interface-check-profile"));
    controller.CheckInterface(lines);
    File.WriteAllLines(report,lines);return 0;
   }catch(Exception e){lines.Add(e.ToString());File.WriteAllLines(report,lines);return 1;}
   finally{app.Shutdown();}
  }
 }
 public partial class Controller {
  internal void CheckInterface(List<string> lines){
   timer.Stop();renderingPreview=true;
   Action<bool,string> expect=(ok,label)=>{if(!ok)throw new InvalidOperationException(label);lines.Add("PASS: "+label);};
   T("RootBox").Clear();UpdateState();
   expect((string)C<Button>("StartButton").Content=="选择服务器目录","missing directory shows setup action");
   C<Button>("StartButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   expect(C<ScrollViewer>("PageSettings").Visibility==Visibility.Visible,"setup action routes to server settings");
   expect(!C<Button>("CancelScheduleButton").IsEnabled,"no plan keeps cancel unavailable");
   var task=C<ComboBox>("TaskBox");task.SelectedIndex=1;
   expect(K("RepeatBox").IsEnabled,"restart supports repetition");
   K("RepeatBox").IsChecked=true;task.SelectedIndex=0;
   expect(!K("RepeatBox").IsEnabled&&K("RepeatBox").IsChecked==false,"choosing shutdown clears invalid repetition");
   countdown.Set(5,true,true);UpdateSchedule();
   C<Button>("CancelScheduleButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   expect(!countdown.DueUtc.HasValue,"cancel action clears the plan");
   saveWait=new System.Threading.CancellationTokenSource();saveClock=System.Diagnostics.Stopwatch.StartNew();saveLimit=TimeSpan.FromMinutes(6);
   try{
    UpdateSaveControls(false);Navigate("Logs");
    expect(C<Border>("SaveActivity").Visibility==Visibility.Visible&&L("SaveActivityTime").Text.Contains("06:00"),"save wait remains visible after navigation");
    C<Button>("CancelSaveWaitButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    expect(saveWait.IsCancellationRequested,"global cancel requests cancellation");
   }finally{saveWait.Dispose();saveWait=null;UpdateSaveControls(false);}
   var font=new Typeface(Window.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
   GlyphTypeface glyph;
   expect(font.TryGetGlyphTypeface(out glyph)&&glyph.FamilyNames.Values.Any(n=>n=="Alimama Agile VF"),"WPF resolves the Alimama Agile VF face");
   expect(glyph.FontUri.Scheme=="pack"&&glyph.FontUri.AbsoluteUri.EndsWith("/fonts/alimamaagilevf-thin.ttf",StringComparison.OrdinalIgnoreCase),"the resolved font comes from the EXE resource, not the installed font");
   expect(glyph.CharacterToGlyphMap.ContainsKey((int)'G')&&glyph.CharacterToGlyphMap.ContainsKey((int)'0'),"the resolved font supplies letters and digits");
   var license=Application.GetResourceStream(new Uri("pack://application:,,,/fonts/license.txt"));
   using(var reader=new StreamReader(license.Stream)){
    expect(reader.ReadToEnd().Contains("淘宝（中国）软件有限公司"),"the embedded license identifies the font copyright holder");
   }
   Window.Close();
  }
 }
}
