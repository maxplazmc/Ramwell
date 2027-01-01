using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
partial class Program {
 const string edition="Ramwell";
 // Surface, panel, highlight and accent. Chart preferences remain independent.
 static readonly string[] skins={
 "Midnight|0A0E17|121927|233B57|64E8CC",
 "Pine|091A19|112B29|1F5146|81E9B0",
 "Iris|151326|211E38|443A68|C8AEFF",
 "Ember|1D1417|302127|66393A|FFB085",
 "Slate|10151D|1A222D|344759|A4D7FA",
 "Lagoon|081925|102B3D|1D506B|6FE6F9",

 };
 static int skin;
 static string ThemePath(){return Path.Combine(Path.GetDirectoryName(file),edition+"-theme.txt");}
 static void LoadTheme(){
  int ix=0;
  try{string name=File.ReadAllText(ThemePath());ix=Array.FindIndex(skins,t=>t.Split('|')[0]==name);}catch{}
  SetSkin(Math.Max(0,ix),false);
 }
 static void SetSkin(int i,bool save){
  skin=i;var data=skins[i].Split('|');
  var accent=Paint(data[4]);
  Color primary=((SolidColorBrush)accent).Color;
  Color background=((SolidColorBrush)Paint(data[1])).Color;
  Color panel=((SolidColorBrush)Paint(data[2])).Color;
  Color highlight=((SolidColorBrush)Paint(data[3])).Color;
  Func<Color,Color,double,SolidColorBrush> mix=(a,b,k)=>new SolidColorBrush(Color.FromRgb(
   (byte)(a.R*(1-k)+b.R*k),(byte)(a.G*(1-k)+b.G*k),(byte)(a.B*(1-k)+b.B*k)));
  w.Resources["SurfaceColor"]=Paint(data[1]);
  w.Resources["PanelColor"]=Paint(data[2]);
  w.Resources["AccentColor"]=accent;
  w.Resources["RailColor"]=mix(background,panel,.56);
  w.Resources["MeterColor"]=new LinearGradientBrush(mix(primary,highlight,.29).Color,primary,0);
  w.Resources["AdvisorColor"]=new LinearGradientBrush(mix(panel,Color.FromRgb(117,94,210),.14).Color,panel,0);
  w.Resources["RowRule"]=new SolidColorBrush(Color.FromArgb(17,175,195,225));
  Get<Border>("ReadoutCard").Background=new LinearGradientBrush(mix(panel,primary,.075).Color,panel,13);
  Get<System.Windows.Shapes.Ellipse>("LiveDot").Fill=Get<TextBlock>("LiveText").Foreground=Get<TextBlock>("PauseGlyph").Foreground=paused?Paint("FFCB80"):accent;
  w.Resources["HeadColor"]=mix(panel,highlight,.24);
  w.Resources["HoverColor"]=mix(panel,highlight,.42);
  w.Resources["ActiveColor"]=Paint(data[3]);
  w.Resources["ButtonColor"]=mix(panel,highlight,.48);
  w.Resources["RuleColor"]=new SolidColorBrush(Color.FromArgb(35,173,196,229));
  w.Resources["SoftAccent"]=new SolidColorBrush(Color.FromArgb(34,primary.R,primary.G,primary.B));
  Get<System.Windows.Shapes.Path>("UsageRing").Stroke=new LinearGradientBrush(
   mix(primary,Color.FromRgb(88,151,255),.78).Color,primary,5);
  Get<Border>("GaugeCard").Background=new RadialGradientBrush(Color.FromArgb(24,primary.R,primary.G,primary.B),Colors.Transparent){
   Center=new Point(.22,.45),GradientOrigin=new Point(.22,.45),RadiusX=.44,RadiusY=.95};
  ThemeLabel();
  Get<Grid>("GraphPanel").Background=Paint(data[1]);
  RefreshDensity();
  if(!gaming)B("Gaming").SetResourceReference(Control.BackgroundProperty,"ButtonColor");
  if(save&&page=="Insights")Report();

  if(save)try{Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(ThemePath(),data[0]);}catch{Note("Theme applied for this session only.");}
 }
 static void CreateThemes(){
  var grid=Get<UniformGrid>("ThemeGrid");grid.Children.Clear();
  for(int i=0;i<skins.Length;i++){
   int ix=i;var data=skins[i].Split('|');
   var swatch=new StackPanel{Orientation=Orientation.Horizontal};
   swatch.Children.Add(new Border{Width=14,Height=14,CornerRadius=new CornerRadius(7),Background=Paint(data[4]),Margin=new Thickness(0,0,9,0)});
   swatch.Children.Add(new TextBlock{Text=data[0]+(skin==i?"  ✓":""),FontWeight=FontWeights.SemiBold});
   var b=new Button{Content=swatch,Background=new LinearGradientBrush(((SolidColorBrush)Paint(data[2])).Color,((SolidColorBrush)Paint(data[3])).Color,15),Foreground=Brushes.White,Padding=new Thickness(6,7,6,7),Margin=new Thickness(3)};
   b.Click+=(s,e)=>{SetSkin(ix,true);CloseModes();};grid.Children.Add(b);
  }
 }
}
