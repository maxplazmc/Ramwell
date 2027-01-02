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
 // Prefer a verified overview when requested. A fast catalog match should
 // still be available on timeout, without cancelling the browser early.
 static async Task<string> RaceAnswers(Func<CancellationToken,Task<string>> find,Func<CancellationToken,Task<string>> read,CancellationToken cancel,int deadline){
  using(var current=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
   var token=current.Token;
   var limit=Task.Delay(deadline,token);
   try{
    token.ThrowIfCancellationRequested();
    var catalog=SafeResult(StartProvider(find,token));
    var overview=SafeResult(StartProvider(read,token));
    await Task.WhenAny(overview,limit);
    token.ThrowIfCancellationRequested();
    if(overview.IsCompleted&&UsableAnswer(await overview))return await overview;
    await Task.WhenAny(catalog,limit);
    token.ThrowIfCancellationRequested();
    return catalog.IsCompleted?(await catalog??"Lookup unavailable."):"Lookup unavailable.";
   }finally{current.Cancel();}
  }
 }
 static async Task<string> StartProvider(Func<CancellationToken,Task<string>> start,CancellationToken token){
  token.ThrowIfCancellationRequested();
  return await start(token);
 }
 static Task<string> FindAnswer(Window owner,Panel panel,string query,CancellationToken cancel,string recent){
#if UI_TEST
  ++testLookups;
  if(testLookup!=null)return testLookup(query);
#endif
  return RaceAnswers(token=>recent==null?Task.Run(()=>AppLookup.Find(AppLookup.Query(query)??query,token),token):Task.FromResult(recent),
   token=>GoogleOverview(owner,panel,query,token),cancel,17500);
 }
 static string ProcessQuery(string name){
  // A product alias such as Steam can hide what SteamWebHelper actually does.
  if(AppLookup.Query(name)==null)return null;
  return System.Text.RegularExpressions.Regex.Replace(name.Trim(),@"\.exe$","",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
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
  string state=r.State,usage=r.MB.ToString("N1")+" MB",query=ProcessQuery(name);
  string localStatus=r.Eligible&&r.Seen!=default(DateTime)&&!r.Refilled?ReasonFor(r):"";
  if(r.Eligible&&r.Streak>0&&!r.Suggested&&!r.Rising&&!r.Refilled&&r.InScan&&(r.Seen-r.LastTrim).TotalMinutes>=10){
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
  var consent=new CheckBox{Content="Get a Google AI Overview for each process I open",IsChecked=ReadSearchSetting(LookupPreference()),Foreground=white,Margin=new Thickness(0,0,0,4)};
  body.Children.Add(consent);
  var prefs=new DockPanel{Margin=new Thickness(0,2,0,3)};
  var clear=button("Clear saved");clear.FontSize=12;clear.Padding=new Thickness(10,4,10,4);
  clear.ToolTip="Remove all saved process overviews from this Windows account";
  DockPanel.SetDock(clear,Dock.Right);prefs.Children.Add(clear);
  var remember=new CheckBox{Content="Remember Google overviews on this PC",IsChecked=!ReadSearchSetting(OverviewStore.Disabled),Foreground=white,VerticalAlignment=VerticalAlignment.Center};
  prefs.Children.Add(remember);body.Children.Add(prefs);
  var note=text(body,"Saved reviews open offline. A new search sends the app name to Google, winget.run and Wikipedia. Paths stay local. A name match cannot verify the file.",12,muted);
  var alternateSearch=button("");
  alternateSearch.Visibility=Visibility.Collapsed;alternateSearch.HorizontalAlignment=HorizontalAlignment.Left;
  alternateSearch.Margin=new Thickness(0,6,0,0);
  alternateSearch.MaxWidth=465;alternateSearch.FontSize=13;
  body.Children.Add(alternateSearch);
  var status=text(body,"",13,accent);status.Visibility=Visibility.Collapsed;
  var actions=new DockPanel{Margin=new Thickness(0,13,0,0)};body.Children.Add(actions);
  const string lookupLabel="AI Overview";
  var web=button(lookupLabel);web.IsEnabled=false;actions.Children.Add(web);
  var google=button("Google ↗");google.Margin=new Thickness(8,0,0,0);actions.Children.Add(google);
  var done=button("Done");done.Padding=new Thickness(23,8,23,8);done.Background=accent;done.Foreground=Paint("0A1522");done.IsCancel=true;done.IsDefault=true;done.HorizontalAlignment=HorizontalAlignment.Right;
  done.Click+=(s,e)=>dlg.Close();actions.Children.Add(done);
  var cancel=new CancellationTokenSource();CancellationTokenSource pending=null;
  var token=cancel.Token;bool ready=false;
  Identity info=null;
  string localSource=source.Text,localSummary=summary.Text,activeQuery=query,alternative=null;
  OverviewStore.Entry saved=null;
  bool allowed=OfferGoogle(UnknownProcess,query);
  web.Visibility=google.Visibility=allowed?Visibility.Visible:Visibility.Collapsed;
  if(!allowed)note.Text="Online search is unavailable for this process name. No details have been sent.";
  if(allowed){
   web.ToolTip="Read Google's AI Overview for “"+query+"” here. If unavailable, try the app catalog and Wikipedia.";
   google.ToolTip="Open the search in your default browser";
  }
  Action<string> say=value=>{status.Text=value;status.Visibility=value.Length==0?Visibility.Collapsed:Visibility.Visible;};
  Action updateButtons=()=>{
   clear.IsEnabled=ready&&pending==null&&System.IO.File.Exists(OverviewStore.FileName);
   remember.IsEnabled=ready&&pending==null;
   web.Content=pending!=null?"Cancel lookup":saved!=null?"Refresh overview":lookupLabel;
   web.ToolTip=(saved!=null?"Refresh":"Check")+" Google AI Overview for “"+activeQuery+"”";
  };
  Action<string> showSaved=message=>{
   source.Text="GOOGLE AI OVERVIEW   /   SAVED "+new DateTime(saved.Utc,DateTimeKind.Utc).ToLocalTime().ToString("d MMM yyyy");
   summary.Text=ShortReply(saved.Answer,localSummary);
   say(message);
   updateButtons();
  };
  Func<string,bool> recall=term=>{
   if(term==null||!allowed||remember.IsChecked!=true)return false;
   var entry=OverviewStore.Find(OverviewStore.Key(name,path,term),term,DateTime.UtcNow);
   if(entry==null)return false;
   saved=entry;activeQuery=term;showSaved("");return true;
  };
  Action restoreLocal=()=>{
   saved=null;activeQuery=query;
   if(ready){source.Text=localSource;summary.Text=localSummary;}
   updateButtons();
  };
  Func<string,bool,Task> lookup=async (lookupName,useRecent)=>{
   if(!ready||!allowed||!dlg.IsVisible||token.IsCancellationRequested||pending!=null)return;
   var request=CancellationTokenSource.CreateLinkedTokenSource(token);
   pending=request;
   alternateSearch.IsEnabled=false;updateButtons();
   say("Checking Google AI Overview for “"+lookupName+"”…");
   try{
    string previous=useRecent?RecallAnswer(lookupName):null;
    string answer=await FindAnswer(dlg,body,lookupName,request.Token,previous);
    bool reused=previous!=null&&previous==answer;
    request.Token.ThrowIfCancellationRequested();
    if(!dlg.IsVisible)return;
    bool fromGoogle=UsableAnswer(answer)&&answer.StartsWith(OverviewStore.Prefix,StringComparison.Ordinal);
    if(!fromGoogle&&saved!=null){showSaved("No new Google overview was available. Your saved review is unchanged.");return;}
    if(UsableAnswer(answer)){
     if(!fromGoogle&&!reused)RememberAnswer(lookupName,answer);
     if(fromGoogle&&remember.IsChecked==true){
      var now=DateTime.UtcNow;
      string id=OverviewStore.Key(name,path,lookupName);
      if(OverviewStore.Save(id,lookupName,answer,now)){
       saved=new OverviewStore.Entry{Answer=answer,Id=id,Utc=now.Ticks};activeQuery=lookupName;
       recentAnswers.Remove(lookupName);
       showSaved("");return;
      }
     }
     source.Text="POSSIBLE MATCH   /   "+answer.Substring(0,answer.IndexOf('\n'));
     summary.Text=ShortReply(answer,info.Text);
     say(fromGoogle?(remember.IsChecked==true?"Could not save this answer. It is shown here only.":""):
      reused?"Showing a recent catalog result. Choose AI Overview to check again.":
      "No matching Google AI Overview was available. Showing an alternate source.");
    }else say(answer!=null&&answer.StartsWith("Lookup unavailable")?"Online lookup unavailable. Try again or open Google.":"No matching overview or catalog result. Try Google or check the file details.");
   }catch(OperationCanceledException){if(dlg.IsVisible)say("Lookup canceled.");}
   catch(Exception){if(dlg.IsVisible)say("Could not finish this lookup. You can retry.");}
   finally{
    request.Dispose();pending=null;
    if(dlg.IsVisible){updateButtons();alternateSearch.IsEnabled=true;}
   }
  };
  dlg.Closed+=(s,e)=>{cancel.Cancel();cancel.Dispose();};
  web.Click+=async(s,e)=>{if(pending!=null){pending.Cancel();return;}await lookup(activeQuery,false);};
  remember.Click+=(s,e)=>{
   if(!SaveSearchSetting(OverviewStore.Disabled,remember.IsChecked!=true)){
    remember.IsChecked=!ReadSearchSetting(OverviewStore.Disabled);say("Could not save that preference.");return;
   }
   if(remember.IsChecked!=true){
    restoreLocal();say("Saved answers are paused. Clear saved removes them from this PC.");
   }else if(ready){
    if(!recall(query)&&!recall(alternative))say("New Google overviews will be saved on this PC.");
   }
  };
  clear.Click+=(s,e)=>{
   if(MessageBox.Show(dlg,"Remove all saved Google overviews from this Windows account?","Clear saved overviews",
     MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
   if(!OverviewStore.Clear()){say("Could not clear saved reviews. Please try again.");return;}
   recentAnswers.Clear();restoreLocal();say("Saved reviews cleared.");
  };
  updateButtons();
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
   if(enabled&&saved==null)await lookup(query,true);
  };
  dlg.Loaded+=async(s,e)=>{
   done.Focus();
   // Show the saved definition immediately, even if service discovery takes time.
   recall(query);
   try{
    var reading=Task.Run(()=>LocalIdentity(name,path));
    var finished=await Task.WhenAny(reading,Task.Delay(1800,token));
    if(token.IsCancellationRequested)return;
    info=finished==reading?await reading:Identify(name,null,null,null);
   }
   catch(Exception){info=new Identity{Source="Local check",Text=UnknownProcess,Uncertain=true};}
   if(token.IsCancellationRequested)return;
   localSource=info.Source.ToUpperInvariant();
   localSummary=info.Text==UnknownProcess?UnknownSummary(state,hasWindow):info.Text;
   if(saved==null){source.Text=localSource;summary.Text=localSummary;}
   string details=IdentityDetails(info);
   if(details.Length>0){evidence.Text="File reports  ·  "+details;evidence.Visibility=Visibility.Visible;}
   alternative=AlternateProduct(info,query);
   if(saved==null)recall(alternative);
   if(allowed&&alternative!=null){
    alternateSearch.IsEnabled=false;
    alternateSearch.Visibility=Visibility.Visible;
    alternateSearch.Content=new TextBlock{Text="Search by product   ·   "+alternative,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=424};
    alternateSearch.ToolTip="Look up “"+alternative+"” online only when you click";
    alternateSearch.Click+=async(s2,e2)=>await lookup(alternative,false);
   }
   bool host=KeyName(name)=="svchost";
   if(host||(info.Uncertain&&(state=="Reserved"||state=="Protected"||KeyName(name).Contains("service")))){
    var task=Task.Run(()=>ServiceNames(pid,started,!host,name,observed));
    if(await Task.WhenAny(task,Task.Delay(2000,token))==task&&!token.IsCancellationRequested){
     string names=await task;
     if(names.Length>0){
      services.Text="Running services  ·  "+names;services.Visibility=Visibility.Visible;
      if(info.Text==UnknownProcess||(info.Uncertain&&!host&&names.Contains(" — "))){
       localSource="WINDOWS SERVICE DETAILS";
       localSummary="Windows lists the following services for this process.";
       if(saved==null){source.Text=localSource;summary.Text=localSummary;}
       services.Text=names;
      }
     }
    }
   }
   if(token.IsCancellationRequested)return;
   ready=true;web.IsEnabled=allowed;alternateSearch.IsEnabled=true;
   updateButtons();
   if(!allowed||saved!=null)return;
   if(consent.IsChecked==true)await lookup(query,true);
  };
  dlg.ShowDialog();
 }
}
