using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks;
partial class Row:INotifyPropertyChanged {
 public static double Peak=1;
 public double Bar{get{return Math.Min(66,66*MB/Peak);}}
 public string Badge{get{return State=="Protected"?"#183E38":Eligible?"#213B55":"#243242";}}
 public string Tone{get{return State=="Protected"?"#93EAD1":Eligible?"#A9D6FF":"#C4CEDE";}}
 public string Initial{get{return string.IsNullOrEmpty(Name)?"?":Name.Substring(0,1).ToUpperInvariant();}}
 public string Tint{get{return new[]{"#36466A","#4C3964","#225650","#644536","#394F65"}[(Name.GetHashCode()&0x7fffffff)%5];}}
 public string Ink{get{return Suggested?"#76F1CD":Eligible&&MB>=64?"#C8B5FA":"#949EAF";}}
 public double Delta{get;set;}
 public string ChangeLabel{get{return Delta.ToString("+0.0;-0.0;0.0")+" MB since previous refresh";}}
 public double Cpu=-1,LastCpu=-1,LastMB,IO=-1,LastIO=-1,Stable,Changed;
 public DateTime Seen,QuietSince,LastTrim;
 public int Streak;
 public bool Approved;
 public string Reason="Sampling";
 public double Probability{get{return Estimate();}}
 public bool Suggested{get{return !Refilled&&!Rising&&Eligible&&MB>=64&&Streak>=15&&(Seen-QuietSince).TotalSeconds>=45&&Probability>=.87&&(Seen-LastTrim).TotalMinutes>=10;}}
 public string Score{get{return (Approved?"Auto · ":"")+(!Eligible?"—":Refilled?"Reused RAM":Rising?"Growing":MB<64?"Below 64 MB":(Seen-LastTrim).TotalMinutes<10?"Cooldown":Suggested?"Suggested":Streak==0?Reason:Streak<15?"Learning":"Variable load");}}
 public string Why{get{return Explanation();}}
 public void Learn(Row next,DateTime now){
 ObserveUsage(next.MB,now);
 AppProcess=next.AppProcess;HasWindow=next.HasWindow;UserApp=next.UserApp;
 if(next.ImagePath!=null)ImagePath=next.ImagePath;
 if(next.Icon!=null)Icon=next.Icon;
 bool valid=Eligible&&next.Eligible&&next.Cpu>=LastCpu&&LastCpu>=0&&LastIO>=0&&next.IO>=LastIO&&now>Seen&&(now-Seen).TotalSeconds<=7;
 Reason=!valid?"Sampling":next.Cpu-LastCpu>=32?"CPU active":next.IO-LastIO>=262144?"I/O active":Math.Abs(next.MB-LastMB)>=1?"RAM changing":"Quiet";
 bool quiet=Reason=="Quiet";
 if(!valid){Stable=Changed=0;learner.Reset();}
 else{
 Stable*=.97;Changed*=.97;
 if(quiet&&Streak>=5)Stable++;
 if(!quiet)Changed+=Math.Min(Streak,5);
 }
 if(!quiet){Streak=0;QuietSince=now;}else Streak++;
 if(valid&&next.MB>=64)learner.Observe(now,quiet,Streak,(next.Cpu-LastCpu)/32,(next.IO-LastIO)/262144,Math.Abs(next.MB-LastMB));
 Delta=Seen==default(DateTime)||now<=Seen||(now-Seen).TotalSeconds>7?0:next.MB-LastMB;LastCpu=next.Cpu;LastMB=next.MB;LastIO=next.IO;Seen=now;
 if(!next.Eligible||Refilled)Approved=false;
 }

