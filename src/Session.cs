using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Windows.Shapes;
using Path=System.IO.Path;
partial class Program {
 static bool gaming;
 static int priorMode;
 static readonly Queue<Tuple<DateTime,double>> sessionData=new Queue<Tuple<DateTime,double>>();
 static readonly Queue<string> ledger=new Queue<string>();
 static Action redraw;
 static string palette="62E6C2";
 static string paletteFile=Path.Combine(Path.GetDirectoryName(file),"accent.txt");
 static void Accent(string hex,bool save){
  var brush=Paint(hex);palette=hex;
  foreach(string id in new[]{"GraphCurrent","GraphRead"})Get<TextBlock>(id).Foreground=brush;
  Get<Polyline>("Line").Stroke=Get<Ellipse>("Trace").Fill=Get<Ellipse>("Trace").Stroke=Get<System.Windows.Shapes.Path>("MiniBars").Fill=brush;
  var color=((SolidColorBrush)brush).Color;
  Get<Polygon>("Area").Fill=new LinearGradientBrush(Color.FromArgb(115,color.R,color.G,color.B),Color.FromArgb(0,color.R,color.G,color.B),90);
  foreach(Button b in Get<StackPanel>("GraphColors").Children){
   bool active=(string)b.Tag==hex;
   b.Content=active?"✓":"";
   b.Background=Paint((string)b.Tag);
   b.Foreground=Paint("0B1324");
  }
  DrawUsage();if(snapshot!=null)DrawBigChart();
  if(save)try{Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(paletteFile,hex);}catch{Note("Color applied for this session only.");}
 }
 static void InitSession(){
  B("Gaming").Click+=(s,e)=>Game(!gaming);
  foreach(string entry in new[]{"Mint 62E6C2","Sky 86C9FF","Lilac D2B1FF","Amber FFD382","Rose FFACBB","Lime B7EA76","Coral FF957B"}){
   string[] parts=entry.Split(' ');string hex=parts[1];
   var b=new Button{Tag=hex,ToolTip=parts[0],Width=32,Height=32,Padding=new Thickness(0),Margin=new Thickness(2),FontWeight=FontWeights.Bold};
   System.Windows.Automation.AutomationProperties.SetName(b,parts[0]+" graph color");
   b.Click+=(s,e)=>Accent(hex,true);
   Get<StackPanel>("GraphColors").Children.Add(b);
  }
  Accent(palette,false);
  try{string h=File.ReadAllText(paletteFile);if(h.Length==6&&h.All(Uri.IsHexDigit))Accent(h,false);}catch{}
  B("Session").Click+=(s,e)=>OpenSession();
 }
 static void SampleSession(DateTime time,double used){
  if(sessionData.Count>0&&sessionData.Last().Item1>=time)sessionData.Clear();
  sessionData.Enqueue(Tuple.Create(time,used));
  while(sessionData.Count>3601||(time-sessionData.Peek().Item1).TotalHours>1)sessionData.Dequeue();
  if(redraw!=null)redraw();
 }
 static void Game(bool on){
  if(on==gaming)return;
  gaming=on;
  if(on){priorMode=chosen;ApplyMode(5,false);}
  else ApplyMode(priorMode,false);
  B("Picker").IsEnabled=!on;
  System.Windows.Automation.AutomationProperties.SetName(B("Gaming"),on?"Gaming mode on":"Gaming mode off");
  Get<System.Windows.Shapes.Ellipse>("GameDot").HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
  Get<Border>("GameTrack").Background=Paint(on?"12533F":"65748D");
  B("Gaming").SetResourceReference(Control.BackgroundProperty,on?"AccentColor":"ButtonColor");
  B("Gaming").Foreground=Paint(on?"0A2632":"E0E9F8");
  B("More").IsEnabled=!on;
  if(on)Visible("AutoPanel",false);
  if(automatic)ModeLabel();
  if(!on)Refresh();
 }
 static string Reading(Row r){
  try{using(var p=Process.GetProcessById(r.Id)){
   if(p.StartTime.ToFileTimeUtc()==r.Start)return (p.WorkingSet64/1048576.0).ToString("N1")+" MiB";
  }}catch{}
  return "unavailable";
 }
 static bool MeasuredTrim(Row r,string type,bool predicted){
  string before=Reading(r);
  bool success=Trim(r,predicted);
  string line=DateTime.Now.ToString("HH:mm:ss")+"   "+type+"   •   "+r.Name+"  ("+r.Id+")    "+before+"  →  "+Reading(r)+"    "+(success?"Trim accepted":"Skipped");
  ledger.Enqueue(line);while(ledger.Count>100)ledger.Dequeue();
  return success;
 }
 static void OpenSession(){
  if(redraw!=null)return;
  var dialog=new Window{Owner=w,Title="Ramwell   •   Session",Width=Math.Min(760,SystemParameters.WorkArea.Width),Height=Math.Min(680,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=(Brush)w.Resources["SurfaceColor"],Foreground=Brushes.White,FontSize=14,ShowInTaskbar=false};
  var body=new StackPanel{Margin=new Thickness(25)};
  dialog.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  Func<string,int,TextBlock> text=(str,size)=>{var label=new TextBlock{Text=str,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6),Foreground=Paint(size>=18?"FFFFFF":"BCD1E8")};body.Children.Add(label);return label;};
  Func<Panel,string,Button> btn=(panel,str)=>{var b=new Button{Content=str,Padding=new Thickness(14,7,14,7),Margin=new Thickness(0,5,8,5),Style=(Style)w.FindResource(typeof(Button)),Background=(Brush)w.Resources["ActiveColor"],Foreground=Brushes.White,BorderThickness=new Thickness(0)};panel.Children.Add(b);return b;};
  text("Memory history",24);
  var tools=new WrapPanel();body.Children.Add(tools);
  int minutes=15;
  var range=new List<Button>();
  foreach(int m in new[]{5,15,60}){int target=m;var b=btn(tools,m+" min");range.Add(b);b.Tag=m;b.Click+=(s,e)=>{minutes=target;redraw();};}
  var stats=text("",15);
  var graph=new Canvas{Height=126,Background=(Brush)w.Resources["PanelColor"],ClipToBounds=true};body.Children.Add(graph);
  var axis=text("",12);
  text("Cleanup activity",19);
  text("Process working sets immediately before and after each request. Memory may return. The latest 100 entries stay here until you exit.",13);
  var log=new ListBox{Height=132,Background=(Brush)w.Resources["PanelColor"],Foreground=Brushes.White,BorderThickness=new Thickness(0),FontSize=13};
  body.Children.Add(log);
  var close=btn(body,"Done");close.HorizontalAlignment=HorizontalAlignment.Right;close.IsCancel=true;close.Click+=(s,e)=>dialog.Close();
  redraw=()=>{
   foreach(var b in range)b.Foreground=(int)b.Tag==minutes?Paint(palette):Brushes.White;
   string latest=ledger.Count==0?"No cleanup requests yet.":ledger.Last();
   if((string)log.Tag!=latest){log.Tag=latest;log.ItemsSource=ledger.Count==0?new[]{latest}:ledger.Reverse().ToArray();}
   if(sessionData.Count==0)return;
   var end=sessionData.Last().Item1;
   var a=sessionData.Where(v=>(end-v.Item1).TotalMinutes<=minutes).ToArray();
   double span=Math.Max(1,(end-a[0].Item1).TotalSeconds);
   stats.Text=String.Format("In use   {0:F2} GB       Average   {1:F2} GB       Peak   {2:F2} GB",a.Last().Item2,a.Average(v=>v.Item2),a.Max(v=>v.Item2));
   double total=Math.Max(1,physical/1073741824.0),width=Math.Max(1,graph.ActualWidth-8);
   axis.Text=a[0].Item1.ToLocalTime().ToString("HH:mm:ss")+"   –   "+end.ToLocalTime().ToString("HH:mm:ss")+"     •     0 to "+total.ToString("F1")+" GB     •     This session only";
   graph.Children.Clear();var color=Paint(palette);var geo=new StreamGeometry();
   using(var ctx=geo.Open()){
    DateTime prev=DateTime.MinValue;
    foreach(var v in a){var point=new Point(4+width*(v.Item1-a[0].Item1).TotalSeconds/span,122-118*v.Item2/total);
     if((v.Item1-prev).TotalSeconds>3)ctx.BeginFigure(point,false,false);else ctx.LineTo(point,true,false);prev=v.Item1;}
   }
   geo.Freeze();graph.Children.Add(new System.Windows.Shapes.Path{Stroke=color,StrokeThickness=2,Data=geo});
   var dot=new Ellipse{Fill=color,Width=8,Height=8};Canvas.SetLeft(dot,width*(end-a[0].Item1).TotalSeconds/span);Canvas.SetTop(dot,118-118*a.Last().Item2/total);graph.Children.Add(dot);
  };
  graph.SizeChanged+=(s,e)=>{if(redraw!=null)redraw();};
  try{redraw();dialog.ShowDialog();}finally{redraw=null;}
 }
}
