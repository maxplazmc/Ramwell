using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

partial class Program {
 sealed class Lesson {
  public readonly string Section,Title,Body,Target,Screen,Icon;
  public Lesson(string section,string icon,string target,string title,string body,string screen="Tasks"){
   Section=section;Icon=icon;Target=target;Title=title;Body=body;Screen=screen;
  }
 }
 static readonly Lesson[] lessons={
  new Lesson("OVERVIEW","\uE9D9","GaugeCard","Welcome to Ramwell","The dial shows how much memory is in use. The amount available tells you how much room your apps have. If your PC feels fast, you can leave it alone."),
  new Lesson("MEMORY HISTORY","\uE9D2","GraphUsed:GraphBars","Explore your last minute",
   "Ctrl+G opens this graph. Pick a reading, color and style. Your choices also appear on Overview. Freeze graph holds a snapshot while monitoring continues. Session history in the sidebar shows a longer view.",
   "Graph"),
  new Lesson("APPS","\uECAA","AllGroups:SafeGroups","Close an app or limit RAM","Use Close app to review helpers. End remaining can lose unsaved work. Select any verified user process in Overview for Close app or End task and Limit RAM. Save first. Hitting a limit can crash the app.","Apps"),
  new Lesson("PROCESSES","\uE721","ProcessTools","Find what’s using RAM","Use Ctrl+F for names, paths or PIDs. Sort with Most RAM or a column heading. All apps filters by trust or protection. Reset clears filters. Click Live to pause the list. Ctrl+D changes row spacing."),
  new Lesson("PROCESS DETAILS","\uE8A7","NameCells","What does this process do?","Double-click a process for local advice. Choose AI Overview to search by name, or enable automatic lookup for each process you open. Saved Google overviews reopen offline. Choose Refresh overview for a new answer or Clear saved to remove them all. A name match cannot verify a file."),
  new Lesson("PROTECTION","\uE72E","SafetyCells","Protect apps from cleanup","Click the shield to exclude every process with that name from cleanup. A filled shield means protected. Close app asks for confirmation separately. Trust labels are personal notes."),
  new Lesson("MANUAL CLEANUP","\uE73A","PickCells","Choose exactly what to trim","Tick an eligible task to reveal Clean RAM. Review the list before confirming. Trimming keeps apps open, though they may slow down briefly. Close app is separate and asks first."),
  new Lesson("RAMWELL AI","\uE945","AdvisorBar","Scan by memory use","Smart scan shows every process using at least 15 MB by default. Open Settings (Ctrl+,) to change the cutoff. Suggestions narrows the list to quiet tasks. Smart clean asks before trimming."),
  new Lesson("AUTO-CLEAN","\uE895","AutoPanel","Set your own limit","Pick tasks first, then open Auto-clean. Choose a memory threshold and approve the list. Only approved quiet tasks qualify. Stop auto-clean clears your approvals."),
  new Lesson("GAMING MODE","\uE7FC","Gaming","Give games more room","Gaming mode pauses automatic cleanup and hides moving scenes. It checks processes every six seconds. Switch it off to bring back your previous scene."),
  new Lesson("RAM ADVISOR","\uE9D9","RefreshAdvice","Check before buying RAM","Use your PC normally for a minute, then refresh this report. Repeated high readings during slowdowns tell you more than one short spike.","Insights"),
  new Lesson("PC SPECS","\uE7F8","Specs","Find your hardware details","PC specs shows the processor, graphics, memory and drives reported by Windows. Copy specs puts the report on your clipboard. Review it before sharing.","Specs"),
  new Lesson("APPEARANCE","\uE790","Picker","Make it yours","Open the palette to choose one of six themes. Pick a scene for the sidebar or choose Focus for a still workspace. Turn Gaming mode off before switching scenes."),
  new Lesson("UPDATES","\uE895","UpdatesButton","You’re ready","Updates in the sidebar opens the manual update checker. Choose Check now to look for a Free release. Select Tutorial any time to replay this guide.")
 };
 static bool touring,priorAutoPanel;
 static string priorScreen;
 static int lesson;
 static Rect previousRect;
 static string TourFile(){
#if UI_TEST
  return Path.GetFullPath("test-tour.txt");
#else
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ramwell","tutorial-seen.txt");
#endif
 }
 static void StartIfNew(){if(!File.Exists(TourFile()))StartTour();}
 static void SetupTutorial(){
  B("Tutorial").Click+=(s,e)=>StartTour();
  B("TourSkip").Click+=(s,e)=>EndTour();
  B("TourNext").Click+=(s,e)=>Step(lesson+1);
  B("TourBack").Click+=(s,e)=>Step(lesson-1);
  var layer=Get<Grid>("TourLayer");
  for(int i=0;i<lessons.Length;i++){
   int n=i;
   var segment=new Button{Height=20,Padding=new Thickness(0,6,0,6),Background=Brushes.Transparent,Margin=new Thickness(2,0,2,0),Focusable=false,ToolTip=lessons[n].Title,
    Content=new Border{Height=4,Width=22,CornerRadius=new CornerRadius(2)}};
   System.Windows.Automation.AutomationProperties.SetName(segment,lessons[n].Title);
   segment.Click+=(s,e)=>Step(n);
   Get<UniformGrid>("TourSteps").Children.Add(segment);
  }
  w.PreviewKeyDown+=(s,e)=>{
   if(!touring)return;
   if(e.Key==Key.Escape)EndTour();
   else if(e.Key==Key.Right)Step(lesson+1);
   else if(e.Key==Key.Left)Step(lesson-1);
   else return;
   e.Handled=true;
  };
  layer.SizeChanged+=(s,e)=>{previousRect=Rect.Empty;PositionLesson();};
  Get<Border>("TourCard").SizeChanged+=(s,e)=>PositionLesson();
 }
 static void StartTour(){
  if(locked||touring||choosing)return;
  priorScreen=page;priorAutoPanel=Get<Border>("AutoPanel").Visibility==Visibility.Visible;
  touring=true;
  Get<Grid>("TourLayer").Visibility=Visibility.Visible;
  w.LayoutUpdated+=LayoutTour;
  Step(0);
 }
 static void LayoutTour(object s,EventArgs e){PositionLesson();}
 static void Step(int index){
  if(!touring||index<0)return;
  if(index>=lessons.Length){EndTour();return;}
  lesson=index;var item=lessons[index];
  bool graph=item.Screen=="Graph";
  if(Get<Grid>("GraphPanel").Visibility==Visibility.Visible&&!graph)Expand(false);
  if(!graph&&page!=item.Screen)Show(item.Screen);
  if(graph)Expand(true);
  Visible("AutoPanel",item.Target=="AutoPanel");
  Label("TourIcon",item.Icon);Label("TourSection",item.Section);
  Label("TourTitle",item.Title);Label("TourBody",item.Body);
  Label("TourIndex","Step "+(index+1)+" of "+lessons.Length);
  Visible("TourBack",index>0);Visible("TourSkip",index<lessons.Length-1);
  B("TourNext").Content=index==lessons.Length-1?"Finish":index==0?"Start tour":"Next  →";
  var bars=Get<UniformGrid>("TourSteps").Children;
  for(int i=0;i<bars.Count;i++)((Border)((Button)bars[i]).Content).Background=i<=index?(Brush)w.Resources["AccentColor"]:Paint("435267");
  previousRect=Rect.Empty;
  w.UpdateLayout();PositionLesson();B("TourNext").Focus();
  System.Windows.Automation.AutomationProperties.SetName(B("TourNext"),"Step "+(index+1)+". "+item.Title+". "+item.Body+" "+B("TourNext").Content);
  var card=Get<Border>("TourCard");
  card.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?155:0)));
 }
 static void PositionLesson(){
  if(!touring)return;
  var layer=Get<Grid>("TourLayer");var card=Get<Border>("TourCard");
  double width=layer.ActualWidth,height=layer.ActualHeight;
  if(width<50||height<50||card.ActualHeight<1)return;
  var rect=Rect.Empty;
  foreach(string name in lessons[lesson].Target.Split(':')){
   bool cells=name=="PickCells"||name=="NameCells"||name=="SafetyCells";
   var target=Get<FrameworkElement>(cells?"Table":name);
   if(!target.IsVisible||target.ActualWidth<=0)return;
   var p=target.TranslatePoint(new Point(),layer);
   double length=target.ActualWidth;
   if(cells){
    int first=name=="SafetyCells"?6:name=="NameCells"?1:0;
    int last=name=="SafetyCells"?7:1;
    for(int i=0;i<first;i++)if(table.Columns[i].Visibility==Visibility.Visible)p.X+=table.Columns[i].ActualWidth;
    length=0;for(int i=first;i<=last;i++)if(table.Columns[i].Visibility==Visibility.Visible)length+=table.Columns[i].ActualWidth;
   }
   rect.Union(new Rect(Math.Round(p.X),Math.Round(p.Y),length,Math.Min(cells?135:500,target.ActualHeight)));
  }
  rect.Inflate(6,6);rect.Intersect(new Rect(6,6,width-12,height-12));
  if(rect.IsEmpty)return;
  double x=Math.Max(12,Math.Min(width-card.ActualWidth-12,rect.Left+(rect.Width-card.ActualWidth)/2));
  double y=rect.Bottom+16;
  if(rect.Width<width*.39&&(rect.Right+card.ActualWidth+28<=width||rect.Left>card.ActualWidth+28)){
   x=rect.Right+card.ActualWidth+28<=width?rect.Right+16:rect.Left-16-card.ActualWidth;
   y=Math.Max(14,Math.Min(height-card.ActualHeight-14,rect.Top+(rect.Height-card.ActualHeight)/2));
  }else if(y+card.ActualHeight>height-12)y=Math.Max(12,rect.Top-16-card.ActualHeight);
  if(previousRect==rect&&Canvas.GetLeft(card)==x&&Canvas.GetTop(card)==y)return;
  previousRect=rect;
  var ring=Get<Border>("TourRing");
  Canvas.SetLeft(ring,rect.Left);Canvas.SetTop(ring,rect.Top);ring.Width=rect.Width;ring.Height=rect.Height;
  Get<System.Windows.Shapes.Path>("TourShade").Data=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(0,0,width,height)),new RectangleGeometry(rect,12,12));
  Canvas.SetLeft(card,x);Canvas.SetTop(card,y);
 }
 static void EndTour(){
  if(!touring)return;
  touring=false;w.LayoutUpdated-=LayoutTour;
  if(Get<Grid>("GraphPanel").Visibility==Visibility.Visible)Expand(false);
  Visible("TourLayer",false);Visible("AutoPanel",priorAutoPanel);
  if(page!=priorScreen)Show(priorScreen);
  B("Tutorial").Focus();
  try{var path=TourFile();Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"seen");}
  catch(Exception){Note("Could not save tutorial preference. The guide may open again.");}
 }
}
