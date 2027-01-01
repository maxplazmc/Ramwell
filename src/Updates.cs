using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;

#if RAMWELL_CMD
[assembly:AssemblyVersion("2.4.1.0")]
#else
[assembly:AssemblyVersion("2.4.2.0")]
#endif
partial class Updates {
 const string uninstall=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6FC18B3F-B89C-45C3-BC42-B38CFED729AF}_is1";
 static readonly Assembly assembly=typeof(Updates).Assembly;
 static Version Current(){
  Version v;
  if(!Version.TryParse(Registry.GetValue(uninstall,"DisplayVersion","") as string,out v))v=new Version(0,0,0);
  var installed=new Version(v.Major,v.Minor,Math.Max(0,v.Build));
#if STANDALONE
  return installed;
#else
  var running=assembly.GetName().Version;
  return running>installed?new Version(running.Major,running.Minor,running.Build):installed;
#endif
 }
 internal static Version Verify(FileStream file){
  using(var key=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey}))
  using(var pub=new StreamReader(assembly.GetManifestResourceStream("publickey")))
  using(var sig=File.OpenRead(file.Name+".sig")){
   key.FromXmlString(pub.ReadToEnd());
   if(sig.Length!=key.KeySize/8||file.Length>32*1024*1024)throw new InvalidDataException();
   using(var sha=SHA256.Create())
   using(var reader=new BinaryReader(sig)){
    if(!key.VerifyHash(sha.ComputeHash(file),CryptoConfig.MapNameToOID("SHA256"),reader.ReadBytes((int)sig.Length)))throw new InvalidDataException();
   }
   var info=FileVersionInfo.GetVersionInfo(file.Name);
   return new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart);
  }
 }
 static readonly string sourceFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ramwell","updates-folder.txt");
 internal static string Folder(){
  try{return ResolveSource(File.ReadAllText(sourceFile));}catch(Exception){return DefaultSite();}
 }
 internal static string ResolveSource(string value){
  string s=(value??"").Trim();
  if(WebSource(s))return BaseAddress(s).AbsoluteUri;
  return s.Length>0 && Path.IsPathRooted(s)?s:DefaultSite();
 }
 static void SaveFolder(string path){
  Directory.CreateDirectory(Path.GetDirectoryName(sourceFile));
  File.WriteAllText(sourceFile,path);
 }
 static string Package(string folder){return Path.Combine(folder,"Ramwell-Setup.exe");}
 internal static Version NewRelease(string folder,Version current){
  if(string.IsNullOrEmpty(folder))return null;
  try{
   if(WebSource(folder)){var available=OnlineVersion(folder);return available>current?available:null;}
   using(var f=File.OpenRead(Package(folder))){
    var v=Verify(f);return v>current?v:null;
   }
  }catch(Exception){return null;}
 }
 void SourceLabel(){
  var folder=Folder();
  Find<TextBlock>("FolderPath").Text=folder==DefaultSite()?"Official website  ·  Manual checks":"Custom source  ·  Manual checks";
  Find<TextBlock>("Source").Text=folder;
  Find<TextBox>("SiteUrl").Text=WebSource(folder)?folder:DefaultSite();
  Find<Button>("Forget").Visibility=folder==DefaultSite()?Visibility.Collapsed:Visibility.Visible;
 }
 void ChangeFolder(string path){
  try{SaveFolder(path);SourceLabel();Ready();}
  catch(Exception ex){Set("Could not change folder",ex.Message);}
 }
 void ChooseFolder(){
  using(var picker=new System.Windows.Forms.FolderBrowserDialog()){
   picker.Description="Choose the synced folder containing Ramwell-Setup.exe and its .sig file.";
   picker.ShowNewFolderButton=false;
   if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)ChangeFolder(picker.SelectedPath);
  }
 }
 Window dialog;
 string candidate;
 Version latest;
 T Find<T>(string name) where T:class{return dialog.FindName(name) as T;}
 void Set(string title,string detail){
  Find<TextBlock>("Headline").Text=title;
  Find<TextBlock>("Detail").Text=detail;
  Find<Button>("Install").Content=remote!=null?"Download":"Install update";
  Find<Button>("Install").Visibility=candidate==null&&remote==null?Visibility.Collapsed:Visibility.Visible;
 }
 int request;
#if UI_TEST
 internal static int searches;
