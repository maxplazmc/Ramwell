using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;

partial class Row {
 internal bool PersonalProcess {get{return UserApp&&Start>0&&Id>0&&!String.IsNullOrEmpty(ImagePath)&&State!="Reserved";}}
 internal bool ExplorerShell {get{return Start>0&&String.Equals(ImagePath,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),StringComparison.OrdinalIgnoreCase);}}
 bool linkedWindow;
 internal void LinkWindow(bool linked){
  if(linkedWindow==linked)return;
  linkedWindow=linked;
  if(PropertyChanged!=null){
   foreach(var name in new[]{"CloseVisible","StatusVisible","CloseTip"})
    PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs(name));
  }
 }
 public string ActionLabel{get{return ExplorerShell?"Folder…":"Close app";}}
 public string CloseTip{get{return ExplorerShell?"Choose a folder window to close.":linkedWindow?"Review closing the main window and its verified helpers.":"Review this app and its helpers before closing.";}}
}

partial class Program {
 // A helper may point to a window only if exactly one instance of that binary owns one.
 static void LinkWindows(){
  var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var many=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in rows)if(row.CanClose&&!String.IsNullOrEmpty(row.ImagePath)&&!unique.Add(row.ImagePath))many.Add(row.ImagePath);
  foreach(var row in rows)row.LinkWindow(row.PersonalProcess&&row.AppProcess&&!row.HasWindow&&unique.Contains(row.ImagePath)&&!many.Contains(row.ImagePath));
 }
 static bool CanEndTask(Row r){
  return r!=null&&r.PersonalProcess&&r.Id!=self&&!r.HasWindow&&!r.IsProtected&&
   (r.State=="Background"||r.State=="App open")&&!keep.Contains(r.Name);
 }

 static void ChooseLimitPID(Button button,string name){
  var menu=new ContextMenu{PlacementTarget=button,Placement=PlacementMode.Bottom};
  foreach(var row in rows.Where(r=>r.PersonalProcess&&r.Id!=self&&String.Equals(r.Name,name,StringComparison.OrdinalIgnoreCase)).OrderByDescending(r=>r.MB)){
   var chosen=row;
   var item=new MenuItem{Header="PID "+row.Id+"   ·   "+row.MB.ToString("N1")+" MB   ·   "+row.State};
   item.Click+=(s,e)=>{
    var target=LimitTarget(chosen);
    if(target==null)Note("That process changed. Pick a current PID.");else ShowLimit(target);
   };
   menu.Items.Add(item);
  }
  if(menu.Items.Count>0)menu.IsOpen=true;else Note("No current user process for this app.");
 }
 static void Advice(){
  var selected=table.SelectedItem as Row;
  Visible("ContextBox",selected!=null);
  if(selected==null)return;
  var target=CloseTarget(selected);
  var cap=LimitTarget(selected);
  var close=B("CloseSelected");
  var limitButton=B("LimitSelected");
  bool folders=selected.ExplorerShell;
  bool end=target==null&&CanEndTask(selected);
  string blocked=folders?"Windows desktop and taskbar share this process. Only folder windows can be closed.":
   selected.Id==self?"Ramwell cannot limit or end itself.":"Windows component or unverified process. Actions are unavailable.";
  close.Visibility=limitButton.Visibility=Visibility.Visible;
  close.IsEnabled=target!=null||folders||end;
  close.Content=folders?"Close folder…":end?"End task":target!=null&&target!=selected?"Close main app":"Close app";
  close.ToolTip=folders?"Choose a File Explorer window. The desktop will stay running.":
   target!=null?"Review closing "+target.Name+" (PID "+target.Id+") and its helpers.":
   end?"End only PID "+selected.Id+" after confirmation. Unsaved work can be lost.":
   selected.IsProtected?"No verified window. Unprotect this task before ending it.":blocked;
  limitButton.IsEnabled=cap!=null;
  limitButton.Content=LimitLabelFor(cap);
  limitButton.ToolTip=cap==null?blocked:LimitHintFor(cap);
  string explanation=cap==null?blocked:target!=null&&target!=selected?"Close main app targets PID "+target.Id+". Limit RAM targets PID "+cap.Id+".":ReasonFor(selected);
  Label("Advice",Usage(selected)+"   ·   "+explanation);
 }
 static void SelectedClose(Row selected){
  if(locked||selected==null||!rows.Contains(selected))return;
  if(selected.ExplorerShell){table.SelectedItem=selected;w.UpdateLayout();ChooseFolderWindow(selected);return;}
  var target=CloseTarget(selected);
  if(target!=null){CloseApp(target);return;}
  if(!CanEndTask(selected)){Note("No verified window or eligible background task.");return;}
  locked=true;
  try{
   bool ended=EndReviewedTask(selected,member=>MessageBox.Show(w,
    "End "+member.Name+" (PID "+member.Id+") immediately?\n\nThis process has no app window. Ending it can interrupt its parent app or lose unsaved work. Only this PID will be stopped.",
    "End background task",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes);
   Note(ended?"Ended "+selected.Name+" (PID "+selected.Id+").":"No exit confirmed. Check the process list.");
  }catch(Exception ex){Note("Could not end that task. "+ex.Message);}
  finally{locked=false;Refresh();}
 }
 static bool EndReviewedTask(Row row,Func<CloseMember,bool> confirm){
  if(!CanEndTask(row))return false;
  using(var member=CloseMember.Open(row.Id)){
   if(member==null)return false;
   Func<bool> valid=()=>CanEndTask(row)&&member.Started==row.Start&&member.Name==row.Name&&
    String.Equals(member.PathName,row.ImagePath,StringComparison.OrdinalIgnoreCase)&&member.Verify()&&
    Check(member.App,member.App.Handle,Active())=="Background"&&
    (!File.Exists(file)||!File.ReadLines(file).Contains(row.Name,StringComparer.OrdinalIgnoreCase));
   if(!valid()||!confirm(member)||!valid())return false;
   member.App.Kill();
   return member.App.WaitForExit(800);
  }
 }

 // Explorer is the desktop shell. Only send an ordinary close request to the
 // specific folder window the user chose, never to the shell or its process.
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr handle,StringBuilder buffer,int capacity);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr handle,StringBuilder buffer,int capacity);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool PostMessage(IntPtr handle,uint message,IntPtr w,IntPtr l);
 static string FolderTitle(IntPtr handle,int pid){
  int ownerPid;GetWindowThreadProcessId(handle,out ownerPid);
  if(pid!=ownerPid||!IsWindowVisible(handle))return null;
  var name=new StringBuilder(128);
  if(GetClassName(handle,name,name.Capacity)==0||name.ToString()!="CabinetWClass")return null;
  var title=new StringBuilder(512);
  return GetWindowText(handle,title,title.Capacity)>0?title.ToString():null;
 }
 static bool SameExplorer(Row r){
  if(!r.ExplorerShell)return false;
  try{using(var p=Process.GetProcessById(r.Id)){
   return p.SessionId==session&&p.StartTime.ToFileTimeUtc()==r.Start&&
    String.Equals(r.ImagePath,p.MainModule.FileName,StringComparison.OrdinalIgnoreCase);
  }}catch{return false;}
 }
 static void ChooseFolderWindow(Row row){
  if(!SameExplorer(row)){Note("Explorer changed. Select its current row.");return;}
  var menu=new ContextMenu{PlacementTarget=B("CloseSelected"),Placement=PlacementMode.Bottom};
  EnumWindows((handle,data)=>{
   var title=FolderTitle(handle,row.Id);
   if(title==null)return true;
   var item=new MenuItem{Header=new TextBlock{Text=title,MaxWidth=380,TextTrimming=TextTrimming.CharacterEllipsis},ToolTip=title};
   item.Click+=(s,e)=>{
    if(MessageBox.Show(w,"Close this File Explorer window and its tabs?\n\n"+title,"Close folder window",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
    if(!SameExplorer(row)||FolderTitle(handle,row.Id)!=title||!PostMessage(handle,0x0010,IntPtr.Zero,IntPtr.Zero))
     Note("Folder changed or Windows declined the request.");
    else Note("Sent a close request to the selected folder window.");
   };
   menu.Items.Add(item);return true;
  },IntPtr.Zero);
  if(menu.Items.Count==0){Note("No open folder windows for this PID. The Windows desktop must stay open.");return;}
  menu.IsOpen=true;
 }
}
