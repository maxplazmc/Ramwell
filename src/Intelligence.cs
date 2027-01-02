using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

// Every observation is labelled only after the following 15 seconds have elapsed.
// Keep the short training window and the shared weights in this session only.
sealed class ActivityModel {
 sealed class Observation {
  public DateTime Time;
  public double[] Features;
  public bool StayedQuiet=true;
 }
 readonly Queue<Observation> pending=new Queue<Observation>();
 static readonly double[] weights={0,0,0,0,0,0};
 public static int Examples;
 public int Labels{get;private set;}
 double cpu,io,memory,activity;
 public double Forecast{get;private set;}
 static double Predict(double[] x){
  double z=0;for(int i=0;i<x.Length;i++)z+=weights[i]*x[i];
  return 1/(1+Math.Exp(-z));
 }
 public void Reset(){pending.Clear();Labels=0;Forecast=.5;cpu=io=memory=activity=0;}
 public void Observe(DateTime now,bool quiet,int streak,double cpuRatio,double ioRatio,double drift){
  if(!quiet)foreach(var o in pending)o.StayedQuiet=false;
  while(pending.Count!=0&&(now-pending.Peek().Time).TotalSeconds>=14.98){
   var o=pending.Dequeue();
   if((now-o.Time).TotalSeconds>19)continue;
   double err=(o.StayedQuiet?1:0)-Predict(o.Features);
   for(int j=0;j<weights.Length;j++)weights[j]=.9999*weights[j]+.055*err*o.Features[j];
   Examples++;Labels++;
  }
  cpu=.78*cpu+.22*Math.Min(cpuRatio,2);
  io=.78*io+.22*Math.Min(ioRatio,2);
  memory=.78*memory+.22*Math.Min(drift,2);
  activity=.9*activity+(quiet?0:.1);
  var x=new double[]{1,Math.Min(1,streak/12.0),cpu,io,memory,activity};
  Forecast=Predict(x);
  if(pending.Count==0||(now-pending.Last().Time).TotalSeconds>2.3)pending.Enqueue(new Observation{Time=now,Features=x});
 }
}

partial class Row {
 readonly ActivityModel learner=new ActivityModel();
 readonly Queue<KeyValuePair<DateTime,double>> samples=new Queue<KeyValuePair<DateTime,double>>();
 public double NetGrowth{get;private set;}
 public bool Rising{get;private set;}
 public bool Refilled{get;private set;}
 double beforeTrim;
 public double Rank{get{return MB*Probability*(1+Math.Min(180,(Seen-QuietSince).TotalSeconds)/720);}}
 public void RecordTrim(DateTime t){
  LastTrim=t;beforeTrim=MB;NetGrowth=Delta=0;Rising=false;Streak=0;Stable=Changed=0;QuietSince=t;learner.Reset();samples.Clear();
 }
 double Estimate(){
  double local=(Stable+1)/(Stable+Changed+2);
  // Require good evidence from this particular process even if its neighbours are idle.
  if(ActivityModel.Examples<60||learner.Labels<10)return local;
  return Math.Min(local,.70*local+.30*learner.Forecast);
 }
 void ObserveUsage(double mb,DateTime now){
  if(samples.Count!=0&&(now<=samples.Last().Key||(now-samples.Last().Key).TotalSeconds>8))samples.Clear();
  while(samples.Count>0&&(now-samples.Peek().Key).TotalSeconds>63)samples.Dequeue();
  if(samples.Count==0||(now-samples.Last().Key).TotalSeconds>2)samples.Enqueue(new KeyValuePair<DateTime,double>(now,mb));
  NetGrowth=mb-samples.Peek().Value;
  Rising=(now-samples.Peek().Key).TotalSeconds>=27 && NetGrowth>Math.Max(32,mb*.08);
  if(beforeTrim>0&&(now-LastTrim).TotalSeconds>=15&&(now-LastTrim).TotalSeconds<=60&&mb>=beforeTrim*.8)Refilled=true;
 }
 public string Explanation(){
  if(!Eligible)return State=="Protected"?"You protected this app.":State=="Reserved"?"Windows or an unverified task. Excluded.":State=="Same name"?"A window shares this process name. Cleanup skipped.":"An app window is open. Excluded.";
  if(!InScan)return "Below the current Smart scan minimum of "+ScanMinimum+" MB.";
  if(Refilled)return "At least 80% of the previous working set returned within a minute. Smart and automatic cleanup will skip this task for the session.";
  if(Rising)return "Its working set grew by "+NetGrowth.ToString("N0")+" MB recently. Wait while it is changing.";
  return string.Format("{0:0} seconds quiet. Estimated chance of another quiet 15 seconds: {1}.\nCPU time, memory changes and I/O inform this estimate. It does not predict how much memory you can free.",(Seen-QuietSince).TotalSeconds,Stable+Changed<5?"still observing":Probability.ToString("P0"));
 }
 public ImageSource Icon{get;set;}
 public Visibility ShowLetter{get{return Icon==null?Visibility.Visible:Visibility.Collapsed;}}
}

