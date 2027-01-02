using System;using System.IO;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Threading.Tasks;
partial class Program{
static void CheckClick(string id){
 w.UpdateLayout();
 var b=B(id);
 var pt=b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),w);
 var hit=w.InputHitTest(pt) as DependencyObject;
 if(!b.IsEnabled||!b.IsHitTestVisible||hit==null||(hit!=b&&!b.IsAncestorOf(hit)))throw new Exception("Mouse blocked: "+id+" at "+pt+" in "+w.Width+" x "+w.Height);
}
static void RunTestWindow(Application app){
 var test=new Window{Title="Ramwell disposable test",Width=200,Height=100,ShowInTaskbar=true,ShowActivated=false,Opacity=0};
 var timeout=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(24)};
 var probe=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(70)};
 probe.Tick+=(s,e)=>{
  var fileName="test-commit-"+System.Diagnostics.Process.GetCurrentProcess().Id;
  if(!File.Exists(fileName+".go"))return;
  File.Delete(fileName+".go");
  var ptr=VirtualAlloc(IntPtr.Zero,new UIntPtr(272*1048576),0x3000,4);
  if(ptr!=IntPtr.Zero)VirtualFree(ptr,UIntPtr.Zero,0x8000);
  File.WriteAllText(fileName+".result",ptr==IntPtr.Zero?"denied":"ok");
 };probe.Start();
 timeout.Tick+=(s,e)=>test.Close();timeout.Start();app.Run(test);
}
[System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern IntPtr VirtualAlloc(IntPtr addr,UIntPtr size,uint type,uint protect);
[System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern bool VirtualFree(IntPtr addr,UIntPtr size,uint type);
static async Task ProbeAllocation(Row target,string expected){
 var prefix="test-commit-"+target.Id;
 File.WriteAllText(prefix+".go","");
 for(int i=0;i<65&&!File.Exists(prefix+".result");i++)await Task.Delay(50);
 await Task.Delay(40);
 var result=File.ReadAllText(prefix+".result");File.Delete(prefix+".result");
 if(result!=expected)throw new Exception("Windows allocation: got "+result+", expected "+expected);
}
static void LimitClickTest(Row target,AppFamily family,MemoryCap cap,string action,int amount){
 var test=w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
  var dlg=Application.Current.Windows.Cast<Window>().Single(d=>d.Owner==w&&d.Title=="Limit RAM");
  try{
   var slider=(Slider)dlg.FindName("Cap");var apply=(Button)dlg.FindName("Apply");
   slider.Value=amount;dlg.UpdateLayout();
   
   if(slider.ActualWidth<220||!ReadPanel(dlg).Any(t=>t.Text.Contains("may crash")))throw new Exception("Warning or slider missing "+slider.ActualWidth);
   if(action=="Apply"&&(!apply.IsEnabled||LimitValue(target)==amount))throw new Exception("Slider applied before confirmation or unavailable: "+((TextBlock)dlg.FindName("Feedback")).Text);
   if(action=="Apply")CaptureView(cap==null?"Limit":"LimitEdit",(FrameworkElement)dlg.Content);
   if(action=="Cancel")return;
   ((Button)dlg.FindName(action)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(dlg.IsVisible)throw new Exception("Limit action failed: "+((TextBlock)dlg.FindName("Feedback")).Text);
  }finally{if(dlg.IsVisible)dlg.Close();}
 }));
 LimitDialog(target,family,cap);
 test.Task.GetAwaiter().GetResult();
}
static async Task TestMemoryCap(Row target){
 var member=CloseMember.Open(target.Id);
 using(var family=new AppFamily(member)){
  if(!IsLimitRoot(target,member))throw new Exception("Test app identity");
  keep.Add(target.Name);
  if(IsLimitRoot(target,member))throw new Exception("Protected cap");
  keep.Remove(target.Name);target.Start++;
  if(IsLimitRoot(target,member))throw new Exception("Stale cap");
  target.Start--;
  if(MinimumLimit(257)<=257)throw new Exception("no limit buffer");
  LimitClickTest(target,family,null,"Cancel",256);
  if(caps.Count!=0)throw new Exception("Cancelled cap");
  await ProbeAllocation(target,"ok");
  LimitClickTest(target,family,null,"Apply",256);
  var cap=CapFor(target);
  if(cap==null||JobLimits.Read(cap.Job)!=256)throw new Exception("Wrong native limit");
  await ProbeAllocation(target,"denied");
  LimitClickTest(target,family,cap,"Apply",768);
  if(JobLimits.Read(cap.Job)!=768)throw new Exception("Limit not raised");
  await ProbeAllocation(target,"ok");
  cap.Change(target,256);
  LimitClickTest(target,family,cap,"Remove",256);
  if(caps.Count!=0)throw new Exception("Limit not removed");
  await ProbeAllocation(target,"ok");
 }
 var next=new AppFamily(CloseMember.Open(target.Id));
 ApplyNewLimit(target,next,next.Members.ToArray(),256);
 SweepLimits(true);
 await ProbeAllocation(target,"ok");
 File.AppendAllText("checks.log","RAM slider, cancellation, protection, stale PID, live allocation denied at 256 MiB, allowed at 768 MiB, removal and exit cleanup passed\n");
}
// The disposable window exits normally. Its helper and that helper's child
// stay up long enough to test the second confirmation, then time out.
static void RunFamilyWindow(Application app){
 var helper=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RamwellFixture-"+System.Diagnostics.Process.GetCurrentProcess().Id+".exe");
 File.Copy(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,helper);
 using(var child=System.Diagnostics.Process.Start(helper,"--test-mid")){}
 RunTestWindow(app);
}
static async Task TestFamily(){
 if(!InAppFolder(@"C:\Example\App.exe",@"c:\example\tools\helper.exe")||
    InAppFolder(@"C:\Example\App.exe",@"C:\ExampleOther\helper.exe")||
    InAppFolder(@"C:\Example\App.exe",@"D:\Example\App.exe")||
    InAppFolder(@"C:\A.exe",@"C:\Other.exe"))throw new Exception("Helper boundary");
 var exe=System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
 using(var other=System.Diagnostics.Process.Start(exe,"--test-leaf"))
 using(var main=System.Diagnostics.Process.Start(exe,"--test-family")){
  for(int j=0;j<65;j++){await Task.Delay(70);main.Refresh();if(main.MainWindowHandle!=IntPtr.Zero)break;}
  var target=(await Task.Run(()=>Scan())).Single(r=>r.Id==main.Id);
  var fixture=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RamwellFixture-"+main.Id+".exe");
  for(int i=0;i<30;i++){
   var children=System.Diagnostics.Process.GetProcessesByName(Path.GetFileNameWithoutExtension(fixture));
   foreach(var child in children)child.Dispose();
   if(children.Length==2)break;
   await Task.Delay(70);
  }
  var scope=new AppFamily(CloseMember.Open(target.Id));
  await Task.Run(()=>scope.Discover());
  if(scope.Members.Count!=3||scope.Members.Any(m=>m.Id==other.Id))throw new Exception("Unexpected memory scope");
  var shared=ApplyNewLimit(target,scope,scope.Members.ToArray(),512);
  if(JobLimits.Read(shared.Job)!=512||!shared.Release())throw new Exception("Job memory scope");
  File.AppendAllText("checks.log","Three-process shared limit and independent sibling exclusion passed\n");
  int reviews=0;
  Func<CloseReview,bool> cancelDialog=review=>{
   var check=w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
    var prompt=Application.Current.Windows.Cast<Window>().Single(t=>t.Owner==w&&t.Title=="Close app");
    try{
     var body=(ScrollViewer)prompt.Content;
     if(body.ActualHeight<125)throw new Exception("Close review clipped");
     CaptureView(review.Force?"CloseRemaining":"CloseApp",body);
    }finally{prompt.Close();}
   }));
   bool accepted=ConfirmFamily(review);
   check.Task.GetAwaiter().GetResult();
   if(accepted)throw new Exception("Closing a review must cancel");
   return false;
  };
  Func<CloseReview,bool> approve=review=>{
   reviews++;
   if(review.Items.Length!=(review.Force?2:3)||review.Items.Any(m=>m.Id==other.Id||
      !(m.Id==main.Id&&!review.Force||m.PathName==fixture)))
    throw new Exception("Unexpected family review: "+String.Join(" | ",review.Lines()));
   if(review.Force&&!main.HasExited)throw new Exception("Owner still running");
   if(review.Force)cancelDialog(review);
   return true;
  };
  var cancel=await CloseFamily(target,cancelDialog,s=>{});
  if(cancel.Complete||main.HasExited||other.HasExited)throw new Exception("Cancelled app exited");
  var result=await CloseFamily(target,approve,s=>{});
  if(!result.Complete||other.HasExited||reviews!=2||!main.HasExited)throw new Exception("Family exit: "+result.Message);
  File.Delete(fixture);
  File.AppendAllText("checks.log","App family confirmation, surviving helper, unrelated instance and install boundary passed\n");
 }
}
static async Task TestClose(){
 using(var helper=System.Diagnostics.Process.Start(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,"--test-window")){
  for(int j=0;j<45;j++){await Task.Delay(70);helper.Refresh();if(helper.MainWindowHandle!=IntPtr.Zero)break;}
  var scan=await Task.Run(()=>Scan());
  var names=new[]{"Lunar Client","Discord","ChatGPT","Spotify","Dawn (Feather)","Freebuff","firefox","chrome"};
  foreach(var group in scan.Where(x=>names.Contains(x.Name)).GroupBy(x=>x.Name))
   File.AppendAllText("checks.log",group.Key+" badges "+group.Count(x=>x.AppBadge==Visibility.Visible)+"/"+group.Count()+", close targets "+group.Count(x=>x.CanClose)+"\n");
  if(scan.Any(x=>x.State=="App open"&&x.AppBadge!=Visibility.Visible))throw new Exception("unbadged sibling");
  var main=new Row{Name="Example",ImagePath=@"C:\App\Example.exe",State="Window open",HasWindow=true,UserApp=true,Start=10};
  var child=new Row{Name="Example",ImagePath=@"c:\app\EXAMPLE.EXE",State="Background",UserApp=true,Start=11};
  var other=new Row{Name="Example",ImagePath=@"C:\Other\Example.exe",State="Background",UserApp=true,Start=12};
  ClassifyApps(new System.Collections.Generic.List<Row>{main,child,other});
  if(!main.CanClose||child.CanClose||child.Eligible||child.AppBadge!=Visibility.Visible||other.AppBadge==Visibility.Visible||other.Eligible)throw new Exception("grouping");
  child.Update(new Row{State="Protected"});
  if(child.AppBadge!=Visibility.Visible||child.CanClose)throw new Exception("lost badge");
  var next=new Row{Name="Example",State="Background"};
  child.Learn(next,DateTime.UtcNow);child.Update(next);
  if(child.AppBadge==Visibility.Visible)throw new Exception("stale badge");
  File.AppendAllText("checks.log","Grouping, protection, refresh and name collision passed\n");
  var target=scan.Single(r=>r.Id==helper.Id);
  if(!target.CanClose||target.AppBadge!=Visibility.Visible||target.Eligible)throw new Exception("app detection "+target.State+target.HasWindow+target.UserApp);
   await TestMemoryCap(target);
   keep.Add(target.Name);
   bool protectedAsked=false;
   if(RequestClose(target,msg=>{protectedAsked=true;return false;})||!protectedAsked)throw new Exception("protected close");
   keep.Remove(target.Name);
  target.Start++;
  if(RequestClose(target,msg=>{throw new Exception("stale prompt");}))throw new Exception("stale");
  target.Start--;
  bool asked=false;
  if(RequestClose(target,msg=>{asked=true;return false;})||!asked||helper.HasExited)throw new Exception("cancel");
  if(!RequestClose(target,msg=>true)||!helper.WaitForExit(2200))throw new Exception("close");
  File.AppendAllText("checks.log","App badge, protection, stale PID, cancel, graceful close passed\n");
 }
 await TestFamily();
}
static void AssertFit(){
 w.UpdateLayout();
 var visible=table.Columns.Where(c=>c.Visibility==Visibility.Visible).ToList();
 var sum=visible.Sum(c=>c.ActualWidth);
 if(sum>table.ActualWidth-10||sum<table.ActualWidth-20||visible.Any(c=>c.ActualWidth+1<c.Width.Value))
  throw new Exception("Table did not use the available width: "+sum+"/"+table.ActualWidth);
 var tools=Get<DockPanel>("ProcessTools");
 var title=tools.Children.Cast<FrameworkElement>().Last();
 if(title.DesiredSize.Width>title.ActualWidth+1||title.ActualWidth<80)throw new Exception("Process heading clipped");
 if(Get<TextBlock>("Rows").TranslatePoint(new Point(),tools).X<0)throw new Exception("Count outside toolbar");
}
static async Task PreviewFree(){
 var oldRows=rows.ToArray();var oldSkin=skin;var oldColor=palette;int oldMode=chosen;int oldOrder=order;
 var savedWidth=w.Width;var savedHeight=w.Height;
 rows.Clear();SetSkin(0,false);Accent("62E6C2",false);SetOrder(0);B("Tasks").Focus();
 var names=new[]{"Chrome","Minecraft","Discord","Spotify","Desktop Window Manager","Steam Client WebHelper","OBS Studio","File Explorer","MedalEncoder","OneDrive","Windows Terminal","Microsoft Edge","Runtime Broker","Windows Audio"};
 string[] states={"Window open","Protected","App open","Window open","Reserved","Background","Protected","Reserved","Background","Protected","Window open","App open","Reserved","Reserved"};
 double[] amounts={2342.2,1853.7,681.4,447.5,368.4,341.9,321.9,298,225.4,199.2,160,110,98,86};
 var now=DateTime.UtcNow;
 var images=System.Diagnostics.Process.GetProcesses();
 try{
 for(int i=0;i<names.Length;i++){
  string match=new[]{"chrome","javaw","Discord","spotify","dwm","steamwebhelper","obs64","explorer","MedalEncoder","OneDrive","WindowsTerminal","msedge","RuntimeBroker","audiodg"}[i];
  var demo=new Row{Id=4224+i*1388,Name=names[i],State=states[i],MB=amounts[i],Start=1};
  var live=images.FirstOrDefault(p=>{try{return p.ProcessName.Equals(match,StringComparison.OrdinalIgnoreCase);}catch{return false;}});
  if(live!=null)try{string path;demo.Icon=AppIcon(live.Handle,out path);}catch{}
  for(int j=0;j<21;j++){
   var sample=new Row{Name=demo.Name,Id=demo.Id,State=demo.State,MB=amounts[i]+(j-20)*(i%3==0?.7:i%3==1?-.35:.01)+Math.Cos(.7*j+i)*1.8,Cpu=50,IO=0,HasWindow=demo.State=="Window open"||i==1,UserApp=true,AppProcess=i<4||i==6};
   demo.Learn(sample,now.AddSeconds(3*(j-20)));
  }
  if(i==1||i==2||i==6)trust[demo.TrustKey]="Trusted";
  rows.Add(demo);
 }
 }finally{foreach(var process in images)process.Dispose();}
 Row.Peak=amounts[0];View();await Task.Delay(280);
 Action draw=()=>{
  Meter();history.Clear();
  double last=Double.Parse(Get<TextBlock>("Used").Text)/(physical/1073741824.0);
  for(int t=0;t<61;t++)history.Enqueue(1-last+(60-t)*.00026+.007*Math.Sin(t*.31)+.002*Math.Cos(t*.95)+.012*Math.Exp(-Math.Pow(t-15,2)/14)-.01*Math.Exp(-Math.Pow(t-42,2)/14));
  DrawUsage();w.UpdateLayout();
 };
 draw();AssertFit();Capture("Dashboard");
 CheckClick("Biggest");
 if((string)B("Biggest").Tag!=rows[0].Name)throw new Exception("Wrong largest group");
 B("Biggest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(table.Items.Count!=1||table.Items[0]!=rows[0])throw new Exception("Largest group filter");
 ResetFilters();
 var first=rows[0];var helper=rows[2];
 var savedName=helper.Name;
 helper.ImagePath=first.ImagePath=@"C:\Games\App.exe";helper.Name=first.Name;
 if(CloseTarget(helper)!=first)throw new Exception("No window link for an app helper");
 table.SelectedItem=helper;w.UpdateLayout();CheckClick("CloseSelected");
 rows[1].ImagePath=first.ImagePath;
 if(CloseTarget(helper)!=null)throw new Exception("Ambiguous main window");
 rows[1].ImagePath=null;helper.ImagePath=@"D:\Other\App.exe";
 if(CloseTarget(helper)!=null)throw new Exception("Unrelated main window");
 if(MatchesQuery(helper,"App",@"C:\Games\App.exe")||!MatchesQuery(first,"App",@"C:\Games\App.exe")||
    !MatchesQuery(first,"Games",@"C:/Games/"))throw new Exception("Path search collision");
 helper.Name=savedName;helper.ImagePath=first.ImagePath=null;
 table.SelectedItem=first;View();
 if(first.StatusText!="Window open"||!first.CanClose)throw new Exception("Lost app status");
 B("Pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 first.SetProtection(true);View();
 if(first.StatusText!="Protected"||!first.CanClose||first.Eligible)throw new Exception("Protected window lost its state");
 first.SetProtection(false);View();
 if(first.State!="Window open"||!first.CanClose||!paused)throw new Exception("Unprotect while paused");
 B("Pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));table.SelectedItem=null;
 File.AppendAllText("checks.log","Separate app status and actions, sibling lookup, duplicate paths and paused unprotect passed\n");
 ApplyMode(0,false);await Task.Delay(380);draw();Capture("Season");
 w.Width=960;w.Height=640;await Task.Delay(260);draw();Capture("Compact");
 var check=rows.First(x=>x.Eligible);check.Selected=true;SetOrder(2);FilterTrust("Not protected");
 CheckClick("ClearAll");CheckClick("Clean");CheckClick("Density");CheckClick("TrustFilter");CheckClick("Pause");
 if(Get<TextBlock>("Heading").ActualWidth<80)throw new Exception("Process controls clipped");
 if(table.Columns.Where(col=>col.Visibility==Visibility.Visible).Sum(col=>col.ActualWidth)>table.ActualWidth+1)throw new Exception("Clipped table");
 draw();AssertFit();Capture("CompactSelected");
 rows[3].ImagePath=@"C:\Games\Spotify.exe";table.SelectedItem=rows[3];w.UpdateLayout();CheckClick("CloseSelected");CheckClick("LimitSelected");CheckClick("AskApp");
 Visible("AutoPanel",true);Note("Choose tasks to set up automatic cleanup.");w.UpdateLayout();
 if(table.ActualHeight<80)throw new Exception("No room left for processes");
 Capture("CompactDetails");Note("");Visible("AutoPanel",false);table.SelectedItem=null;
 SetOrder(19);
 foreach(double testWidth in new[]{1024d,1150d,1220d,1250d,1280d,1366d,1500d,960d}){
  w.Width=testWidth;w.Height=760;w.UpdateLayout();await Task.Delay(45);
  AssertFit();CheckClick("Clean");CheckClick("Pause");CheckClick("ClearAll");
  if(testWidth==1024)Capture("Narrow");
 }
 check.Selected=false;ResetFilters();
 w.Width=savedWidth;w.Height=savedHeight;ApplyMode(5,false);Show("Apps");await Task.Delay(300);Capture("Apps");
 Get<TextBox>("GroupQuery").Text="Chrome";
 CheckClick("ClearGroup");B("ClearGroup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(Get<DataGrid>("Groups").Items.Count!=names.Length)throw new Exception("Clear groups");
 foreach(var name in new[]{"WindowGroups","SafeGroups","AllGroups"}){
  CheckClick(name);B(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var items=Get<DataGrid>("Groups").Items.Cast<AppTotal>().ToArray();
  var expected=rows.Where(r=>name=="AllGroups"||(name=="SafeGroups"?r.IsProtected:r.CanClose)).Select(r=>r.Name).Distinct().Count();
  if(items.Length!=expected||items.Any(item=>item.Target!=null&&!item.Target.CanClose))throw new Exception("Group filter "+name);
 }
 if(UniqueWindow(new[]{rows[0],rows[1]})!=null)throw new Exception("Ambiguous group");
 File.AppendAllText("checks.log","Largest app jump, open and protected group filters passed\n");
 var savedKeep=keep;
 keep=new System.Collections.Generic.HashSet<string>(rows.Where(r=>r.IsProtected).Select(r=>r.Name),StringComparer.OrdinalIgnoreCase);
 keep.Add("Offline sample");
 Show("Keep");await Task.Delay(250);Capture("Protected");
 var savedApps=Get<DataGrid>("ProtectedTable");
 if(savedApps.Items.Count!=4||savedApps.Items.Cast<AppTotal>().Single(a=>a.Name=="Offline sample").Count!=0)throw new Exception("Inactive saved protection");
 Get<TextBox>("KeepQuery").Text="obs studio.exe";
 if(savedApps.Items.Count!=1||((AppTotal)savedApps.Items[0]).Total!=amounts[6])throw new Exception("Protected view search");
 Get<TextBox>("KeepQuery").Text="no-match";
 if(!Get<StackPanel>("KeepEmpty").IsVisible)throw new Exception("Protected empty view");
 CheckClick("ClearKeep");B("ClearKeep").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CheckClick("GoProtect");
 B("GoProtect").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(page!="Tasks"||table.Items.Count!=rows.Count)throw new Exception("Return to find a process");
 FilterTrust("Protected");B("Filter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(trustFilter!="All apps"||!only||table.Items.Count==0||table.Items.Cast<Row>().Any(x=>!x.Eligible))throw new Exception("Contradictory filters");
 ResetFilters();keep=savedKeep;
 File.AppendAllText("checks.log","Protected list, search, offline apps, app search reset and compatible filters passed\n");
 Show("Tasks");await Task.Delay(250);Pick();await Task.Delay(250);Capture("Appearance");CloseModes();
 foreach(var item in rows)trust.Remove(item.TrustKey);
 rows.Clear();foreach(var item in oldRows)rows.Add(item);
 Row.Peak=100;SetSkin(oldSkin,false);Accent(oldColor,false);ApplyMode(oldMode,false);SetOrder(oldOrder);View();
 File.AppendAllText("checks.log","Free sidebar, table bounds, crowded toolbar and six Gaming mode restores passed\n");
}
static async Task CheckTutorial(){
 if(!touring||lesson!=0)throw new Exception("first launch");
 Action<string> click=id=>{CheckClick(id);B(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
 click("TourNext");click("TourBack");click("TourSkip");
 if(touring||!File.Exists(TourFile()))throw new Exception("skip failed");
 StartIfNew();if(touring)throw new Exception("repeated tour");
 int oldMode=chosen;double width=w.Width,height=w.Height;
 foreach(var m in new[]{5,0}){
  ApplyMode(m,false);w.Width=m==5?1120:960;w.Height=m==5?725:640;w.UpdateLayout();
  click("Tutorial");
  for(int i=0;i<lessons.Length;i++){
   await Task.Delay(50);w.UpdateLayout();
   var card=Get<Border>("TourCard");var layer=Get<Grid>("TourLayer");
   var box=new Rect(card.TranslatePoint(new Point(),layer),card.RenderSize);
   if(!touring||lesson!=i||previousRect.IsEmpty||box.IntersectsWith(previousRect)||box.Bottom>layer.ActualHeight||box.Right>layer.ActualWidth)throw new Exception("layout "+i+" "+box+" "+previousRect);
   if(automatic||locked)throw new Exception("unexpected action");
   if(m==5&&i==0){await Task.Delay(240);Capture("Tutorial");}
   if(m==5&&i==5){await Task.Delay(240);Capture("ProtectionTour");}
   click("TourNext");
  }
  if(touring||page!="Tasks"||Get<Grid>("GraphPanel").IsVisible||Get<Border>("AutoPanel").IsVisible)throw new Exception("restore");
 }
 ApplyMode(oldMode,false);w.Width=width;w.Height=height;w.UpdateLayout();
 Show("Apps");click("Tutorial");
 ((Button)Get<System.Windows.Controls.Primitives.UniformGrid>("TourSteps").Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(lesson!=1||!Get<Grid>("GraphPanel").IsVisible)throw new Exception("Tour step link");
 click("TourSkip");
 if(page!="Apps"||Get<Grid>("GraphPanel").IsVisible||touring)throw new Exception("Tour restore");
 Show("Tasks");await Task.Delay(240);
 File.AppendAllText("checks.log","Tour passed all "+lessons.Length+" steps, 1120x725 and 960x640, step links and Apps restore\n");
}
static void Capture(string name){
 if(table.IsVisible)File.AppendAllText("checks.log",name+" table "+table.ActualWidth+" widths "+String.Join(",",table.Columns.Select(col=>col.ActualWidth.ToString("0")))+"\n");
 CaptureView(name,(FrameworkElement)w.Content);
}
static void CaptureView(string name,FrameworkElement root){
 root.UpdateLayout();
 var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 bmp.Render(root);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
 using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png")))png.Save(f);
}
static System.Collections.Generic.IEnumerable<TextBlock> ReadPanel(DependencyObject parent){
 for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++){
  var child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
  if(child is TextBlock)yield return (TextBlock)child;
  else foreach(var item in ReadPanel(child))yield return item;
 }
}
static int testLookups;
static Func<string,Task<string>> testLookup;
static async Task TestDescriptionPanel(bool enabled,string expected,string name="FixtureApp",string state="Background",int pid=123456,bool refresh=false){
 if(!SaveSearchSetting(LookupPreference(),enabled))throw new Exception("Could not save fixture settings");
 var inspect=w.Dispatcher.InvokeAsync(async ()=>{
  var panel=Application.Current.Windows.Cast<Window>().Single(x=>x.Owner==w);
  try{
   for(int tries=0;tries<80;tries++){
    await Task.Delay(60);
    var message=ReadPanel(panel).FirstOrDefault(x=>x.Name=="ProcessSummary");
    if(message==null||!message.Text.Contains(expected))continue;
    if(name!="FixtureApp"){
     if(!ReadPanel(panel).Any(x=>x.Text.StartsWith("GOOGLE AI OVERVIEW   /   SAVED ")))continue;
     var contents=(StackPanel)((ScrollViewer)panel.Content).Content;
     var button=contents.Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<Button>()).Single(b=>b.Content.ToString()=="Refresh overview");
     if(!button.IsEnabled)continue;
     if(refresh){
      button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      await Task.Delay(100);
      if(!message.Text.Contains(expected)||!ReadPanel(panel).Any(x=>x.Text.Contains("saved review is unchanged")))throw new Exception("Refresh lost previous answer");
     }
    }
    return;
   }
   throw new Exception("Process summary missing "+expected);
  }finally{panel.Close();}
 });
 ExplainProcess(new Row{Name=name,ImagePath=@"C:\Tests\"+name+".exe",Id=pid,State=state,MB=42,Seen=DateTime.UtcNow});
 await inspect.Task.Unwrap();
}
static async Task TestRememberedOverview(){
 const string name="ShareX",path=@"C:\Tests\ShareX.exe",answer="Google AI Overview\nShareX is a Windows app for capturing screenshots.";
 if(!OverviewStore.Clear())throw new Exception("Fixture clear failed");
 int start=testLookups;
 testLookup=q=>Task.FromResult(q==name?answer:null);
 await TestDescriptionPanel(true,"capturing screenshots.",name,"Protected");
 if(testLookups!=start+1)throw new Exception("Known protected app was skipped");
 recentAnswers.Clear();
 testLookup=q=>Task.FromResult("Lookup unavailable.");
 await TestDescriptionPanel(true,"capturing screenshots.",name,"Background",123457);
 await TestDescriptionPanel(false,"capturing screenshots.",name,"Protected",123458);
 if(testLookups!=start+1)throw new Exception("Repeat online request made for saved program");
 await TestDescriptionPanel(true,"capturing screenshots.",name,"Protected",123459,true);
 if(testLookups!=start+2)throw new Exception("Refresh did not request a fresh overview");
 var now=DateTime.UtcNow;
 string id=OverviewStore.Key(name,path,name);
 if(OverviewStore.Key("sharex",path.ToUpperInvariant(),"sharex")!=id||
    OverviewStore.Find(OverviewStore.Key(name,@"C:\Other\ShareX.exe",name),name,now)!=null)throw new Exception("Incorrect app match");
 if(OverviewStore.Save(id,name,"Wikipedia\nShareX is a Windows app for capturing screenshots.",now)||
    OverviewStore.Save(id,name,"Google AI Overview\nShareX is a Windows app that",now)||
    OverviewStore.Save(id,name,"Google AI Overview\nAnotherApp is a Windows app for capturing screenshots.",now))throw new Exception("Invalid overview saved");
 var entry=OverviewStore.Find(id,name,now.AddYears(1));
 if(entry==null||entry.Answer!=answer||System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(OverviewStore.FileName)).Contains("ShareX"))throw new Exception("Saved overview missing or plaintext");
 if(!OverviewStore.Clear()||OverviewStore.Find(id,name,now)!=null)throw new Exception("Clear saved did not work");
 File.AppendAllText("checks.log","Google memory passed: known protected app, changed PID, offline reopen, failed refresh, identity separation, encryption, no expiration and clear\n");
}
static async Task TestOverviewButton(){
 const string path=@"C:\Tests\ShareX.exe";
 var inspect=w.Dispatcher.InvokeAsync(async ()=>{
  var panel=Application.Current.Windows.Cast<Window>().Single(x=>x.Owner==w);
  try{
   var contents=(StackPanel)((ScrollViewer)panel.Content).Content;
   var button=contents.Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<Button>()).Single(b=>b.Content.ToString()=="AI Overview");
   for(int n=0;n<50&&!button.IsEnabled;n++)await Task.Delay(100);
   if(!button.IsVisible||!button.IsEnabled)throw new Exception("Overview unavailable");
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   for(int n=0;n<200&&button.Content.ToString()=="Cancel lookup";n++)await Task.Delay(100);
   var result=ReadPanel(panel).Single(x=>x.Name=="ProcessSummary");
   var source=ReadPanel(panel).FirstOrDefault(x=>x.Text.StartsWith("GOOGLE AI OVERVIEW")||x.Text.StartsWith("POSSIBLE MATCH"));
   if(button.Content.ToString()=="Cancel lookup"||contents.Children.OfType<Microsoft.Web.WebView2.Wpf.WebView2>().Any())
    throw new Exception("Overview button did not finish or release the browser");
   if(source!=null&&source.Text.StartsWith("GOOGLE AI OVERVIEW")){
    var hit=OverviewStore.Find(OverviewStore.Key("ShareX",path,"ShareX"),"ShareX",DateTime.UtcNow);
    if(hit==null||ShortReply(hit.Answer,"")!=result.Text||button.Content.ToString()!="Refresh overview")throw new Exception("Google result not saved");
   }
   CaptureView("LiveOverview",(FrameworkElement)panel.Content);
   File.AppendAllText("checks.log","Live result via AI Overview button: "+(source==null?"unavailable":source.Text)+"\n");
  }finally{panel.Close();}
 });
 ExplainProcess(new Row{Name="ShareX",ImagePath=path,Id=123456,State="Protected",MB=25,Seen=DateTime.UtcNow});
 await inspect.Task.Unwrap();
}
static async Task TestDescriptions(){
 foreach(var app in new[]{"OBS Studio","Microsoft Edge WebView2 Runtime","Google Chrome (64-bit)","RzSDKService","RzDeviceManagerEx","RzDiagnosticService","RzAppManager","SignalRgbService","GameManagerService3","Sucrose.Live.CefSharp","CefSharp.BrowserSubprocess","DiscordSystemHelper","MpDefenderCoreService","ArmouryCrate.Service"}){
  var check=Identify(app,app,null,null);
  if(check.Uncertain||check.Text==UnknownProcess)throw new Exception("Missed name "+app);
 }
 if(Identify("x1","Google Chrome (64-bit)",null,null).Uncertain||!Identify("x1","Google Chrome Cleaner",null,null).Uncertain)throw new Exception("Product alias specificity");
 var guess=Identify("DiscordUpdater",null,null,null);
 if(!guess.Uncertain||!guess.Text.Contains("Discord")||!guess.Text.Contains("updates"))throw new Exception("Helper family");
 if(UnknownSummary("Protected",false).IndexOf("protected")<0)throw new Exception("Unknown app");
 string answer="FixtureApp.exe is a Windows application by Example Inc. that captures game clips.";
 if(OverviewText("FixtureApp",answer)!="Google AI Overview\n"+answer)throw new Exception("Publisher abbreviation");
 if(OverviewText("ShareX","ShareX is [Highlight start] a Windows screenshot utility [Highlight end] .\u2060 Other text")!="Google AI Overview\nShareX is a Windows screenshot utility.")throw new Exception("Google highlight annotation");
 if(OverviewText("FixtureApp","FixtureApp is a Windows helper that [Highlight end] .")!=null)throw new Exception("Incomplete highlighted answer");
 if(OverviewText("FixtureApp","Fixture App is a Windows application for editing audio.")==null||OverviewText("App","FixtureApp is a Windows application for editing audio.")!=null)throw new Exception("Spaced product name");
 if(UsableAnswer("Provider\n ")||UsableAnswer("Provider\nThis program is a tool that")||UsableAnswer("Provider\n   ...")||UsableAnswer("Provider\nNo description..."))throw new Exception("Fragment displayed");
 const string wiki="{\"type\":\"standard\",\"title\":\"FixtureApp (software)\",\"extract\":\"FixtureApp is a Windows application by Example Inc. that captures game clips. A partial sentence that\"}";
 var good=AppLookup.Match("FixtureApp",wiki,true);
 if(!UsableAnswer(good)||!good.EndsWith("clips."))throw new Exception("Wiki fragment");
 if(AppLookup.Match("FixtureApp",wiki.Replace("that captures game clips. A partial sentence that","that"),true)!=null)throw new Exception("Bad source accepted");
 var token=System.Threading.CancellationToken.None;
 foreach(string bad in new[]{"not json","",null,"{broken","{}",new string('x',132000)}){
  string response=await AppLookup.TryProviders("FixtureApp",(second,ct)=>Task.FromResult(second?wiki:bad),token);
  if(response!=good)throw new Exception("Source failure blocked fallback");
 }
 if(await AppLookup.TryProviders("FixtureApp",(second,ct)=>{if(!second)throw new TimeoutException();return Task.FromResult(wiki);},token)!=good)throw new Exception("Unavailable first provider");
 if(await RaceAnswers(ct=>Task.FromResult(good),ct=>{throw new Exception("Unavailable");},token,2000)!=good)throw new Exception("Catalog result lost");
 if(await RaceAnswers(ct=>{throw new Exception();},ct=>Task.FromResult(good),token,2000)!=good)throw new Exception("Fallback result lost");
 string preferred="Google AI Overview\n"+answer;
 if(await RaceAnswers(ct=>Task.FromResult(good),async ct=>{await Task.Delay(75,ct);return preferred;},token,2000)!=preferred)throw new Exception("Fast catalog replaced Google");
 Func<System.Threading.CancellationToken,Task<string>> stalled=async ct=>{await Task.Delay(4000,ct);return good;};
 if(await RaceAnswers(ct=>Task.FromResult(good),stalled,token,50)!=good)throw new Exception("Timeout lost catalog result");
 if(UsableAnswer(await RaceAnswers(stalled,stalled,token,30)))throw new Exception("Deadline");
 using(var stop=new System.Threading.CancellationTokenSource()){
  var running=RaceAnswers(stalled,stalled,stop.Token,4000);
  stop.Cancel();
  try{await running;throw new Exception("Cancellation ignored");}catch(OperationCanceledException){}
 }
 RememberAnswer("FixtureApp",good);RememberAnswer("FixtureApp","Lookup unavailable.");
 if(RecallAnswer("fixtureapp")!=good)throw new Exception("Lost cached answer");
 recentAnswers["FixtureApp"].Time=DateTime.UtcNow.AddMinutes(-20);
 if(RecallAnswer("fixtureapp")!=null)throw new Exception("Expired result");
 for(int slot=0;slot<32;slot++)RememberAnswer("sample"+slot,good);
 if(recentAnswers.Count!=24)throw new Exception("Cache size");
 recentAnswers.Clear();
 RememberAnswer("FixtureApp",good);
 testLookup=q=>Task.FromResult(good);
 int calls=testLookups;
 await TestDescriptionPanel(false,"no visible app window");
 if(testLookups!=calls)throw new Exception("Lookup without permission");
 await TestDescriptionPanel(true,"captures game clips.");
 if(testLookups!=calls+1)throw new Exception("Automatic lookup not triggered");
 await TestRememberedOverview();
 testLookup=null;
 if(!SaveSearchSetting(LookupPreference(),false))throw new Exception("Restore search default");
 recentAnswers.Clear();
 File.AppendAllText("checks.log","Opt-in lookup and offline fallback both displayed in the app dialog\n");
 File.AppendAllText("checks.log","Descriptions passed: product aliases, helper context, full sentences, alternate providers, timeout, cancellation and recent results\n");
}
static void ExerciseDialog(string title,Action run,Action<Window> verify){
 Exception failure=null;bool seen=false;
 w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
  var dlg=Application.Current.Windows.Cast<Window>().FirstOrDefault(x=>x.Owner==w&&x.Title==title);
  try{
   if(dlg==null)throw new Exception("Missing dialog "+title);
   seen=true;dlg.UpdateLayout();verify(dlg);
  }catch(Exception ex){failure=ex;}
  finally{if(dlg!=null&&dlg.IsVisible)dlg.Close();}
 }));
 run();
 if(failure!=null)throw failure;
 if(!seen)throw new Exception("Dialog not shown: "+title);
}
static async Task TestProcessActions(){
 var original=rows.ToArray();rows.Clear();
 var window=new Row{Id=56789,Start=10,ImagePath=@"C:\Example\Browser.exe",Name="Browser",MB=245,State="Window open",UserApp=true,HasWindow=true,AppProcess=true};
 var renderer=new Row{Id=56790,Start=12,ImagePath=window.ImagePath,Name=window.Name,MB=193,State="App open",UserApp=true,AppProcess=true};
 var shell=new Row{Id=56791,Start=13,ImagePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),Name="explorer",MB=170,State="Window open",HasWindow=true};
 var svc=new Row{Id=56792,Start=14,Name="System",State="Reserved",MB=87};
 rows.Add(window);rows.Add(renderer);rows.Add(shell);rows.Add(svc);View();
 table.SelectedItem=renderer;w.UpdateLayout();CheckClick("CloseSelected");CheckClick("LimitSelected");
 if(CloseTarget(renderer)!=window||renderer.CloseVisible!=Visibility.Visible||LimitTarget(renderer)!=renderer)throw new Exception("Helper targets");
 Capture("ProcessActions");
 table.SelectedItem=shell;w.UpdateLayout();
 if(B("LimitSelected").IsEnabled||!shell.ExplorerShell||LimitTarget(shell)!=null||CanEndTask(shell)||(string)B("CloseSelected").Content!="Close folder…")throw new Exception("Explorer guard");
 table.SelectedItem=svc;
 if(B("LimitSelected").IsEnabled||B("CloseSelected").IsEnabled||CanEndTask(svc))throw new Exception("Reserved guard");
 rows.Clear();View();
 using(var child=System.Diagnostics.Process.Start(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,"--test-leaf")){
  await Task.Delay(320);
  var p=(await Task.Run(()=>Scan())).Single(x=>x.Id==child.Id);
  rows.Add(p);View();table.SelectedItem=p;w.UpdateLayout();
  if(!p.PersonalProcess||p.HasWindow||LimitTarget(p)!=p||!CanEndTask(p))throw new Exception("Background identity "+p.State);
  CheckClick("LimitSelected");CheckClick("CloseSelected");
  var family=new AppFamily(CloseMember.Open(p.Id));
  var cap=ApplyNewLimit(p,family,family.Members.ToArray(),256);
  if(JobLimits.Read(cap.Job)!=256||!cap.Release())throw new Exception("No headless limit");
  var state=p.State;
  keep.Add(p.Name);p.State="Protected";
  try{
   var approved=new AppFamily(CloseMember.Open(p.Id));
   if(IsLimitRoot(p,approved.Members[0])||CanEndTask(p))throw new Exception("Missing protected gate");
   ExerciseDialog("Limit RAM",()=>LimitDialog(p,approved,null),dlg=>{
    var permit=(CheckBox)dlg.FindName("ProtectedConsent");
    var apply=(Button)dlg.FindName("Apply");
    if(!permit.IsVisible||apply.IsEnabled)throw new Exception("Protected consent missing");
    permit.IsChecked=true;permit.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    ((Slider)dlg.FindName("Cap")).Value=384;
    if(!apply.IsEnabled)throw new Exception("No explicit protected override");
    CaptureView("ProtectedLimit",(FrameworkElement)dlg.Content);
    apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   });
   var safety=CapFor(p);
   if(safety==null)throw new Exception("Protected test limit missing");
   SweepLimits(false);
   if(JobLimits.Read(safety.Job)!=384||!safety.Release()||!keep.Contains(p.Name))throw new Exception("Protected consent or cleanup changed");
  }finally{keep.Remove(p.Name);p.State=state;}
  p.Start++;
  if(EndReviewedTask(p,m=>true)||child.HasExited)throw new Exception("Stale PID end");
  p.Start--;
  if(EndReviewedTask(p,m=>false)||child.HasExited)throw new Exception("End cancel");
  if(!EndReviewedTask(p,m=>true)||!child.WaitForExit(1500))throw new Exception("Failed to end verified test child");
 }
 rows.Clear();foreach(var r in original)rows.Add(r);View();
 File.AppendAllText("checks.log","Helper action routing, Explorer safeguards, real background cap, protected consent, stale PID and confirmed background exit passed\n");
}
static void TestSmartScan(){
 Action<string> click=name=>B(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 var prev=rows.ToList();rows.Clear();
 var tiny=new Row{Name="Mini",MB=14.999,State="Background",Id=800};
 var edge=new Row{Name="Browser",MB=15,State="Window open",Id=801};
 rows.Add(tiny);rows.Add(edge);
 rows.Add(new Row{Name="Shield",MB=41,State="Protected",Id=802});
 rows.Add(new Row{Name="OS",MB=62,State="Reserved",Id=803});
 rows.Add(new Row{Name="Worker",MB=115,State="App open",Id=804});
 for(int i=0;i<14;i++)rows.Add(new Row{Name="Idle "+(i+1),Id=900+i,State="Background",MB=15+i,Seen=DateTime.UtcNow,QuietSince=DateTime.UtcNow.AddMinutes(-1),Streak=20,Stable=30});
 if(Row.ScanMinimum!=15||limit.Value!=85||dense)throw new Exception("Scan defaults");
 Get<TextBox>("Search").Text="Mini";ApplySearch();FilterTrust("Protected");
 click("SmartScan");w.UpdateLayout();CheckClick("Settings");CheckClick("SmartScan");
 if(!scanActive||table.Items.Count!=18||table.Items.Contains(tiny)||!table.Items.Contains(edge)||table.Items.Cast<Row>().Count(x=>x.Suggested)!=14)throw new Exception("Scan omitted a process or ignored the minimum");
 Capture("SmartScan");
 click("ScanAI");
 if(table.Items.Count!=14||table.Items.Cast<Row>().Any(r=>!r.Eligible))throw new Exception("Suggestions unsafe");
 click("ScanAI");
 ExerciseDialog("Review cleanup",()=>click("Smart"),dlg=>{
  var panel=(StackPanel)dlg.FindName("ReviewRows");
  if(panel.Children.Count!=14)throw new Exception("Incomplete review");
  var all=(Button)dlg.FindName("ToggleAll");
  all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(((Button)dlg.FindName("TrimChosen")).IsEnabled)throw new Exception("Empty review allowed");
  all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  ((CheckBox)panel.Children[0]).IsChecked=false;
  if(!((Button)dlg.FindName("TrimChosen")).Content.ToString().Contains("13"))throw new Exception("Review deselection");
  CaptureView("Review",(FrameworkElement)dlg.Content);
 });
 if(reviewing||locked)throw new Exception("Review did not unlock");
 ExerciseDialog("Ramwell settings",()=>click("Settings"),dlg=>{
  var field=(TextBox)dlg.FindName("MinimumInput");
  var save=(Button)dlg.FindName("Save");
  CaptureView("Settings",(FrameworkElement)dlg.Content);
  foreach(string bad in new[]{"","-2","513","1.5","NaN"}){
   field.Text=bad;if(save.IsEnabled)throw new Exception("Invalid minimum accepted");
  }
  ((Button)dlg.FindName("Preset0")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(field.Text!="0"||!save.IsEnabled)throw new Exception("All sizes preset");
  ((Slider)dlg.FindName("MinimumSlider")).Value=16;
  if(field.Text!="16")throw new Exception("Slider input");
  field.Text="41";
  if(((Slider)dlg.FindName("MinimumSlider")).Value!=41)throw new Exception("Manual input");
  ((CheckBox)dlg.FindName("Compact")).IsChecked=true;
  ((Slider)dlg.FindName("Trigger")).Value=90;
  save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 });
 if(Row.ScanMinimum!=41||table.Items.Count!=3||!dense||limit.Value!=90||automatic||B("Smart").IsEnabled)throw new Exception("Changes did not apply");
 Row.ScanMinimum=0;limit.Value=75;LoadScanSettings();
 if(Row.ScanMinimum!=41||limit.Value!=90||!ReadSearchSetting(DensityPath()))throw new Exception("Settings did not persist");
 ExerciseDialog("Ramwell settings",()=>click("Settings"),dlg=>{
  ((Button)dlg.FindName("Defaults")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 });
 if(Row.ScanMinimum!=41||!dense||limit.Value!=90)throw new Exception("Cancel lost settings");
 ExerciseDialog("Ramwell settings",()=>click("Settings"),dlg=>{
  ((Button)dlg.FindName("Defaults")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  ((Button)dlg.FindName("Save")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 });
 if(Row.ScanMinimum!=15||table.Items.Count!=18||dense||limit.Value!=85)throw new Exception("Reset defaults");
 tiny.Update(new Row{MB=15,State="Background"});View();
 if(table.Items.Count!=19)throw new Exception("Threshold crossing");
 click("SmartScan");if(scanActive||table.Items.Count!=19)throw new Exception("Exit scan");
 File.WriteAllLines(ScanPath(),new[]{"-12","101"});LoadScanSettings();
 if(Row.ScanMinimum!=15||limit.Value!=85)throw new Exception("Invalid settings fallback");
 File.Delete(ScanPath());
 rows.Clear();foreach(var r in prev)rows.Add(r);ResetFilters();Note("");
 File.AppendAllText("checks.log","Scan boundary, all statuses, live size changes, 14-item cleanup review, Settings, save, cancel and reset passed\n");
}
static void Exercise(){
 busy=true;
 file=Path.GetFullPath("mock-protected.txt");
 trustFile=Path.GetFullPath("mock-labels.txt");
 keep.Clear();trust.Clear();
 w.ShowInTaskbar=false;w.Opacity=0;w.ShowActivated=false;w.Loaded+=async(s,e)=>{try{
SetSkin(0,false);Accent("62E6C2",false);await CheckTutorial();TestSmartScan();await TestProcessActions();await TestDescriptions();var r=new Row{Name="Preview",ImagePath=@"C:\Tests\Preview.exe",Id=54321,State="Background",MB=100,Delta=2};
rows.Add(r);
View();table.SelectedItem=r;w.UpdateLayout();CheckClick("AskApp");
var proc=System.Diagnostics.Process.GetCurrentProcess();
proc.Refresh();long baseline=proc.WorkingSet64,high=baseline,basePrivate=proc.PrivateMemorySize64,highPrivate=basePrivate;
string prefTest=System.IO.Path.Combine(Environment.CurrentDirectory,"search-setting-test.txt");
if(ReadSearchSetting(prefTest)||!SaveSearchSetting(prefTest,true)||!ReadSearchSetting(prefTest)||!SaveSearchSetting(prefTest,false)||ReadSearchSetting(prefTest))throw new Exception("Search preference persistence");
if(!DescribeLocal("RzEngineMon",null).Contains("Razer App Engine")||OfferGoogle(DescribeLocal("RzEngineMon.exe",null),"RzEngineMon"))throw new Exception("Razer lookup");
if(!InlineAnswer("Wikipedia · ShareX\nScreen capture software.").StartsWith("Screen capture software.")||!InlineAnswer(null).Contains("No reliable match"))throw new Exception("Plain English answer");
if(!OfferGoogle(DescribeLocal("MysteryProcess",null),"MysteryProcess")||OfferGoogle(ExplainName("Medal"),"Medal")||OfferGoogle(UnknownProcess,AppLookup.Query(@"C:\Private\App.exe"))||OfferGoogle(UnknownProcess,"private@example.org")||!GoogleUrl("Foo Bar").Contains("Foo%20Bar"))throw new Exception("Google fallback");
if(!DescribeLocal("Medal",null).Contains("gameplay")||!DescribeLocal("MedalEncoder",null).Contains("video helper"))throw new Exception("Medal");
if(AppLookup.Query(@"C:\Private\Medal.exe")!=null||AppLookup.Query("MedalEncoder")!="Medal")throw new Exception("lookup privacy");
string catalogSample="{\"Packages\":[{\"Latest\":{\"Name\":\"ShareX\",\"Description\":\"Screen capture\"}}]}";
if(!AppLookup.Match("sharex",catalogSample,false).Contains("Screen capture")||AppLookup.Match("Share",catalogSample,false)!=null)throw new Exception("catalog match");
if(AppLookup.Match("Medal","{\"type\":\"standard\",\"title\":\"Medal\",\"extract\":\"A small metal disc\"}",true)!=null)throw new Exception("unrelated article");
if(!DescribeLocal("Memory Compression",null).Contains("compressed")||!DescribeLocal("MysteryProcess",null).Contains("couldn't identify"))throw new Exception("local descriptions");
if(!DescribeLocal("SampleMusicPlayer",null).Contains("plays audio")||!DescribeLocal("SampleBrowser",null).Contains("web pages"))throw new Exception("classification");
var candidate=Identify("CaptureHost","Medal","Recorder helper","Sample Company");
if(candidate.Uncertain||!candidate.Text.Contains("gameplay")||!IdentityDetails(candidate).Contains("Sample Company"))throw new Exception("Product info match");
var unclear=Identify("X42","Example Tools","Library component","Sample Ltd.");
if(AlternateProduct(unclear,"X42")!="Example Tools"||!unclear.Uncertain||!unclear.Text.Contains("Example Tools")||ShortReply(null,unclear.Text)!=unclear.Text)throw new Exception("File context lost");
if(!Identify("GameUpdateService",null,null,null).Uncertain||!DescribeLocal("EpicWebHelper.EXE",null).Contains("Epic Games"))throw new Exception("Helper or alias");
if(AppLookup.Query("private@company.test")!=null||AppLookup.Query("https://local.invalid")!=null)throw new Exception("unsafe query");
if(UsableAnswer(await SafeResult(Task.Run<string>(()=>{return Int32.Parse("broken").ToString();}))))throw new Exception("Provider failure");
if(AppLookup.Match("ShareX",catalogSample.Replace("Screen capture","An application that"),false)!=null)throw new Exception("Fragment accepted");
if(!AppLookup.Match("ShareX",catalogSample.Replace("ShareX","ShareX (x64)"),false).Contains("Screen capture"))throw new Exception("Architecture variant");
var dup="{\"Packages\":[{\"Latest\":{\"Name\":\"ShareX\",\"Description\":\"A\"}},{\"Latest\":{\"Name\":\"ShareX\",\"Description\":\"B\"}}]}";
if(AppLookup.Match("ShareX",dup,false)!=null)throw new Exception("Ambiguous result");
if(!NameOrId("Test",52,"pid:52")||NameOrId("Test",520,"pid:52")||NormalizeSearch("C:/Apps/Medal.exe")!="Medal")throw new Exception("PID/path match");
if(ServiceNames(0,0)!="")throw new Exception("Invalid service target");
File.AppendAllText("checks.log","Helper, product, unknown, ambiguous and private lookup tests passed\n");
var example=new Row{Name="chrome",ImagePath=@"C:\app\chrome.exe",Id=43211,State="Window open",Start=1,HasWindow=true,UserApp=true};
bool optional;
CloseAdvice(example,out optional);if(!optional)throw new Exception("browser");
example.State="Protected";CloseAdvice(example,out optional);if(optional)throw new Exception("protected");
example.State="Window open";example.Name="MysteryProcess";CloseAdvice(example,out optional);if(optional)throw new Exception("unknown");
example.Name="svchost";CloseAdvice(example,out optional);if(optional)throw new Exception("system");
example.Name="chrome";example.HasWindow=false;CloseAdvice(example,out optional);if(optional)throw new Exception("helper");
string partialText="TextInputHost.exe (often labeled Microsoft Text Input Application in Task Manager) is a legitimate Windows system process that";
if(OverviewText("TextInputHost",partialText)!=null||OverviewText("TextInputHost",partialText+"...")!=null||OverviewText("TextInputHost",partialText+"…")!=null)throw new Exception("Accepted unfinished overview");
if(OverviewText("TextInputHost",partialText+"\nshows the touch keyboard. Another fragment")!="Google AI Overview\n"+partialText+" shows the touch keyboard.")throw new Exception("Lost complete sentence");
if(!DescribeLocal("TextInputHost",null).Contains("touch keyboard"))throw new Exception("Offline input host");
if(OverviewText("App","OtherApp is a Windows application for drawing.")!=null||OverviewText("App","App is a Windows service. Click here to download software.")!=null)throw new Exception("Overview mismatch");
if(Environment.GetEnvironmentVariable("RAMWELL_TEST_GOOGLE")!=null){
 var sample=new Window{Owner=w,Width=510,Height=100,ShowInTaskbar=false};
 var area=new StackPanel();sample.Content=area;
 sample.Show();
 try{
  var fixture=await GoogleOverview(sample,area,"FixtureApp",System.Threading.CancellationToken.None);
  if(fixture==null||!fixture.Contains("creating music")||area.Children.Count!=0)throw new Exception("Overview reading or disposal failed");
  var menu=await GoogleOverview(sample,area,"FixtureMenu",System.Threading.CancellationToken.None);
  if(menu!="Google AI Overview\nFixtureMenu is a Windows program for capturing screenshots."||area.Children.Count!=0)throw new Exception("Plain intro lost to list");
  using(var outside=new System.Threading.CancellationTokenSource(2600)){
   if(await GoogleOverview(sample,area,"FixtureOutside",outside.Token)!=null||area.Children.Count!=0)throw new Exception("Ordinary result labelled as overview");
  }
  File.AppendAllText("checks.log","Google priority, plain div before bullet list, fallback and search result isolation passed\n");
  using(var canceled=new System.Threading.CancellationTokenSource()){
   canceled.Cancel();
   if(await GoogleOverview(sample,area,"FixtureApp",canceled.Token)!=null)throw new Exception("Canceled result");
  }
  using(var running=new System.Threading.CancellationTokenSource()){
   var partial=GoogleOverview(sample,area,"FixtureApp",running.Token);
   running.CancelAfter(80);
   if(await partial!=null||area.Children.Count!=0)throw new Exception("Browser survived cancellation");
  }
  File.AppendAllText("checks.log","Delayed overview and cancellation checks passed\n");
 }finally{sample.Close();}
 if(Environment.GetEnvironmentVariable("RAMWELL_TEST_GOOGLE")=="1")await TestOverviewButton();
}
var inspectTask=w.Dispatcher.InvokeAsync(async ()=>{
 await Task.Delay(400);
 var info=Application.Current.Windows.Cast<Window>().Single(x=>x.Owner==w);
 try{CaptureView("OverviewDialog",(FrameworkElement)info.Content);}finally{info.Close();}
});
ExplainProcess(new Row{Name="MedalEncoder",State="Background",Id=15800,MB=91.3,Seen=DateTime.UtcNow,QuietSince=DateTime.UtcNow});
await inspectTask.Task.Unwrap();
for(int run=0;run<10;run++){
 r.ImagePath=typeof(Program).Assembly.Location;
 bool popupSeen=false;
 var closeAbout=w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
  var popup=Application.Current.Windows.Cast<Window>().Single(x=>x.Owner==w);
  popupSeen=popup.Title=="About this process";
  proc.Refresh();high=Math.Max(high,proc.WorkingSet64);highPrivate=Math.Max(highPrivate,proc.PrivateMemorySize64);
  popup.Close();
 }));
 B("AskApp").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await closeAbout.Task;
 if(!popupSeen)throw new Exception("process popup");
}
table.SelectedItem=null;
string measurements=String.Format("Offline checks passed, 10 dialog opens. Sampled working set baseline {0:F1} MB, peak {1:F1} MB, increase {2:F1} MB. Private increase {3:F1} MB",baseline/1e6,high/1e6,(high-baseline)/1e6,(highPrivate-basePrivate)/1e6);
if(high-baseline>100000000||highPrivate-basePrivate>100000000)throw new Exception(measurements);
rows.Add(new Row{Name="ProtectedApp",Id=43210,State="Protected",MB=12,Delta=-1});
rows.Add(new Row{Name="Open",Id=32100,State="Window open",MB=45});
View();
if(string.IsNullOrEmpty(r.ImagePath))throw new Exception("missing path");
TrustMenu(B("TrustFilter"),null);
var choices=Get<StackPanel>("TrustChoices").Children;
if(((Button)choices[2]).IsEnabled||((Button)choices[3]).IsEnabled||!((Button)choices[4]).IsEnabled)throw new Exception("empty choices enabled");
Get<System.Windows.Controls.Primitives.Popup>("TrustPopup").IsOpen=false;
FilterTrust("Trusted");
if(Get<StackPanel>("EmptyPanel").Visibility!=Visibility.Visible)throw new Exception("empty");
B("ResetFilters").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
if(table.Items.Count!=rows.Count)throw new Exception("reset failed");
File.AppendAllText("checks.log",measurements+"\nFirst launch, skip, replay, back, finish and tour positioning passed. Empty filters disabled and reset passed\n");
int i=2;
foreach(string label in new[]{"Trusted","Not trusted","Unrated"}){
TrustMenu(B("TrustFilter"),r);
((Button)Get<StackPanel>("TrustChoices").Children[i++]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
trust.Clear();LoadTrust();FilterTrust(label);
if(r.Trust!=label||!table.Items.Contains(r)||table.Items.Cast<Row>().Any(t=>t.Trust!=label))throw new Exception("failed "+label);
File.AppendAllText("checks.log",label+" passed "+table.Items.Count+"\n");
}
FilterTrust("All apps");
foreach(var option in new[]{"Protected","Not protected"}){
 TrustMenu(B("TrustFilter"),null);
 var btn=choices.OfType<Button>().Single(b=>b.Content.ToString().StartsWith(option+" "));
 var expected=rows.Where(x=>(x.State=="Protected")==(option=="Protected")).ToList();
 if(!btn.IsEnabled||!btn.Content.ToString().Contains("   "+expected.Count))throw new Exception("count "+option);
 btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(table.Items.Count!=expected.Count||table.Items.Cast<Row>().Except(expected).Any())throw new Exception(option);
 Get<TextBox>("Search").Text=expected.First().Name;ApplySearch();
 if(!table.Items.Contains(expected.First())||table.Items.Cast<Row>().Except(expected).Any())throw new Exception("search");
 File.AppendAllText("checks.log",option+" passed "+expected.Count+" with search\n");
 ResetFilters();
}
for(int j=0;j<fields.Length;j++){
 SetOrder(j);
 var prop=typeof(Row).GetProperty(fields[j]);
 var items=table.Items.Cast<Row>().ToList();
 for(int k=1;k<items.Count;k++){
 int cmp=System.Collections.Comparer.Default.Compare(prop.GetValue(items[k-1],null),prop.GetValue(items[k],null));
 if((Desc(j)?cmp:-cmp)<0)throw new Exception(labels[j]);
 }
}
File.AppendAllText("checks.log",fields.Length+" sort orders passed\n");
SetOrder(12);
r.Selected=true;
await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
if(table.Items[0]!=r||Picked().Count()!=1)throw new Exception("picked sort");
var search=Get<TextBox>("Search");
search.Text=@"""C:\Tools\Open.exe""";ApplySearch();
if(table.Items.Count!=1||B("ClearSearch").Visibility!=Visibility.Visible)throw new Exception("path search");
CheckClick("ClearAll");CheckClick("ClearSearch");B("ClearSearch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
if(search.Text!=""||table.Items.Count!=3)throw new Exception("clear search");
bool wasDense=dense;CheckClick("Density");ToggleRows();
if(table.RowHeight!=(wasDense?49:38)||ReadSearchSetting(DensityPath())==wasDense)throw new Exception("compact mode");
ToggleRows();
File.AppendAllText("checks.log","Path search, clear and saved row density passed\n");
foreach(char ch in "OPEN.exe")search.AppendText(ch.ToString());
if(search.Text!="OPEN.exe"||!searchDelay.IsEnabled)throw new Exception("typing");
await Task.Delay(240);
if(searchDelay.IsEnabled)throw new Exception("search timer");
if(Picked().Any()||table.Items.Count!=1||B("Clean").Visibility==Visibility.Visible)throw new Exception("hidden pick");
search.Text="54321";ApplySearch();
if(!Picked().Any()||table.Items.Count!=1)throw new Exception("pid");
search.Clear();
var fullSize=w.Width;
w.Width=960;
FilterTrust("Not protected");w.UpdateLayout();CheckClick("ClearAll");CheckClick("Clean");
B("ClearAll").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(trustFilter!="All apps")throw new Exception("Reset all");
w.Width=fullSize;w.UpdateLayout();
FilterTrust("Protected");
if(Picked().Any())throw new Exception("hidden by protection");
ResetFilters();
B("Pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
if(B("Clean").IsEnabled||B("Smart").IsEnabled||B("Auto").IsEnabled)throw new Exception("pause");
B("Pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
if(!B("Clean").IsEnabled)throw new Exception("resume");
r.Approved=true;
Protect(r.Name);
if(r.Selected||r.Approved||r.State!="Protected"||!File.ReadAllLines(file).Contains(r.Name))throw new Exception("protect");
Protect(r.Name);
if(File.ReadAllLines(file).Contains(r.Name))throw new Exception("unprotect");
File.AppendAllText("checks.log","Live picked sort, hidden selections, search, pause, resume and protection passed\n");
var extra=new Row{Name="OpenHelper",Id=78012,State="Reserved",MB=14};
var twin=new Row{Name="OPEN",Id=78013,State="Reserved",MB=23};
rows.Add(extra);rows.Add(twin);
double wide=w.Width,tall=w.Height;
 w.Width=960;w.Height=640;w.UpdateLayout();
 CheckClick("SmartScan");CheckClick("Settings");CheckClick("ExpandGraph");CheckClick("UpdatesButton");CheckClick("Specs");CheckClick("Apps");CheckClick("Density");
 w.Width=wide;w.Height=tall;w.UpdateLayout();
 CheckClick("Apps");Show("Apps");w.UpdateLayout();
var totals=Get<DataGrid>("Groups");var matching=totals.Items.Cast<AppTotal>().Single(x=>x.Name.Equals("Open",StringComparison.OrdinalIgnoreCase));
if(matching.Count!=2||Math.Abs(matching.Total-68)>.01)throw new Exception("wrong totals");
Get<TextBox>("GroupQuery").Text="helper";
if(totals.Items.Count!=1)throw new Exception("group search");
Get<TextBox>("GroupQuery").Text="pid:78013";
if(totals.Items.Count!=1||((AppTotal)totals.Items[0]).Count!=2)throw new Exception("Group PID");
Get<TextBox>("GroupQuery").Clear();
await Task.Delay(280);Capture("Apps");
ShowAppRows("Open");
if(table.Items.Count!=2)throw new Exception("exact group");
ResetFilters();rows.Remove(extra);rows.Remove(twin);View();
Row.Peak=100;foreach(var item in rows)item.Update(item);
await Task.Delay(260);
File.AppendAllText("checks.log","App totals, app search and exact drill-down passed\n");
int saved=chosen;
foreach(int mode in Enumerable.Range(0,6)){
 ApplyMode(mode,false);Game(true);Game(false);
 if(gaming||chosen!=mode||B("Picker").IsEnabled==false)throw new Exception("Game mode restore "+mode);
 CheckClick("UpdatesButton");CheckClick("Specs");CheckClick("Gaming");CheckClick("ExpandGraph");CheckClick("Session");
}
ApplyMode(saved,false);CheckClick("ExpandGraph");
 paletteFile=Path.GetFullPath("test-accent.txt");
 int original=skin;
 ApplyMode(5,false);Meter();
 history.Clear();for(int t=0;t<61;t++)history.Enqueue(.3+.01*Math.Sin(t*.25)+.002*Math.Cos(t*.95));
 Note("");DrawUsage();await PreviewFree();
 Show("Insights");await Task.Delay(270);w.UpdateLayout();CheckClick("RefreshAdvice");
 Capture("Advisor");B("RefreshAdvice").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 Show("Tasks");await Task.Delay(240);

 var lastLabel=Get<TextBlock>("WindowSize");if(lastLabel.TranslatePoint(new Point(0,lastLabel.ActualHeight),Get<Grid>("Hero")).Y>Get<Grid>("Hero").Height)throw new Exception("Clipped graph label");

 CheckClick("Picker");Pick();w.UpdateLayout();
 var themeOptions=Get<System.Windows.Controls.Primitives.UniformGrid>("ThemeGrid");
 if(themeOptions.Children.Count!=skins.Length)throw new Exception("theme count");
 ((Button)themeOptions.Children[skins.Length-1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 LoadTheme();if(skin!=skins.Length-1)throw new Exception("theme save");
 SetSkin(original,false);File.AppendAllText("checks.log",skins.Length+" themes verified\n");
 ApplyMode(saved,false);CheckClick("Gaming");B("Gaming").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(chosen!=5||!gaming)throw new Exception("Game on");
 CheckClick("Gaming");B("Gaming").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(chosen!=saved||gaming)throw new Exception("Game off");
 Meter();
 var closeSessionOp=w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{foreach(Window win in Application.Current.Windows.Cast<Window>().ToList())if(win.Owner==w&&win.Title.Contains("Session"))win.Close();}));
 OpenSession();await closeSessionOp.Task;if(redraw!=null||sessionData.Count==0)throw new Exception("Session");
 File.AppendAllText("checks.log","Session, game and scene restore passed\n");
File.AppendAllText("checks.log","Expand mouse targeting passed in all six modes\n");
B("ExpandGraph").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
w.UpdateLayout();
if(!Get<Grid>("GraphPanel").IsVisible||Get<DockPanel>("Dashboard").IsEnabled)throw new Exception("expand");
history.Clear();
for(int a=0;a<61;a++)history.Enqueue(.22+.012*Math.Sin(a*.22));
foreach(var m in metrics)foreach(var kind in styles){
 CheckClick("Graph"+m);CheckClick("Graph"+kind);CheckClick("ExitGraph");
 B("Graph"+m).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 B("Graph"+kind).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(series==null||series.Length!=61||style!=kind||metric!=m||chartPoints.Any(pt=>double.IsNaN(pt.Y)))throw new Exception("chart switch");
 double expectedStart=m=="Free"?.22*physical/1073741824d:m=="Percent"?78:.78*physical/1073741824d;
 if(!miniValues.SequenceEqual(series)||Math.Abs(series[0]-expectedStart)>.001)throw new Exception("Overview metric mismatch");
 InspectMini(0);if(!Get<TextBlock>("GraphRange").Text.Contains(ValueText(expectedStart)))throw new Exception("Hover start");
 InspectMini(miniWidth);if(!Get<TextBlock>("GraphRange").Text.StartsWith("Now"))throw new Exception("Hover end");
 InspectMini(null);if(!Get<TextBlock>("GraphRange").Text.StartsWith("Low"))throw new Exception("Hover reset");
 metric="";style="";LoadGraph();if(metric!=m||style!=kind)throw new Exception("Chart preference");
}
CheckClick("Freeze");FreezeGraph(true);
double[] before=series.ToArray();
history.Dequeue();history.Enqueue(.87);DrawUsage();
if(snapshot==null||!before.SequenceEqual(series))throw new Exception("Snapshot changed");
FreezeGraph(false);if(snapshot!=null||before.SequenceEqual(series))throw new Exception("Chart did not resume");
Capture("Chart");
File.AppendAllText("checks.log","Freeze and resume passed\n");
foreach(Button sw in Get<StackPanel>("GraphColors").Children){
 sw.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(File.ReadAllText(paletteFile)!=(string)sw.Tag||Get<System.Windows.Shapes.Path>("MiniBars").Fill.ToString()!="#FF"+palette||!Get<Canvas>("BigChart").Children.OfType<System.Windows.Shapes.Path>().Any(x=>x.Fill.ToString()=="#FF"+palette))throw new Exception("chart color");
}
File.AppendAllText("checks.log","Graph colors passed\n");
Meter();if(series.Length!=61)throw new Exception("live sample");
B("ExitGraph").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
if(Get<Grid>("GraphPanel").IsVisible||!Get<DockPanel>("Dashboard").IsEnabled)throw new Exception("return");
File.AppendAllText("checks.log","Chart expand, 9 combinations, live update and back passed\n");
Meter();if(Get<TextBlock>("FreePercent").Text!=(100-load)+"% free")throw new Exception("Available RAM percentage");File.AppendAllText("checks.log","Free RAM badge passed\n");
bool manual=false;
var modalCheck=w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
 var dialog=Application.Current.Windows.Cast<Window>().Single(x=>x.Owner==w);
 var url=(TextBox)dialog.FindName("SiteUrl");
 string official="https://ramwell.freebuff.site/";
 bool ok=updateDialog&&Updates.ResolveSource(null)==official&&Updates.ResolveSource("  ")==official&&Updates.ResolveSource(official)==official;
 url.Clear();foreach(char ch in official)url.AppendText(ch.ToString());
 manual=ok&&url.Text==official&&Updates.searches==0&&((Button)dialog.FindName("Scan")).Content.ToString()=="Check now";
 dialog.Close();
}));
B("UpdatesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
await modalCheck.Task;if(!manual||Updates.searches!=0)throw new Exception("Unrequested update check");
File.AppendAllText("checks.log","No update scans at launch or on opening Updates passed\n");
await TestClose();}catch(Exception ex){File.WriteAllText("fail.txt",ex.ToString());}finally{w.Close();}};}
}
