using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Program {
 static string ProcessContext(Row selected){
  if(String.IsNullOrEmpty(selected.ImagePath))return "";
  var related=rows.Where(p=>String.Equals(p.ImagePath,selected.ImagePath,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(related.Length<2)return "";
  return related.Length+" processes from this file use "+related.Sum(p=>p.MB).ToString("N0")+" MB in total. Shared pages can count more than once.";
 }
 static string IdentityDetails(Identity info){
  return String.Join("   ·   ",new[]{info.Product,info.Description,info.Company}
   .Where(t=>!String.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase));
 }
 static bool UsableAnswer(string result){
  if(String.IsNullOrWhiteSpace(result))return false;
  int end=result.IndexOf('\n');
  if(end<=0||end>225||String.IsNullOrWhiteSpace(result.Substring(0,end)))return false;
  var body=result.Substring(end+1).Trim();
  return body.Length>=8&&!body.Contains("\n")&&AppLookup.Descriptive(body);
 }
 static string ShortReply(string answer,string fallback){
  if(!UsableAnswer(answer))return fallback;
  return answer.Substring(answer.IndexOf('\n')+1).Trim();
 }
 static async Task<string> SafeResult(Task<string> source){
  try{return await source;}
  catch(OperationCanceledException){return null;}
  catch(Exception){return "Lookup unavailable.";}
 }
 // All accesses are made on the UI thread. Keep only successful answers for this session.
 sealed class RecentAnswer {
  internal string Value;
  internal DateTime Time;
 }
 static readonly System.Collections.Generic.Dictionary<string,RecentAnswer> recentAnswers=
   new System.Collections.Generic.Dictionary<string,RecentAnswer>(StringComparer.OrdinalIgnoreCase);
 static void RememberAnswer(string name,string value){
  if(!UsableAnswer(value))return;
  if(recentAnswers.Count>=24&&!recentAnswers.ContainsKey(name))
   recentAnswers.Remove(recentAnswers.OrderBy(kv=>kv.Value.Time).First().Key);
  recentAnswers[name]=new RecentAnswer{Value=value,Time=DateTime.UtcNow};
 }
 static string RecallAnswer(string name){
  RecentAnswer answer;
  if(name==null||!recentAnswers.TryGetValue(name,out answer))return null;
  var age=DateTime.UtcNow-answer.Time;
  if(age>=TimeSpan.Zero&&age<TimeSpan.FromMinutes(15))return answer.Value;
  recentAnswers.Remove(name);
  return null;
 }
 // Let fast catalog responses avoid creating a browser. Fallbacks share one overall deadline.
 static async Task<string> RaceAnswers(Func<CancellationToken,Task<string>> find,Func<CancellationToken,Task<string>> read,CancellationToken cancel,int deadline){
  using(var current=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
   var token=current.Token;
   var limit=Task.Delay(deadline,token);
   try{
    token.ThrowIfCancellationRequested();
    var catalog=SafeResult(StartProvider(find,token));
    await Task.WhenAny(catalog,Task.Delay(Math.Min(450,deadline),token),limit);
    token.ThrowIfCancellationRequested();
    if(catalog.IsCompleted&&UsableAnswer(await catalog))return await catalog;
    if(limit.IsCompleted)return "Lookup unavailable.";
    var overview=SafeResult(StartProvider(read,token));
    var first=await Task.WhenAny(catalog,overview,limit);
    token.ThrowIfCancellationRequested();
    if(first==limit)return "Lookup unavailable.";
    string result=await (first==catalog?catalog:overview);
    if(UsableAnswer(result))return result;
    var other=first==catalog?overview:catalog;
    await Task.WhenAny(other,limit);
    token.ThrowIfCancellationRequested();
    if(!other.IsCompleted)return "Lookup unavailable.";
    var alternative=await other;
    if(UsableAnswer(alternative))return alternative;
    return await catalog??"Lookup unavailable.";
   }finally{current.Cancel();}
  }
 }
 static async Task<string> StartProvider(Func<CancellationToken,Task<string>> start,CancellationToken token){
  token.ThrowIfCancellationRequested();
  return await start(token);
 }
 static Task<string> FindAnswer(Window owner,Panel panel,string query,CancellationToken cancel){
  return RaceAnswers(token=>Task.Run(()=>AppLookup.Find(query,token),token),
   token=>GoogleOverview(owner,panel,query,token),cancel,12000);
 }
 static string UnknownSummary(string state,bool hasWindow){
  if(state=="Reserved")return "Ramwell could not identify this task. It is excluded from cleanup. The name alone does not tell us whether it belongs to Windows.";
  if(state=="Protected")return "Ramwell could not identify this task. You have protected it from cleanup.";
  if(hasWindow)return "This process has an app window. Ramwell could not identify its purpose from the available file details.";
  if(state=="App open")return "Another process for this app has a window open. This task may support that window, but its exact role is unclear.";
  return "This process has no visible app window. Ramwell could not identify its purpose from the available file details.";
 }
 static void ExplainProcess(Row r){
  if(r==null)return;
  string name=r.Name,path=r.ImagePath;int pid=r.Id;long started=r.Start;DateTime observed=r.Seen;
  bool optional;string reason=CloseAdvice(r,out optional),related=ProcessContext(r);
  bool hasWindow=r.HasWindow;
  string state=r.State,usage=r.MB.ToString("N1")+" MB",query=AppLookup.Query(name);
  string localStatus=r.Eligible&&r.Seen!=default(DateTime)&&!r.Refilled?ReasonFor(r):"";
  if(r.Eligible&&r.Streak>0&&!r.Suggested&&!r.Rising&&!r.Refilled&&r.MB>=64&&(r.Seen-r.LastTrim).TotalMinutes>=10){
   int seconds=(int)Math.Max(0,(r.Seen-r.QuietSince).TotalSeconds);
   localStatus=seconds+" seconds of quiet activity. "+(r.Streak<15?"Ramwell needs more samples before suggesting a trim.":"Recent CPU and disk activity still affect this estimate.");
  }
  var accent=(Brush)w.Resources["AccentColor"];
  var panel=(Brush)w.Resources["PanelColor"];
  var surface=(Brush)w.Resources["SurfaceColor"];
  var rule=(Brush)w.Resources["RuleColor"];
  var dlg=new Window{Owner=w,Title="About this process",Width=Math.Min(562,SystemParameters.WorkArea.Width),MaxHeight=SystemParameters.WorkArea.Height-16,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=surface,Foreground=Brushes.White,FontFamily=w.FontFamily,FontSize=14,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,UseLayoutRounding=true};
  var body=new StackPanel{Margin=new Thickness(24,22,24,20)};
  dlg.Content=new ScrollViewer{Background=surface,Content=body,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  Func<Panel,string,int,Brush,TextBlock> text=(parent,msg,size,color)=>{
   var line=new TextBlock{Text=msg,FontSize=size,Foreground=color,TextWrapping=TextWrapping.Wrap,LineHeight=size*1.45,Margin=new Thickness(0,2,0,2)};
   parent.Children.Add(line);return line;
  };
  Func<string,Button> button=caption=>new Button{Content=caption,Style=(Style)w.FindResource(typeof(Button)),Background=(Brush)w.Resources["ButtonColor"],Foreground=Brushes.White,Padding=new Thickness(14,8,14,8)};
  var muted=Paint("B1BED4");var white=Paint("F2F6FF");
  var heading=new DockPanel();body.Children.Add(heading);
  var icon=new Border{Background=panel,Width=54,Height=54,CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,15,0)};
  if(r.Icon!=null)icon.Child=new Image{Source=r.Icon,Width=34,Height=34};
  else icon.Child=new TextBlock{Text=r.Initial,Foreground=accent,FontSize=24,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  heading.Children.Add(icon);
  var identity=new StackPanel();heading.Children.Add(identity);
  text(identity,name,22,white).FontWeight=FontWeights.SemiBold;
  text(identity,"PID "+pid+"     ·     "+usage+"     ·     "+state,13,muted);
  var facts=new StackPanel();
  body.Children.Add(new Border{Background=panel,BorderBrush=rule,BorderThickness=new Thickness(1),Padding=new Thickness(17,12,17,13),CornerRadius=new CornerRadius(14),Child=facts,Margin=new Thickness(0,17,0,13)});
  var source=text(facts,"PROCESS OVERVIEW",12,accent);
  source.FontWeight=FontWeights.SemiBold;
  var summary=text(facts,ProductGuide(name)??"Reading local file details…",15,white);
  summary.Name="ProcessSummary";
  var services=text(facts,"",13,muted);services.Visibility=Visibility.Collapsed;
  var evidence=text(facts,"",13,muted);evidence.Visibility=Visibility.Collapsed;
  if(related.Length>0)text(facts,related,13,muted);
  var verdict=text(body,optional?"Can close if unused":"Keep open",17,optional?Paint("FFCC89"):Paint("97EAD2"));
  verdict.FontWeight=FontWeights.SemiBold;
  text(body,reason,14,white);
  if(!String.IsNullOrEmpty(localStatus))text(body,localStatus,13,muted);
  body.Children.Add(new Border{Height=1,Background=rule,Margin=new Thickness(0,15,0,12)});
  var consent=new CheckBox{Content="Automatically look up unfamiliar processes",IsChecked=ReadSearchSetting(LookupPreference()),Foreground=white,Margin=new Thickness(0,0,0,4)};
  body.Children.Add(consent);
  var note=text(body,"When you open this panel, online lookup can send the process name to Google, winget.run and Wikipedia. File paths stay local. A match cannot verify the file.",12,muted);
  var alternateSearch=button("");
  alternateSearch.Visibility=Visibility.Collapsed;alternateSearch.HorizontalAlignment=HorizontalAlignment.Left;
  alternateSearch.Margin=new Thickness(0,6,0,0);
  alternateSearch.MaxWidth=465;alternateSearch.FontSize=13;
  body.Children.Add(alternateSearch);
  var status=text(body,"",13,accent);status.Visibility=Visibility.Collapsed;
  var actions=new DockPanel{Margin=new Thickness(0,13,0,0)};body.Children.Add(actions);
  var web=button("Look up online");web.IsEnabled=false;actions.Children.Add(web);
  var google=button("Google ↗");google.Margin=new Thickness(8,0,0,0);actions.Children.Add(google);
  var done=button("Done");done.Padding=new Thickness(23,8,23,8);done.Background=accent;done.Foreground=Paint("0A1522");done.IsCancel=true;done.IsDefault=true;done.HorizontalAlignment=HorizontalAlignment.Right;
  done.Click+=(s,e)=>dlg.Close();actions.Children.Add(done);
  var cancel=new CancellationTokenSource();CancellationTokenSource pending=null;
  var token=cancel.Token;bool ready=false,auto=false;
  Identity info=null;
  bool allowed=OfferGoogle(UnknownProcess,query);
  web.Visibility=google.Visibility=allowed?Visibility.Visible:Visibility.Collapsed;
  if(!allowed)note.Text="Online search is unavailable for this process name. No details have been sent.";
  if(allowed){
   web.ToolTip="Search for “"+query+"”";
   google.ToolTip="Open the search in your default browser";
  }
  Action<string> say=value=>{status.Text=value;status.Visibility=value.Length==0?Visibility.Collapsed:Visibility.Visible;};
  Func<string,bool,Task> lookup=async (lookupName,useRecent)=>{
   if(!ready||!allowed||!dlg.IsVisible||token.IsCancellationRequested||pending!=null)return;
   var request=CancellationTokenSource.CreateLinkedTokenSource(token);
   pending=request;
   alternateSearch.IsEnabled=false;web.Content="Cancel lookup";
   say("Looking up “"+lookupName+"”…");
   try{
    string previous=RecallAnswer(lookupName);
    string answer=useRecent?previous:null;
    bool reused=answer!=null;
    if(answer==null)answer=await FindAnswer(dlg,body,lookupName,request.Token);
    request.Token.ThrowIfCancellationRequested();
    if(!dlg.IsVisible)return;
    if(!UsableAnswer(answer)&&previous!=null){answer=previous;reused=true;}
    if(UsableAnswer(answer)){
     if(!reused)RememberAnswer(lookupName,answer);
     source.Text="POSSIBLE MATCH   /   "+answer.Substring(0,answer.IndexOf('\n'));
     summary.Text=ShortReply(answer,info.Text);
     say(reused?"Showing a recent result from this session. Use Look up online to check again.":"");
    }else say(answer!=null&&answer.StartsWith("Lookup unavailable")?"Online sources are unavailable. Your local details are still here.":"No clear online match. Your local details are still here.");
   }catch(OperationCanceledException){if(dlg.IsVisible)say("Lookup canceled.");}
   catch(Exception){if(dlg.IsVisible)say("Could not finish this lookup. You can retry.");}
   finally{
    request.Dispose();pending=null;
    if(dlg.IsVisible){web.Content="Look up online";alternateSearch.IsEnabled=true;}
   }
  };
  dlg.Closed+=(s,e)=>{cancel.Cancel();cancel.Dispose();};
  web.Click+=async(s,e)=>{if(pending!=null){pending.Cancel();return;}await lookup(query,false);};
  google.Click+=(s,e)=>{
   try{Process.Start(new ProcessStartInfo(GoogleUrl(query)){UseShellExecute=true});}
   catch(Exception){say("Could not open the default browser.");}
  };
  consent.Click+=async(s,e)=>{
   bool enabled=consent.IsChecked==true;
   if(!enabled){recentAnswers.Clear();if(pending!=null)pending.Cancel();}
   if(!SaveSearchSetting(LookupPreference(),enabled)){
    consent.IsChecked=ReadSearchSetting(LookupPreference());
    note.Text="Could not save your choice. Check the Ramwell settings folder.";return;
   }
   if(enabled&&auto)await lookup(query,true);
  };
  dlg.Loaded+=async(s,e)=>{
   done.Focus();
   try{
    var reading=Task.Run(()=>LocalIdentity(name,path));
    var finished=await Task.WhenAny(reading,Task.Delay(1800,token));
    if(token.IsCancellationRequested)return;
    info=finished==reading?await reading:Identify(name,null,null,null);
   }
   catch(Exception){info=new Identity{Source="Local check",Text=UnknownProcess,Uncertain=true};}
   if(token.IsCancellationRequested)return;
   source.Text=info.Source.ToUpperInvariant();
   summary.Text=info.Text==UnknownProcess?UnknownSummary(state,hasWindow):info.Text;
   string details=IdentityDetails(info);
   if(details.Length>0){evidence.Text="File reports  ·  "+details;evidence.Visibility=Visibility.Visible;}
   var alternative=AlternateProduct(info,query);
   if(allowed&&alternative!=null){
    alternateSearch.IsEnabled=false;
    alternateSearch.Visibility=Visibility.Visible;
    alternateSearch.Content=new TextBlock{Text="Search by product   ·   "+alternative,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=424};
    alternateSearch.ToolTip="Look up “"+alternative+"” online only when you click";
    alternateSearch.Click+=async(s2,e2)=>await lookup(alternative,false);
   }
   bool host=KeyName(name)=="svchost",serviceExplained=false;
   if(host||(info.Uncertain&&(state=="Reserved"||state=="Protected"||KeyName(name).Contains("service")))){
    var task=Task.Run(()=>ServiceNames(pid,started,!host,name,observed));
    if(await Task.WhenAny(task,Task.Delay(2000,token))==task&&!token.IsCancellationRequested){
     string names=await task;
     if(names.Length>0){
      services.Text="Running services  ·  "+names;services.Visibility=Visibility.Visible;
      if(info.Text==UnknownProcess||(info.Uncertain&&!host&&names.Contains(" — "))){
       source.Text="WINDOWS SERVICE DETAILS";
       summary.Text="Windows lists the following services for this process.";
       services.Text=names;serviceExplained=names.Contains(" — ");
      }
     }
    }
   }
   if(token.IsCancellationRequested)return;
   ready=true;web.IsEnabled=allowed;alternateSearch.IsEnabled=true;
   auto=info.Uncertain&&allowed&&!serviceExplained;
   if(auto&&consent.IsChecked==true)await lookup(query,true);
  };
  dlg.ShowDialog();
 }
}