partial class Program {
#if !RAMWELL_CMD
 static readonly Dictionary<string,ImageSource> images=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
#endif
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="PrivateExtractIconsW")]static extern uint Extract(string path,int index,int x,int y,IntPtr[] icons,uint[] ids,uint count,uint flags);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
 static ImageSource AppIcon(IntPtr handle,out string imagePath){imagePath=null;
  if(handle==IntPtr.Zero)return null;
  int len=2048;var path=new System.Text.StringBuilder(len);
  if(!QueryFullProcessImageName(handle,0,path,ref len))return null;
  string name=path.ToString();imagePath=name;
#if RAMWELL_CMD
  // The console needs the path for grouping and identification, but no icon bitmaps.
  return null;
#else
  ImageSource image;
  if(images.TryGetValue(name,out image))return image;
  if(images.Count>=400||name.Length<4||name[1]!=':'||!name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
  var icons=new IntPtr[1];
  try{
   if(new DriveInfo(name.Substring(0,3)).DriveType==DriveType.Fixed&&Extract(name,0,32,32,icons,null,1,0)==1&&icons[0]!=IntPtr.Zero){
    image=Imaging.CreateBitmapSourceFromHIcon(icons[0],Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());image.Freeze();
   }
  }catch{image=null;}finally{if(icons[0]!=IntPtr.Zero)DestroyIcon(icons[0]);}
  images[name]=image;return image;
#endif
 }
 static void SummaryLine(){
  var eligible=rows.Where(r=>r.Eligible&&r.InScan).ToList();
  int n=eligible.Count(r=>r.Suggested&&Matches(r)),refills=eligible.Count(r=>r.Refilled);
  var grow=rows.Where(r=>r.Rising&&Matches(r)).OrderByDescending(r=>r.NetGrowth).FirstOrDefault();
  bool tight=history.Count>=15&&history.Reverse().Take(15).Count(x=>x<.12)>=12;
  string heading=paused?"Process updates paused":tight?"Memory is staying high":load>=85?"Memory is busy":load>=75?"Memory looks steady":"Plenty of memory available";
  string detail=eligible.Count+(eligible.Count==1?" task monitored":" tasks monitored");
  if(paused)detail="Resume for fresh recommendations.";
  else if(n==0&&rows.Any(c=>c.Suggested))detail="Filters are hiding suggestions. Use Reset to see all processes.";
  else if(grow!=null)detail=grow.Name+" grew by "+grow.NetGrowth.ToString("N0")+" MB recently. "+(grow.Eligible?"Waiting for usage to settle.":"Excluded from cleanup.");
  else if(n>0)detail=n+(n==1?" quiet task":" quiet tasks")+" to review. "+(load<85?"No cleanup needed right now.":"Review suggestions if your apps feel slow.");
  else if(refills>0)detail=refills+(refills==1?" task reused its RAM. Skipping it this session.":" tasks reused their RAM. Skipping them this session.");
  else if(rows.Count==0)detail="Reading the process list…";
  else if(eligible.Count==0)detail="No eligible background tasks at "+Row.ScanMinimum+" MB or more.";
  else if(eligible.Any(x=>x.Streak<15))detail+=gaming?". Gaming mode needs 90 quiet seconds.":". Waiting for 45 quiet seconds.";
  else detail+=". Nothing to trim yet.";
  Label("Learn",heading);Label("Detail",detail);
  B("ScanAI").Content=ai?"Exit suggestions":"Suggestions  "+n;
  B("Smart").ToolTip=paused?"Resume the process list to review tasks.":n==0?detail:"Review matching tasks in order of memory use and inactivity.";
  B("ScanAI").ToolTip=ai?"Show all matching processes":n==0?B("Smart").ToolTip:"Only show quiet tasks ready for review.";
 }
}

