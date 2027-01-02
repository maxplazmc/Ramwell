using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

partial class Program {
 // One unnamed job per reviewed set. Never set kill-on-close, CPU, scheduling,
 // UI, or process-count limits. SILENT_BREAKAWAY keeps future launches out.
 static class JobLimits {
  const uint JobMemory=0x200,SilentBreakaway=0x1000;
  const int Extended=9;
  [StructLayout(LayoutKind.Sequential)]
  struct Basic {
   internal long ProcessTime,JobTime;
   internal uint Flags;
   internal UIntPtr Minimum,Maximum;
   internal uint ActiveCount;
   internal UIntPtr Affinity;
   internal uint Priority,Scheduling;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct Limits {
   internal Basic Basic;
   internal IOStats IO;
   internal UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob;
  }
  [DllImport("kernel32.dll",EntryPoint="CreateJobObjectW",SetLastError=true)]
  static extern SafeFileHandle CreateJobObject(IntPtr attributes,IntPtr name);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool SetInformationJobObject(SafeFileHandle job,int info,ref Limits limits,int length);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool QueryInformationJobObject(SafeFileHandle job,int info,out Limits limits,int length,IntPtr size);
  internal static SafeFileHandle Create(){
   var handle=CreateJobObject(IntPtr.Zero,IntPtr.Zero);
   if(handle.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
   try{Set(handle,0);return handle;}catch{handle.Dispose();throw;}
  }
  internal static void Join(SafeFileHandle handle,CloseMember item){
   if(!AssignProcessToJobObject(handle,item.App.Handle)){
    int code=Marshal.GetLastWin32Error();
    throw new InvalidOperationException("Windows declined "+item.Name+" (PID "+item.Id+", error "+code+"). No limit was applied. Some sandboxed apps manage their own memory.");
   }
  }
  internal static void Set(SafeFileHandle handle,int mib){
   var data=new Limits();
   data.Basic.Flags=SilentBreakaway;
   if(mib>0){data.Basic.Flags|=JobMemory;data.JobMemory=new UIntPtr((ulong)mib*1048576UL);}
   if(!SetInformationJobObject(handle,Extended,ref data,Marshal.SizeOf(data)))
    throw new Win32Exception(Marshal.GetLastWin32Error());
  }
  internal static int Read(SafeFileHandle handle){
   Limits limits;
   if(!QueryInformationJobObject(handle,Extended,out limits,Marshal.SizeOf(typeof(Limits)),IntPtr.Zero))
    throw new Win32Exception(Marshal.GetLastWin32Error());
   return (limits.Basic.Flags&JobMemory)==0?0:checked((int)(limits.JobMemory.ToUInt64()/1048576UL));
  }
 }

