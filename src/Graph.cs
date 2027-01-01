using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Program {
 static string metric="Used",style="Area";
 static readonly string[] metrics={"Used","Free","Percent"},styles={"Area","Line","Bars"};
 static double[] snapshot;
 static void FreezeGraph(bool freeze){
  snapshot=freeze&&history.Count>0?history.ToArray():null;
  bool held=snapshot!=null;
  Label("GraphState",held?"Snapshot   ·   "+DateTime.Now.ToString("HH:mm:ss"):"●   Live   ·   1 sec");
  Label("GraphNow",held?"Last reading":"Current");
  B("Freeze").Content=held?"Resume live":"Freeze graph";
  B("Freeze").SetResourceReference(Control.BackgroundProperty,held?"ActiveColor":"ButtonColor");
  DrawBigChart();
 }
 static Point DialPoint(double portion,double radius){
  double radians=(135+270*portion)*Math.PI/180;
  return new Point(66+radius*Math.Cos(radians),66+radius*Math.Sin(radians));
 }
 static Geometry DialArc(double portion){
  var geometry=new StreamGeometry();
  using(var ctx=geometry.Open()){
   ctx.BeginFigure(DialPoint(0,51),false,false);
   ctx.ArcTo(DialPoint(portion,51),new Size(51,51),0,portion>2.0/3,SweepDirection.Clockwise,true,false);
  }
  geometry.Freeze();return geometry;
 }
 static uint dialLoad=uint.MaxValue;
 static void DrawDial(uint value){
  if(dialLoad==value)return;
  dialLoad=value;
  double fraction=Math.Min(1,value/100.0);
  Get<Path>("UsageRing").Data=value==0?Geometry.Empty:DialArc(fraction);
  var end=DialPoint(fraction,51);var tip=Get<Ellipse>("DialTip");
  Canvas.SetTop(tip,end.Y-4);Canvas.SetLeft(tip,end.X-4);
  Visible("DialTip",value!=0);
 }
 static string GraphFile(){return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file),"free-graph.txt");}
 static void LoadGraph(){
  try{
   var prefs=System.IO.File.ReadAllLines(GraphFile());
   if(prefs.Length==2&&metrics.Contains(prefs[0])&&styles.Contains(prefs[1])){metric=prefs[0];style=prefs[1];}
  }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
 }
 static void SaveGraph(){
  try{
   System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
   SaveLines(GraphFile(),new[]{metric,style});
  }catch(System.IO.IOException){Note("Chart settings changed for this session only.");}
   catch(UnauthorizedAccessException){Note("Chart settings changed for this session only.");}
 }
 static void SetupGraph(){
  var ticks=new StreamGeometry();
  using(var ctx=ticks.Open()){
   for(int i=0;i<=40;i++){
    ctx.BeginFigure(DialPoint(i/40d,59),false,false);
    ctx.LineTo(DialPoint(i/40d,i%5==0?65:62),true,false);
   }
  }
  ticks.Freeze();Get<Path>("DialTicks").Data=ticks;
  Get<Path>("DialTrack").Data=DialArc(1);
  var trend=Get<Grid>("TrendBox");
  trend.MouseMove+=(s,e)=>InspectMini(e.GetPosition(trend).X);
  trend.MouseLeave+=(s,e)=>InspectMini(null);
  LoadGraph();
  B("Freeze").Click+=(s,e)=>FreezeGraph(snapshot==null);
  B("ExpandGraph").Click+=(s,e)=>Expand(true);
  B("ExitGraph").Click+=(s,e)=>Expand(false);
  w.PreviewKeyDown+=(s,e)=>{if(!touring&&e.Key==Key.Escape&&Get<Grid>("GraphPanel").IsVisible){Expand(false);e.Handled=true;}};
  foreach(string id in metrics.Concat(styles)){
   B("Graph"+id).Click+=(s,e)=>{
    if(metrics.Contains(id))metric=id;else style=id;
    SaveGraph();GraphTabs();DrawUsage();if(snapshot!=null)DrawBigChart();
   };
  }
  var c=Get<Canvas>("BigChart");
  c.SizeChanged+=(s,e)=>DrawBigChart();
  c.MouseMove+=(s,e)=>InspectGraph();
  c.MouseLeave+=(s,e)=>InspectGraph();
  GraphTabs();
 }
 static void Expand(bool open){
  Visible("GraphPanel",open);
  if(!open)FreezeGraph(false);
  Get<DockPanel>("Dashboard").IsEnabled=!open;
  Get<Grid>("Playfield").IsEnabled=!open;
  B(open?"ExitGraph":page=="Tasks"?"ExpandGraph":page).Focus();
  if(open){GraphTabs();DrawBigChart();}
 }
 static void GraphTabs(){
  foreach(var id in metrics.Concat(styles)){
   bool on=id==metric||id==style;
   B("Graph"+id).Background=on?(w.Resources["ActiveColor"] as Brush??Paint("284660")):Brushes.Transparent;
   B("Graph"+id).Foreground=on?(w.Resources["AccentColor"] as Brush??Paint("9CFFE1")):Paint("B5C6DF");
  }
 }
 static Geometry Columns(PointCollection pts,double left,double width,double bottom){
  var g=new StreamGeometry();
  double step=width/pts.Count;
  using(var ctx=g.Open()){
   for(int i=0;i<pts.Count;i++){
    double x=left+step*(i+.5),d=Math.Min(step*.36,width*.035),y=pts[i].Y;
    ctx.BeginFigure(new Point(x-d,bottom),true,true);
    ctx.LineTo(new Point(x-d,y),false,false);
    ctx.LineTo(new Point(x+d,y),false,false);
    ctx.LineTo(new Point(x+d,bottom),false,false);
   }
  }
  g.Freeze();return g;
 }
 static PointCollection miniPoints;
 static double[] miniValues;
 static double miniWidth;
 static string miniRange;
 static double[] Readings(double[] free){
  double units=metric=="Percent"?100:physical/1073741824.0;
  return free.Select(a=>units*(metric=="Free"?a:1-a)).ToArray();
 }
 static void DrawMiniChart(){
  var canvas=Get<Canvas>("Chart");
  double height=canvas.ActualHeight;
  miniWidth=Math.Max(0,canvas.ActualWidth-6);
  var values=miniValues=Readings(history.ToArray());
  int count=values.Length;
  double low=values.Min(),high=values.Max(),mid=(low+high)/2;
  double span=Math.Max((metric=="Percent"?100:physical/1073741824.0)*.01,(high-low)*1.45);
  span=Math.Max(.001,span);
  double ceiling=Math.Max(.001,high+span*.12);
  var points=miniPoints=new PointCollection(count);
  for(int i=0;i<count;i++){
   double x=count==1?miniWidth:miniWidth*i/(count-1);
   double y=style=="Bars"?height*(1-values[i]/ceiling):height*(.5+(mid-values[i])/span);
   points.Add(new Point(x,y));
  }
  var last=points[count-1];
  Canvas.SetTop(Get<Ellipse>("Trace"),last.Y-4);Canvas.SetLeft(Get<Ellipse>("Trace"),last.X-4);
  double delta=values[count-1]-values[0];
  bool percent=metric=="Percent";
  Label("HistoryTitle",metric=="Free"?"Available RAM":percent?"RAM usage":"RAM in use");
  Label("WindowSize",count<2?"Live":"Last "+(count-1)+" s");
  Label("Trend",count<2?"Sampling":percent?
    (Math.Abs(delta)<.005?"Steady":delta.ToString("+0.00;-0.00")+" pp"):
    (Math.Abs(delta*1024)<1?"Steady":(delta*1024).ToString("+0;-0")+" MB"));
  Get<TextBlock>("Trend").ToolTip=percent?"Change in percentage points":"Change across this time range";
  miniRange=count<2?"Collecting samples…":"Low  "+ValueText(low)+"    ·    High  "+ValueText(high);
  MiniStyle(points,miniWidth,height);
  Get<Polyline>("Line").Points=points;
  if(style=="Area"){
   var fill=points.Clone();fill.Add(new Point(miniWidth,height));fill.Add(new Point(points[0].X,height));Get<Polygon>("Area").Points=fill;
  }
  var trend=Get<Grid>("TrendBox");
  InspectMini(trend.IsMouseOver?(double?)Mouse.GetPosition(trend).X:null);
 }
 static int SampleIndex(double fraction,int count,bool bars){
  double f=Math.Max(0,Math.Min(1,fraction));
  return bars?Math.Min(count-1,(int)(count*f)):(int)Math.Round((count-1)*f);
 }
 static void InspectMini(double? position){
  if(miniPoints==null)return;
  bool inspect=position.HasValue&&miniWidth>0;
  Visible("HoverGuide",inspect);Visible("HoverPoint",inspect);
  if(!inspect){Label("GraphRange",miniRange);return;}
  int n=miniValues.Length,index=SampleIndex(position.Value/miniWidth,n,style=="Bars");
  double x=style=="Bars"?miniWidth*(index+.5)/n:miniPoints[index].X;
  var guide=Get<Line>("HoverGuide");guide.X1=guide.X2=x;guide.Y2=Get<Canvas>("Chart").ActualHeight;
  var marker=Get<Ellipse>("HoverPoint");marker.Stroke=Get<Polyline>("Line").Stroke;
  Canvas.SetLeft(marker,x-5);Canvas.SetTop(marker,miniPoints[index].Y-5);
  Label("GraphRange",(index==n-1?"Now":(n-1-index)+"s ago")+"    ·    "+ValueText(miniValues[index]));
 }
 static void MiniStyle(PointCollection pts,double width,double height){
  Visible("Area",style=="Area");Visible("Line",style!="Bars");Visible("Trace",style!="Bars");
  Visible("MiniBars",style=="Bars");
  if(style=="Bars")Get<Path>("MiniBars").Data=Columns(pts,0,width,height);
 }
 static string ValueText(double v){return v.ToString("0.00")+(metric=="Percent"?"%":" GB");}
 static void At(Canvas c,UIElement item,double x,double y){
  Canvas.SetLeft(item,x);Canvas.SetTop(item,y);c.Children.Add(item);
 }
 static double[] series;
 static PointCollection chartPoints;
 static double plotWidth;
 const double leftEdge=94;
 static readonly Line guide=new Line{Stroke=Brushes.LightSteelBlue,Opacity=.65};
 static readonly Ellipse dot=new Ellipse{Width=10,Height=10,Fill=Brushes.White,Stroke=Brushes.Teal,StrokeThickness=2};
 static void InspectGraph(){
  var c=Get<Canvas>("BigChart");
  if(series==null||plotWidth<=0)return;
  bool hover=c.IsMouseOver;
  double f=Math.Min(1,Math.Max(0,(Mouse.GetPosition(c).X-leftEdge)/plotWidth));
  int last=series.Length-1;
  int i=!hover?last:SampleIndex(f,series.Length,style=="Bars");
  double x=style=="Bars"?leftEdge+plotWidth*(i+.5)/series.Length:chartPoints[i].X;
  guide.X1=guide.X2=x;guide.Visibility=hover?Visibility.Visible:Visibility.Collapsed;
  dot.Visibility=hover||style!="Bars"?Visibility.Visible:Visibility.Collapsed;
  Canvas.SetLeft(dot,x-5);Canvas.SetTop(dot,chartPoints[i].Y-5);
  Label("GraphRead",(i==last?(snapshot==null?"Now":"End"):(last-i)+(snapshot==null?"s ago":"s before end"))+"   ·   "+ValueText(series[i]));
 }
 static void DrawBigChart(){
  if((snapshot==null&&history.Count==0)||Get<Grid>("GraphPanel").Visibility!=Visibility.Visible)return;
  var c=Get<Canvas>("BigChart");
  double h=c.ActualHeight-54;
  plotWidth=c.ActualWidth-leftEdge-20;
  if(h<30||plotWidth<50)return;
  c.Children.Clear();
  double total=metric=="Percent"?100:physical/1073741824.0;
  series=Readings(snapshot??history.ToArray());
  int n=series.Length;
  double low=series.Min(),high=series.Max();
  Label("GraphCurrent",ValueText(series.Last()));Label("GraphLow",ValueText(low));
  Label("GraphHigh",ValueText(high));Label("GraphMean",ValueText(series.Average()));
  Label("GraphSpan",n==1?"Collecting samples":(n-1)+"s history    ·    "+n+" samples");
  double pad=Math.Max(total*.004,(high-low)*.18);
  double floor=style=="Bars"?0:Math.Max(0,low-pad),ceil=Math.Min(total,high+pad);
  double bottom=h+14;
  var muted=Paint("9DB2D1");var accent=Paint(palette);dot.Stroke=accent;
  for(int j=0;j<=4;j++){
   double y=14+h*j/4;
   At(c,new Line{X2=plotWidth,Stroke=Paint("283953")},leftEdge,y);
   At(c,new TextBlock{Text=ValueText(ceil-(ceil-floor)*j/4),Foreground=muted,FontSize=13},0,y-10);
  }
  int ticks=Math.Min(6,n-1);
  for(int j=0;j<=ticks;j++){
   int ago=ticks==0?0:(int)Math.Round((n-1)*j/(double)ticks);
   double pos=style=="Bars"?1-(ago+.5)/n:n==1?1:1-ago/(double)(n-1);
   At(c,new TextBlock{Text=ago==0?(snapshot==null?"Now":"End"):"−"+ago+"s",Foreground=muted,FontSize=13,Width=42,TextAlignment=TextAlignment.Center},leftEdge+plotWidth*pos-21,bottom+13);
  }
  chartPoints=new PointCollection();
  for(int i=0;i<n;i++)chartPoints.Add(new Point(leftEdge+plotWidth*(n==1?1:i/(double)(n-1)),bottom-h*(series[i]-floor)/(ceil-floor)));
  if(style=="Bars")c.Children.Add(new Path{Data=Columns(chartPoints,leftEdge,plotWidth,bottom),Fill=accent,Opacity=.88});
  else{
   if(style=="Area"){
    var fill=chartPoints.Clone();fill.Add(new Point(leftEdge+plotWidth,bottom));fill.Add(new Point(leftEdge,bottom));
    c.Children.Add(new Polygon{Points=fill,Fill=new LinearGradientBrush(((SolidColorBrush)accent).Color,Color.FromArgb(0,16,28,49),90),Opacity=.4});
   }
   c.Children.Add(new Polyline{Points=chartPoints,Stroke=accent,StrokeThickness=3,StrokeLineJoin=PenLineJoin.Round});
  }
  guide.Y1=14;guide.Y2=bottom;c.Children.Add(guide);c.Children.Add(dot);InspectGraph();
 }
}
