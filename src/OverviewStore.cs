using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

partial class Program {
 // Only used when a process panel opens. No timer or resident search engine.
 static class OverviewStore {
  internal const string Prefix="Google AI Overview\n";
  static readonly string folder=Path.GetDirectoryName(LookupPreference());
  internal static readonly string FileName=Path.Combine(folder,"free-overviews-v1.dat");
  internal static readonly string Disabled=Path.Combine(folder,"free-overviews-off.txt");
  const int MaxBytes=2*1024*1024;
  internal sealed class Entry {
   public string Id {get;set;}
   public long Utc {get;set;}
   public string Answer {get;set;}
  }
  // Match the same program and search term across restarts. Never store a
  // file path, window title, process ID, trust label or close recommendation.
  internal static string Key(string name,string path,string query){
   var value=KeyName(name)+"\n"+(path??"").ToUpperInvariant()+"\n"+(query??"").ToUpperInvariant();
   using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
  }
  static List<Entry> Read(){
   try{
    byte[] encrypted;
    using(var stream=new FileStream(FileName,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
    using(var reader=new BinaryReader(stream)){
     if(stream.Length<=0||stream.Length>MaxBytes)return null;
     encrypted=reader.ReadBytes((int)stream.Length);
    }
    var bytes=ProtectedData.Unprotect(encrypted,null,DataProtectionScope.CurrentUser);
    var items=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=6}.Deserialize<Entry[]>(Encoding.UTF8.GetString(bytes));
    return items.Where(x=>x!=null&&x.Id!=null&&x.Id.Length==44&&x.Utc>0&&x.Utc<=DateTime.MaxValue.Ticks&&
      x.Answer!=null&&x.Answer.Length<=450&&x.Answer.StartsWith(Prefix,StringComparison.Ordinal))
      .ToList();
   }catch(FileNotFoundException){return new List<Entry>();}
   catch(DirectoryNotFoundException){return new List<Entry>();}
   catch(Exception){return null;} // Never overwrite a temporarily unreadable store.
  }
  internal static Entry Find(string id,string query,DateTime now){
   var items=Read();
   if(items==null)return null;
   var item=items.FirstOrDefault(x=>x.Id==id);
   if(item==null||item.Utc>now.Ticks||!Valid(query,item.Answer))return null;
   return item;
  }
  static bool Valid(string query,string value){
   return value!=null&&value.StartsWith(Prefix,StringComparison.Ordinal)&&UsableAnswer(value)&&
     OverviewText(query,value.Substring(Prefix.Length))==value;
  }
  internal static bool Save(string id,string query,string answer,DateTime now){
   if(!Valid(query,answer))return false;
   string temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    var items=Read();
    if(items==null)return false;
    items.RemoveAll(e=>e.Id==id);
    items.Insert(0,new Entry{Id=id,Answer=answer,Utc=now.Ticks});
    string data=new JavaScriptSerializer().Serialize(items);
    byte[] encrypted=ProtectedData.Protect(Encoding.UTF8.GetBytes(data),null,DataProtectionScope.CurrentUser);
    if(encrypted.Length>MaxBytes)return false;
    Directory.CreateDirectory(folder);
    File.WriteAllBytes(temp,encrypted);
    if(File.Exists(FileName))File.Replace(temp,FileName,null);else File.Move(temp,FileName);
    return true;
   }catch(Exception){return false;}
   finally{try{File.Delete(temp);}catch(Exception){}}
  }
  internal static bool Clear(){
   try{File.Delete(FileName);return true;}catch(Exception){return false;}
  }
 }
}
