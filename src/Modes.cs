using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.IO;
using System.Windows.Input;
using System.Windows.Threading;

partial class Program {
 static bool choosing;
 static int chosen;

 static readonly DispatcherTimer hideNote=new DispatcherTimer{Interval=TimeSpan.FromSeconds(7)};
 static void CreateModes(){
  var grid=Get<UniformGrid>("ModeGrid");
  if(grid.Children.Count==0){
   for(int i=0;i<6;i++){
    int ix=i;
    var pic=new Image{Width=208,Height=110,Stretch=Stretch.Fill,Source=valley.Thumbnail(i)};
    pic.Clip=new RectangleGeometry(new Rect(0,0,208,110),10,10);
    var name=new TextBlock{Text=Valley.Names[i],FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(5,9,0,2)};
    var desc=new TextBlock{Text=i==5?"Just the memory dashboard":new[]{"Penguin","Black cat","Bunny","Crab","Robot"}[i],FontSize=13,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(5,0,0,4)};
    var stack=new StackPanel();stack.Children.Add(pic);stack.Children.Add(name);stack.Children.Add(desc);
    var b=new Button{Content=stack,Margin=new Thickness(6),Padding=new Thickness(9)};
    b.Click+=(s,e)=>{CloseModes();ApplyMode(ix,true);};
    grid.Children.Add(b);
   }
  }
  for(int i=0;i<6;i++){
   var button=(Button)grid.Children[i];
   button.SetResourceReference(Control.BackgroundProperty,i==chosen?"ActiveColor":"PanelColor");
   button.Foreground=i==chosen?(Brush)w.Resources["AccentColor"]:Brushes.White;
  }
 }
 static Brush Paint(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));b.Freeze();return b;}
 static void Pick(){
  if(choosing)return;
  CreateThemes();CreateModes();choosing=true;
  Visible("PickLayer",true);B("CloseModes").Focus();
  Animate(Get<Grid>("PickLayer"),1,150);
 }
 static void CloseModes(){
  Get<UniformGrid>("ModeGrid").Children.Clear();choosing=false;Visible("PickLayer",false);
  B("Picker").Focus();
 }
 static void LoadMode(){
  int m=5;
  try{if(File.Exists(setting)){
   string saved=File.ReadAllText(setting).Trim();
   int ix=Array.IndexOf(Valley.Names,saved);
   if(ix>=0)m=ix;
  }}catch{}
  LoadTheme();ApplyMode(m,false);
 }
 static void ApplyMode(int m,bool save){

  winter=m<5;chosen=m;valley.Choose(m);
  Visible("Playfield",winter);
  if(save)try{Directory.CreateDirectory(Path.GetDirectoryName(setting));File.WriteAllText(setting,Valley.Names[m]);}
  catch{Note("Could not save scene settings.");}
  ThemeLabel();




  if(winter){
   var strip=Get<Grid>("Playfield");
   strip.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.15,1,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?300:0)));
  }
  TrailLayout();w.Title=edition+" "+typeof(Program).Assembly.GetName().Version.ToString(3)+"  •  "+Valley.Names[m];
 }
 static void ThemeLabel(){
  string theme=skins[skin].Split('|')[0];
  Label("ModeName",theme+(winter?"  ·  "+Valley.Names[chosen]:""));
  B("Picker").ToolTip=gaming?"Turn off Gaming mode to change your theme or scene.":"Choose theme and scene";
 }
 static void TrailLayout(){
  double width=w.ActualWidth>0?w.ActualWidth:w.Width;
  double height=w.ActualHeight>0?w.ActualHeight:w.Height;
  double scale=Math.Min(1.0,Math.Min(width/1090.0,height/740.0));
  var root=(Grid)w.Content;
  if(Math.Abs(root.LayoutTransform.Value.M11-scale)>.001)root.LayoutTransform=new ScaleTransform(scale,scale);
  double logical=width/scale;
  bool narrow=logical<1230;
  Get<Border>("Sidebar").Width=narrow?173:192;
  var scene=Get<Grid>("Playfield");
  var bannerHeight=Math.Min(134,Math.Max(58,height/scale-685));
  scene.Width=bannerHeight*3.65;scene.Height=bannerHeight;
  scene.Margin=new Thickness(0,0,-bannerHeight*.33,0);
  Get<Grid>("Hero").Height=height/scale<800?152:180;
  Get<Grid>("Readout").ColumnDefinitions[0].Width=new GridLength(narrow?338:372);
  Get<Grid>("HeroWash").ColumnDefinitions[0].Width=new GridLength(narrow?136:148);
  DrawUsage();
 }
 static int tableSize=-1;
 static void FitColumns(){
  // Keep the PID available under the name when the table cannot fit another column.
  int size=table.ActualWidth<1015?0:table.ActualWidth<1070?1:2;
  if(table.ActualWidth<=0)return;
  bool small=size==0;
  // Fixed columns retain their full size as the window crosses a DPI or layout breakpoint.
  double[] widths={46,0,small?0:68,small?126:size==1?143:158,small?97:145,128,115,78,small?73:96};
  double remaining=table.ActualWidth-14;
  for(int i=0;i<widths.Length;i++)remaining-=widths[i];
  widths[1]=Math.Max(142,Math.Floor(remaining));
  if(size!=tableSize){
  tableSize=size;
  w.Resources["InlinePid"]=small?Visibility.Visible:Visibility.Collapsed;
  w.Resources["UsageWidth"]=small?39d:size==1?53d:66d;
  w.Resources["ShowTrendPlot"]=small?Visibility.Collapsed:Visibility.Visible;
  w.Resources["CloseLabel"]=small?"Close":"Close app";
  table.Columns[2].Visibility=small?Visibility.Collapsed:Visibility.Visible;
  }
  for(int i=0;i<widths.Length;i++)
   if(widths[i]>0&&table.Columns[i].Width.Value!=widths[i])table.Columns[i].Width=new DataGridLength(widths[i]);
 }
 static void FitTools(){
  double width=Get<Grid>("ToolHost").ActualWidth;
  bool picked=B("Clean").Visibility==Visibility.Visible;
  bool compact=width<1000;
  bool crowded=picked&&width<1110;
  bool tight=picked&&width<940;
  B("Filter").Content=only?"Eligible  ✓":compact||crowded?"Eligible":"Eligible only";
  Get<Border>("SearchFrame").Width=tight?139:compact||crowded?164:216;
  Get<TextBlock>("Hint").Text=tight?"Search":"Name or PID";
  Get<TextBlock>("OrderLabel").MaxWidth=tight?85:145;
  Get<TextBlock>("OrderLabel").ToolTip=labels[order];
  var reset=B("ClearAll");
  reset.Content=crowded?"↺":"Reset";
  reset.FontSize=crowded?18:13;
  reset.Margin=new Thickness(crowded?0:6,0,0,0);
  System.Windows.Documents.TextElement.SetFontSize(Get<DockPanel>("ProcessTools"),compact||crowded?13:14);
 }
 static void InitControls(){
  table.SizeChanged+=(s,e)=>FitColumns();
  FitColumns();
  Label("BuildLabel","Free  ·  "+typeof(Program).Assembly.GetName().Version.ToString(3));
  Get<Grid>("ToolHost").SizeChanged+=(s,e)=>FitTools();
  B("Picker").Click+=(s,e)=>Pick();
  B("CloseModes").Click+=(s,e)=>CloseModes();
  B("More").Click+=(s,e)=>Visible("AutoPanel",Get<Border>("AutoPanel").Visibility!=Visibility.Visible);
  B("Return").Click+=(s,e)=>Show("Tasks");
  hideNote.Tick+=(s,e)=>{Visible("MessageBar",false);hideNote.Stop();};
  B("Dismiss").Click+=(s,e)=>{Visible("MessageBar",false);hideNote.Stop();};
  Get<Grid>("PickLayer").MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==s)CloseModes();};
  w.PreviewKeyDown+=(s,e)=>{if(choosing&&e.Key==Key.Escape){CloseModes();e.Handled=true;}};
 }
}
