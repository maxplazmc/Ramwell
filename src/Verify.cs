using System;
class Verify {
 static void Assert(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine(name+" passed");}
 [STAThread] static void Main(){
 var app=new System.Windows.Application();
 var now=DateTime.UtcNow;
 var r=new Row{State="Background",Cpu=0,IO=0,MB=128};
 Action tick=()=>{r.Learn(r,now);now=now.AddSeconds(3);};
 for(int i=0;i<15;i++)tick();Assert(!r.Suggested,"warmup");tick();Assert(r.Suggested,"quiet");
 r.IO+=300000;tick();Assert(!r.Suggested&&r.Reason=="I/O active","io");
 for(int i=0;i<15;i++)tick();Assert(!r.Suggested,"burst history");
 for(int i=0;i<80;i++)tick();Assert(r.Suggested,"recovery");
 r.LastTrim=now;Assert(!r.Suggested,"cooldown");r.LastTrim=DateTime.MinValue;
 r.Cpu+=90;tick();Assert(r.Reason=="CPU active"&&!r.Suggested,"cpu");
 r.MB+=5;tick();Assert(r.Reason=="RAM changing","memory");
 now=now.AddMinutes(1);tick();Assert(r.Stable==0&&!r.Suggested,"sample gap");
 Assert(ActivityModel.Examples>=60,"learn from labelled history");
 var task=new Row{State="Background",Cpu=0,IO=0,MB=150};
 for(int i=0;i<18;i++){task.MB+=4;task.Learn(task,now);now=now.AddSeconds(3);}
 Assert(task.Rising&&!task.Suggested,"detect growth");
 Assert(task.Sparkline.Count==18&&task.NetGrowth>60,"trend samples");
 task.RecordTrim(now);Assert(task.NetGrowth==0&&!task.Rising&&task.Delta==0,"reset trends after trim");task.Approved=true;
 for(int i=0;i<10;i++){task.Learn(task,now);now=now.AddSeconds(3);}
 Assert(task.Refilled&&!task.Approved,"rapid return");
 for(int i=0;i<225;i++){task.Learn(task,now);now=now.AddSeconds(3);}
 Assert(!task.Suggested&&task.Sparkline.Count<=22,"exclude quick refills after cooldown");
 r.Approved=true;r.SetProtection(true);r.SetProtection(false);
 Assert(!r.Approved&&!r.Suggested&&r.Eligible&&r.Streak==0,"unprotect without stale approval");
 r.Approved=true;r.Update(new Row{State="Protected"});Assert(!r.Approved&&!r.Suggested,"protected");
 var edge=new Row{State="Background",MB=15,IO=0,Cpu=0};
 Assert(Row.ScanMinimum==15&&edge.InScan&&!new Row{MB=14.999}.InScan,"15 MB inclusive scan");
 foreach(var state in new[]{"Protected","Reserved","App open","Window open","Same name"}){
  var visible=new Row{MB=15,State=state,Stable=75,Streak=20,Seen=now,QuietSince=now.AddMinutes(-5)};
  Assert(visible.InScan&&!visible.Suggested,"scan without trimming "+state);
 }
 for(int i=0;i<50;i++){edge.Learn(edge,now);now=now.AddSeconds(3);}
 Assert(edge.Suggested,"15 MB quiet recommendation");
 Row.ScanMinimum=16;
 Assert(!edge.Suggested&&!edge.InScan&&edge.Score.Contains("16 MB"),"custom threshold");
 edge.Learn(edge,now);now=now.AddSeconds(3);
 Row.ScanMinimum=0;Assert(new Row{MB=0}.InScan&&!edge.Suggested,"all sizes, fresh learning");
 Row.ScanMinimum=Row.DefaultMinimum;
 }
}