 public int Id{get;set;} public string Name{get;set;} public long Start; public double MB{get;set;} public string State{get;set;}
 public bool Eligible{get{return State=="Background";}}
 public bool IsProtected{get{return State=="Protected";}}
 public string ObservedState;
 public void SetProtection(bool protect){
  if(protect==IsProtected)return;
  if(protect)ObservedState=State;
  // Re-learning is necessary after protection. Never revive an old pick or approval.
  Streak=0;Stable=Changed=0;learner.Reset();QuietSince=Seen;LastCpu=LastIO=-1;Reason="Sampling";
  Update(new Row{MB=MB,State=protect?"Protected":ObservedState??"Reserved"});
 }
 public string Action{get{return IsProtected?"Unprotect":"Protect";}}
 public string ProtectionHint{get{return IsProtected?"Remove cleanup protection for all "+Name+" processes":"Exclude all "+Name+" processes from RAM cleanup";}}
 bool check;
 public bool Selected{get{return check;}set{bool v=value&&Eligible;if(check==v)return;check=v;if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs("Selected"));Program.PickChanged();}}
 public event PropertyChangedEventHandler PropertyChanged;
 public void Update(Row r){MB=r.MB;State=r.State;if(!Eligible){check=false;Approved=false;}if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs(""));}
}
partial class Program {
[StructLayout(LayoutKind.Sequential)] struct Memory{public uint size,load;public ulong total,free,a,b,c,d,e;}
[DllImport("kernel32")]static extern bool GlobalMemoryStatusEx(ref Memory m);
[DllImport("kernel32")]static extern IntPtr OpenProcess(int rights,bool inherit,int pid);
[DllImport("kernel32")]static extern bool CloseHandle(IntPtr h);
[DllImport("kernel32")]static extern bool IsProcessCritical(IntPtr h,out bool critical);
[DllImport("kernel32",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder path,ref int size);
[DllImport("advapi32")]static extern bool OpenProcessToken(IntPtr h,int rights,out IntPtr t);
[DllImport("psapi")]static extern bool EmptyWorkingSet(IntPtr h);
[DllImport("user32")]static extern IntPtr GetForegroundWindow();
[DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
static int self=Process.GetCurrentProcess().Id,session=Process.GetCurrentProcess().SessionId;
static string owner=WindowsIdentity.GetCurrent().User.Value,win=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\";
static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ramwell","protected.txt");
static HashSet<string> keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
static ObservableCollection<Row> rows=new ObservableCollection<Row>();
static Window w;static DataGrid table;static bool only,paused,busy,locked;static string page="Tasks";
static T Get<T>(string n) where T:class{return w.FindName(n) as T;}
static Button B(string n){return Get<Button>(n);}
static void Label(string n,string s){Get<TextBlock>(n).Text=s;}
static void Note(string s){Label("Status",s);Visible("MessageBar",s.Length>0);hideNote.Stop();if(s.Length>0)hideNote.Start();}
static bool ai,automatic;
static uint load;
static DateTime nextAuto;
static Slider limit;
static void AutoMode(){
 if(automatic){StopAuto();View();return;}
 if(paused||locked||gaming||searchDelay.IsEnabled)return;var set=Picked().Where(r=>!r.Refilled).ToList();
 if(set.Count==0){Note("Pick eligible tasks for auto-clean. Tasks that quickly reused memory are excluded.");return;}
 if(set.Count>10){Note("Choose up to 10 tasks so you can review each approval.");return;}
 locked=true;
 try{
 if(MessageBox.Show(w,"Allow automatic trims for these running tasks only?\n\n"+string.Join("\n",set.Select(r=>r.Name+"  ·  "+r.Id))+"\n\nOnly AI candidates at or above "+limit.Value+"% system RAM usage qualify. One trim per minute at most, with a 10-minute cooldown per task. Apps may slow down. Approval ends when the task exits, becomes ineligible or Ramwell closes.","Approve automatic cleanup",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
 foreach(var r in set){r.Approved=true;r.Selected=false;r.Update(r);}
 automatic=true;limit.IsEnabled=false;B("Auto").Content="Stop auto-clean";B("More").Content="Auto-clean  ·  On";ModeLabel();
 }finally{locked=false;View();}
}
static void StopAuto(){
 automatic=false;limit.IsEnabled=true;B("Auto").Content="Set up auto-clean";B("More").Content="Auto-clean  ·  Off";
 foreach(var r in rows){r.Approved=false;r.Update(r);}
 Get<TextBlock>("Mode").ToolTip=null;Label("Mode","Off   ·   Only approved tasks");
}
static void ModeLabel(){
 var set=rows.Where(r=>r.Approved).ToList();
 if(set.Count==0){StopAuto();return;}
 B("More").Content=paused||gaming?"Auto-clean  ·  Paused":"Auto-clean  ·  On";
 Label("Mode",((paused||gaming)?"Paused":"On")+"   ·   "+set.Count+" approved   ·   Hover for list");
 Get<TextBlock>("Mode").ToolTip=string.Join("\n",set.Select(r=>r.Name+"  ·  "+r.Id));
}
static void RunAuto(){
 if(!automatic||locked)return;ModeLabel();if(gaming||touring||paused)return;
 if(!automatic||load<limit.Value||DateTime.UtcNow<nextAuto)return;
 var r=rows.Where(x=>x.Approved&&x.Suggested).OrderByDescending(x=>x.Rank).FirstOrDefault();
 if(r==null)return;
 nextAuto=DateTime.UtcNow.AddMinutes(1);
 if(MeasuredTrim(r,"Auto",true)){r.RecordTrim(DateTime.UtcNow);Note("Auto-clean trimmed "+r.Name+"  ·  "+DateTime.Now.ToShortTimeString());}
 else{r.Approved=false;Note("Skipped "+r.Name+" and removed its approval.");}
 r.Update(r);ModeLabel();
}
[StructLayout(LayoutKind.Sequential)]struct IOStats{public ulong a,b,c,read,write,other;}
[DllImport("kernel32")]static extern bool GetProcessIoCounters(IntPtr h,out IOStats stats);
static double Bytes(IntPtr h){IOStats stats;return GetProcessIoCounters(h,out stats)?(double)stats.read+stats.write:-1;}
static int Active(){int id;GetWindowThreadProcessId(GetForegroundWindow(),out id);return id;}
static string Check(Process p,IntPtr h,int active,HashSet<int> windows=null){
 if(p.Id==self||p.SessionId!=session||h==IntPtr.Zero)return "Reserved";
 if((windows==null?p.MainWindowHandle!=IntPtr.Zero:windows.Contains(p.Id))||active==p.Id)return "Window open";
 bool critical;int len=2048;var path=new StringBuilder(len);
 if(!IsProcessCritical(h,out critical)||critical||!QueryFullProcessImageName(h,0,path,ref len)||path.ToString().StartsWith(win,StringComparison.OrdinalIgnoreCase))return "Reserved";
 IntPtr token;if(!OpenProcessToken(h,8,out token))return "Reserved";
 try{using(var identity=new WindowsIdentity(token))return identity.User.Value==owner?"Background":"Reserved";}finally{CloseHandle(token);}
}
delegate bool WindowProc(IntPtr window,IntPtr data);
[DllImport("user32")]static extern bool EnumWindows(WindowProc proc,IntPtr data);
[DllImport("user32")]static extern bool IsWindowVisible(IntPtr window);

[DllImport("kernel32")]static extern bool GetProcessTimes(IntPtr h,out long created,out long exited,out long kernel,out long user);
sealed class CachedInfo{public bool DesktopApp;public long Start;public string Name,State,Path;public ImageSource Icon;}
static Dictionary<int,CachedInfo> cache=new Dictionary<int,CachedInfo>();
static List<Row> Scan(){
 var desktopApps=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
 var apps=new HashSet<int>();var windows=new HashSet<int>();var none=new HashSet<int>();
 bool ok=EnumWindows((hwnd,data)=>{if(IsWindowVisible(hwnd)){int pid;GetWindowThreadProcessId(hwnd,out pid);windows.Add(pid);if(IsAppWindow(hwnd))apps.Add(pid);}return true;},IntPtr.Zero);
 int active=Active();var result=new List<Row>(400);var next=new Dictionary<int,CachedInfo>(400);
 foreach(var p in Process.GetProcesses())using(p)try{
 var r=new Row{Id=p.Id,Name=p.ProcessName,MB=p.WorkingSet64/1048576.0,State="Reserved"};r.HasWindow=ok&&apps.Contains(r.Id);result.Add(r);
 IntPtr h=OpenProcess(0x1000,false,r.Id);if(h==IntPtr.Zero)continue;
 try{
 long exit,kernel,user;if(!GetProcessTimes(h,out r.Start,out exit,out kernel,out user)||r.Start<=0)continue;
 CachedInfo ci;
 if(!cache.TryGetValue(r.Id,out ci)||ci.Start!=r.Start||ci.Name!=r.Name){
 string imagePath;ci=new CachedInfo{Start=r.Start,Name=r.Name,State=Check(p,h,-1,none),Icon=AppIcon(h,out imagePath),Path=imagePath};
 if(ci.State=="Background"&&imagePath!=null){
  bool desktop;
  if(!desktopApps.TryGetValue(imagePath,out desktop))desktopApps[imagePath]=desktop=NamedDesktopApp(imagePath);
  ci.DesktopApp=desktop;
 }
 }
 next[r.Id]=ci;r.AppProcess=ci.DesktopApp;r.UserApp=ci.State=="Background";r.Icon=ci.Icon;r.ImagePath=ci.Path;
 r.State=!ok?"Reserved":windows.Contains(r.Id)||active==r.Id?"Window open":ci.State;
 if(r.Eligible){r.Cpu=(kernel+user)/10000.0;r.IO=Bytes(h);}
 }finally{CloseHandle(h);}
 }catch{}
 cache=next;ClassifyApps(result);return result;
}
static bool ListInUse(){
 return (System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed&&
  (table.IsMouseOver||Get<DataGrid>("Groups").IsMouseOver||Get<DataGrid>("ProtectedTable").IsMouseOver))||Get<System.Windows.Controls.Primitives.Popup>("TrustPopup").IsOpen;
}
static async void Refresh(){
 if(busy||locked||paused||searchDelay.IsEnabled||ListInUse())return;busy=true;
 try{
 var list=await Task.Run(()=>Scan());if(locked||paused||searchDelay.IsEnabled||ListInUse())return;
 Row.Peak=Math.Max(1,list.Select(x=>x.MB).DefaultIfEmpty().Max());var old=rows.ToDictionary(r=>r.Id);
 foreach(var r in list){
 r.ObservedState=r.State;
 if(keep.Contains(r.Name))r.State="Protected";
 Row o;if(old.TryGetValue(r.Id,out o)&&o.Start==r.Start&&o.Name==r.Name){o.ObservedState=r.ObservedState;o.Learn(r,DateTime.UtcNow);o.Update(r);old.Remove(r.Id);}else {r.Learn(r,DateTime.UtcNow);rows.Add(r);}
 }
 foreach(var o in old.Values){
  rows.Remove(o);
  if(o.TrustKey.StartsWith("@"))trust.Remove(o.TrustKey);
 }
 RunAuto();
 View();
 }catch(Exception e){Note(e.Message);}finally{busy=false;}
}
static bool winter=true;
static string setting=Path.Combine(Path.GetDirectoryName(file),"season.txt");
static void Move(System.Windows.Media.Animation.Animatable obj,DependencyProperty property,double start,double end,int ms){
 obj.BeginAnimation(property,new System.Windows.Media.Animation.DoubleAnimation(start,end,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?ms:0)){EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut}});
}
static void Animate(UIElement el,double opacity,int ms){
 el.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(opacity,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?ms:0)));
}
static string Usage(Row r){
 return r.Name+" ("+r.MB.ToString("N0")+" MB)";
}
static string ReasonFor(Row r){
 if(r.State=="Protected")return "Protected. Ramwell skips this app during cleanup.";
 if(r.State=="Reserved")return "Leave it alone. It is a system task or Ramwell cannot verify its eligibility.";
 if(r.State=="Same name")return "Another program with the same name has a window. Skipping cleanup.";
 if(!r.Eligible)return "Keep it. This app has an open window.";
 if(r.Refilled||r.Rising)return r.Why;
 if(r.MB<64)return "Skip it. Its working set is below 64 MB.";
 if(r.Score.Contains("Cooldown"))return "Skip it. A recent trim is still in cooldown.";
 if(r.Suggested)return "Quiet for "+(int)(r.Seen-r.QuietSince).TotalSeconds+"s. "+(load<85?"There is no need to trim it now.":"Consider trimming only if you know it is idle.");
 if(r.Reason=="CPU active"||r.Reason=="I/O active"||r.Reason=="RAM changing")return "Keep it for now. Recent activity detected ("+r.Reason+").";
 return gaming?"Gaming mode samples every 6 seconds. Allow at least 90 seconds of quiet activity.":"Waiting for at least 45 seconds of low CPU, disk and memory activity.";
}
static string Pressure(){
 if(load<80)return "No cleanup needed right now.";
 if(load<90)return "RAM is busy. Trim only if you notice slowdowns.";
 return "RAM is nearly full. Review the largest apps first.";
}
static Row CloseTarget(Row selected){
 if(selected==null||!rows.Contains(selected))return null;
 if(selected.CanClose)return selected;
 if(!selected.AppProcess||!selected.UserApp||selected.HasWindow||selected.Start<=0||String.IsNullOrEmpty(selected.ImagePath))return null;
 // Only offer a redirect to an unambiguous window from this same app.
 var matches=rows.Where(r=>r.CanClose&&String.Equals(r.ImagePath,selected.ImagePath,StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
 return matches.Count==1?matches[0]:null;
}
static void Advice(){
 var selected=table.SelectedItem as Row;
 var target=CloseTarget(selected);
 Visible("CloseSelected",target!=null);
 var cap=LimitTarget(selected);
 Visible("LimitSelected",cap!=null);
 B("LimitSelected").Content=LimitLabelFor(cap);
 B("LimitSelected").ToolTip=LimitHintFor(cap);
 B("CloseSelected").ToolTip=target==null?null:"Review closing "+target.Name+" (PID "+target.Id+")";
 B("CloseSelected").Content=target==selected?"Close app":"Close main app";

 Visible("ContextBox",selected!=null);Label("Advice",selected!=null?Usage(selected)+"   ·   "+(target!=null&&target!=selected?"Main window belongs to PID "+target.Id+". ":"")+ReasonFor(selected):"");
}
static void Report(){
 var cards=Get<StackPanel>("Cards");cards.Children.Clear();
 var snapshotRow=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,1,0,12)};
 cards.Children.Add(snapshotRow);
 Action<string,string,string> tile=(caption,value,detail)=>{
  var contents=new StackPanel();
  contents.Children.Add(new TextBlock{Text=caption,FontSize=13,Foreground=Paint("B6C7DF")});
  contents.Children.Add(new TextBlock{Text=value,FontSize=25,FontWeight=FontWeights.SemiBold,Foreground=(Brush)w.Resources["AccentColor"],Margin=new Thickness(0,3,0,4)});
  contents.Children.Add(new TextBlock{Text=detail,FontSize=13,Foreground=Paint("CFDDF0"),TextWrapping=TextWrapping.Wrap});
  snapshotRow.Children.Add(new Border{Style=(Style)w.FindResource("card"),Child=contents,Margin=new Thickness(0,0,10,0)});
 };
 int high=history.Count(x=>x<=.10);
 int monitored=rows.Count(x=>x.Eligible&&x.MB>=64);
 int suggestions=rows.Count(x=>x.Suggested);
 tile("Available now",Get<TextBlock>("Free").Text,load+"% of physical memory in use");
 tile("At or above 90%",""+high+" / "+history.Count,"Recent memory readings");
 tile("Quiet tasks",paused?"Paused":suggestions.ToString(),paused?"Resume monitoring for fresh advice":monitored+" background tasks monitored");
 var selected=table.SelectedItem as Row;
 if(selected!=null)Card(Usage(selected),ReasonFor(selected)+(selected.Eligible&&!selected.Refilled&&!selected.Rising?"\n"+selected.Why:""));
 string upgrade=history.Count<60?"Give Ramwell a minute to check how often usage stays high.":high>=45?
  "Most recent readings were above 90%. If that keeps happening while your games stutter, extra memory may help.":
  "Memory has not stayed above 90% for most of this minute. A single peak is a weak reason to upgrade.";
 Card(Pressure(),upgrade);
 GroupedUsage();
 var growing=rows.Where(x=>x.Rising).OrderByDescending(x=>x.NetGrowth).Take(4);
 if(growing.Any())Card("Growing working sets",string.Join("\n",growing.Select(x=>x.Name+"   +"+x.NetGrowth.ToString("N0")+" MB recently"))+"\nGrowth can be normal while an app loads data.");
 Card("What the AI has learned",ActivityModel.Examples+" local observations checked against the next 15 seconds. The model learns only during this session. It skips tasks that quickly reuse memory after a trim.");
 Card("How to interpret a suggestion","The local model estimates whether a task will stay quiet. It cannot determine whether you need the app or identify exactly what it stores. Trimming may slow an app when it reloads memory.");
 Label("TitleText","Report   ·   "+DateTime.Now.ToString("HH:mm:ss"));
}
static System.Windows.Data.ListCollectionView results;
static string query="",rawQuery="";
internal static bool updateDialog;
static readonly DispatcherTimer searchDelay=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(120)};
static void ApplySearch(){
 if(!searchDelay.IsEnabled)return;
 searchDelay.Stop();
 View();
 if(table.Items.Count>0&&table.IsVisible)table.ScrollIntoView(table.Items[0]);
}
static bool Matches(object item){
 var r=(Row)item;
 return MatchesCategory(r,trustFilter)&&MatchesOtherFilters(r);
}
static string NormalizeSearch(string raw){
 string key=(raw??"").Trim();
 if(key.StartsWith("="))return key;
 key=key.Trim('"');
 int slash=Math.Max(key.LastIndexOf('\\'),key.LastIndexOf('/'));
 if(slash>=0&&slash+1<key.Length)key=key.Substring(slash+1);
 if(key.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&key.Length>4)key=key.Substring(0,key.Length-4);
 return key;
}
static bool NameOrId(string name,int id,string filter){
 if(filter.Length==0)return true;
 if(filter.StartsWith("="))return String.Equals(name,filter.Substring(1),StringComparison.OrdinalIgnoreCase);
 if(filter.StartsWith("pid:",StringComparison.OrdinalIgnoreCase))return filter.Substring(4).Trim()==id.ToString();
 return name.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0||id.ToString().Contains(filter);
}
static bool MatchesQuery(Row r,string filter,string raw){
 bool direct=NameOrId(r.Name,r.Id,filter);
 if(String.IsNullOrEmpty(r.ImagePath)||filter.StartsWith("=")||filter.StartsWith("pid:",StringComparison.OrdinalIgnoreCase))return direct;
 var path=raw.Trim().Trim('"').Replace('/','\\');
 if(path.IndexOf('\\')<0)return direct;
 return r.ImagePath.IndexOf(path,StringComparison.OrdinalIgnoreCase)>=0;
}
static bool MatchesOtherFilters(Row r){return (!ai||r.Suggested)&&(!only||r.Eligible)&&MatchesQuery(r,query,rawQuery);}
static string[] fields={"MB","MB","Delta","Delta","Name","Name","Id","Id","StatusText","StatusText","Score","Score","Selected","Selected","NetGrowth","NetGrowth","Trust","Trust","IsProtected","IsProtected"};
static string[] labels={"Most RAM","Least RAM","Fastest growth","Biggest drop","Name A–Z","Name Z–A","Lowest PID","Highest PID","Status A–Z","Status Z–A","AI A–Z","AI Z–A","Picked first","Picked last","Trend up","Trend down","Trust A–Z","Trust Z–A","Protected first","Unprotected first"};
static int order;
static bool Desc(int i){return (i<4||(i>=12&&i<16)||i>=18)?i%2==0:i%2==1;}
static void SetOrder(int index){
 order=index;
 using(results.DeferRefresh()){
 results.SortDescriptions.Clear();
 results.SortDescriptions.Add(new SortDescription(fields[index],Desc(index)?ListSortDirection.Descending:ListSortDirection.Ascending));
 if(fields[index]!="Id")results.SortDescriptions.Add(new SortDescription("Id",ListSortDirection.Ascending));
 }
 foreach(var col in table.Columns)col.SortDirection=col.SortMemberPath==fields[index]?(ListSortDirection?)results.SortDescriptions[0].Direction:null;
 Label("OrderLabel",labels[index]);
 foreach(Button b in Get<StackPanel>("Choices").Children)b.Foreground=(int)b.Tag==index?Brushes.Aquamarine:Brushes.White;
 if(table.Items.Count>0&&table.IsVisible)table.ScrollIntoView(table.Items[0]);
}
static void SetupOrder(){
 var popup=Get<System.Windows.Controls.Primitives.Popup>("Orders");
 popup.PlacementTarget=B("SortMenu");
 B("SortMenu").Click+=(s,e)=>popup.IsOpen=true;
 for(int i=0;i<labels.Length;i++){
 var option=new Button{Content=labels[i],Tag=i,Padding=new Thickness(8,5,8,5),Background=Brushes.Transparent};
 option.Click+=(s,e)=>{popup.IsOpen=false;SetOrder((int)((Button)s).Tag);};
 Get<StackPanel>("Choices").Children.Add(option);
 }
 table.Sorting+=(s,e)=>{
 e.Handled=true;int index=Array.IndexOf(fields,e.Column.SortMemberPath);
 if(index>=0)SetOrder(order==index?index+1:index);
 };
 SetOrder(0);
}
static bool pendingSort;
public static void PickChanged(){
 if(table==null)return;
 Counter();
 if(fields[order]!="Selected"||pendingSort)return;
 pendingSort=true;
 table.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{pendingSort=false;if(fields[order]=="Selected")View();}));
}
static IEnumerable<Row> Picked(){return rows.Where(r=>r.Selected&&r.Eligible&&Matches(r));}
static void View(){
 Label("LiveText",paused?"Paused":"Live");
 Label("PauseGlyph",paused?"\uE768":"\uE769");
 B("Pause").ToolTip=paused?"Resume process updates":"Pause the process list. The graph stays live.";
 System.Windows.Automation.AutomationProperties.SetName(B("Pause"),paused?"Resume process list":"Pause process list");
 Get<System.Windows.Shapes.Ellipse>("LiveDot").Fill=Get<TextBlock>("LiveText").Foreground=Get<TextBlock>("PauseGlyph").Foreground=paused?Paint("FFCB80"):(Brush)w.Resources["AccentColor"];
 SummaryLine();results.Refresh();Advice();Label("Heading",(ai?"Suggestions":"Processes"));Label("Rows",table.Items.Count.ToString());
 UpdateEmpty();UpdateGroups();UpdateProtected();UpdateBiggest();
 Visible("ClearAll",rawQuery.Length!=0||ai||only||trustFilter!="All apps");
 B("Filter").SetResourceReference(Control.BackgroundProperty,only?"ActiveColor":"ButtonColor");
 B("TrustFilter").SetResourceReference(Control.BackgroundProperty,trustFilter=="All apps"?"ButtonColor":"ActiveColor");
 B("Smart").IsEnabled=!paused&&!locked&&!searchDelay.IsEnabled&&table.Items.Cast<Row>().Any(x=>x.Suggested);
 B("ScanAI").IsEnabled=ai||(!paused&&table.Items.Cast<Row>().Any(x=>x.Suggested));
 Counter();
}
public static void Counter(){int n=Picked().Count();B("Auto").IsEnabled=automatic||(!paused&&!locked&&!gaming&&!searchDelay.IsEnabled);Label("Count","");B("Clean").Content="Clean RAM ("+n+")";Visible("Clean",n>0);FitTools();B("Clean").IsEnabled=n>0&&!locked&&!paused&&!searchDelay.IsEnabled;}
static void Protect(string name){
 if(locked)return;
 bool add=!keep.Contains(name);
 var updated=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 try{Directory.CreateDirectory(Path.GetDirectoryName(file));if(File.Exists(file))updated.UnionWith(File.ReadAllLines(file));
 if(add)updated.Add(name);else updated.Remove(name);
 SaveLines(file,updated);keep=updated;SweepLimits(false);}
 catch(Exception e){Note(e.Message);return;}
 foreach(var r in rows)r.SetProtection(keep.Contains(r.Name));
 if(automatic)ModeLabel();View();if(page!="Keep")Note(name+(add?" is protected across all instances.":" removed from cleanup protection."));
 Refresh();
}
static bool Trim(Row r,bool predicted=true){
 if(!r.Eligible||paused||keep.Contains(r.Name)||r.Start<=0)return false;
 IntPtr h=OpenProcess(0x1100,false,r.Id);if(h==IntPtr.Zero)return false;
 try{using(var p=Process.GetProcessById(r.Id)){
 if(predicted){
  double io=Bytes(h),cpu=p.TotalProcessorTime.TotalMilliseconds;
  var age=DateTime.UtcNow-r.Seen;
  if(age<TimeSpan.Zero||age>TimeSpan.FromSeconds(15)||r.LastCpu<0||cpu<r.LastCpu||cpu-r.LastCpu>=32||
     Math.Abs(p.WorkingSet64/1048576.0-r.LastMB)>=1||r.LastIO<0||io<r.LastIO||io-r.LastIO>=262144)return false;
 }
 var siblings=Process.GetProcessesByName(r.Name);
 try{
 var ids=new HashSet<int>(siblings.Select(s=>s.Id));ids.Add(r.Id);
 if(!EnumWindows((hwnd,data)=>{int pid;GetWindowThreadProcessId(hwnd,out pid);return !ids.Contains(pid)||!IsWindowVisible(hwnd);},IntPtr.Zero))return false;
 }finally{foreach(var sibling in siblings)sibling.Dispose();}
 if(File.Exists(file)&&File.ReadLines(file).Contains(r.Name,StringComparer.OrdinalIgnoreCase))return false;
 return !keep.Contains(r.Name)&&p.StartTime.ToFileTimeUtc()==r.Start&&p.ProcessName==r.Name&&Check(p,h,Active())=="Background"&&EmptyWorkingSet(h);
 }}catch{return false;}finally{CloseHandle(h);}
}
static void Clean(bool smart=false){
 if(paused||locked||searchDelay.IsEnabled)return;
 var set=smart?table.Items.Cast<Row>().Where(r=>r.Suggested).OrderByDescending(r=>r.Rank).Take(10).ToList():Picked().ToList();if(set.Count==0){Note("No matching candidates. Allow at least 45 seconds for learning. Only quiet background tasks using 64 MB or more qualify.");return;}locked=true;
 try{
 if(MessageBox.Show(w,"Trim RAM for these processes?\n\n"+string.Join("\n",set.Take(12).Select(r=>r.Name+"  ·  "+r.Id+(smart?"   /   "+(r.Seen-r.QuietSince).TotalSeconds.ToString("0")+"s quiet":"")))+(set.Count>12?"\nAnd "+(set.Count-12)+" more":"")+"\n\nApps stay open. Memory may reload and briefly slow them down. Background tasks may still be doing important work.","Review "+set.Count+" selected processes",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
 int ok=0;foreach(var r in set)if(MeasuredTrim(r,smart?"Smart":"Manual",smart)){ok++;r.RecordTrim(DateTime.UtcNow);r.Update(r);}foreach(var r in set)r.Selected=false;
 Note("Windows accepted "+ok+" trim requests. Skipped "+(set.Count-ok)+". Open Session for before and after measurements.");
 }finally{locked=false;View();Refresh();}
}
static ulong physical;static Queue<double> history=new Queue<double>();
static DateTime lastMeter;
static bool dense;
static string DensityPath(){return Path.Combine(Path.GetDirectoryName(file),edition+"-density.txt");}
static void RefreshDensity(){
 table.RowHeight=dense?38:49;
 var button=B("Density");
 button.SetResourceReference(Control.BackgroundProperty,dense?"ActiveColor":"ButtonColor");
 if(dense)button.SetResourceReference(Control.ForegroundProperty,"AccentColor");
 if(!dense)button.Foreground=Paint("D4DEEF");
 button.ToolTip=(dense?"Use comfortable rows":"Use compact rows")+" (Ctrl+D)";
}
static void ToggleRows(){
 dense=!dense;RefreshDensity();
 if(!SaveSearchSetting(DensityPath(),dense))Note("Row spacing changed for this session only.");
}
sealed class AppTotal:INotifyPropertyChanged {
 public int Windows;
 public bool Saved;
 public Row Target;
 public Row LimitRow;
 public int Applied;
 public string LimitLabel {get{return LimitLabelFor(LimitRow);}}
 public string LimitHint {get{return LimitHintFor(LimitRow);}}
 public Visibility LimitVisible {get{return LimitRow!=null?Visibility.Visible:Visibility.Collapsed;}}
 public Visibility CanRequest {get{return Target!=null?Visibility.Visible:Visibility.Collapsed;}}
 public string CloseHint {get{return Target==null?"":"Review closing "+Name+" (PID "+Target.Id+")";}}
 public event PropertyChangedEventHandler PropertyChanged;
 public void RefreshFrom(AppTotal source){
  if(Count==source.Count&&Total==source.Total&&Icon==source.Icon&&Share==source.Share&&Name==source.Name&&Windows==source.Windows&&Saved==source.Saved&&Target==source.Target&&LimitRow==source.LimitRow&&Applied==source.Applied)return;
  LimitRow=source.LimitRow;Applied=source.Applied;
  Windows=source.Windows;Saved=source.Saved;Target=source.Target;
  Count=source.Count;Total=source.Total;Icon=source.Icon;Share=source.Share;Name=source.Name;
  if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs(""));
 }
 public string Name{get;set;}
 public ImageSource Icon{get;set;}
 public string Letter{get{return Icon==null&&!String.IsNullOrEmpty(Name)?Name.Substring(0,1).ToUpperInvariant():"";}}
 public int Count{get;set;}
 public double Total{get;set;}
 public double Share{get;set;}
 public string Amount{get{return Total.ToString("N1")+" MB";}}
 public string Running{get{return Count==0?"Not running":Count+" running";}}
 public string ProtectedAmount{get{return Count==0?"—":Amount;}}
}
static bool alpha;
static string scope="AllGroups";
static void UpdateBiggest(){
 if(page!="Tasks")return;
 var biggest=rows.GroupBy(r=>r.Name,StringComparer.OrdinalIgnoreCase)
  .Select(g=>new{Name=g.Key,Total=g.Sum(r=>r.MB),Count=g.Count()}).OrderByDescending(g=>g.Total).FirstOrDefault();
 Visible("Biggest",biggest!=null);
 if(biggest==null)return;
 var b=B("Biggest");
 b.Tag=biggest.Name;
 Label("BiggestName",biggest.Name);
 Label("BiggestAmount",biggest.Total>=1024?(biggest.Total/1024).ToString("N1")+" GB":biggest.Total.ToString("N0")+" MB");
 b.ToolTip="Largest group by RAM · "+biggest.Name+" ("+biggest.Count+" processes)\nView this group in Overview. Shared pages may count more than once.";
 System.Windows.Automation.AutomationProperties.SetName(b,"View largest group, "+biggest.Name);
}
static Row UniqueWindow(IEnumerable<Row> group){
 var windows=group.Where(r=>r.CanClose).Take(2).ToArray();
 return windows.Length==1?windows[0]:null;
}
static void ShowAppRows(string name){
 ResetFilters();
 Get<TextBox>("Search").Text="="+name;ApplySearch();
 Show("Tasks");
}
static void UpdateGroups(){
 if(page!="Apps")return;
 var raw=Get<TextBox>("GroupQuery").Text;
 var keyword=NormalizeSearch(raw);
 Visible("GroupHint",raw.Length==0);
 B("ClearGroup").Visibility=raw.Length>0?Visibility.Visible:Visibility.Hidden;
 var all=rows.GroupBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).Select(g=>new AppTotal{
  Name=g.Key,Count=g.Count(),Total=g.Sum(x=>x.MB),Icon=g.Select(x=>x.Icon).FirstOrDefault(icon=>icon!=null),
  Saved=g.Any(x=>x.IsProtected),Windows=g.Count(x=>x.CanClose),Target=UniqueWindow(g)
 }).ToArray();
 double peak=Math.Max(1,all.Select(a=>a.Total).DefaultIfEmpty().Max());
 foreach(var a in all){
  a.Share=100*a.Total/peak;
  a.LimitRow=LimitGroupTarget(a.Name,a.Target);
  a.Applied=LimitValue(a.LimitRow);
 }
 var selectedNames=new HashSet<string>(rows.Where(x=>MatchesQuery(x,keyword,raw)).Select(x=>x.Name),StringComparer.OrdinalIgnoreCase);
 Label("AllNumber",all.Length.ToString());
 Label("WindowNumber",all.Count(a=>a.Windows>0).ToString());
 Label("SafeNumber",all.Count(a=>a.Saved).ToString());
 var list=all.Where(a=>selectedNames.Contains(a.Name)&&(scope=="AllGroups"||(scope=="WindowGroups"?a.Windows>0:a.Saved)));
 var items=(alpha?list.OrderBy(a=>a.Name,StringComparer.OrdinalIgnoreCase):list.OrderByDescending(a=>a.Total).ThenBy(a=>a.Name)).ToList();
 BindTotals(Get<DataGrid>("Groups"),items);
 Label("GroupCount",(scope=="AllGroups"?"Process groups":scope=="WindowGroups"?"Open apps":"Protected groups")+"   ·   "+items.Count+(paused?"   ·   Paused":""));
 Visible("NoGroups",items.Count==0);
 B("GroupSort").Content=alpha?"Name A–Z":"Most RAM ↓";
}
static void BindTotals(DataGrid grid,List<AppTotal> items){
 var selected=grid.SelectedItem as AppTotal;
 var previous=grid.ItemsSource as List<AppTotal>;
 if(previous!=null&&previous.Count==items.Count&&previous.Select(a=>a.Name).SequenceEqual(items.Select(a=>a.Name),StringComparer.OrdinalIgnoreCase)){
  for(int i=0;i<items.Count;i++)previous[i].RefreshFrom(items[i]);
 }else{
  grid.ItemsSource=items;
  if(selected!=null)grid.SelectedItem=items.FirstOrDefault(a=>String.Equals(a.Name,selected.Name,StringComparison.OrdinalIgnoreCase));
 }
}
static void UpdateProtected(){
 if(page!="Keep")return;
 string raw=Get<TextBox>("KeepQuery").Text;
 string key=NormalizeSearch(raw);
 Visible("KeepHint",raw.Length==0);B("ClearKeep").Visibility=raw.Length>0?Visibility.Visible:Visibility.Hidden;
 var running=rows.ToLookup(r=>r.Name,StringComparer.OrdinalIgnoreCase);
 var items=keep.Where(name=>name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0)
  .OrderBy(name=>name,StringComparer.OrdinalIgnoreCase)
  .Select(name=>new AppTotal{Name=name,Count=running[name].Count(),Total=running[name].Sum(r=>r.MB),
   Icon=running[name].Select(r=>r.Icon).FirstOrDefault(icon=>icon!=null)}).ToList();
 BindTotals(Get<DataGrid>("ProtectedTable"),items);
 Label("KeepCount","Cleanup exclusions   ·   "+items.Count+(paused?"   ·   Paused":""));
 Visible("KeepEmpty",items.Count==0);
 Label("KeepEmptyTitle",keep.Count==0?"No protected apps yet":"No matching names");
 Label("KeepEmptyHelp",keep.Count==0?"Choose Find a process, then click its shield to protect it.":"Try a shorter name or clear the search.");
}
static string specText;
static int specRequest;
static void Tools(TextBox search){
 var keepSearch=Get<TextBox>("KeepQuery");
 keepSearch.TextChanged+=(s,e)=>UpdateProtected();
 keepSearch.GotKeyboardFocus+=(s,e)=>Get<Border>("KeepSearchFrame").SetResourceReference(Border.BorderBrushProperty,"AccentColor");
 keepSearch.LostKeyboardFocus+=(s,e)=>Get<Border>("KeepSearchFrame").SetResourceReference(Border.BorderBrushProperty,"RuleColor");
 keepSearch.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)keepSearch.Clear();};
 B("ClearKeep").Click+=(s,e)=>{keepSearch.Clear();keepSearch.Focus();};
 B("GoProtect").Click+=(s,e)=>{ResetFilters();Show("Tasks");search.Focus();};
 Get<DataGrid>("ProtectedTable").AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
  var b=e.OriginalSource as Button;
  var item=b==null?null:b.DataContext as AppTotal;
  if(item!=null&&keep.Contains(item.Name))Protect(item.Name);
 }));
 B("Biggest").Click+=(s,e)=>{var name=B("Biggest").Tag as string;if(!string.IsNullOrEmpty(name))ShowAppRows(name);};
 string[] scopes={"AllGroups","WindowGroups","SafeGroups"};
 foreach(var id in scopes){
  B(id).Tag=id==scope?"active":null;
  B(id).Click+=(s,e)=>{
   scope=((Button)s).Name;
   foreach(var name in scopes)B(name).Tag=name==scope?"active":null;
   UpdateGroups();
   var grid=Get<DataGrid>("Groups");if(grid.Items.Count>0)grid.ScrollIntoView(grid.Items[0]);
  };
 }
 var appSearch=Get<TextBox>("GroupQuery");
 appSearch.TextChanged+=(s,e)=>UpdateGroups();
 appSearch.GotKeyboardFocus+=(s,e)=>Get<Border>("GroupSearchFrame").SetResourceReference(Border.BorderBrushProperty,"AccentColor");
 appSearch.LostKeyboardFocus+=(s,e)=>Get<Border>("GroupSearchFrame").SetResourceReference(Border.BorderBrushProperty,"RuleColor");
 B("ClearGroup").Click+=(s,e)=>{appSearch.Clear();appSearch.Focus();};
 appSearch.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)appSearch.Clear();};
 B("GroupSort").Click+=(s,e)=>{alpha=!alpha;UpdateGroups();};
 var groups=Get<DataGrid>("Groups");
 groups.PreviewKeyDown+=(s,e)=>{
  if(System.Windows.Input.Keyboard.FocusedElement is Button)return;
  var selected=groups.SelectedItem as AppTotal;
  if(e.Key==System.Windows.Input.Key.Enter&&selected!=null&&!e.IsRepeat){e.Handled=true;ShowAppRows(selected.Name);}
 };
 groups.PreviewMouseDoubleClick+=(s,e)=>{
  if(e.ChangedButton!=System.Windows.Input.MouseButton.Left)return;
  var row=ItemsControl.ContainerFromElement(groups,e.OriginalSource as DependencyObject) as DataGridRow;
  if(row==null||!(row.Item is AppTotal))return;
  if(row.IsKeyboardFocusWithin&&System.Windows.Input.Keyboard.FocusedElement is Button)return;
  e.Handled=true;ShowAppRows(((AppTotal)row.Item).Name);
 };
 groups.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
  var button=e.OriginalSource as Button;
  var item=button==null?null:button.DataContext as AppTotal;
  if(item==null)return;
  if((string)button.Tag=="limitGroup"){
   var target=LimitGroupTarget(item.Name,UniqueWindow(rows.Where(r=>String.Equals(r.Name,item.Name,StringComparison.OrdinalIgnoreCase))));
   if(target==null||target!=item.LimitRow){Note("App changed. Choose a process in Details.");return;}
   ShowLimit(target);
  }else if((string)button.Tag=="closeGroup"){
   var target=UniqueWindow(rows.Where(r=>String.Equals(r.Name,item.Name,StringComparison.OrdinalIgnoreCase)));
   if(target==null||target!=item.Target){Note("Window changed. Choose a process in Details.");return;}
   CloseApp(target);
  }else ShowAppRows(item.Name);
 }));
 B("CopySpecs").Click+=(s,e)=>{
  if(String.IsNullOrEmpty(specText))return;
  try{Clipboard.SetText(specText);Note("PC specifications copied.");}catch(Exception){Note("Clipboard is busy. Try again.");}
 };

 dense=ReadSearchSetting(DensityPath());RefreshDensity();
 B("Density").Click+=(s,e)=>ToggleRows();
 B("ClearSearch").Click+=(s,e)=>{search.Clear();search.Focus();};
 search.GotKeyboardFocus+=(s,e)=>Get<Border>("SearchFrame").SetResourceReference(Border.BorderBrushProperty,"AccentColor");
 search.LostKeyboardFocus+=(s,e)=>Get<Border>("SearchFrame").SetResourceReference(Border.BorderBrushProperty,"RuleColor");
 w.PreviewKeyDown+=(s,e)=>{
  if(touring||choosing||Get<Grid>("GraphPanel").IsVisible||e.IsRepeat||
    System.Windows.Input.Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.Control)return;
  switch(e.Key){
   case System.Windows.Input.Key.F:if(page=="Keep"){keepSearch.Focus();keepSearch.SelectAll();break;}if(page=="Apps"){appSearch.Focus();appSearch.SelectAll();break;}if(page!="Tasks")Show("Tasks");search.Focus();search.SelectAll();break;
   case System.Windows.Input.Key.G:Expand(true);break;
   case System.Windows.Input.Key.D:ToggleRows();break;
   default:return;
  }
  e.Handled=true;
 };
}
static void Meter(){
 var m=new Memory();m.size=(uint)Marshal.SizeOf(m);if(!GlobalMemoryStatusEx(ref m)||m.total==0)return;
 var now=DateTime.UtcNow;if(now<=lastMeter||(now-lastMeter).TotalSeconds>3)history.Clear();lastMeter=now;load=m.load;OwnUsage();double gb=1073741824.0;Label("Percent",m.load+"%");
 DrawDial(m.load);
 Label("Used",((m.total-m.free)/gb).ToString("0.0"));Label("Capacity","of "+(m.total/gb).ToString("0.0")+" GB");Label("Free",(m.free/gb).ToString("0.00")+" GB");Label("FreePercent",(100-m.load)+"% free");SampleSession(now,(m.total-m.free)/gb);history.Enqueue((double)m.free/m.total);if(history.Count>61)history.Dequeue();
 physical=m.total;DrawUsage();
}
static void DrawUsage(){
 if(history.Count==0)return;
 if(snapshot==null)DrawBigChart();
 DrawMiniChart();
}
internal static string ComponentText(string field,string value){
 if(field!="PartNumber"||!value.StartsWith("0x",StringComparison.OrdinalIgnoreCase)||
    value.Length<10||value.Length>130||value.Length%2!=0)return value;
 var result=new StringBuilder();
 for(int i=2;i<value.Length;i+=2){
  byte part;
  if(!Byte.TryParse(value.Substring(i,2),System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out part)||part<32||part>126)return value;
  result.Append((char)part);
 }
 return result.ToString().Trim().Length>=4?result.ToString().Trim():value;
}
static string Query(string cls,params string[] fields){
 try{using(var q=new ManagementObjectSearcher("SELECT "+string.Join(",",fields)+" FROM Win32_"+cls))using(var items=q.Get()){
 return string.Join("\n",items.Cast<ManagementObject>().Select(o=>string.Join("   ·   ",fields.Where(f=>o[f]!=null).Select(f=>f=="Capacity"||f=="Size"?((Convert.ToDouble(o[f])/1073741824).ToString("0.#")+" GB"):f=="ConfiguredClockSpeed"?o[f]+" MT/s":f=="NumberOfCores"?o[f]+" cores":f=="NumberOfLogicalProcessors"?o[f]+" threads":f=="CurrentRefreshRate"?o[f]+" Hz":ComponentText(f,Convert.ToString(o[f]).Trim())))));
 }}catch{return "Unavailable";}
}
static Dictionary<string,string> Hardware(){
 var d=new Dictionary<string,string>();
 d["Windows"]=Query("OperatingSystem","Caption","Version","OSArchitecture");
 d["Computer"]=Query("ComputerSystem","Manufacturer","Model");
 d["Processor"]=Query("Processor","Name","NumberOfCores","NumberOfLogicalProcessors");
 d["Graphics and refresh rate"]=Query("VideoController","Name","CurrentRefreshRate");
 d["Memory modules"]=Query("PhysicalMemory","Manufacturer","PartNumber","Capacity","ConfiguredClockSpeed");
 d["Motherboard"]=Query("BaseBoard","Manufacturer","Product");
 d["Firmware"]=Query("BIOS","Manufacturer","SMBIOSBIOSVersion");
 d["Physical disks"]=Query("DiskDrive","Model","Size");
 foreach(var drive in DriveInfo.GetDrives())try{if(drive.DriveType==DriveType.Fixed)d[drive.Name]=string.Format("{0:N1} GB free of {1:N1} GB",drive.AvailableFreeSpace/1073741824.0,drive.TotalSize/1073741824.0);}catch{}
 return d;
}
static void Card(string title,string value){
 var panel=new DockPanel{Margin=new Thickness(0,7,0,7)};
 var stack=new StackPanel();stack.Children.Add(new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=(Brush)w.Resources["AccentColor"],TextWrapping=TextWrapping.Wrap});
 stack.Children.Add(new TextBlock{Text=string.IsNullOrWhiteSpace(value)?"Unavailable":value,TextWrapping=TextWrapping.Wrap,LineHeight=21,Foreground=Paint("D4DFF1"),Margin=new Thickness(0,5,0,0)});
 panel.Children.Add(stack);Get<StackPanel>("Cards").Children.Add(new Border{Style=(Style)w.FindResource("card"),Child=panel,Margin=new Thickness(0,0,10,10)});
}
static async void Show(string name){
 var surface=Get<Grid>("Surface");
 if(name!=page&&!touring&&SystemParameters.ClientAreaAnimation&&w.IsActive){
  var offset=new TranslateTransform();surface.RenderTransform=offset;
  Move(offset,TranslateTransform.XProperty,5,0,150);
  surface.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.78,1,TimeSpan.FromMilliseconds(150)));
 }else{surface.BeginAnimation(UIElement.OpacityProperty,null);surface.RenderTransform=Transform.Identity;}
 Get<ScrollViewer>("Info").ScrollToTop();page=name;Label("PageTitle",name=="Tasks"?"Memory overview":name=="Apps"?"Apps":name=="Keep"?"Protected apps":name=="Insights"?"RAM advisor":"PC specs");
 Visible("Hero",name=="Tasks");Visible("LiveBadge",name=="Tasks"||name=="Apps");
 Label("TitleText",name=="Keep"?"Saved exclusions":"Hardware details");
 foreach(var n in new[]{"Tasks","Apps","Keep","Specs","Insights"})B(n).Tag=n==name?"selected":null;
 Visible("RefreshAdvice",name=="Insights");
 Get<DockPanel>("Main").Visibility=name=="Tasks"?Visibility.Visible:Visibility.Collapsed;
 Visible("InfoBox",name=="Specs"||name=="Insights");
 Visible("Exclusions",name=="Keep");
 Visible("AppTotals",name=="Apps");
 Visible("CopySpecs",false);
 int generation=++specRequest;
 if(name!="Keep")Get<DataGrid>("ProtectedTable").ItemsSource=null;
 if(name=="Apps"){Note("");UpdateGroups();return;}
 Get<DataGrid>("Groups").ItemsSource=null;
 Get<StackPanel>("Cards").Children.Clear();
 if(name=="Insights"){Note("");Report();return;}if(name=="Tasks"){View();DrawUsage();Note("");return;}
 if(name=="Keep"){Note("");UpdateProtected();return;}
 Note("Reading hardware…");Dictionary<string,string> specs;
 try{specs=await Task.Run(()=>Hardware());}
 catch(Exception){if(page==name&&generation==specRequest)Note("Windows could not read the hardware details.");return;}
 if(page!=name||generation!=specRequest)return;
 specText=string.Join(Environment.NewLine+Environment.NewLine,specs.Select(p=>p.Key+Environment.NewLine+(String.IsNullOrWhiteSpace(p.Value)?"Unavailable":p.Value)));
 Visible("CopySpecs",true);
 Get<StackPanel>("Cards").Children.Clear();var cardList=Get<StackPanel>("Cards");
 var layout=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
 foreach(var item in specs){Card(item.Key,item.Value);var card=cardList.Children[0];cardList.Children.RemoveAt(0);layout.Children.Add(card);}
 cardList.Children.Add(layout);Note("Reported by Windows. Some devices may omit details.");
}
[DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
[STAThread]static void Main(string[] args){
 var app=new Application();
#if UI_TEST
 if(args.Length==1&&args[0]=="--test-window"){RunTestWindow(app);return;}
 if(args.Length==1&&args[0]=="--test-family"){RunFamilyWindow(app);return;}
 if(args.Length==1&&args[0]=="--test-mid"){
  using(var leaf=Process.Start(Process.GetCurrentProcess().MainModule.FileName,"--test-leaf"))leaf.WaitForExit(20000);
  return;
 }
 if(args.Length==1&&args[0]=="--test-leaf"){System.Threading.Thread.Sleep(19000);return;}
#endif
#if UI_TEST
 file=Path.GetFullPath("mock-protected.txt");trustFile=Path.GetFullPath("mock-labels.txt");
 paletteFile=Path.GetFullPath("test-accent.txt");setting=Path.GetFullPath("test-scene.txt");
#endif
 w=(Window)XamlReader.Load(typeof(Program).Assembly.GetManifestResourceStream("ui"));
 var area=SystemParameters.WorkArea;
 w.MinHeight=Math.Min(area.Height,640);w.MinWidth=Math.Min(area.Width,960);
 w.Height=Math.Min(w.Height,area.Height);w.Width=Math.Min(w.Width,area.Width);
 try{if(File.Exists(file))keep.UnionWith(File.ReadAllLines(file));}catch{MessageBox.Show("Cannot read protections. Check access to "+file);return;}
 table=Get<DataGrid>("Table");results=new System.Windows.Data.ListCollectionView(rows);results.Filter=Matches;table.ItemsSource=results;table.SelectionChanged+=(s,e)=>Advice();
 B("CloseSelected").Click+=(s,e)=>{var target=CloseTarget(table.SelectedItem as Row);if(target!=null)CloseApp(target);};
 B("LimitSelected").Click+=(s,e)=>ShowLimit(LimitTarget(table.SelectedItem as Row));
 B("AskApp").Click+=(s,e)=>ExplainProcess(table.SelectedItem as Row);
 B("RefreshAdvice").Click+=(s,e)=>{Report();Get<ScrollViewer>("Info").ScrollToTop();};
 B("ClearAll").Click+=(s,e)=>ResetFilters();
 B("Deselect").Click+=(s,e)=>{table.SelectedItem=null;table.Focus();};
 table.PreviewKeyDown+=(s,e)=>{
  if(touring||choosing||e.IsRepeat||!(e.OriginalSource is DataGridCell))return;
  if(e.Key==System.Windows.Input.Key.Enter&&table.SelectedItem is Row){
   e.Handled=true;ExplainProcess((Row)table.SelectedItem);
  }
  if(e.Key==System.Windows.Input.Key.Escape){table.SelectedItem=null;e.Handled=true;}
 };
 table.PreviewMouseDoubleClick+=(s,e)=>{
  if(touring||choosing||e.ChangedButton!=System.Windows.Input.MouseButton.Left)return;
  var node=e.OriginalSource as DependencyObject;
  while(node is Visual&&node!=table){
   if(node is System.Windows.Controls.Primitives.ButtonBase)return;
   var cell=node as DataGridCell;
   if(cell!=null){
    if(cell.Column.SortMemberPath=="Name"&&cell.DataContext is Row){
     e.Handled=true;ExplainProcess((Row)cell.DataContext);
    }
    return;
   }
   node=VisualTreeHelper.GetParent(node);
  }
 };
 B("Explain").Click+=(s,e)=>Show("Insights");

 try{winter=!File.Exists(setting)||File.ReadAllText(setting)!="off";}catch{}
 Get<Image>("LogoChip").Source=Valley.LoadPicture("logo");InitSnow();SetupTutorial();InitControls();SetupGraph();LoadMode();InitSession();Get<Canvas>("Chart").SizeChanged+=(s,e)=>DrawUsage();


 B("UpdatesButton").Click+=(s,e)=>{if(locked)return;locked=true;updateDialog=true;valley.Schedule();try{if(new Updates().Open(w))w.Close();}finally{updateDialog=false;locked=false;if(w.IsVisible)valley.Schedule();}};
 SetupOrder();B("ResetFilters").Click+=(s,e)=>ResetFilters();try{LoadTrust();}catch(Exception ex){Note(ex.Message);}B("TrustFilter").Click+=(s,e)=>TrustMenu(B("TrustFilter"),null);
 table.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{var b=e.OriginalSource as Button;if(b!=null&&b.DataContext is Row){if((string)b.Tag=="trust")TrustMenu(b,(Row)b.DataContext);else if((string)b.Tag=="close")CloseApp((Row)b.DataContext);else if((string)b.Tag=="protect")Protect(((Row)b.DataContext).Name);}}));
 var search=Get<TextBox>("Search");Tools(search);
 searchDelay.Tick+=(s,e)=>ApplySearch();
 search.LostKeyboardFocus+=(s,e)=>ApplySearch();
 search.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter)ApplySearch();};
 search.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)search.Clear();};
 search.TextChanged+=(s,e)=>{
 B("ClearSearch").Visibility=search.Text.Length>0?Visibility.Visible:Visibility.Hidden;
 rawQuery=search.Text;
 query=NormalizeSearch(rawQuery);
 Get<TextBlock>("Hint").Visibility=Get<TextBox>("Search").Text.Length>0?Visibility.Hidden:Visibility.Visible;
 searchDelay.Stop();searchDelay.Start();
 if(query.Length==0)ApplySearch();
 else {B("Clean").IsEnabled=false;B("Smart").IsEnabled=false;B("ScanAI").IsEnabled=false;B("Auto").IsEnabled=automatic;}
};
 B("Filter").Click+=(s,e)=>{
  only=!only;
  if(only&&trustFilter=="Protected"){
   FilterTrust("All apps");Note("Protection excludes tasks from cleanup. Showing eligible tasks across all apps.");
  }else View();
 };
 B("Pause").Click+=(s,e)=>{paused=!paused;if(automatic)ModeLabel();View();Refresh();};
 limit=Get<Slider>("Limit");limit.ValueChanged+=(s,e)=>Label("Threshold",limit.Value+"%");
 B("Auto").Click+=(s,e)=>AutoMode();
 B("ScanAI").Click+=(s,e)=>{ai=!ai;View();Note("");};
 B("Smart").Click+=(s,e)=>Clean(true);
 B("Clean").Click+=(s,e)=>Clean();
 foreach(string n in new[]{"Tasks","Apps","Keep","Specs","Insights"})B(n).Click+=(s,e)=>Show(n);
 var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};int ticks=0;
 timer.Tick+=(s,e)=>{SweepLimits(false);if(updateDialog)return;Meter();if(++ticks%(gaming?6:3)==0)Refresh();};
 w.Loaded+=(s,e)=>{
 Show("Tasks");Meter();Refresh();timer.Start();
 StartIfNew();
 };
 w.SourceInitialized+=(s,e)=>{int dark=1;DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(w).Handle,20,ref dark,4);};
#if UI_TEST
 Exercise();
#endif
 app.Exit+=(s,e)=>SweepLimits(true);
 try{app.Run(w);}finally{SweepLimits(true);}
}
}
