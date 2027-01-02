using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;

partial class Row {
 public bool HasWindow,UserApp,AppProcess;
 public string AppHint{get{return HasWindow?"This process owns an app window.":State=="App open"?"Another process for this app owns the window.":"App process without a closable main window.";}}
 // Protection controls cleanup. Closing an app is a separate, confirmed action.
 public bool CanClose{get{return UserApp&&HasWindow&&(State=="Window open"||State=="Protected")&&Start>0;}}
 public Visibility AppBadge{get{return (AppProcess||HasWindow)?Visibility.Visible:Visibility.Collapsed;}}
 public Visibility CloseVisible{get{return ExplorerShell||CanClose||linkedWindow?Visibility.Visible:Visibility.Collapsed;}}

}

partial class Program {
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr hwnd);
 static bool IsAppWindow(IntPtr hwnd){
  return hwnd!=IntPtr.Zero&&IsWindowVisible(hwnd)&&GetWindow(hwnd,4)==IntPtr.Zero&&GetWindowTextLength(hwnd)>0;
 }
 // Keep the display classification separate from close and cleanup permissions.
 static bool NamedDesktopApp(string path){
  if(string.IsNullOrEmpty(path)||path.Length<4||path[1]!=':'||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return false;
  try{
   if(new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return false;
   // A named Windows GUI program can be in the tray without a visible window.
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var reader=new BinaryReader(f)){
    if(reader.ReadUInt16()!=0x5A4D)return false;
    f.Position=60;long header=reader.ReadUInt32();
    if(header+94>f.Length)return false;
    f.Position=header;if(reader.ReadUInt32()!=0x4550)return false;
    f.Position=header+92;if(reader.ReadUInt16()!=2)return false;
   }
   var info=FileVersionInfo.GetVersionInfo(path);
   var stem=Path.GetFileNameWithoutExtension(path);
   return string.Equals(stem,info.ProductName,StringComparison.OrdinalIgnoreCase)||
          string.Equals(stem,info.FileDescription,StringComparison.OrdinalIgnoreCase);
  }catch(Exception){return false;}
 }
 static void ClassifyApps(System.Collections.Generic.List<Row> list){
  var paths=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var visible=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var missing=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var r in list){
   if(r.State=="Window open")visible.Add(r.Name);
   if(r.State!="Window open"&&!r.HasWindow)continue;
   if(string.IsNullOrEmpty(r.ImagePath))missing.Add(r.Name);else paths.Add(r.ImagePath);
  }
  foreach(var r in list){
   bool related=string.IsNullOrEmpty(r.ImagePath)?visible.Contains(r.Name):paths.Contains(r.ImagePath)||missing.Contains(r.Name);
   r.AppProcess|=r.HasWindow||related||r.State=="Window open";
   if(r.Eligible&&visible.Contains(r.Name))r.State=related?"App open":"Same name";
  }
 }
 static bool RequestClose(Row row,Func<string,bool> confirm){
  if(!row.CanClose||row.Id==self)return false;
  using(var p=Process.GetProcessById(row.Id)){
   var h=p.Handle;
   if(p.StartTime.ToFileTimeUtc()!=row.Start||p.ProcessName!=row.Name||
      Check(p,h,-1,new System.Collections.Generic.HashSet<int>())!="Background")return false;
   var window=p.MainWindowHandle;
   if(!IsAppWindow(window))return false;
   var title=p.MainWindowTitle;
   if(title.Length>140)title=title.Substring(0,140)+"…";
   if(!confirm(title))return false;
   p.Refresh();
   if(!row.CanClose||p.HasExited||p.MainWindowHandle!=window||!IsAppWindow(window))return false;
   return p.CloseMainWindow();
  }
 }
 // Capture only on a manual close. Keep the verified process handles until review
 // finishes so a reused PID cannot silently replace something in the list.
 sealed class CloseMember : IDisposable {
  internal Process App;
  internal long Started;
  internal string PathName,Name;
  internal int Id;
  internal double MB;
  public void Dispose(){App.Dispose();}
  internal bool Running(){
   try{return !App.HasExited;}catch(Exception){return true;} // Unknown never counts as a successful exit.
  }
  internal static CloseMember Open(int id){
   Process p=null;
   try{
    if(id<=0||id==self)return null;
    p=Process.GetProcessById(id);
    var member=new CloseMember{App=p,Id=id,Name=p.ProcessName,Started=p.StartTime.ToFileTimeUtc()};
    if(!member.Verify())return null;
    p=null;
    return member;
   }catch(Exception){return null;}
   finally{if(p!=null)p.Dispose();}
  }
  internal bool Verify(){
   try{
    App.Refresh();
    if(App.HasExited||Id==self||App.Id!=Id||Started<=0||App.StartTime.ToFileTimeUtc()!=Started)return false;
    var handle=App.Handle;
    if(Check(App,handle,-1,new HashSet<int>())!="Background")return false;
    int size=2048;var image=new System.Text.StringBuilder(size);
    if(!QueryFullProcessImageName(handle,0,image,ref size)||size==0)return false;
    var path=image.ToString();
    if(PathName!=null&&!String.Equals(path,PathName,StringComparison.OrdinalIgnoreCase))return false;
    PathName=path;MB=App.WorkingSet64/1048576.0;
    return true;
   }catch(Exception){return false;}
  }
 }

 // Require a parent chain AND an app-specific location. A browser launching a
 // document editor or another copy launched independently is not a helper.
 internal static bool InAppFolder(string root,string child){
  if(String.IsNullOrWhiteSpace(root)||String.IsNullOrWhiteSpace(child))return false;
  if(String.Equals(root,child,StringComparison.OrdinalIgnoreCase))return true;
  var folder=Path.GetDirectoryName(root);
  if(String.IsNullOrEmpty(folder)||folder.Length<4||!child.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase))return false;
  foreach(var key in new[]{Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.DesktopDirectory,
    Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,
    Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
   if(String.Equals(folder,Environment.GetFolderPath(key),StringComparison.OrdinalIgnoreCase))return false;
  }
  return !String.Equals(folder,Path.GetTempPath().TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)&&
    !String.Equals(folder,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),StringComparison.OrdinalIgnoreCase)&&
    !String.Equals(folder,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),StringComparison.OrdinalIgnoreCase);
 }

 sealed class AppFamily : IDisposable {
  internal readonly List<CloseMember> Members=new List<CloseMember>();
  internal bool Incomplete;
  internal int Excluded;
  internal AppFamily(CloseMember owner){Members.Add(owner);}
  public void Dispose(){foreach(var item in Members)item.Dispose();}

  internal void Discover(){
   // No paths, command lines or process names from WMI are used as identity.
   var links=new Dictionary<int,List<int>>();
   try{
    using(var query=new System.Management.ManagementObjectSearcher("SELECT ProcessId, ParentProcessId FROM Win32_Process"))
    using(var all=query.Get()){
     foreach(System.Management.ManagementObject info in all)using(info){
      int parent=Convert.ToInt32(info["ParentProcessId"]),pid=Convert.ToInt32(info["ProcessId"]);
      List<int> children;
      if(!links.TryGetValue(parent,out children))links.Add(parent,children=new List<int>());
      children.Add(pid);
     }
    }
   }catch(Exception){Incomplete=true;return;}
   var visited=new HashSet<int>(Members.Select(x=>x.Id));
   Excluded=0;
   for(int i=0;i<Members.Count;i++){
    var parent=Members[i];List<int> children;
    if(!links.TryGetValue(parent.Id,out children))continue;
    foreach(var id in children){
     if(!visited.Add(id))continue;
     CloseMember child=CloseMember.Open(id);
     if(child==null){Excluded++;continue;}
     try{
      // If an app closed between snapshots, consider only children born
      // before that verified instance exited. Never follow a restarted app.
      if(child.Started<parent.Started||(!parent.Running()&&child.Started>parent.App.ExitTime.ToFileTimeUtc())||
        !InAppFolder(Members[0].PathName,child.PathName)){Excluded++;continue;}
      Members.Add(child);child=null;
     }catch(Exception){Excluded++;}
     finally{if(child!=null)child.Dispose();}
    }
   }
  }

  internal CloseMember[] Alive(){
   return Members.Where(x=>x.Running()).ToArray();
  }
  internal async Task Wait(int milliseconds){
   var timer=Stopwatch.StartNew();
   while(timer.ElapsedMilliseconds<milliseconds&&Members.Any(x=>x.Running()))await Task.Delay(100);
  }
  internal string LimitNote(){
   return Incomplete?" Windows could not list all helpers.":Excluded>0?" Separate or unverified tasks were skipped.":"";
  }
 }

 sealed class CloseReview {
  internal bool Force;
  internal string Name,WindowTitle,Notice;
  internal CloseMember[] Items;
  internal string Heading{get{return Force?Name+" · still running":"Close "+Name+"?";}}
  internal string Summary{get{return Items.Length+(Items.Length==1?" process":" processes")+"  /  "+Items.Sum(m=>m.MB).ToString("N0")+" MB combined";}}
  internal string Warning{get{return (Force?
   "Ending these processes immediately can lose unsaved work or interrupt active tasks. Check for save prompts first.":
   "Save your work first. Ramwell will ask the app to quit, then check its helpers. Ending anything still running requires another confirmation.")+Notice;}}
  internal IEnumerable<string> Lines(){
   return Items.GroupBy(m=>m.Name,StringComparer.OrdinalIgnoreCase)
    .Select(g=>g.Key+"   ("+g.Count()+")   "+g.Sum(x=>x.MB).ToString("N0")+" MB     PID "+String.Join(", ",g.Select(m=>m.Id)));
  }
 }
 sealed class CloseResult {
  internal bool Complete;
  internal string Message;
  internal CloseResult(string message,bool complete=false){Message=message;Complete=complete;}
 }

 static async Task<CloseResult> CloseFamily(Row row,Func<CloseReview,bool> confirm,Action<string> progress){
  if(row==null||!row.CanClose||row.Id==self)return new CloseResult("No verified app window.");
  var root=CloseMember.Open(row.Id);
  if(root==null)return new CloseResult("Windows could not verify the app. Nothing closed.");
  using(var family=new AppFamily(root)){
   if(root.Started!=row.Start||root.Name!=row.Name||(!String.IsNullOrEmpty(row.ImagePath)&&
      !String.Equals(root.PathName,row.ImagePath,StringComparison.OrdinalIgnoreCase)))
    return new CloseResult("The selected process changed. Nothing closed.");
   progress("Checking "+row.Name+" and its helpers...");
   await Task.Run(()=>family.Discover());
   bool declined=false;
   var first=family.Alive();
   bool sent=RequestClose(row,message=>{
    declined=!confirm(new CloseReview{Name=root.Name,WindowTitle=message,Items=first,Notice=family.LimitNote()});
    return !declined;
   });
   if(!sent)return new CloseResult(declined?"Cancelled. Nothing closed.":"Window unavailable. No close request sent.");
   progress("Waiting for "+root.Name+" to exit. Check for save prompts.");
   await family.Wait(3000);
   await Task.Run(()=>family.Discover());
   var remaining=family.Alive();
   if(remaining.Length==0)return new CloseResult(root.Name+" and its verified helpers exited."+family.LimitNote(),true);
   foreach(var member in remaining)member.Verify();
   remaining=family.Alive();
   if(remaining.Length==0)return new CloseResult(root.Name+" and its verified helpers exited."+family.LimitNote(),true);
   var review=new CloseReview{Force=true,Name=root.Name,Items=remaining,Notice=family.LimitNote()};
   if(!confirm(review)){
    var count=family.Alive().Length;
    return new CloseResult("No processes were forced to exit. "+count+" still running."+family.LimitNote(),count==0);
   }
   // Parent first to reduce respawns. No process found after this review
   // is added to the force list, even if it has the same name.
   foreach(var member in remaining){
    if(!member.Verify())continue;
    try{member.App.Kill();}catch(Exception){/* Recheck actual exits below. */}
   }
   await family.Wait(1600);
   await Task.Run(()=>family.Discover());
   var left=family.Alive();
   if(left.Length==0)return new CloseResult(root.Name+" and its verified helpers exited."+family.LimitNote(),true);
   return new CloseResult(left.Length+" still running: "+String.Join(", ",left.Take(4).Select(x=>x.Name+" ("+x.Id+")"))+family.LimitNote());
  }
 }
 static bool ConfirmFamily(CloseReview review){
  var surface=(Brush)w.Resources["SurfaceColor"];
  var accent=review.Force?Paint("FFB5AB"):(Brush)w.Resources["AccentColor"];
  var muted=Paint("B8C7DB");
  var dialog=new Window{Title="Close app",Owner=w,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(536,SystemParameters.WorkArea.Width),
   MaxHeight=SystemParameters.WorkArea.Height-18,SizeToContent=SizeToContent.Height,Background=surface,Foreground=Brushes.White,
   FontFamily=w.FontFamily,FontSize=14,UseLayoutRounding=true};
  var body=new StackPanel{Margin=new Thickness(24,22,24,20)};
  dialog.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  Func<string,int,Brush,TextBlock> line=(value,size,color)=>new TextBlock{Text=value,Foreground=color,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};
  var title=line(review.Heading,22,Brushes.White);title.FontWeight=FontWeights.SemiBold;body.Children.Add(title);
  if(!String.IsNullOrWhiteSpace(review.WindowTitle)){
   var window=line(review.WindowTitle,13,muted);
   window.TextWrapping=TextWrapping.NoWrap;window.TextTrimming=TextTrimming.CharacterEllipsis;window.ToolTip=review.WindowTitle;
   body.Children.Add(window);
  }
  var stack=new StackPanel();
  var summary=line(review.Summary,15,accent);summary.FontWeight=FontWeights.SemiBold;stack.Children.Add(summary);
  var names=new StackPanel();
  foreach(var text in review.Lines())names.Children.Add(line(text,13,muted));
  stack.Children.Add(new ScrollViewer{Content=names,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=168,Margin=new Thickness(0,6,0,0)});
  body.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=(Brush)w.Resources["PanelColor"],Padding=new Thickness(14,9,14,9),Margin=new Thickness(0,14,0,12),Child=stack});
  body.Children.Add(line(review.Warning,14,review.Force?accent:muted));
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,0,0)};
  var style=(Style)w.FindResource(typeof(Button));
  var cancel=new Button{Content=review.Force?"Leave running":"Cancel",IsCancel=true,Background=(Brush)w.Resources["ButtonColor"],Style=style};
  var ok=new Button{Content=review.Force?"End remaining":"Close app",Background=accent,Foreground=surface,FontWeight=FontWeights.SemiBold,Margin=new Thickness(9,0,0,0),Style=style};
  ok.Click+=(s,e)=>dialog.DialogResult=true;
  actions.Children.Add(cancel);actions.Children.Add(ok);body.Children.Add(actions);
  dialog.Loaded+=(s,e)=>cancel.Focus();
  return dialog.ShowDialog()==true;
 }
 static async void CloseApp(Row row){
  if(locked)return;
  locked=true;
  try{
   var result=await CloseFamily(row,ConfirmFamily,Note);
   Note(result.Message);
  }catch(Exception ex){Note("Could not finish closing the app. "+ex.Message);}
  finally{locked=false;Refresh();}
 }
}
