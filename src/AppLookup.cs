using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

internal static class AppLookup {
 public static string Query(string name){
  if(String.IsNullOrWhiteSpace(name)||name.Length>80||name.Any(c=>Char.IsControl(c)||"\\/:*?\"<>|".Contains(c)))return null;
  name=Regex.Replace(name.Trim(),@"\.exe$","",RegexOptions.IgnoreCase);
  if(String.IsNullOrEmpty(name)||!Regex.IsMatch(name,@"^[\p{L}\p{N}][\p{L}\p{N} ._()+-]{0,79}$"))return null;
  switch(name.ToLowerInvariant()){
   case "medalencoder":case "medal":return "Medal";
   case "chrome":return "Google Chrome";
   case "msedge":case "msedgewebview2":return "Microsoft Edge";
   case "firefox":return "Mozilla Firefox";
   case "vlc":return "VLC media player";
   case "code":return "Visual Studio Code";
   case "obs64":return "OBS Studio";
   case "steamwebhelper":return "Steam";
   case "winword":return "Microsoft Word";
   case "powerpnt":return "Microsoft PowerPoint";
   case "ms-teams":return "Microsoft Teams";
   case "7zfm":return "7-Zip";
   case "notepad":return "Windows Notepad";
   case "javaw":return "Java";
   case "epicwebhelper":case "epicgameslauncher":return "Epic Games Launcher";
   case "lghub":case "lghub_agent":case "lghub_updater":return "Logitech G Hub";
   case "obs-browser-page":return "OBS Studio";
   case "radeonsoftware":return "AMD Software";
   case "robloxplayerbeta":return "Roblox";
   case "discordcanary":case "discordptb":return "Discord";
   case "msiafterburner":return "MSI Afterburner";
   default: return name.Any(Char.IsLetterOrDigit)?name:null;
  }
 }
 public class Catalog {public Package[] Packages{get;set;}}
 public class Package {public string Id{get;set;} public Info Latest{get;set;}}
 public class Info {public string Name{get;set;} public string Description{get;set;} public string Publisher{get;set;}}
 public class Article {public string title{get;set;} public string extract{get;set;} public string type{get;set;}}
 static string Key(string value){return Regex.Replace(value??"",@"[\s_-]","").ToLowerInvariant();}
 static string Flat(string value){
  return Regex.Replace(value??"", @"[\s\p{Cf}\p{Cc}]+"," ").Trim();
 }
 // Splitting on every period loses the subject when the publisher is Example Inc. or the text includes e.g.
 public static System.Collections.Generic.IEnumerable<string> Sentences(string text){
  string value=Flat(text);
  int start=0;
  foreach(Match end in Regex.Matches(value,@"[.!?]+[”""')\]]*(?=\s|$)")){
   int last=end.Index+end.Length;
   var candidate=value.Substring(start,last-start).Trim();
   if(last<value.Length&&end.Value=="."&&
      (Regex.IsMatch(candidate,@"\b(?:e\.g|i\.e|vs|Mr|Mrs|Dr|Co|Inc|Corp|Ltd|Co\. Ltd|U\.S|U\.K)\.$",RegexOptions.IgnoreCase)
       ||Regex.IsMatch(candidate,@"\b[A-Z]\.$"))&&
      (Char.IsLower(value[last+1])||value[last+1]==')'||Regex.IsMatch(candidate,@"\b(?:e\.g|i\.e|Mr|Mrs|Dr)\.$",RegexOptions.IgnoreCase)))continue;
   start=last;
   yield return candidate;
  }
 }
 static bool Fragment(string s){
  return String.IsNullOrWhiteSpace(s)||Regex.IsMatch(s,@"(?:…|\.{2,}|[,;:\-]|\b(?:that|which|the|of|is|are|to|and|or|with|for|from|by|a|an|in|such as|allows|lets|helps|can|used to|e\.g|i\.e))[\s.?!""”')\]]*$",RegexOptions.IgnoreCase);
 }
 public static bool Descriptive(string s){
  return !Fragment(s)&&s.Length<=620&&!Regex.IsMatch(s,@"(?:https?://|www\.|\b(?:click here|download now|uninstall|disable|delete|password(?! (?:managers?|safe)\b)|safe to|malware|virus|end task|powershell|cmd\.exe)\b)",RegexOptions.IgnoreCase);
 }
 static string Description(string value,bool wiki){
  var text=Flat(value);
  if(text.Length==0||text.Length>8192)return null;
  string complete="";
  foreach(var line in Sentences(text)){
   if(!Descriptive(line)||complete.Length+line.Length>420)break;
   complete=(complete+" "+line).Trim();
   if(complete.Length>=115)break;
  }
  if(complete.Length>=8)return complete;
  // Catalog entries can be short noun phrases without terminal punctuation.
  return !wiki&&text.Length>=8&&text.Length<=360&&Descriptive(text)?text:null;
 }
 public static string Match(string query,string json,bool wiki){
  if(String.IsNullOrWhiteSpace(query)||String.IsNullOrWhiteSpace(json))return null;
  var reader=new JavaScriptSerializer{MaxJsonLength=131072,RecursionLimit=16};
  if(wiki){
   var page=reader.Deserialize<Article>(json);
   if(page==null||page.type!="standard"||String.IsNullOrWhiteSpace(page.extract))return null;
   var title=Regex.Replace(page.title??"",@" \([^()]+\)$","");
   if(Key(title)!=Key(query))return null;
   var summary=Description(page.extract,true);
   if(summary==null||!Regex.IsMatch(summary,@"\b(software|application|web browser|computer program|video game|messaging platform|media player|operating system|text editor|password manager|web server|video editor|file manager|graphics editor|device driver|archive manager|programming language|email client|instant messaging|screen recorder|media server|terminal emulator|file archiver|game launcher|file sharing|audio editor|integrated development environment|word processor)\b",RegexOptions.IgnoreCase))return null;
   return "Wikipedia · "+Flat(page.title)+"\n"+summary;
  }
  var catalog=reader.Deserialize<Catalog>(json);
  if(catalog==null||catalog.Packages==null)return null;
  var packages=catalog.Packages.Where(p=>p!=null&&p.Latest!=null&&
    !String.IsNullOrWhiteSpace(p.Latest.Name)&&!String.IsNullOrWhiteSpace(p.Latest.Description)&&
    p.Latest.Description.Length<=4096).ToArray();
  // Exact displayed name wins. A unique package ID or architecture suffix is secondary evidence.
  string key=Key(query);
  if(key.Length<2)return null;
  var matches=packages.Where(p=>Key(p.Latest.Name)==key).ToArray();
  if(matches.Length==0&&key.Length>=4)matches=packages.Where(p=>
    Key(Regex.Replace(p.Latest.Name,@"\s*[\(\[]?(x64|x86|64[- ]bit|32[- ]bit|arm64)[\)\]]?$","",RegexOptions.IgnoreCase))==key||
    (Key((p.Id??"").Split('.').Last())==key && Key(p.Latest.Name).Contains(key))).ToArray();
  if(matches.Length!=1)return null;
  var match=matches[0].Latest;
  var description=Description(match.Description,false);
  if(description==null||Flat(match.Name).Length>100||Flat(match.Publisher).Length>100)return null;
  return "winget.run · "+Flat(match.Name)+(String.IsNullOrWhiteSpace(match.Publisher)?"":" by "+Flat(match.Publisher))+"\n"+description;
 }
 const string Unavailable="Lookup unavailable. Check your connection or try again.";
 const string Missing="No clear match. Try another name.";
 // Each provider gets a separate deadline. Bad JSON, a timeout or a redirect on one endpoint
 // must not prevent checking the next one. Only the requested name leaves the device.
 internal static async Task<string> TryProviders(string query,Func<bool,CancellationToken,Task<string>> fetch,CancellationToken stop){
  bool reached=false;
  foreach(bool wiki in new[]{false,true}){
   stop.ThrowIfCancellationRequested();
   try{
    string json=await fetch(wiki,stop).ConfigureAwait(false);
    stop.ThrowIfCancellationRequested();
    if(json==null)continue;
    string answer=json==""?null:Match(query,json,wiki);
    reached=true;
    if(answer!=null)return answer;
   }catch(OperationCanceledException){stop.ThrowIfCancellationRequested();}
   catch(Exception){stop.ThrowIfCancellationRequested();}
  }
  return reached?Missing:Unavailable;
 }
 public static async Task<string> Find(string query,CancellationToken stop){
  if(String.IsNullOrWhiteSpace(query)||Query(query)==null)return "No valid app name.";
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
   client.MaxResponseContentBufferSize=131072;
   client.Timeout=TimeSpan.FromSeconds(5);
   client.DefaultRequestHeaders.UserAgent.ParseAdd("Ramwell/1.0 (+https://ramwell.freebuff.site/)");
   return await TryProviders(query,async (wiki,cancel)=>{
    string url=wiki?"https://en.wikipedia.org/api/rest_v1/page/summary/"+Uri.EscapeDataString(query.Replace(' ','_')):"https://api.winget.run/v2/packages?query="+Uri.EscapeDataString(query);
    using(var response=await client.GetAsync(url,cancel).ConfigureAwait(false)){
     if(response.StatusCode==HttpStatusCode.NotFound)return "";
     if(!response.IsSuccessStatusCode)return null;
     return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
   },stop).ConfigureAwait(false);
  }
 }
}
