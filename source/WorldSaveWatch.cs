using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GateControl {
 internal enum SaveWaitOutcome { Observed, TimedOut, Cancelled, ServerExited, WriteFailed, Unavailable }

 // Observe only the selected live world's files. Backups, INIs and writes that
 // predate this request are not evidence that its current progress was saved.
 internal sealed class WorldSaveWatch {
  const string Metadata = "WorldSave_MetaData.sav";
  readonly string world, log;
  readonly TimeSpan settleTime, interval;
  readonly DateTime requestedUtc;
  readonly Dictionary<string, Stamp> baseline;
  readonly long startLogLength;
  readonly DateTime logCreationUtc;

  struct Stamp {
   public long Length, Written;
   public Stamp(FileInfo f) { Length=f.Length; Written=f.LastWriteTimeUtc.Ticks; }
  }

  public WorldSaveWatch(string world, string log, TimeSpan settleTime, TimeSpan interval) {
   this.world=world;this.log=log;this.settleTime=settleTime;this.interval=interval;
   baseline=Snapshot();
   var info=new FileInfo(log);startLogLength=info.Exists?info.Length:0;
   logCreationUtc=info.Exists?info.CreationTimeUtc:DateTime.MinValue;
   requestedUtc=DateTime.UtcNow;
  }

  Dictionary<string, Stamp> Snapshot(){
   var result=new Dictionary<string, Stamp>(StringComparer.OrdinalIgnoreCase);
   if(!Directory.Exists(world))return result;
   Files.EnsureNoLinks(world);
   foreach(var f in new DirectoryInfo(world).EnumerateFiles("WorldSave*.sav")){
    Files.EnsureNoLinks(f.FullName);result.Add(f.FullName,new Stamp(f));
   }
   string players=Path.Combine(world,"PlayerData");
   if(Directory.Exists(players)){
    Files.EnsureNoLinks(players);
    foreach(var f in new DirectoryInfo(players).EnumerateFiles("Player_*.sav")){
     Files.EnsureNoLinks(f.FullName);result.Add(f.FullName,new Stamp(f));
    }
   }
   return result;
  }

  bool Candidate(Dictionary<string,Stamp> current){
   string metadata=Path.Combine(world,Metadata);
   Stamp stamp, old;
   return current.TryGetValue(metadata,out stamp)&&stamp.Length>0&&stamp.Written>=requestedUtc.Ticks
    &&(!baseline.TryGetValue(metadata,out old)||stamp.Written>old.Written)
    &&current.Any(x=>{
      Stamp original;
      return String.Equals(Path.GetDirectoryName(x.Key),world,StringComparison.OrdinalIgnoreCase)
       &&!String.Equals(x.Key,metadata,StringComparison.OrdinalIgnoreCase)&&x.Value.Length>0
       &&x.Value.Written>=requestedUtc.Ticks
       &&(!baseline.TryGetValue(x.Key,out original)||x.Value.Written>original.Written);
    });
  }

  static bool Same(Dictionary<string,Stamp> a, Dictionary<string,Stamp> b){
   return a!=null&&a.Count==b.Count&&b.All(x=>{Stamp s;return a.TryGetValue(x.Key,out s)&&s.Length==x.Value.Length&&s.Written==x.Value.Written;});
  }

  static bool HasNoOpenWriter(Dictionary<string,Stamp> files){
   // Share reads only. An active world/player writer prevents the final check.
   try{foreach(var f in files.Keys){using(File.Open(f,FileMode.Open,FileAccess.Read,FileShare.Read)){} }return true;}
   catch(IOException){return false;}
  }

  static readonly Regex Failure=new Regex(@"(?:Log\w+:\s*(?:Error:\s*)?)(?:\*\*\* Failed to save (?:world|player) for path|Failed to complete save, check logs)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
  SaveWaitOutcome? CheckLog(ref long position,ref string remainder){
   var info=new FileInfo(log);
   if(!info.Exists)return position>0?(SaveWaitOutcome?)SaveWaitOutcome.Unavailable:null;
   if((logCreationUtc!=DateTime.MinValue&&info.CreationTimeUtc!=logCreationUtc)||info.Length<position)return SaveWaitOutcome.Unavailable;
   using(var stream=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    if(stream.Length<position)return SaveWaitOutcome.Unavailable;
    if(stream.Length-position>1024*1024)return SaveWaitOutcome.Unavailable;
    stream.Position=position;
    using(var reader=new StreamReader(stream,Encoding.UTF8,true)){
     string text=remainder+reader.ReadToEnd();position=stream.Position;
     if(Failure.IsMatch(text))return SaveWaitOutcome.WriteFailed;
     remainder=text.Substring(Math.Max(0,text.Length-180));
    }
   }
   return null;
  }

  public async Task<SaveWaitOutcome> WaitAsync(Func<bool> alive,TimeSpan timeout,CancellationToken cancel){
   var clock=Stopwatch.StartNew();var quiet=Stopwatch.StartNew();Dictionary<string,Stamp> previous=null;
   long position=startLogLength;string remainder="";
   try{
    while(clock.Elapsed<timeout){
     cancel.ThrowIfCancellationRequested();if(!alive())return SaveWaitOutcome.ServerExited;
     try{
      var failure=CheckLog(ref position,ref remainder);if(failure.HasValue)return failure.Value;
      var current=Snapshot();if(!Same(previous,current))quiet.Restart();previous=current;
      if(Candidate(current)&&quiet.Elapsed>=settleTime&&HasNoOpenWriter(current)&&Same(current,Snapshot())){
       failure=CheckLog(ref position,ref remainder);if(failure.HasValue)return failure.Value;
       cancel.ThrowIfCancellationRequested();return alive()?SaveWaitOutcome.Observed:SaveWaitOutcome.ServerExited;
      }
     }catch(IOException){previous=null;quiet.Restart();}
     await Task.Delay(interval,cancel).ConfigureAwait(false);
    }
    return SaveWaitOutcome.TimedOut;
   }catch(OperationCanceledException){return SaveWaitOutcome.Cancelled;}
   catch(UnauthorizedAccessException){return SaveWaitOutcome.Unavailable;}
  }
 }
}
