using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
partial class Row {
 public string ImagePath;
 public string TrustKey{get{return string.IsNullOrEmpty(ImagePath)?"@"+Id+"-"+Start+"-"+Name:ImagePath;}}
 public string Trust{get{return Program.TrustFor(TrustKey);}}
 public string TrustInk{get{return Trust=="Trusted"?"#8DECCD":Trust=="Not trusted"?"#FFAC9E":"#ADBED8";}}
 public string TrustHint{get{return "Personal label only. No security scan or cleanup changes.\n"+(string.IsNullOrEmpty(ImagePath)?"Path unavailable. Applies only to this task for this session.":ImagePath);}}
 public void NotifyTrust(){if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs(""));}
}
partial class Program{
 static string trustFilter="All apps";
 static string trustFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ramwell","labels.txt");
 static Dictionary<string,string> trust=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public static string TrustFor(string key){string s;return trust.TryGetValue(key,out s)?s:"Unrated";}
 static void SaveLines(string target,IEnumerable<string> lines){
  string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(tmp,lines);
   if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);
  }finally{try{File.Delete(tmp);}catch(IOException){}}
 }
 static Dictionary<string,string> ReadTrust(){
  var data=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  if(File.Exists(trustFile))foreach(var line in File.ReadAllLines(trustFile)){
   if(line.Length>2&&line[1]=='|'&&(line[0]=='T'||line[0]=='N'))data[line.Substring(2)]=line[0]=='T'?"Trusted":"Not trusted";
  }
  return data;
 }
 static void LoadTrust(){trust=ReadTrust();}
 static void SetTrust(string key,string value){
  bool temporary=key.StartsWith("@");
  try{
   var data=temporary?trust:ReadTrust();
   if(value=="Unrated")data.Remove(key);else data[key]=value;
   if(!temporary){
    Directory.CreateDirectory(Path.GetDirectoryName(trustFile));
    SaveLines(trustFile,data.Select(x=>(x.Value=="Trusted"?"T|":"N|")+x.Key));
    foreach(var label in trust.Where(x=>x.Key.StartsWith("@")))data[label.Key]=label.Value;
    trust=data;
   }
  }catch(Exception ex){Note("Cannot save trust label. "+ex.Message);return;}
  foreach(var r in rows)r.NotifyTrust();
  View();
  if(temporary)Note("Windows did not provide a path. This label lasts for this running task only.");
 }
 static bool IsProtectionFilter(string option){return option=="Protected"||option=="Not protected";}
 static bool MatchesCategory(Row row,string option){
  if(IsProtectionFilter(option))return (row.State=="Protected")==(option=="Protected");
  return option=="All apps"||row.Trust==option;
 }
 static void ResetFilters(){
  scanActive=ai=only=false;
  Get<TextBox>("Search").Clear();FilterTrust("All apps");
 }
 static void UpdateEmpty(){
  bool empty=table.Items.Count==0;
  Get<StackPanel>("EmptyPanel").Visibility=empty?Visibility.Visible:Visibility.Collapsed;
  if(!empty)return;
      if(scanActive&&!rows.Any(r=>r.InScan)){
       Label("Empty",rows.Count==0?"Waiting for processes":"No processes at "+Row.ScanMinimum+" MB or more");
       Label("EmptyHelp",rows.Count==0?"Resume monitoring or wait for the next sample.":"Lower the minimum in Settings (Ctrl+,) or choose Exit scan.");return;
      }
  bool missing=trustFilter!="All apps"&&!rows.Any(x=>MatchesCategory(x,trustFilter));
  Label("Empty",missing?"No running processes marked "+trustFilter:ai?"No matching suggestions":"No matching processes");
  Label("EmptyHelp",missing&&IsProtectionFilter(trustFilter)?"Click a shield in the Protect column to change this.":missing?"Show all processes and choose a label in the Trust column.":ai?(gaming?"Gaming mode needs at least 90 quiet seconds. Try clearing your filters.":"Learning takes at least 45 seconds. Try clearing your filters."):"Clear search and filters to see all running processes.");
 }
 static void FilterTrust(string option){
  trustFilter=option;B("TrustFilter").Content=(option=="All apps"?"All apps":option)+"  ▾";View();
  if(table.Items.Count>0&&table.IsVisible)table.ScrollIntoView(table.Items[0]);
 }
 static void TrustMenu(Button anchor,Row r){
  var pop=Get<Popup>("TrustPopup");pop.IsOpen=false;pop.PlacementTarget=anchor;
  var box=Get<StackPanel>("TrustChoices");box.Children.Clear();
  var heading=new TextBlock{Text=r==null?"Trust and protection":r.Name,FontWeight=FontWeights.SemiBold,Margin=new Thickness(9,6,9,7),TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Brushes.White};
  box.Children.Add(heading);
  if(r!=null)box.Children.Add(new TextBlock{Text=string.IsNullOrEmpty(r.ImagePath)?"This task only · session label":r.ImagePath,TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(9,0,9,9)});
  string key=r==null?null:r.TrustKey;
  foreach(string option in new[]{"All apps","Trusted","Not trusted","Unrated","Protected","Not protected"}){
   if(r!=null&&(option=="All apps"||IsProtectionFilter(option)))continue;
   if(option=="Protected")box.Children.Add(new Border{Height=1,Background=Paint("415674"),Margin=new Thickness(8,5,8,5)});
   bool selected=(r==null?trustFilter:r.Trust)==option;
   int count=r==null?rows.Count(x=>MatchesOtherFilters(x)&&MatchesCategory(x,option)):0;
   var b=new Button{IsEnabled=r!=null||option=="All apps"||count>0,Content=option+(r==null?"   "+count:"")+(selected?"   ✓":""),Margin=new Thickness(0,1,0,1),Background=selected?Paint("354966"):Brushes.Transparent,Foreground=option=="Trusted"?Paint("8DECCD"):option=="Not trusted"?Paint("FFAC9E"):Brushes.White};
   b.Click+=(s,e)=>{pop.IsOpen=false;if(r==null)FilterTrust(option);else SetTrust(key,option);};box.Children.Add(b);
  }
  box.Children.Add(new TextBlock{Text=r==null?"Counts reflect current filters. Unprotected apps may still be ineligible for cleanup.":"Personal labels only. Protection and cleanup stay separate.",TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(9,8,9,5)});
  pop.IsOpen=true;
 }
}