#endif
 async void Search(string chosen){
#if UI_TEST
  searches++;
#endif
  int id=++request;
  remote=null;candidate=null;latest=Current();
  Find<TextBlock>("Current").Text=latest.Major==0?"No installation found":"Current   "+latest.ToString(3);
  Set("Checking for updates…","Looking for verified releases.");
  Version published=null; Version best=latest;string pathFound=null;
  int failed=0,seen=0;bool folderFailed=false,siteFailed=false;string website=null;
  try{
  await System.Threading.Tasks.Task.Run(()=>{
  Action<string> inspect=path=>{
   try{
    using(var f=File.OpenRead(path)){
     var version=Verify(f);seen++;
     if(version>best){website=null;best=version;pathFound=path;}
    }
   }catch(Exception){failed++;}
  };
  if(chosen!=null)inspect(chosen);
  else{
#if STANDALONE
   inspect(bundled);
#endif
   string folder=Folder();
   if(WebSource(folder)){
    try{var online=OnlineVersion(folder);published=online;seen++;if(online>best){best=online;website=folder;}}
    catch(Exception){siteFailed=true;}
   }else if(folder!=""){int before=failed;inspect(Package(folder));folderFailed=failed>before;}
   string downloads=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null) as string;
   foreach(var dir in new[]{AppDomain.CurrentDomain.BaseDirectory,downloads??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")}.Distinct(StringComparer.OrdinalIgnoreCase)){
    try{if(Directory.Exists(dir))foreach(var file in Directory.EnumerateFiles(dir,"Ramwell-Setup*.exe"))inspect(file);}catch(IOException){failed++;}catch(UnauthorizedAccessException){failed++;}
   }
  }
  });
  }catch(Exception){if(request==id)Set("Check failed","Choose a local update file or try again.");return;}
  if(request!=id||!dialog.IsVisible)return;
  remote=website;candidate=pathFound;latest=best;
  if(remote!=null){Set("Ramwell "+latest+" is available","Choose Download to get the signed installer. You can review it before installation.");return;}
  if(candidate!=null)Set("Ramwell "+latest+" is ready","Signature verified. Install update opens Setup for review. Close other copies of Ramwell first.");
  else if(siteFailed)Set("Website check failed","Could not verify the release information. Check your connection and the public HTTPS address.");
  else if(folderFailed)Set("Check your update folder","Could not verify Ramwell-Setup.exe and its .sig file. Make sure both files have synced.");
  else if(chosen!=null&&failed>0&&seen==0)Set("Could not verify an update","This check needs both the setup file and its matching .exe.sig. Extract the complete Ramwell update ZIP and choose its installer.");
  else if(published!=null)Set("No newer version found","Website version "+published.ToString(3)+"  ·  Installed "+latest.ToString(3)+". No newer signed installer was found.");
  else if(seen>0)Set("No newer version found","No verified release newer than "+latest.ToString(3)+" was found in the sources checked. No changes were made.");
  else Set("No local update found","Enter the public website address below to check for online updates.");
 }
 void Install(){
  if(remote!=null){Download();return;}
  if(candidate==null||latest<=Current()){Ready();return;}
  try{
   using(var file=File.OpenRead(candidate)){
    if(Verify(file)!=latest)throw new InvalidDataException("The update changed. Check again.");
#if STANDALONE
    setup=
#endif
    Process.Start(new ProcessStartInfo(file.Name){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file.Name)});
   }
   if(staged==candidate)staged=null;
   dialog.DialogResult=true;
  }catch(Exception ex){candidate=null;Set("Setup could not start",ex.Message);}
 }
 void Ready(){
  request++;
  candidate=null;remote=null;latest=Current();
  Find<TextBlock>("Current").Text=latest.Major==0?"No installation found":"Current   "+latest.ToString(3);
  Set("Check for updates","Choose Check now to look for newer releases, or choose an installer file. Ramwell only checks when you ask.");
 }
 public bool Open(Window owner){
  dialog=(Window)XamlReader.Load(assembly.GetManifestResourceStream("updates"));
  if(owner!=null){dialog.Owner=owner;dialog.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
  var urlBox=Find<TextBox>("SiteUrl");
  urlBox.GotKeyboardFocus+=(s,e)=>urlBox.SelectAll();
  urlBox.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Find<Button>("UseWebsite").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  Find<Button>("UseWebsite").Click+=(s,e)=>{
   try{ChangeFolder(BaseAddress(Find<TextBox>("SiteUrl").Text).AbsoluteUri);}
   catch(ArgumentException ex){Set("Check the website address",ex.Message);}
  };
  dialog.Closed+=(s,e)=>{request++;Discard(staged);};
  SourceLabel();Find<Button>("PickFolder").Click+=(s,e)=>ChooseFolder();Find<Button>("Forget").Click+=(s,e)=>ChangeFolder(DefaultSite());
  Find<Button>("Browse").Click+=(s,e)=>{
   var picker=new OpenFileDialog{Filter="Ramwell setup (Ramwell-Setup*.exe)|Ramwell-Setup*.exe"};
   if(picker.ShowDialog(dialog)==true)Search(picker.FileName);
  };
  Find<Button>("Scan").Click+=(s,e)=>Search(null);
  Find<Button>("Install").Click+=(s,e)=>Install();
  Ready();
#if STANDALONE
  dialog.ContentRendered+=(s,e)=>Search(bundled);
#endif
  return dialog.ShowDialog()==true;
 }
#if STANDALONE
 string bundled;
 Process setup;
 internal static string Unpack(string dir){
  Directory.CreateDirectory(dir);
  string dest=Path.Combine(dir,"Ramwell-Setup.exe");
  foreach(string resource in new[]{"installer","signature"})
   using(var input=assembly.GetManifestResourceStream(resource))
   using(var output=new FileStream(dest+(resource=="signature"?".sig":""),FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
  using(var stream=File.OpenRead(dest)){
   if(Verify(stream).ToString(3)!=assembly.GetName().Version.ToString(3))throw new InvalidDataException("Version mismatch.");
  }
  return dest;
 }
 [STAThread]static void Main(){
  new Application();
  string dir=Path.Combine(Path.GetTempPath(),"Ramwell-"+Guid.NewGuid().ToString("N"));
  var updater=new Updates();
  try{
   updater.bundled=Unpack(dir);
   updater.Open(null);
   if(updater.setup!=null)using(updater.setup)updater.setup.WaitForExit();
  }catch(Exception e){MessageBox.Show("Could not start the updater. "+e.Message,"Ramwell");}
  finally{
   try{
    File.Delete(Path.Combine(dir,"Ramwell-Setup.exe.sig"));
    File.Delete(Path.Combine(dir,"Ramwell-Setup.exe"));
    Directory.Delete(dir);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
#endif
}
