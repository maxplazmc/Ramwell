using System;
using System.IO;
using System.Net;
using System.Text;
using System.Security.Cryptography;

partial class Updates {
 static string DefaultSite(){
  return "https://ramwell.freebuff.site/";
 }
 internal static bool WebSource(string s){
  return s.StartsWith("https://",StringComparison.OrdinalIgnoreCase);
 }
 internal static Uri BaseAddress(string value){
  Uri uri;
  if(!Uri.TryCreate(value.Trim().TrimEnd('/')+"/",UriKind.Absolute,out uri)||
     uri.Scheme!=Uri.UriSchemeHttps||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||uri.Host=="")
   throw new ArgumentException("Enter the HTTPS folder containing Ramwell-Setup.exe.");
  return uri;
 }
 internal static byte[] Fetch(Uri uri,int limit){
  // Framework 4 builds can otherwise negotiate only legacy protocols.
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var req=(HttpWebRequest)WebRequest.Create(uri);
  req.UserAgent="Ramwell/"+assembly.GetName().Version.ToString(3);
  req.AllowAutoRedirect=false;
  req.Timeout=12000;req.ReadWriteTimeout=12000;
  req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  using(var response=(HttpWebResponse)req.GetResponse()){
   if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new InvalidDataException();
   using(var stream=response.GetResponseStream())
   using(var data=new MemoryStream()){
    byte[] chunk=new byte[16384];int n;
    while((n=stream.Read(chunk,0,chunk.Length))>0){
     if(data.Length+n>limit)throw new InvalidDataException();
     data.Write(chunk,0,n);
    }
    return data.ToArray();
   }
  }
 }
 internal static Version ParseRelease(byte[] feed){
  var parts=Encoding.ASCII.GetString(feed).Trim().Split('|');
  if(parts.Length!=3||parts[0]!="Ramwell")throw new InvalidDataException();
  using(var key=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey}))
  using(var pub=new StreamReader(assembly.GetManifestResourceStream("publickey"))){
   key.FromXmlString(pub.ReadToEnd());
   if(!key.VerifyData(Encoding.ASCII.GetBytes("Ramwell|"+parts[1]),"SHA256",Convert.FromBase64String(parts[2])))throw new InvalidDataException();
  }
  return Version.Parse(parts[1]);
 }
 static Version OnlineVersion(string source){
  return ParseRelease(Fetch(new Uri(BaseAddress(source),"ramwell-release.txt"),2048));
 }
 internal static string Stage(string source,Version expected,Func<Uri,int,byte[]> fetch){
  var root=BaseAddress(source);
  var sig=fetch(new Uri(root,"Ramwell-Setup.exe.sig"),1024);
  var data=fetch(new Uri(root,"Ramwell-Setup.exe"),32*1024*1024);
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(sourceFile),"Updates",Guid.NewGuid().ToString("N")));
  var dest=Package(dir.FullName);
  try{
   File.WriteAllBytes(dest+".sig",sig);
   File.WriteAllBytes(dest,data);
   using(var stream=File.OpenRead(dest))if(Verify(stream)!=expected)throw new InvalidDataException();
   return dest;
  }catch{Discard(dest);throw;}
 }
 static void Discard(string dest){
  if(dest==null)return;
  try{File.Delete(dest);File.Delete(dest+".sig");Directory.Delete(Path.GetDirectoryName(dest));}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 string remote,staged;
 async void Download(){
  var id=++request;var url=remote;var version=latest;
  remote=null;candidate=null;
  Set("Downloading Ramwell…","Checking the installer signature and version before installation.");
  try{
   var path=await System.Threading.Tasks.Task.Run(()=>Stage(url,version,Fetch));
   if(request!=id||!dialog.IsVisible){Discard(path);return;}
   Discard(staged);candidate=staged=path;
   Set("Ramwell "+latest+" is ready","Signature verified. Install update opens Setup for review.");
  }catch(Exception){if(id==request)Set("Download failed","Could not download or verify this release. Check your connection and try again.");}
 }
}
