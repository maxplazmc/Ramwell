using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Program {
 static string ExplainName(string name){
  string key=KeyName(name);
  var extra=MoreNames(key);if(extra!=null)return extra;
  switch(key){
   case "rzenginemon":return "RzEngineMon is usually a background helper for Razer App Engine, the software behind Razer apps such as Synapse. It normally runs without its own window. Keep it open while using Razer software.";
   case "textinputhost":return "Windows uses TextInputHost to display typing tools such as the touch keyboard and emoji panel. Keep it running so these tools work when you need them.";
   case "medal":return "Medal records gameplay so you can save highlights, edit clips and share them. It can stay active in the background to capture your last moments in a game.";
   case "medalencoder":return "MedalEncoder is usually the video helper for Medal. It compresses gameplay footage into clips. Stopping it can interrupt a recording.";
   case "memory compression": return "Windows keeps less active data compressed in RAM so it can avoid slower disk reads. The number is compressed storage in use, not the amount you could free. Leave it protected.";
   case "system":return "The Windows kernel and hardware drivers run core tasks here. Leave this process running.";
   case "idle":return "Windows tracks unused processor time here. This is not an app you need to close.";
   case "registry":return "Windows keeps system and application settings here. Leave it running.";
   case "svchost":return "Windows hosts background services in this process. Several copies are normal. The name alone does not identify the service.";
   case "explorer":return "File Explorer also runs the Windows desktop and taskbar. Closing it may temporarily hide them.";
   case "dwm":return "Desktop Window Manager combines app windows and effects into what you see on screen.";
   case "msmpeng":return "Microsoft Defender uses this process to check files for threats. Memory use can rise during a scan.";
   case "searchindexer":return "Windows indexes files so that searches return results quickly.";
   case "runtimebroker":return "Windows uses Runtime Broker to manage permissions for apps.";
   case "taskmgr":return "Windows Task Manager shows processes and resource usage.";
   case "audiodg":return "Windows processes audio streams and sound effects here.";
   case "lsass":return "Windows uses this security process to manage sign-ins. Leave it running.";
   case "csrss":case "wininit":case "winlogon":case "services":case "smss":return "This name belongs to a core Windows process used to manage sessions or system services. Leave it running.";
   case "chrome":case "firefox":case "msedge":case "brave":case "opera":return "This browser can use separate processes for tabs, extensions and rendering. Closing unused tabs can reduce its memory use.";
   case "msedgewebview2":return "Other apps use Microsoft's WebView2 engine to display web content inside their windows.";
   case "discord":return "Discord handles messaging, voice and video calls. Helpers can stay open for notifications.";
   case "spotify":return "Spotify plays music and podcasts. Helper processes can handle audio, downloads and the interface.";
   case "steam":case "steamwebhelper":return "Steam runs games and manages downloads. Its web helpers display the store, library and chat.";
   case "java":case "javaw":return "This Java runtime runs another program, such as a game. Its name alone cannot tell you which one.";
   case "onedrive":return "OneDrive synchronizes files between your PC and cloud storage.";
   case "chatgpt":return "ChatGPT provides an interface for AI conversations. Additional processes may render windows and content.";
   case "ramwell":case "ramwell-premium":return "Ramwell samples memory usage, displays process trends and suggests optional cleanup.";
   case "notepad":return "Notepad edits plain text files and notes.";
   case "winword":return "Microsoft Word creates and edits documents.";
   case "excel":return "Microsoft Excel works with spreadsheets, formulas and data.";
   case "powerpnt":return "Microsoft PowerPoint creates and presents slide decks.";
   case "outlook":return "Outlook manages email, calendars and contacts.";
   case "code":return "Visual Studio Code edits code and can run terminals and development tasks.";
   case "vlc":return "VLC plays audio, video and network streams.";
   case "mspaint":return "Paint lets you draw and edit images.";
   case "zoom":case "ms-teams":return "This app supports video meetings, messaging and screen sharing.";
   case "obs64":return "OBS Studio records and streams your screen, camera and audio.";
   case "lunar client":case "minecraftlauncher":return "This launcher starts Minecraft and manages game versions or settings.";
   case "nvidia share":case "nvcontainer":return "NVIDIA uses helper processes for graphics settings and optional overlays.";
   case "powershell":case "pwsh":case "cmd":return "This command shell may be running a script or an interactive task.";
   case "python":case "pythonw":case "node":return "This runtime executes another program. The process name alone does not identify that program.";
   case "dllhost":case "conhost":case "sihost":case "shellexperiencehost":return "Windows uses this helper to run system or application components.";
   default:return null;
  }
 }
 // Nearest-centroid text classifier. Build sparse normalized word vectors only on demand.
 static HashSet<string> Terms(string value){
  var tokens=new HashSet<string>();
  var word=new System.Text.StringBuilder();
  char prev=' ';
  foreach(char ch in value+" "){
   if(!char.IsLetter(ch)||(char.IsLower(prev)&&char.IsUpper(ch))){
    if(word.Length>2)tokens.Add(word.ToString());
    word.Clear();
   }
   if(char.IsLetter(ch))word.Append(char.ToLowerInvariant(ch));
   prev=ch;
  }
  return tokens;
 }
 static string InferRole(string input){
  string[] examples={
   "displays web pages and runs tabs|web browser chromium|internet browser vivaldi|firefox browser opera",
   "handles messages, calls or meetings|chat messenger messaging|teams meeting conferencing|voice chat zoom webex",
   "plays audio or video|video media player|music audio player|vlc playback multimedia",
   "helps edit documents or notes|text editor notepad|document editor word processor|notes writing writer",
   "is related to creating or editing images|photo editor graphics|image editing paint|photoshop drawing illustrator",
   "manages games or game downloads|games launcher epicgames|game launcher minecraft|gaming client ubisoft",
   "synchronizes or backs up files|cloud backup sync|file synchronization dropbox|drive sync backup",
   "helps install software or updates|software update installer|setup installation updater|patch update assistant",
   "provides security or network protection|antivirus security protection|firewall endpoint defender|vpn antimalware protection",
   "runs a supporting system component|driver service host|runtime helper service|audio driver broker",
   "supports software development|code editor development|studio compiler debugger|python interpreter developer",
   "records or streams screen content|screen capture recording|broadcast streaming recorder|obs replay capture",
   "manages device lighting or button profiles|peripheral device settings|mouse keyboard lighting|rgb lighting controller",
   "helps record or render video|video capture encoder|gameplay recorder|clip recording broadcast",
   "supports printing or scanning|printer spool print|scanner printing office|printer queue",
   "manages sound devices or effects|headset sound effects|audio control console|speaker microphone enhancement",
   "supports network connections|wireless adapter network|ethernet connectivity|wifi connectivity",
   "works with compressed files|archive extraction archiver|winrar archive compression|zip extractor archiver"
  };
  var q=Terms(input);double best=0,second=0;string label=null;
  foreach(string line in examples){
   var parts=line.Split('|');var weights=new Dictionary<string,int>();
   foreach(string sample in parts.Skip(1))foreach(string term in Terms(sample)){
    int n;weights.TryGetValue(term,out n);weights[term]=n+1;
   }
   double dot=weights.Where(p=>q.Contains(p.Key)).Sum(p=>p.Value);
   double score=dot/Math.Sqrt(weights.Values.Sum(n=>n*n)*Math.Max(1,q.Count));
   if(score>best){second=best;best=score;label=parts[0];}else second=Math.Max(second,score);
  }
  return best>=.23&&best-second>=.1?"This likely "+label+".":null;
 }
 static string DescribeLocal(string name,string path){
  return LocalIdentity(name,path).Text;
 }
 const string UnknownProcess="I couldn't identify this process locally.";
 static string LookupPreference(){
#if UI_TEST
  return Path.GetFullPath("mock-search-preference.txt");
#else
  // Looking up every opened process has a different scope from the old
  // unknown-only switch. Do not expand an existing user's opt-in implicitly.
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ramwell","free-process-search-all.txt");
#endif
 }
 static bool ReadSearchSetting(string fileName){
  try{return File.Exists(fileName)&&File.ReadAllText(fileName).Trim()=="on";}
  catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static bool SaveSearchSetting(string fileName,bool enabled){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(fileName));
   File.WriteAllText(fileName,enabled?"on":"off");
   return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static string InlineAnswer(string answer){
  int split=String.IsNullOrEmpty(answer)?-1:answer.IndexOf('\n');
  if(split<1)return "No reliable match yet. Check the publisher in the file’s Properties before deciding whether to close it.";
  return answer.Substring(split+1)+"\n\nPossible match · "+answer.Substring(0,split);
 }
 static bool OfferGoogle(string description,string query){
  return description==UnknownProcess && query!=null && System.Text.RegularExpressions.Regex.IsMatch(query,@"^[\p{L}\p{N}][\p{L}\p{N} ._()+-]{0,79}$");
 }
 static string GoogleUrl(string query){
  return "https://www.google.com/search?hl=en&q="+Uri.EscapeDataString(query+" Windows process what is it and what does it do");
 }
 // Read only an explicitly labelled overview, never ordinary result snippets.
 const string ReadOverview=@"(()=>{
 const labels=[...document.querySelectorAll('h1,h2,h3,[role=heading],[aria-label=""AI Overview""]')];
 for(const label of labels){
 if(!label.getClientRects().length || label.closest('[aria-hidden=true],nav,a,button') ||
     ![label.innerText,label.getAttribute('aria-label')].some(s=>/^AI Overview$/i.test((s||'').trim())))continue;
 let box=label;
 for(let i=0;i<10 && box.parentElement;i++){
   box=box.parentElement;
   if(box.matches('main,body,#search,#rso,[role=main]') || box.querySelector('a h3,h3 a,form,[data-sokoban-container]'))break;
   // Google can render the introductory definition as a plain div, before
   // a list of secondary facts. Read in display order, including that div.
   const raw=box.innerText.split(/AI Overview\s*/i)[1]||'';
   const text=raw.split(/\n(?:People also ask|Web results|Related searches|Sources|Learn more|Show more|AI can make mistakes)\b/i)[0]
     .split(/\n/).map(t=>t.trim()).filter(t=>t && !/^(?:Listen|Copy|Share|Generating[.…]*|\+\d+|\d+ sources?)$/i.test(t)).join(' ');
   if(text.length>=35 && /[.!?](?:\s|$)/.test(text))return text.slice(0,1800);
 }}
 return '';
 })()";
 static string OverviewText(string query,string raw){
  if(String.IsNullOrWhiteSpace(raw)||String.IsNullOrWhiteSpace(query))return null;
  var rx=System.Text.RegularExpressions.RegexOptions.IgnoreCase;
  // Accessibility annotations and citation markers are sometimes interleaved
  // with the definition. Normalize those before testing sentence boundaries.
  var plain=System.Text.RegularExpressions.Regex.Replace(raw,@"\[(?:highlight\s+(?:start|end)|\d+(?:,\s*\d+)*)\]"," ",rx);
  var clean=System.Text.RegularExpressions.Regex.Replace(plain,@"[\s\p{Cf}\p{Cc}]+"," ").Trim();
  clean=System.Text.RegularExpressions.Regex.Replace(clean,@" +(?=[.,!?])","");
  string term=@"(?<![\p{L}\p{N}])"+System.Text.RegularExpressions.Regex.Escape(query)+@"(?![\p{L}\p{N}])";
  // Match exact words and aliases such as MyCaptureTool vs My Capture Tool.
  string splitName=System.Text.RegularExpressions.Regex.Replace(query,@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])"," ");
  var pieces=System.Text.RegularExpressions.Regex.Split(splitName,@"[ _-]+");
  if(pieces.Length>1&&pieces.Length<=8&&pieces.All(p=>p.Length>=2)){
   string variant=String.Join(@"[ _-]*",pieces.Select(p=>System.Text.RegularExpressions.Regex.Escape(p)));
   term=@"(?<![\p{L}\p{N}])"+variant+@"(?![\p{L}\p{N}])";
  }else if(System.Text.RegularExpressions.Regex.IsMatch(query,@"^[a-z0-9]{8,32}$")){
   // A lower-case executable may be written as two words in the overview.
   var alternatives=Enumerable.Range(3,query.Length-5).Select(n=>query.Substring(0,n)+"[ _-]"+query.Substring(n));
   term=@"(?<![\p{L}\p{N}])(?:"+query+"|"+String.Join("|",alternatives)+@")(?![\p{L}\p{N}])";
  }
  foreach(var line in AppLookup.Sentences(clean)){
   if(!AppLookup.Descriptive(line))continue;
   if(!System.Text.RegularExpressions.Regex.IsMatch(line,@"[^.\s…][.!?]$")||
      System.Text.RegularExpressions.Regex.IsMatch(line,@"\b(that|which|and|or|the|to|for|with|of|is|a|an|in|by|such as|e\.g|i\.e|Inc|Ltd|Corp)\.$",rx))continue;
   if(line.Length<35||line.Length>420||!System.Text.RegularExpressions.Regex.IsMatch(line,term,rx))continue;
   if(!System.Text.RegularExpressions.Regex.IsMatch(line,@"\b(is|are|was|runs|provides|enables|supports|uses|displays|handles|manages|lets|helps|allows|records|captures|monitors|powers|controls|serves|connects|performs|belongs|comes|works|acts|developed|designed)\b",rx))continue;
   if(!System.Text.RegularExpressions.Regex.IsMatch(line,@"\b(process|program|application|app|service|executable|driver|software|component|utility|helper|Windows|tool|client|file manager|browser|editor)\b",rx))continue;
   if(System.Text.RegularExpressions.Regex.IsMatch(line,@"https?:|www\.|click|download|disable|uninstall|delete|password|safe to|malware|virus|end task|powershell|cmd\.exe",rx))continue;
   return "Google AI Overview\n"+line;
  }
  return null;
 }
 // If WebView startup stalls or an executing script never returns, release the hidden control on cancellation.
 static async Task AwaitBrowser(Task work,System.Threading.CancellationToken stop){
  var canceled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  using(stop.Register(()=>canceled.TrySetResult(true))){
   if(await Task.WhenAny(work,canceled.Task)!=work){
    ObserveBrowserFailure(work);
    stop.ThrowIfCancellationRequested();
   }
   await work;
  }
 }
 static async void ObserveBrowserFailure(Task task){try{await task;}catch(Exception){}}
 static async Task<string> ReadGoogle(Window dlg,Panel body,string query,System.Threading.CancellationToken stop){
  if(stop.IsCancellationRequested||!dlg.IsVisible)return null;
  var view=new Microsoft.Web.WebView2.Wpf.WebView2{Height=1,Width=480,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};
  view.CreationProperties=new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties{
   UserDataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ramwell","SearchProfileFree"),IsInPrivateModeEnabled=true};

  body.Children.Add(view);
  try{
   await AwaitBrowser(view.EnsureCoreWebView2Async(),stop);
   if(stop.IsCancellationRequested||!dlg.IsVisible)return null;
   var core=view.CoreWebView2;
   core.Settings.IsWebMessageEnabled=false;
   core.Settings.AreHostObjectsAllowed=false;
   core.Settings.IsPasswordAutosaveEnabled=false;
   core.Settings.IsGeneralAutofillEnabled=false;
   core.PermissionRequested+=(o,e)=>e.State=Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Deny;
   core.DownloadStarting+=(o,e)=>e.Cancel=true;
   core.NewWindowRequested+=(o,e)=>e.Handled=true;
   var ready=new TaskCompletionSource<bool>();
#if UI_TEST
   if(query=="FixtureMenu"){
    core.NavigationCompleted+=(o,e)=>ready.TrySetResult(e.IsSuccess);
    core.NavigateToString("<section><div role='heading'>AI Overview</div><div>FixtureMenu is [Highlight start] a Windows program for capturing screenshots [Highlight end] .&#8288;</div><ul><li>Supports a long list of shortcuts for switching views.</li></ul></section>");
   }else if(query=="FixtureOutside"){
    core.NavigationCompleted+=(o,e)=>ready.TrySetResult(e.IsSuccess);
    core.NavigateToString("<main><section><h2>AI Overview</h2><div>Loading</div></section><div><p>FixtureOutside is a Windows utility for editing documents.</p></div></main>");
   }else if(query=="FixtureApp"){
    core.NavigationCompleted+=(o,e)=>ready.TrySetResult(e.IsSuccess);
    core.NavigateToString("<section><h2>AI Overview</h2><p>FixtureApp is a Windows application that</p><p id='rest'></p><script>setTimeout(()=>document.getElementById('rest').textContent='helps in creating music.',500)</script></section>");
   }else{
#endif
   core.NavigationStarting+=(o,e)=>{
    Uri target;
    if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out target)||target.Scheme!="https"||
       target.Host!="www.google.com"||target.AbsolutePath!="/search"){
     e.Cancel=true;ready.TrySetResult(false);
    }
   };
   core.NavigationCompleted+=(o,e)=>ready.TrySetResult(e.IsSuccess);
   core.Navigate(GoogleUrl(query));
#if UI_TEST
   }
#endif
   await Task.Yield();
   if(await Task.WhenAny(ready.Task,Task.Delay(6500,stop))!=ready.Task||!ready.Task.Result)return null;
   await Task.Yield();
   for(int i=0;i<46;i++){
    stop.ThrowIfCancellationRequested();
    var script=core.ExecuteScriptAsync(ReadOverview);
    await AwaitBrowser(script,stop);
    var json=await script;
    stop.ThrowIfCancellationRequested();
    var match=OverviewText(query,new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<string>(json));
    if(match!=null)return match;
    if(i==23){
     // A single shorter search can yield an overview for an obscure executable.
     // Only retry after a normal results page, never a challenge or consent page.
     var results=core.ExecuteScriptAsync("!!document.querySelector('#search a h3,#rso a h3') && !document.querySelector('form[action*=sorry],iframe[src*=recaptcha]')");
     await AwaitBrowser(results,stop);
     if(await results!="true"||!dlg.IsVisible)return null;
     stop.ThrowIfCancellationRequested();
     ready=new TaskCompletionSource<bool>();
     string shorter="What is "+query+(query.Contains(" ")?" on Windows?":".exe used for on Windows?");
     core.Navigate("https://www.google.com/search?hl=en&q="+Uri.EscapeDataString(shorter));
     if(await Task.WhenAny(ready.Task,Task.Delay(5000,stop))!=ready.Task||!ready.Task.Result)return null;
     await Task.Yield();
    }
    await Task.Delay(300,stop);
   }
   return null;
  }catch(Exception){return null;}
  finally{body.Children.Remove(view);view.Dispose();}
 }
 static async Task<string> GoogleOverview(Window dlg,Panel body,string query,System.Threading.CancellationToken stop){
  using(var timeout=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(stop)){
   var task=ReadGoogle(dlg,body,query,timeout.Token);
   timeout.CancelAfter(16500);
   return await task;
  }
 }
 static bool OptionalApp(string name){
  switch(name.ToLowerInvariant()){
   case "chrome":case "msedge":case "firefox":case "opera":case "brave":case "discord":case "spotify":case "steam":case "chatgpt":
   case "notepad":case "winword":case "excel":case "powerpnt":case "code":case "vlc":case "mspaint":case "zoom":case "ms-teams":case "outlook":case "obs64":return true;
   default:return false;
  }
 }
 static string CloseAdvice(Row r,out bool optional){
  optional=false;
  if(r.State=="Protected"||keep.Contains(r.Name))return "This process is on your protected list. Ramwell skips it during cleanup.";
  if(r.Id==self||r.State=="Reserved")return "Windows or Ramwell needs this process, or its identity could not be verified. Avoid ending it manually.";
  if(String.Equals(r.Name,"Medal",StringComparison.OrdinalIgnoreCase)||String.Equals(r.Name,"MedalEncoder",StringComparison.OrdinalIgnoreCase))return "Keep it running if you want game clips. To stop capturing, finish saving clips and quit Medal from its tray menu.";
  if(r.State=="App open")return "Another process owns this app’s window. Close it from the app after saving your work to avoid interrupting a helper.";
  if(r.State=="Same name")return "An open window has the same process name. Ramwell cannot tell whether they belong together, so it skips cleanup.";
  if(r.Refilled)return "This task quickly reused its memory after cleanup. Ramwell will skip it for the rest of this session.";
  if(!r.CanClose||String.IsNullOrWhiteSpace(r.ImagePath))return "There’s no separate app window to close. Stopping this process could interrupt the app that started it.";
  if(!OptionalApp(KeyName(r.Name))||r.Trust=="Not trusted")return "There isn't enough information to recommend closing this window. Check the app yourself first.";
  optional=true;
  switch(r.Name.ToLowerInvariant()){
   case "chrome":case "firefox":case "brave":case "opera":case "msedge":return "Try closing unused tabs first. Check downloads, calls and unsaved forms before quitting the browser.";
   case "steam":return "Leave Steam open during a game, download or cloud save. Otherwise quit from its menu.";
   case "discord":case "zoom":case "ms-teams":return "Check for calls or screen sharing first. Closing the window may leave the app running in the tray.";
   case "obs64":return "Stop any recording or live stream and let it finish saving before quitting.";
   case "spotify":return "Closing may interrupt playback. It can also leave a background player running.";
   default:return "Save your work and check for active tasks before closing the app normally.";
  }
 }
}