partial class Program {
 sealed class ReportWidth:System.Windows.Data.IValueConverter{
  public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){return Math.Max(630,(double)value-94);}
  public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture){return System.Windows.Data.Binding.DoNothing;}
 }
 static void GroupedUsage(){
  var groups=rows.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)
   .Select(gr=>new {Name=gr.Key,Count=gr.Count(),Total=gr.Sum(x=>x.MB),Icon=gr.First().Icon})
   .OrderByDescending(gr=>gr.Total).Take(7).ToArray();
  if(groups.Length==0)return;
  var stack=new System.Windows.Controls.StackPanel();
  stack.Children.Add(new System.Windows.Controls.TextBlock{Text="Top apps by working set",FontSize=17,FontWeight=FontWeights.SemiBold});
  stack.Children.Add(new System.Windows.Controls.TextBlock{Text="Select an app to see its processes. Shared pages may appear in more than one total.",Foreground=Brushes.LightSteelBlue,Margin=new Thickness(0,5,0,12)});
  foreach(var app in groups){
   string name=app.Name;
   var g=new System.Windows.Controls.Grid();
   g.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=Get<System.Windows.Controls.StackPanel>("Cards"),Converter=new ReportWidth()});
   for(int n=0;n<5;n++)g.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition{Width=n==3?new GridLength(1,GridUnitType.Star):new GridLength(new[]{42,235,112,0,185}[n])});
   if(app.Icon!=null)g.Children.Add(new System.Windows.Controls.Image{Width=23,Height=23,Source=app.Icon,HorizontalAlignment=HorizontalAlignment.Left});
   var a=new System.Windows.Controls.TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold};
   System.Windows.Controls.Grid.SetColumn(a,1);g.Children.Add(a);
   var count=new System.Windows.Controls.TextBlock{Text=app.Count+" task"+(app.Count==1?"":"s"),VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.LightSteelBlue};
   System.Windows.Controls.Grid.SetColumn(count,2);g.Children.Add(count);
   var meter=new System.Windows.Controls.Grid{Height=7};
   double ratio=app.Total/Math.Max(1,groups[0].Total);
   meter.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});
   meter.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition{Width=new GridLength(1-ratio,GridUnitType.Star)});
   var track=new System.Windows.Controls.Border{CornerRadius=new CornerRadius(4),Background=Paint("31405D")};
   System.Windows.Controls.Grid.SetColumnSpan(track,2);meter.Children.Add(track);
   meter.Children.Add(new System.Windows.Controls.Border{Background=(Brush)w.Resources["AccentColor"],CornerRadius=new CornerRadius(4)});
   System.Windows.Controls.Grid.SetColumn(meter,3);g.Children.Add(meter);
   var val=new System.Windows.Controls.TextBlock{Text=app.Total.ToString("N0")+" MB     ›",VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
   System.Windows.Controls.Grid.SetColumn(val,4);g.Children.Add(val);
   var b=new System.Windows.Controls.Button{Content=g,Padding=new Thickness(4,7,4,7),Background=Brushes.Transparent};
   b.Click+=(s,e)=>{ShowAppRows(name);};
   stack.Children.Add(b);
  }
  Get<System.Windows.Controls.StackPanel>("Cards").Children.Add(new System.Windows.Controls.Border{Style=(Style)w.FindResource("card"),Child=stack,Margin=new Thickness(0,0,10,10)});
 }
}

partial class Row {
 public string TrendInk{get{return NetGrowth>=1?"#FFBC86":NetGrowth<=-1?"#84E6CA":"#7799C1";}}
 public string ChangeText{get{
   if(samples.Count<2)return "—";
   if(Math.Abs(NetGrowth)<.1)return "0";
   return NetGrowth.ToString(Math.Abs(NetGrowth)<10?"+0.0;-0.0":"+0;-0");
 }}
 public string TrendInfo{get{
   if(samples.Count<2)return "Waiting for more samples.";
   return "Change over "+(samples.Last().Key-samples.First().Key).TotalSeconds.ToString("0")+" s: "+NetGrowth.ToString("+0.00;-0.00;0.00")+" MB. Each graph has its own scale.";
 }}
 public PointCollection Sparkline{get{
   var track=new PointCollection();
   if(samples.Count<2){track.Add(new Point(1,11));track.Add(new Point(67,11));}
   else{
    double low=samples.Min(p=>p.Value),high=samples.Max(p=>p.Value),mid=(low+high)/2,span=Math.Max(2,high-low);
    int n=0;
    foreach(var item in samples)track.Add(new Point(1+66*n++/(samples.Count-1.0),11-18*(item.Value-mid)/span));
   }
   track.Freeze();return track;
 }}
 public string StatusText{get{return Eligible?(!InScan?"Background":Score):State;}}
 public string StatusInk{get{return Suggested?"#87F7D5":Eligible&&InScan?"#CBC1FF":State=="Window open"?"#9FD4FF":Tone;}}
 public string StatusFill{get{return Suggested?"#284DDFA8":Eligible&&InScan?"#21B496FF":State=="Protected"?"#1D54DFAD":State=="Window open"?"#1E69B8FF":"#1589A5C2";}}
}
