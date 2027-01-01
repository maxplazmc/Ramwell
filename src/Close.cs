using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

partial class Row {
 public bool HasWindow,UserApp,AppProcess;
 public string AppHint{get{return HasWindow?"This process owns an app window.":State=="App open"?"Another process for this app owns the window.":"App process without a closable main window.";}}
 // Protection controls cleanup. Closing an app is a separate, confirmed action.
 public bool CanClose{get{return UserApp&&HasWindow&&(State=="Window open"||State=="Protected")&&Start>0;}}
 public Visibility AppBadge{get{return (AppProcess||HasWindow)?Visibility.Visible:Visibility.Collapsed;}}
 public Visibility CloseVisible{get{return CanClose?Visibility.Visible:Visibility.Collapsed;}}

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
   if(!confirm("Close "+row.Name+"?\n\n"+title+"\nProcess ID "+row.Id+"\n\nSave your work first. The app may close other windows, ask you to save, or stay in the system tray."))return false;
   p.Refresh();
   if(!row.CanClose||p.HasExited||p.MainWindowHandle!=window||!IsAppWindow(window))return false;
   return p.CloseMainWindow();
  }
 }
 static void CloseApp(Row row){
  if(locked)return;
  locked=true;bool cancelled=false;
  try{
   bool sent=RequestClose(row,message=>{
    cancelled=MessageBox.Show(w,message,"Close app",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK;
    return !cancelled;
   });
   if(!cancelled)Note(sent?"Close requested for "+row.Name+". Check the app for save prompts.":"No close request sent. The app window changed or Windows could not verify it.");
  }catch(Exception ex){Note("Could not request close. "+ex.Message);}
  finally{locked=false;Refresh();}
 }
}
