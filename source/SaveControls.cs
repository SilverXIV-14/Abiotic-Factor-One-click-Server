using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GateControl {
 public partial class Controller {
  CancellationTokenSource saveWait;
  bool waitingForScheduledSave;
  Stopwatch saveClock;
  TimeSpan saveLimit;

  void ResetSaveStatus(){L("WorldSaveStatus").Text="本次运行尚未确认存档。";}

  void UpdateSaveControls(bool alive){
   C<Button>("WatchSaveButton").IsEnabled=alive&&!busy&&runner.Health.Ready&&!runner.Health.SaveCorrupt;
   C<Border>("SaveActivity").Visibility=saveWait==null?Visibility.Collapsed:Visibility.Visible;
   if(saveWait!=null){
    var remaining=saveLimit-saveClock.Elapsed;
    L("SaveActivityTime").Text=remaining>TimeSpan.Zero
     ? "剩余等待 "+TimeSpan.FromSeconds(Math.Ceiling(remaining.TotalSeconds)).ToString(@"mm\:ss")
     : "正在结束等待…";
   }
  }

  async Task<SaveWaitOutcome> WaitForFreshSave(string afterSave, TimeSpan timeout){
   var proc=runner.Process;var profile=runner.RunningProfile;
   var cancel=new CancellationTokenSource();
   saveClock=Stopwatch.StartNew();saveLimit=timeout;saveWait=cancel;
   string suffix=String.IsNullOrEmpty(afterSave)?"":"，检测到后将"+afterSave;
   L("SaveActivityTitle").Text="正在等待新存档"+suffix;
   L("WorldSaveStatus").Text="正在等待新存档"+suffix+"。管理员可在游戏内立即强制保存。";
   Status("等待当前世界写盘…");UpdateState();UpdateSchedule();
   try{
    // Capture the baseline synchronously before yielding while the operator switches to the game.
    var watch=new WorldSaveWatch(Paths.World(profile),Path.Combine(Paths.Saved(profile.Root),"Logs","AbioticFactor.log"),TimeSpan.FromSeconds(4),TimeSpan.FromSeconds(1));
    var result=await Task.Run(()=>watch.WaitAsync(()=>!proc.HasExited,timeout,cancel.Token));
    if(result==SaveWaitOutcome.Observed){
     string msg="检测到新存档 · "+DateTime.Now.ToString("HH:mm:ss");
     L("WorldSaveStatus").Text=msg;Status(msg);
    }
    return result;
   }catch(IOException){return SaveWaitOutcome.Unavailable;}
   catch(UnauthorizedAccessException){return SaveWaitOutcome.Unavailable;}
   finally{saveWait=null;cancel.Dispose();UpdateState();}
  }

  void ReportUnconfirmedSave(SaveWaitOutcome result,string action){
   string msg;
   switch(result){
    case SaveWaitOutcome.Cancelled:msg="已取消等待";break;
    case SaveWaitOutcome.WriteFailed:msg="游戏日志报告存档失败，请查看日志";break;
    case SaveWaitOutcome.ServerExited:msg="服务器已退出，无法确认本次保存";break;
    case SaveWaitOutcome.Unavailable:msg="无法核对当前世界存档";break;
    default:msg="6 分钟内未检测到新存档";break;
   }
   if(!String.IsNullOrEmpty(action))msg+="；未执行"+action;
   L("WorldSaveStatus").Text=msg+"。";Status(msg+"。");
  }

  async Task WatchSaveOnly(){
   if(busy||!runner.Alive||!runner.Health.Ready||runner.Health.SaveCorrupt)return;
   busy=true;UpdateState();
   try{var result=await WaitForFreshSave("",TimeSpan.FromMinutes(6));if(result!=SaveWaitOutcome.Observed)ReportUnconfirmedSave(result,"");}
   finally{busy=false;UpdateState();}
  }
 }
}
