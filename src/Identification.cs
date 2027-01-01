using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Collections.Generic;

partial class Program {
 // Name matches describe a typical program. Never use them as proof of identity or permission to trim.
 static string MoreNames(string key){
  switch(key){
   case "sucrose.live.cefsharp":case "sucrose.live.webview":return "Sucrose uses an embedded browser to draw a live wallpaper on your desktop. Pausing the wallpaper can stop its animations while you play.";
   case "sucrose":case "sucrose.launcher":case "sucrose.backgroundog":case "sucrose.reportdog":case "sucrose.live":return "This name is associated with Sucrose Wallpaper Engine. It runs animated or interactive desktop backgrounds and their supporting tasks.";
   case "cefsharp":case "cefsharp.browsersubprocess":return "CefSharp lets another app display web pages using Chromium. This helper can render part of the app even when you have no browser window open.";
   case "discordsystemhelper":return "Discord uses this helper to work with Windows. It can be active alongside the main chat and voice app.";
   case "armourycrate.service":case "armourysocketserver":case "rogliveservice":return "ASUS Armoury Crate and ROG utilities use these background components for connected devices, lighting and performance profiles.";
   case "signalrgb":case "signalrgbservice":return "SignalRGB coordinates lighting effects on compatible devices. Its service can handle hardware tasks that need extra permissions.";
   case "bloody7":return "Bloody 7 configures supported gaming mice. It can manage button assignments and sensitivity profiles.";
   case "gamemanagerservice3":case "gamemanagerservice":return "Razer Game Manager tracks installed games so Razer software can apply game profiles.";
   case "rzsdkserver":case "rzsdkservice":return "Razer Chroma lets compatible games and apps control lighting on connected devices. This component connects those apps to the hardware.";
   case "rzdiagnosticservice":return "Razer Chroma uses this service to help diagnose problems with lighting integrations.";
   case "rzappmanager":case "razerexperienceservice":case "razer_elevation_service":return "This Razer helper supports the desktop software that manages gaming peripherals and profiles.";
   case "rzdevicemanager":case "rzdevicemanagerex":case "rzbtlemanager":case "rziotdevicemanager":return "Razer uses these helpers to communicate with connected peripherals and manage device settings.";
   case "rzsmartlightingdevicemanager":case "rzwdldevicemanager":case "razerwdl":return "This Razer component supports lighting effects and connected lighting devices.";
   case "rgsupdater":return "Razer Gaming Services uses this updater to check for and install software updates.";
   case "mpdefendercoreservice":return "Microsoft Defender uses this Windows service to monitor the health of its protection components. Leave it running.";
   case "sshd":return "The OpenSSH server listens for remote sign-ins and can maintain active terminal or file transfer sessions.";
   case "codex-windows-sandbox-service":return "Codex uses this service to run development tasks in an isolated Windows environment.";
   case "translucenttb":return "TranslucentTB changes how the Windows taskbar looks. Its tray process keeps the selected appearance active.";
   case "armourycrate":case "armourycrate.usersessionhelper":case "armourycrateservice":case "armouryswagent":return "ASUS Armoury Crate manages supported device profiles, lighting and performance settings.";
   case "aacambientlighting":case "lightingservice":case "asus_framework":case "asuscertservice":return "This name is associated with ASUS device software. These components can support lighting, device settings and hardware profiles.";
   case "gameinputrawinputproxy":case "gameinputredistservice":case "gameinputsvc":return "GameInput helps Windows games receive input from controllers and other devices. Keep it open during gameplay.";
   case "crossdeviceresume":case "crossdeviceservice":case "crossdeviceexperiencehost":return "Windows uses these helpers for connected devices and for continuing activity between a PC and another device.";
   case "xboxpcappft":case "xboxservice":case "xboxappservices":return "The Xbox app uses helpers for game management and connected Xbox features.";
   case "sdxhelper":return "Microsoft Office uses this helper to download and apply Office updates.";
   case "useroobebroker":return "Windows uses this broker for setup screens and prompts about completing device setup.";
   case "shellhost":return "This component helps Windows display parts of the desktop shell, such as system menus and flyouts.";
   case "codex":return "Codex is a coding assistant. Active tasks can read project files, run tools and check changes.";
   case "codex-code-mode-host":case "codex-computer-use-swift":return "This Codex helper supports tools used by active development tasks. Stopping it may interrupt the current task.";
   case "extension-host":return "An extension host runs plug-ins separately from the main app. Several editors and desktop apps use this name.";
   case "node_repl":return "This is typically an interactive Node.js process that runs JavaScript commands. Closing it can clear an active session.";
   case "appactions":return "This name is associated with handling app actions. Check the file details to see which product provides it.";
   case "dax3api":case "dolbydaxservice":return "Dolby software uses this component for audio processing and device sound profiles.";
   case "intelgraphicscommandcenter":case "igfxem":case "igcc":case "igccservice":return "Intel graphics software uses this component for display settings and graphics features.";
   case "audiosrv":case "audioses":return "These names are associated with Windows audio. Leave audio components running for calls, games and music.";
   case "onedrivestandaloneupdater":return "OneDrive uses this updater to keep the file synchronization client current.";
   case "sppsvc":return "The Software Protection service supports Windows and Microsoft software licensing.";
   case "presentationfontcache":return "This Windows component caches fonts to help desktop apps display text.";
   case "securityhealthhost":case "mssense":return "This component is associated with Windows security monitoring. Keep security components running.";
   case "wsl":case "wslrelay":return "Windows Subsystem for Linux connects Linux programs and tools with Windows. Closing it can interrupt terminal sessions.";
   case "nvidia web helper":return "This NVIDIA companion process helps provide graphics utilities and overlay controls.";
   case "teamsbootstrapper":case "msedgewebview2setup":return "This installer prepares Microsoft app components. Give the installation time to finish.";
   case "discordhookhelper32":return "Discord uses this helper to connect its in-game overlay to running games.";
   case "dawn (feather)":case "feather launcher":case "feather":return "This name can belong to Feather Client, a Minecraft launcher and mod client. Check the product details if you are not using Feather.";
   case "prismlauncher":case "modrinth app":case "curseforge":return "This game launcher manages modded game installations, downloads and separate profiles.";
   case "fortniteclient-win64-shipping":return "This is usually the Fortnite game client. A large working set is expected while playing.";
   case "minecraftlauncher":return "Minecraft Launcher handles sign-in and starts installed Minecraft versions.";
   case "freebuff":return "Freebuff is an AI desktop app for chat and coding tasks. Closing it can interrupt work in progress.";
   case "startmenuexperiencehost":return "Windows uses this process to display the Start menu and handle pinned apps.";
   case "searchapp":case "searchhost":case "searchui":return "This is the Windows search interface. It shows app, file and setting results from Start or the taskbar.";
   case "searchfilterhost":case "searchprotocolhost":return "Windows Search uses this helper to read file contents and properties for the search index.";
   case "ctfmon":return "Windows uses this component for keyboard layouts, language switching and other text input methods.";
   case "fontdrvhost":return "Windows runs font handling in this process so apps can display text.";
   case "shellexperiencehost":return "This component displays parts of the Windows desktop interface, including shell menus and panels.";
   case "sihost":return "Shell Infrastructure Host helps Windows draw desktop elements and coordinate the shell.";
   case "conhost":case "openconsole":return "This console host connects command-line programs to a terminal. Closing it could interrupt a running command.";
   case "dllhost":return "COM Surrogate runs components on behalf of other apps, such as thumbnail providers for File Explorer.";
   case "taskhostw":return "Windows uses this host to run background tasks implemented as libraries. Different copies may be doing different work.";
   case "rundll32":return "Windows uses this host to run a function from a library. Its name alone does not tell you which library is active.";
   case "wmiprvse":return "WMI Provider Host handles requests for information about the computer, including hardware and running processes.";
   case "spoolsv":return "The Windows print spooler queues print jobs and passes them to printers. Stopping it can interrupt printing.";
   case "applicationframehost":return "Windows uses Application Frame Host to show windows for some packaged apps.";
   case "systemsettings":return "This is usually Windows Settings, where you manage devices, accounts, updates and system preferences.";
   case "sgrmbroker":case "securityhealthservice":case "securityhealthsystray":case "smartscreen":case "nissrv":return "This name is associated with Windows security and protection features. Leave Windows security components running.";
   case "tiworker":case "trustedinstaller":case "mousocoreworker":case "usoclient":case "wuauclt":return "This Windows component helps check, install or maintain system updates. Its activity can increase during an update.";
   case "werfault":case "wermgr":return "Windows Error Reporting collects information after an app crashes or stops responding.";
   case "widgets":case "widgetservice":return "Windows Widgets displays information such as news and weather and can refresh it in the background.";
   case "lockapp":return "Windows uses this process to display the lock screen.";
   case "backgroundtaskhost":return "Windows runs background work for packaged apps here. A single name can represent tasks from different apps.";
   case "wudfhost":return "Windows runs some device drivers in this host. Stopping it can disconnect or disrupt a device.";
   case "lsaiso":case "secure system":return "This Windows process supports isolated security features. Keep it running.";
   case "vmmemwsl":case "vmmem":case "wslservice":case "wslhost":return "This name is associated with virtual machines or the Windows Subsystem for Linux. Memory may belong to a running Linux environment or container.";
   case "phoneexperiencehost":case "yourphone":return "Phone Link connects Windows to your phone for messages, calls and notifications.";
   case "snippingtool":case "screensketch":return "Snipping Tool captures areas of the screen for editing and sharing.";
   case "windowsterminal":return "Windows Terminal hosts command shells such as PowerShell and Command Prompt in tabs.";
   case "msiexec":return "Windows Installer installs, updates or removes software. Wait for setup to finish.";
   case "microsoftedgeupdate":case "googleupdate":case "googleupdater":return "This update helper checks for and installs newer versions of software from its publisher.";
   case "gamebar":case "gamebarftserver":case "gamebarpresencewriter":case "xboxgamebarwidgets":return "Xbox Game Bar provides the Windows gaming overlay, including capture controls and performance widgets.";
   case "gamingservices":case "gamingservicesnet":case "xboxpcapp":return "Xbox gaming components support installing and launching games on Windows.";
   case "nvdisplay.container":case "nvidia app":case "nvsphelper64":return "NVIDIA uses this component to support graphics settings, utilities or the in-game overlay.";
   case "nvidia overlay":case "nvspcaps64":case "nvsphelper":return "This NVIDIA helper supports the in-game overlay and capture controls. Recording can keep it active.";
   case "radeonsoftware":case "amdrsserv":case "amdow":case "amdrssrcext":return "This AMD graphics component supports Radeon settings, performance monitoring or recording.";
   case "rtkauduservice64":case "rtkngui64":return "Realtek audio software manages sound device settings and effects. Stopping it can disrupt audio controls.";
   case "razerappengine":case "razer synapse":case "razer central":case "razercentralservice":case "razer synapse service":return "Razer software manages device profiles, lighting, macros and settings for gaming peripherals.";
   case "lghub":case "lghub_agent":case "lghub_updater":case "logioptionsplus_agent":return "Logitech software manages device profiles and custom controls. Helpers keep those settings available in the background.";
   case "icue":case "corsair.service":return "Corsair iCUE manages connected hardware, lighting profiles and supported cooling settings.";
   case "steelseriesgg":case "steelseriesengine":case "steelseriesggclient":return "SteelSeries software manages gaming devices, audio settings and optional capture features.";
   case "msiafterburner":case "rtss":case "rtsshooksloader64":return "This performance utility can monitor graphics hardware or show frame rates and other readings over games.";
   case "epicgameslauncher":case "epicwebhelper":return "Epic Games Launcher manages the game library, downloads and updates. Its web helper displays parts of the launcher.";
   case "steamservice":case "gameoverlayui":return "This Steam component supports game installation or the in-game overlay. Leave it running while playing or updating a game.";
   case "riotclientservices":case "riotclientux":case "riotclientuxrender":return "Riot Client handles sign-in, updates and launching Riot games.";
   case "eadesktop":case "eabackgroundservice":case "eacefsubprocess":return "The EA app and its helpers manage sign-in, the game library and game downloads.";
   case "battle.net":case "battle.net helper":return "Battle.net launches Blizzard games and manages game downloads and updates.";
   case "robloxplayerbeta":case "robloxplayerlauncher":return "The Roblox player runs games and loads their assets. Memory use changes as you move between experiences.";
   case "robloxstudiobeta":return "Roblox Studio is an editor for building and testing Roblox experiences.";
   case "minecraft.windows":case "minecraft":return "Minecraft runs the game world. Save and exit through the game menu to avoid losing progress.";
   case "easyanticheat":case "easyanticheat_eos":case "beservice":case "vgc":case "vgtray":return "This name is associated with game anti-cheat software. A game may require it to stay running.";
   case "discordcanary":case "discordptb":case "discordhookhelper64":case "discordhookhelper":return "Discord uses separate processes for chat, voice and its in-game overlay.";
   case "overwolf":case "overwolfbrowser":case "overwolflauncher":return "Overwolf runs companion apps and overlays alongside games. Several helpers may display different panels.";
   case "sharex":return "ShareX captures screenshots and screen recordings. It can also edit, save and share captures.";
   case "obs-browser-page":case "obs32":return "OBS Studio records and streams video. Browser helpers display web sources in a scene.";
   case "wallpaper32":case "wallpaper64":case "webwallpaper32":return "Wallpaper Engine uses these processes to render animated desktop backgrounds.";
   case "7zfm":case "7zg":case "winrar":return "This archive tool compresses files and opens formats such as ZIP. Let extraction or compression finish before quitting.";
   case "notepad++":return "Notepad++ edits plain text and code, with support for multiple documents and syntax highlighting.";
   case "devenv":case "servicehub.host.dotnet.x64":case "msbuild":return "Microsoft development tools use this process to edit, build or analyze software projects.";
   case "dotnet":return "The .NET runtime is hosting an application or development tool. The host name does not identify the specific project.";
   case "git":return "Git tracks changes to project files. It may be running in the background for an editor or version control app.";
   case "docker desktop":case "com.docker.backend":return "Docker Desktop runs and manages containers. Active development services can depend on it.";
   case "photoshop":case "illustrator":case "lightroom":case "blender":case "figma":case "gimp":return "This creative app edits visual projects. Large images, models and previews can stay in RAM while a project is open.";
   case "acrobat":case "acrord32":case "acrocef":return "Adobe Acrobat displays and edits PDF documents. Helper processes may provide online tools and panels.";
   case "officeclicktorun":case "officec2rclient":return "Microsoft Office uses this component to install, repair and update its desktop apps.";
   case "teams":case "msteams":case "ms-teamsupdate":return "Microsoft Teams provides chat, video meetings and screen sharing. Helpers handle updates and notifications.";
   case "dropbox":case "googledrivefs":case "onedrive.sync.service":return "This background sync component keeps cloud files and local changes up to date. Check for pending transfers before quitting.";
   case "telegram":case "whatsapp":case "signal":case "slack":return "This messaging app handles conversations, calls and notifications, even while its main window is hidden.";
   case "vivaldi":case "waterfox":case "opera_gx":case "zen":case "chromium":return "This web browser can run separate processes for tabs, extensions and page rendering.";
   case "crashpad_handler":case "chrome_crashpad_handler":return "This helper collects crash information for another application. Several apps can use the same helper.";
   default:return null;
  }
 }
 // Strip only recognizable platform and version suffixes. Do not use partial brand matches.
 static string BaseProduct(string label){
  string key=KeyName(label);
  return Regex.Replace(key,@"(?:\s+(?:[\(\[]?(?:x64|x86|arm64|(?:32|64)[- ]bit)[\)\]]?|v?\d+\.\d+(?:\.\d+){0,3}))+$","").Trim();
 }
 static string ProductGuide(string label){
  string key=BaseProduct(label);
  switch(key){
   case "razer app engine":return ExplainName("razerappengine");
   case "razer chroma sdk":return ExplainName("rzsdkservice");
   case "sucrose wallpaper engine":return ExplainName("sucrose");
   case "steam client":case "steam client webhelper":return ExplainName("steam");
   case "microsoft edge webview2":case "microsoft edge webview2 runtime":return ExplainName("msedgewebview2");
   case "microsoft teams":return ExplainName("ms-teams");
   case "discord desktop":return ExplainName("discord");
   case "google chrome":return ExplainName("chrome");
   case "mozilla firefox":return ExplainName("firefox");
   case "microsoft edge":return ExplainName("msedge");
   case "microsoft onedrive":return ExplainName("onedrive");
   case "visual studio code":return ExplainName("code");
   case "obs studio":return ExplainName("obs64");
   case "epic games launcher":return ExplainName("epicgameslauncher");
   case "logitech g hub":return ExplainName("lghub");
   case "nvidia app":return ExplainName("nvidia app");
   case "windows terminal":return ExplainName("windowsterminal");
   case "vlc media player":return ExplainName("vlc");
   case "medal.tv":return ExplainName("Medal");
   default:return ExplainName(key);
  }
 }
 static string AlternateProduct(Identity info,string query){
  var title=info.Product;
  if(!info.Uncertain||!OfferGoogle(UnknownProcess,title)||title.Length<3||String.Equals(title,query,StringComparison.OrdinalIgnoreCase))return null;
  if(Regex.IsMatch(title,@"Windows.*Operating System|^Microsoft Windows$|^electron$|^node\.js$|^chromium$|^windows$|^application$",RegexOptions.IgnoreCase))return null;
  return title;
 }
 static string FileLabel(string value){
  if(String.IsNullOrWhiteSpace(value))return "";
  string s=Regex.Replace(value,@"[\s\p{Cf}\p{Cc}]+"," ").Trim();
  return s.Length>96?s.Substring(0,96):s;
 }
 sealed class Identity {
  public string Text,Source,Product="",Company="",Description="";
  public bool Uncertain;
 }
 static string KeyName(string name){
  return Regex.Replace((name??"").Trim(),@"\.exe$","",RegexOptions.IgnoreCase).ToLowerInvariant();
 }
 static Identity Identify(string name,string product,string detail,string company){
  var info=new Identity{Product=FileLabel(product),Description=FileLabel(detail),Company=FileLabel(company)};
  string direct=ProductGuide(name);
  if(direct!=null){info.Text=direct;info.Source="Local guide · Name match";return info;}
  foreach(string label in new[]{info.Product,info.Description}){
   if(label.Length<3||label.Equals(name,StringComparison.OrdinalIgnoreCase))continue;
   string known=ProductGuide(label);
   if(known!=null){
    info.Text="The file lists "+label+". "+known+(HelperRole(name)==null?"":" "+HelperRole(name));
    info.Source="Local guide · File details";return info;
   }
  }
  // A helper can carry the product name in its executable even when file metadata is empty.
  var parent=Regex.Match(KeyName(name),@"^(.+?)[ ._-]?(webhelper|browserprocess|crashreporter|crashhandler|updateservice|updater|encoder|helper|agent)$");
  if(parent.Success&&parent.Groups[1].Length>=4){
   var family=ProductGuide(parent.Groups[1].Value);
   if(family!=null){
    info.Text=family+" "+HelperRole(name);
    info.Source="Local estimate · Helper name";info.Uncertain=true;return info;
   }
  }
  string role=InferRole(name+" "+info.Product+" "+info.Description)??InferRole(info.Description)??InferRole(name);
  string helper=HelperRole(name);
  string subject=info.Product.Length>0?info.Product:info.Description;
  if(subject.Equals(name,StringComparison.OrdinalIgnoreCase))subject=info.Description.Equals(name,StringComparison.OrdinalIgnoreCase)?"":info.Description;
  info.Source=role!=null||helper!=null?"Local estimate":subject.Length>0?"File details":"Local check";
  info.Text=(subject==""?"":"The file lists “"+subject+"”. ")+(helper??role??(subject==""?UnknownProcess:"Its specific role is unclear."));
  info.Uncertain=true;
  return info;
 }
 static string HelperRole(string name){
  string key=KeyName(name);
  if(key=="hapticservice")return "Its name suggests a service for vibration or touch feedback on a connected device. The name alone does not identify the device.";
  if(key=="acpowernotification")return "Its name suggests it monitors changes to your power connection, such as plugging in a charger.";
  if(key.EndsWith("browsersubprocess")||key.EndsWith("cefsharp")||key.Contains("cefsubprocess")||key.EndsWith("webhelper")||key.Contains("browserprocess"))return "This likely displays web content inside another app, such as sign-in screens or a store.";
  if(key.EndsWith("updater")||key.EndsWith("updateservice"))return "This likely checks for or applies updates to another app.";
  if(key.EndsWith("crashreporter")||key.EndsWith("crashhandler"))return "This likely collects information after another app crashes.";
  if(key.EndsWith("launcher"))return "This likely starts another app or game and may manage updates.";
  if(key.EndsWith("encoder"))return "This may encode audio or video for recording or streaming.";
  if(key.EndsWith("helper")||key.EndsWith("agent"))return "Its name suggests a background helper for another app.";
  return null;
 }
 static Identity LocalIdentity(string name,string path){
  try{
   if(!String.IsNullOrEmpty(path)&&path.Length>3&&path[1]==':'&&path[2]=='\\'&&new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Fixed){
    var fileInfo=new FileInfo(path);
    if(fileInfo.Exists&&(fileInfo.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0){
     var details=FileVersionInfo.GetVersionInfo(path);
     return Identify(name,details.ProductName,details.FileDescription,details.CompanyName);
    }
   }
  }catch(Exception){}
  return Identify(name,null,null,null);
 }
 // Windows can deny a process handle but still expose service metadata through WMI.
 // These checks are only for an explanation. They never change a Row or its permissions.
 static string ServiceNames(int id,long start){return ServiceNames(id,start,false,null,default(DateTime));}
 static string SnapshotStamp(int id,string name,DateTime observed){
  if(id<1||String.IsNullOrWhiteSpace(name)||observed==default(DateTime))return "";
  var options=new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2)};
  using(var search=new ManagementObjectSearcher(new ManagementScope(),new ObjectQuery(
    "SELECT Name, CreationDate FROM Win32_Process WHERE ProcessId="+id.ToString(System.Globalization.CultureInfo.InvariantCulture)),options))
  using(var found=search.Get()){
   foreach(ManagementObject process in found)using(process){
    string created=process["CreationDate"] as string;
    if(String.IsNullOrEmpty(created)||KeyName(process["Name"] as string)!=KeyName(name))return "";
    DateTime birth=ManagementDateTimeConverter.ToDateTime(created).ToUniversalTime();
    return birth<=observed.ToUniversalTime()?created:"";
   }
  }
  return "";
 }
 static string ServiceNames(int id,long start,bool includeDetails,string name,DateTime observed){
  if(id<1||start<0)return "";
  try{
   string stamp=null;
   if(start==0){
    stamp=SnapshotStamp(id,name,observed);
    if(String.IsNullOrEmpty(stamp))return "";
   }else using(var proc=Process.GetProcessById(id)){
    if(proc.StartTime.ToFileTimeUtc()!=start||proc.HasExited)return "";
   }
   var options=new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2)};
   var list=new List<string>();
   using(var search=new ManagementObjectSearcher(new ManagementScope(),new ObjectQuery(
     "SELECT DisplayName, Description FROM Win32_Service WHERE ProcessId="+id.ToString(System.Globalization.CultureInfo.InvariantCulture)),options))
   using(var found=search.Get()){
    foreach(ManagementObject svc in found)using(svc){
     string title=FileLabel(svc["DisplayName"] as string);
     if(title.Length==0)continue;
     string description=svc["Description"] as string;
     if(includeDetails&&!String.IsNullOrWhiteSpace(description)&&description.Length<=240){
      description=Regex.Replace(description,@"[\s\p{Cf}\p{Cc}]+"," ").Trim();
      if(!description.StartsWith("@")&&!String.Equals(title,description,StringComparison.OrdinalIgnoreCase)
         &&!description.Contains(@":\")&&!description.Contains("://"))title+=" — "+description;
     }
     list.Add(title);
    }
   }
   if(list.Count==0)return "";
   if(start==0){
    if(stamp!=SnapshotStamp(id,name,observed))return "";
   }else using(var proc=Process.GetProcessById(id)){
    if(proc.StartTime.ToFileTimeUtc()!=start||proc.HasExited)return "";
   }
   int max=includeDetails?2:5;
   return String.Join(", ",list.Take(max))+(list.Count>max?" and "+(list.Count-max)+" more":"");
  }catch(Exception){return "";}
 }
}