 // The desktop dispatcher owns this list. An open Process handle and the
 // original creation time pin the identity even across pauses and PID reuse.
 static readonly List<MemoryCap> caps=new List<MemoryCap>();
 static bool SafeLimitMember(CloseMember member,bool allowProtected=false){
  return (allowProtected||!keep.Contains(member.Name))&&member.Id!=self&&member.Verify();
 }
 static bool IsLimitRoot(Row row,CloseMember root,bool allowProtected=false){
  return row!=null&&root!=null&&row.PersonalProcess&&(allowProtected||!row.IsProtected)&&row.Id==root.Id&&row.Start==root.Started&&
   String.Equals(row.Name,root.Name,StringComparison.OrdinalIgnoreCase)&&
   String.Equals(row.ImagePath,root.PathName,StringComparison.OrdinalIgnoreCase)&&
   SafeLimitMember(root,allowProtected);
 }
 static long CommitMiB(IEnumerable<CloseMember> members){
  long bytes=0;
  foreach(var item in members){
   item.App.Refresh();
   if(item.App.HasExited)continue;
   long amount=item.App.PrivateMemorySize64;
   if(amount<=0)throw new InvalidOperationException("Windows could not measure committed memory.");
   bytes=checked(bytes+amount);
  }
  return (bytes+1048575L)/1048576L;
 }
 static long MinimumLimit(long current){
  // A little runway protects against ordinary growth between preview and apply.
  return Math.Max(128L,((current+Math.Max(32L,current/20)+63L)/64L)*64L);
 }
 sealed class MemoryCap {
  internal readonly CloseMember[] Members;
  internal readonly SafeFileHandle Job;
  internal readonly AppFamily Family;
  internal int Value;
  internal bool ApprovedProtectedRoot;
  internal CloseMember Root {get{return Members[0];}}
  internal MemoryCap(AppFamily family,CloseMember[] members){
   Family=family;Members=members;Job=JobLimits.Create();
  }
  internal void Change(Row target,int mib){
   if(!IsLimitRoot(target,Root,ApprovedProtectedRoot))throw new InvalidOperationException("The process exited, changed or is protected. Choose it again.");
   var current=Members.Where(m=>m.Running()).ToArray();
   if(current.Length==0||current[0]!=Root||current.Any(m=>!SafeLimitMember(m,ApprovedProtectedRoot&&m==Root)))
    throw new InvalidOperationException("A process changed or is protected. Review this app again.");
   long safe=MinimumLimit(CommitMiB(current));
   if(mib<safe||mib%64!=0)throw new InvalidOperationException("Choose at least "+safe.ToString("N0")+" MiB for current use and a small margin.");
   JobLimits.Set(Job,mib);
   Value=mib;
  }
  internal bool Release(){
   try{
    JobLimits.Set(Job,0);
    if(JobLimits.Read(Job)!=0)return false;
   }catch(Exception){if(Members.Any(x=>x.Running()))return false;}
   Value=0;caps.Remove(this);Job.Dispose();Family.Dispose();return true;
  }
 }
 static MemoryCap ApplyNewLimit(Row target,AppFamily family,CloseMember[] members,int mib,bool allowProtected=false){
  if(members.Length==0||members[0]!=family.Members[0]||!IsLimitRoot(target,members[0],allowProtected)||
     members.Any(m=>!family.Members.Contains(m)||!SafeLimitMember(m,allowProtected&&m==members[0])))
   throw new InvalidOperationException("A process changed or is protected. Review this app again.");
  if(mib<MinimumLimit(CommitMiB(members))||mib%64!=0)throw new InvalidOperationException("Increase the limit to leave room above current use.");
  if(members.Any(m=>caps.Any(c=>c.Members.Any(p=>p.Id==m.Id&&p.Started==m.Started))))
   throw new InvalidOperationException("One of these processes already has a limit. Remove its existing limit first.");
  var cap=new MemoryCap(family,members){ApprovedProtectedRoot=allowProtected&&target.IsProtected};
  try{
   // Never attach a running process to a restricted job. A failed join leaves
   // an inert grouping only. Windows does not support detaching a process.
   foreach(var member in members)JobLimits.Join(cap.Job,member);
   caps.Add(cap);
   cap.Change(target,mib);
   return cap;
  }catch{caps.Remove(cap);cap.Job.Dispose();throw;}
 }
 static void SweepLimits(bool ending){
  for(int i=caps.Count-1;i>=0;i--){
   var cap=caps[i];
   if(!keep.Contains(cap.Root.Name))cap.ApprovedProtectedRoot=false;
   if(ending||!cap.Root.Running()||cap.Members.Any(m=>keep.Contains(m.Name)&&!(m==cap.Root&&cap.ApprovedProtectedRoot))){
    if(!cap.Release()&&!ending)Note("Could not clear the limit on "+cap.Root.Name+". Save your work and restart that app.");
   }
  }
 }
 static MemoryCap CapFor(Row row){
  if(row==null||caps.Count==0)return null;
  return caps.FirstOrDefault(c=>c.Root.Id==row.Id&&c.Root.Started==row.Start);
 }
 static Row LimitTarget(Row selected){
  if(selected==null||!rows.Contains(selected))return null;
      foreach(var cap in caps){
       if(cap.Members.Any(m=>m.Id==selected.Id&&m.Started==selected.Start))
        return rows.FirstOrDefault(r=>r.Id==cap.Root.Id&&r.Start==cap.Root.Started);
      }
      return selected.PersonalProcess&&selected.Id!=self?selected:null;
 }
 static Row LimitGroupTarget(string name,Row unique,IEnumerable<Row> group=null){
  if(unique==null){
       var valid=(group??rows).Where(r=>r.PersonalProcess&&r.Id!=self&&String.Equals(name,r.Name,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
       if(valid.Length==1)unique=valid[0];
      }
      if(caps.Count==0)return unique;
  var roots=caps.Where(c=>String.Equals(c.Root.Name,name,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(roots.Length==0)return unique;
  if(roots.Length!=1)return null;
  return rows.FirstOrDefault(r=>r.Id==roots[0].Root.Id&&r.Start==roots[0].Root.Started);
 }
 static int LimitValue(Row r){var c=CapFor(r);return c==null?0:c.Value;}
 static string LimitLabelFor(Row r){return LimitValue(r)>0?"Edit limit":"Limit RAM";}
 static string LimitHintFor(Row r){
  if(r==null)return "";
  if(LimitValue(r)>0)return "Current cap · "+LimitValue(r).ToString("N0")+" MiB. Change or remove it.";
  if(r.IsProtected)return "Review a manual limit for this PID. Cleanup protection stays on.";
  return "Choose a temporary memory limit for "+r.Name+" (PID "+r.Id+").";
 }

 static async void ShowLimit(Row row){
  if(row==null||locked)return;
  var active=CapFor(row);
  if(active==null&&!row.PersonalProcess){Note("This process cannot be verified as your own app.");return;}
  locked=true;
  AppFamily pending=null;
  try{
   if(active==null){
    var root=CloseMember.Open(row.Id);
    if(root==null){Note("Windows could not verify this process. No limit applied.");return;}
    pending=new AppFamily(root);
    if(!IsLimitRoot(row,root,row.IsProtected)){Note("The process changed or Windows blocked verification. No limit applied.");return;}
    Note("Checking "+row.Name+" and its helpers…");
    if(row.CanClose&&!row.IsProtected)await Task.Run(()=>pending.Discover());
    if(!w.IsVisible)return;
    Note("");
   }
   var family=active==null?pending:active.Family;
   var result=LimitDialog(row,family,active);
   if(active==null&&CapFor(row)!=null)pending=null;
   if(result!=null)Note(result);
  }catch(Exception ex){Note("RAM limit · "+ex.Message);}
  finally{
   if(pending!=null&&!caps.Any(c=>c.Family==pending))pending.Dispose();
   locked=false;
   if(w.IsVisible){Advice();UpdateGroups();Refresh();}
  }
 }

 static string LimitDialog(Row row,AppFamily family,MemoryCap active){
  var dialog=(Window)XamlReader.Load(typeof(Program).Assembly.GetManifestResourceStream("limitwindow"));
  dialog.Owner=w;dialog.Resources.MergedDictionaries.Add(w.Resources);dialog.FontFamily=w.FontFamily;
  dialog.Width=Math.Min(dialog.Width,SystemParameters.WorkArea.Width);
  dialog.MaxHeight=SystemParameters.WorkArea.Height-14;
  Func<string,TextBlock> label=n=>(TextBlock)dialog.FindName(n);
  Func<string,Button> button=n=>(Button)dialog.FindName(n);
  var slider=(Slider)dialog.FindName("Cap");
  var helpers=(CheckBox)dialog.FindName("Helpers");
  var apply=button("Apply");var remove=button("Remove");
  var feedback=label("Feedback");
  var root=family.Members[0];
  var options=active==null?family.Members.Where(m=>m==root||(!keep.Contains(m.Name)&&m.Running())).ToArray():active.Members;
  var onlyRoot=new[]{root};
      var consent=(CheckBox)dialog.FindName("ProtectedConsent");
      bool ask=active==null&&row.IsProtected;
      consent.Visibility=ask?Visibility.Visible:Visibility.Collapsed;
  Func<CloseMember[]> selected=()=>helpers.IsChecked==true?options:onlyRoot;
  label("AppName").Text=row.Name;
  label("AppName").ToolTip=row.Name;
  label("Pid").Text="PID "+root.Id+"   ·   This session";
  label("Initial").Text=row.Icon==null?row.Name.Substring(0,1).ToUpperInvariant():"";
  ((Image)dialog.FindName("AppIcon")).Source=row.Icon;
  label("State").Text=active==null?"No limit":"Active  ·  "+active.Value.ToString("N0")+" MiB";
  helpers.Visibility=options.Length>1?Visibility.Visible:Visibility.Collapsed;
  helpers.Content="Include "+(options.Length-1)+" verified helper"+(options.Length==2?"":"s")+" in this limit";
  helpers.IsEnabled=active==null;
  helpers.ToolTip=String.Join("\n",options.Skip(1).Select(m=>m.Name+"   ·   PID "+m.Id));
  remove.Visibility=active==null?Visibility.Collapsed:Visibility.Visible;
  apply.Content=active==null?"Apply limit":"Save limit";
  long use=0;
  string error="";
  Action show=()=>{
   int value=(int)slider.Value;
   long minimum=MinimumLimit(use);
   label("Amount").Text=value.ToString("N0");
   label("Unit").Text="MiB"+(value>=1024?"   /   "+(value/1024.0).ToString("0.##")+" GiB":"");
   button("Less").IsEnabled=value>slider.Minimum;
   button("More").IsEnabled=value<slider.Maximum;
   label("Current").Text="Committed now  ·  "+use.ToString("N0")+" MiB      Minimum  ·  "+minimum.ToString("N0")+" MiB";
   string message=error!=""?error:value<minimum?"Leave room for current use. Choose at least "+minimum.ToString("N0")+" MiB.":"";
   feedback.Text=message;
   feedback.Visibility=message==""?Visibility.Collapsed:Visibility.Visible;
   apply.IsEnabled=(!ask||consent.IsChecked==true)&&message==""&&(active==null||value!=active.Value);
  };
  Action measure=()=>{
   try{
    if(!root.Running())throw new InvalidOperationException("This app has exited.");
    use=CommitMiB(selected());
   }catch(Exception){error="Cannot read this app. It may have exited. Close this panel and check again.";}
   show();
  };
  Action scope=()=>{
   var set=selected();
   label("Scope").Text=(set.Length==1?"Only PID "+root.Id+" is included.":"The "+set.Length+" selected processes share one limit.")+
    (family.Incomplete||family.Excluded>0||options.Length<family.Members.Count?" Some tasks are excluded.":"")+
    " New processes are excluded. Quit Ramwell normally to clear limits. Restart the app to clear any remaining Windows grouping.";
   measure();
  };
  scope();
  long maximum=Math.Max(4096L,Math.Max((long)(physical/1048576UL),use*2));
  if(active!=null)maximum=Math.Max(maximum,active.Value);
  slider.Maximum=Math.Min(2147483584L,((maximum+1023L)/1024L)*1024L);
  label("Max").Text=(slider.Maximum/1024).ToString("N0")+" GiB";
  slider.Value=active!=null?active.Value:Math.Max(512L,((use+Math.Max(256L,use/2)+63L)/64L)*64L);
  slider.ValueChanged+=(s,e)=>{error="";show();};
  consent.Click+=(s,e)=>show();
  helpers.Click+=(s,e)=>{error="";scope();};
  button("Less").Click+=(s,e)=>slider.Value-=64;
  button("More").Click+=(s,e)=>slider.Value+=64;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  timer.Tick+=(s,e)=>measure();
  string result=null;
  apply.Click+=(s,e)=>{
   try{
    int value=(int)slider.Value;
    if(ask&&consent.IsChecked!=true)return;
    if(active==null)ApplyNewLimit(row,family,selected(),value,ask);
    else active.Change(row,value);
    result=row.Name+"   ·   "+value.ToString("N0")+" MiB limit active. Choose Edit limit to change or remove it.";
    dialog.DialogResult=true;
   }catch(Exception ex){error=ex.Message;show();}
  };
  remove.Click+=(s,e)=>{
   if(active==null)return;
   if(!active.Release()){error="Windows could not clear this limit. Save your work and restart the app.";show();return;}
   result="Removed the RAM limit for "+row.Name+".";dialog.DialogResult=true;
  };
  dialog.Loaded+=(s,e)=>{slider.Focus();timer.Start();};
  show();
  try{dialog.ShowDialog();return result;}finally{timer.Stop();}
 }
}
