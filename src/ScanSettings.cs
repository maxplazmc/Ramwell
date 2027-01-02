using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

partial class Row {
 // The scan covers all processes, even when cleanup is unsafe or unavailable.
#if RAMWELL_CMD
 internal const int DefaultMinimum=64;
#else
 internal const int DefaultMinimum=15;
#endif
 internal static int ScanMinimum=DefaultMinimum;
 public bool InScan {get{return MB>=ScanMinimum;}}
}

partial class Program {
 const int MaxMinimum=512,DefaultTrigger=85;
 static bool scanActive,reviewing;
 static string ScanPath(){return Path.Combine(Path.GetDirectoryName(file),edition+"-scan.txt");}
 static bool ReadNumber(string text,int min,int max,out int value){
  return int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out value)
   &&value>=min&&value<=max;
 }
 static void LoadScanSettings(){
  int minimum=Row.DefaultMinimum,trigger=DefaultTrigger;
  try{
   var saved=File.ReadAllLines(ScanPath());
   int n;
   if(saved.Length>=1&&ReadNumber(saved[0],0,MaxMinimum,out n))minimum=n;
   if(saved.Length>=2&&ReadNumber(saved[1],70,98,out n))trigger=n;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  Row.ScanMinimum=minimum; limit.Value=trigger;
  Label("Threshold",trigger+"%");
 }
 static bool SaveScanSettings(int minimum,int trigger){
  if(minimum<0||minimum>MaxMinimum||trigger<70||trigger>98)return false;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(ScanPath()));
   SaveLines(ScanPath(),new[]{minimum.ToString(),trigger.ToString()});
   return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static int savedTrigger;
 static void InitScan(){
  LoadScanSettings();
  // Avoid disk writes on every mouse movement while dragging the dashboard slider.
  savedTrigger=(int)limit.Value;
  Action saveTrigger=()=>{
   int trigger=(int)limit.Value;
   if(savedTrigger==trigger)return;
   if(SaveScanSettings(Row.ScanMinimum,trigger))savedTrigger=trigger;
   else Note("Auto-clean trigger changed for this session only.");
  };
  limit.LostMouseCapture+=(s,e)=>saveTrigger();
  limit.LostKeyboardFocus+=(s,e)=>saveTrigger();
  limit.KeyUp+=(s,e)=>saveTrigger();
  B("Settings").Click+=(s,e)=>OpenSettings();
  B("SmartScan").Click+=(s,e)=>{
   if(locked)return;
   bool entering=!scanActive;
   ResetFilters();
   scanActive=entering;
   table.SelectedItem=null;
   View();Note("");
   if(table.Items.Count>0)table.ScrollIntoView(table.Items[0]);
   if(entering)Refresh();
  };
 }
 static string ScanSummary(int count,int total,int minimum){
  return count+" of "+total+" processes   ·   "+(minimum==0?"All sizes":minimum+" MB and up");
 }
 static void ScanHeader(){
  var button=B("SmartScan");
  button.Content=scanActive?"Exit scan":"Smart scan";
  button.SetResourceReference(Control.BackgroundProperty,scanActive?"ActiveColor":"ButtonColor");
  button.ToolTip=scanActive?"Return to the full process list.":("Clear filters and show every process using at least "+Row.ScanMinimum+" MB. Change the minimum in Settings.");
  if(!scanActive)return;
  Label("Learn",paused?"Scan paused":"Smart scan");
  Label("Detail",ScanSummary(rows.Count(r=>r.InScan),rows.Count,Row.ScanMinimum)+"   ·   "+table.Items.Count+" shown");
 }
 static Window ScanWindow(string resource){
  var dlg=(Window)XamlReader.Load(typeof(Program).Assembly.GetManifestResourceStream(resource));
  dlg.Owner=w;dlg.Resources.MergedDictionaries.Add(w.Resources);dlg.FontFamily=w.FontFamily;
  dlg.Width=Math.Min(dlg.Width,SystemParameters.WorkArea.Width);
  dlg.MaxHeight=SystemParameters.WorkArea.Height-14;
  return dlg;
 }
 static void OpenSettings(){
  if(locked||touring||choosing)return;
  var dialog=ScanWindow("scansettings");
  Func<string,TextBlock> label=name=>(TextBlock)dialog.FindName(name);
  Func<string,Button> button=name=>(Button)dialog.FindName(name);
  label("EditionName").Text=edition=="Ramwell"?"Ramwell Free":edition;
  var input=(TextBox)dialog.FindName("MinimumInput");
  var slider=(Slider)dialog.FindName("MinimumSlider");
  var trigger=(Slider)dialog.FindName("Trigger");
  var compact=(CheckBox)dialog.FindName("Compact");
  var presets=new[]{0,15,32,64,128};
  bool changing=false;
  Action<string> error=text=>{
   label("ErrorText").Text=text;
   label("ErrorText").Visibility=text.Length==0?Visibility.Collapsed:Visibility.Visible;
  };
  Action validate=()=>{
   int min;
   bool valid=ReadNumber(input.Text,0,MaxMinimum,out min);
   button("Save").IsEnabled=valid;
   error(valid?"":"Enter a whole number from 0 to "+MaxMinimum+" MB.");
   if(valid){
    changing=true;slider.Value=min;changing=false;
    label("Preview").Text=ScanSummary(rows.Count(r=>r.MB>=min),rows.Count,min);
   }else label("Preview").Text="Enter a valid minimum to preview the scan.";
   foreach(int n in presets){
    var preset=button("Preset"+n);
    preset.SetResourceReference(Control.BackgroundProperty,valid&&min==n?"ActiveColor":"ButtonColor");
    if(valid&&min==n)preset.SetResourceReference(Control.ForegroundProperty,"AccentColor");
    else preset.Foreground=Brushes.White;
   }
  };
  input.TextChanged+=(s,e)=>validate();
  input.GotKeyboardFocus+=(s,e)=>input.SelectAll();
  slider.ValueChanged+=(s,e)=>{if(!changing)input.Text=((int)slider.Value).ToString();};
  foreach(int n in presets){
   int value=n;
   button("Preset"+n).Click+=(s,e)=>input.Text=value.ToString();
  }
  trigger.ValueChanged+=(s,e)=>label("TriggerValue").Text=((int)trigger.Value)+"%";
  trigger.IsEnabled=!automatic;
  if(automatic)label("TriggerHint").Text="Stop auto-clean before changing its trigger. Existing approvals still apply when the scan minimum changes.";
  button("Defaults").Click+=(s,e)=>{
   input.Text=Row.DefaultMinimum.ToString();
   if(!automatic)trigger.Value=DefaultTrigger;
   compact.IsChecked=false;
  };
  button("Save").Click+=(s,e)=>{
   int min;
   if(!ReadNumber(input.Text,0,MaxMinimum,out min))return;
   int percent=automatic?(int)limit.Value:(int)trigger.Value;
   if(!SaveScanSettings(min,percent)){error("Could not save settings. Check the Ramwell folder permissions.");return;}
   Row.ScanMinimum=min;limit.Value=percent;savedTrigger=percent;
   if(compact.IsChecked.Value!=dense)ToggleRows();
   foreach(var r in rows)r.Update(r);
   dialog.DialogResult=true;
  };
  trigger.Value=limit.Value;label("TriggerValue").Text=limit.Value+"%";
  compact.IsChecked=dense;input.Text=Row.ScanMinimum.ToString();
  locked=true;
  try{
   if(dialog.ShowDialog()==true){
    if(page=="Insights")Report();
    Note("Settings saved. Smart scan includes processes using "+Row.ScanMinimum+" MB or more.");
   }
  }finally{locked=false;View();}
 }

 static List<Row> ReviewCleanup(List<Row> candidates,bool smart){
  var dlg=ScanWindow("review");
  var list=(StackPanel)dlg.FindName("ReviewRows");
  var apply=(Button)dlg.FindName("TrimChosen");
  var toggle=(Button)dlg.FindName("ToggleAll");
  ((TextBlock)dlg.FindName("ReviewTitle")).Text=smart?"Review smart clean":"Review cleanup";
  ((TextBlock)dlg.FindName("ReviewInfo")).Text=smart?
   "Only quiet background tasks using at least "+Row.ScanMinimum+" MB are suggested. Ramwell checks them again before trimming.":
   "Review the background processes you picked. Ramwell checks them again before trimming.";
  var choices=new List<CheckBox>();
  bool bulk=false;
  Action update=()=>{
   if(bulk)return;
   int n=choices.Count(x=>x.IsChecked==true);
   apply.IsEnabled=n!=0;
   apply.Content="Trim RAM ("+n+")";
   toggle.Content=n==choices.Count?"Clear all":"Select all";
  };
  foreach(var r in candidates){
   var item=new CheckBox{Tag=r,Content=r.Name+"   ·   PID "+r.Id+"   ·   "+r.MB.ToString("N1")+" MB",
    ToolTip=smart?r.Why:Usage(r),IsChecked=true,Foreground=Brushes.White,
    VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7,0,0,0),Margin=new Thickness(7,8,7,8)};
   choices.Add(item);list.Children.Add(item);
   item.Checked+=(s,e)=>update();item.Unchecked+=(s,e)=>update();
  }
  update();
  toggle.Click+=(s,e)=>{
   bool pick=choices.Any(x=>x.IsChecked!=true);
   bulk=true;foreach(var x in choices)x.IsChecked=pick;bulk=false;update();
  };
  apply.Click+=(s,e)=>dlg.DialogResult=true;
  reviewing=true;
  try{
   if(dlg.ShowDialog()!=true)return null;
   return choices.Where(x=>x.IsChecked==true).Select(x=>(Row)x.Tag).ToList();
  }finally{reviewing=false;}
 }
}
