using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
partial class Program {
 static Valley valley;
 static readonly Process current=Process.GetCurrentProcess();
 static void Visible(string name,bool show){Get<UIElement>(name).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
 static void OwnUsage(){
  current.Refresh();
  Label("Own","Ramwell   "+(current.WorkingSet64/1048576.0).ToString("N0")+" MiB");
  Get<TextBlock>("Own").ToolTip="This window’s process (PID "+current.Id+"). Working set includes shared pages. Private committed memory: "+(current.PrivateMemorySize64/1048576.0).ToString("N0")+" MiB.";
 }
 static void InitSnow(){
  valley=new Valley();Get<Grid>("Playfield").Children.Add(valley);
  w.SizeChanged+=(s,e)=>TrailLayout();
  w.StateChanged+=(s,e)=>valley.Schedule();
  w.Activated+=(s,e)=>valley.Schedule();w.Deactivated+=(s,e)=>valley.Schedule();
 }
}
partial class Valley:FrameworkElement {
 const double hgt=370;
 double clock;
 readonly Stopwatch elapsed=Stopwatch.StartNew();
 readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
 public Valley(){
  IsHitTestVisible=false;
  timer.Tick+=(s,e)=>{clock=elapsed.Elapsed.TotalSeconds;InvalidateVisual();};
  IsVisibleChanged+=(s,e)=>Schedule();
  Unloaded+=(s,e)=>timer.Stop();
 }
 public void Schedule(){
  timer.Stop();var host=Window.GetWindow(this);
  if(Program.updateDialog||Mode==5||host==null||!IsVisible||host.WindowState==WindowState.Minimized||!SystemParameters.ClientAreaAnimation)return;
  timer.Interval=TimeSpan.FromMilliseconds(host.IsActive?50:150);timer.Start();
 }
 void Eyes(int space,int y){
  for(int i=-1;i<=1;i+=2){
   At(i*space,y);
   if(clock%4<.18)L("101834",3,-4,0,4,0);
   else{O("111932",0,0,4,5);Dot("FFFFFF",1,-2,1.45);}
   O("A8FC859A",i*5,7,6,3);End();
  }
 }
 void Buddy(){
  double stride=Si(clock*9),step=Si(clock*.36),rise=Math.Abs(stride)*4;
  double x=1040+step*132;
  O("@8E152340/00142145",x,332,65,11);
  At(x,331-rise,Co(clock*.36)<0?-1:1,1,3*stride);
  if(Mode==0){
   O("FEA93C",-14,-3+stride*3,14,6);O("FEA93C",14,-3-stride*3,14,6);
   O("22355A/0D1432",0,-43,39,43);O("FFFCEE/B3E6F8",0,-37,30,32);
   O("1A2943",0,-77,39,34);
   O("FFFDF6",-10,-72,20,23);O("FFFDF6",12,-72,20,23);
   Eyes(13,-73);Path("FFAB34","M-8,-67 Q1,-75 11,-66 L1,-60Z");
   At(-32,-40,1,1,35+stride*15);O("142347",0,0,9,20);End();
   At(35,-36,1,1,-34);O("1D3150",0,0,8,20);End();
   Stroke("DC2345",12,"M-32,-54 Q0,-44 32,-54");L("DA2344",12,-25,-52,-46,-27);
   Path("FF6159/BE153D","M-37,-89 Q-33,-137 16,-121 L50,-100 21,-103 37,-88Z");
   Dot("FFFBED",48,-99,10);R("FFFFF6/B7DEF3",-40,-96,80,13,6);
  }else if(Mode==1||Mode==2){
   bool cat=Mode==1;string fur=cat?"43375D/181331":"FFFFFF/E8CBF3";
   if(cat)Stroke("282040",12,"M-20,-23 Q-69,-22 -57,-53 Q-48,-68 -43,-52");
   else Dot("FFFFFF",-33,-24,13);
   O(fur,0,-32,31,31);
   for(int i=-1;i<=1;i+=2){
    At(21*i,-79,1,1,i*13);
    if(cat){Path("28203D","M-17,2 L0,-33 18,3Z");Path("FF998E","M-8,-5 L0,-23 9,-6Z");}
    else{O("FFF9FB",0,-15,12,32);O("FFAECA",0,-20,6,20);}
    End();O(fur,i*16,-6+stride*i*3,13,7);
   }
   O(fur,0,-68,39,32);
   if(cat){O("FFE389",-14,-68,8,9);O("FFE389",14,-68,8,9);Pumpkin(-23,-18,.93,0);Star(21,-96,10,12);}
   else{Blossom(-23,-91,12,0);Egg(-18,-20,1,18,2);}
   Eyes(14,-69);O("F97193",0,-60,4,3);Stroke(cat?"FEF6FF":"703C54",2,"M-6,-56 Q-2,-51 0,-56 Q3,-51 6,-56");
  }else if(Mode==3){
   for(int i=-1;i<=1;i+=2){
    for(int j=0;j<3;j++)L("AE353B",6,i*15,-25,i*(45-j*10),-11+j*6+stride*3*i);
    L("ED5639",7,i*28,-31,i*49,-56);At(i*49,-61,1,1,i*stride*19);
    Path("FFAA44/F44739","M-16,-14 L0,1 13,-17 Q24,11 0,15 Q-22,12 -16,-14Z");End();
    Dot("FF4839",17*i,-55,13);Dot("FFFFF6",17*i,-55,10);
   }
   O("FF9357/E62F39",0,-32,41,24);Eyes(17,-54);Stroke("511C47",3,"M-8,-35 Q0,-23 8,-35");
  }else{
   L("CFEFFF",3,0,-92,0,-118);Star(0,-121,10,0);
   R("B6DAFF/7C67DF",-26,-58,52,55,16);Dot("75FFFF",0,-31,7);
   for(int i=-1;i<=1;i+=2){Dot("C4EEFF",i*34,-33+stride*i*7,11);O("9D87FF",i*16,-5+stride*i*3,11,6);}
   R("E3FAFF/9375DD",-42,-99,84,55,23);R("162047/292463",-35,-92,70,40,16);
   for(int i=-1;i<=1;i+=2)O("82FFF2",i*14,-74,4,7);
   Stroke("82FFF2",2,"M-5,-66 Q0,-59 5,-66");
  }
  End();
 }
 protected override void OnRender(DrawingContext dc){
  if(Mode==5||ActualWidth<=0||ActualHeight<=0)return;
  d=dc;var art=Landscape(false);double sy=ActualHeight/hgt,sx=ActualWidth/1440;
  At(0,0,sx,sy);d.DrawImage(art,new Rect(0,0,1440,hgt));
  if(Mode==0){
   for(int i=0;i<69;i++)Dot("97ECFBFF",550+(i*293+clock*9)%890,(i*89+clock*(16+i%23))%370,1+i%3*.48);
  }else{At(682,0,.54,.40);MovingSky();End();Particles(0,1);}
  End();
  double size=Math.Min(sx,sy);
  At((1040+132*Si(clock*.36))*(sx-size),331*(sy-size),size,size);Buddy();End();d=null;
 }
}
