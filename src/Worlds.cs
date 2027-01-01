using System;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
partial class Valley {
 public int Mode;
 public static string[] Names={"Christmas","Halloween","Easter","Summer","Galaxy","Focus"};
 public static string[] Accent={"8CEBD6","FFBB73","FFC7DB","FFDC80","C9B5FF","A1DEFF"};
 public void Choose(int m){
  if(Mode!=m){Mode=m;ribbon=null;}

  Schedule();InvalidateVisual();
 }
 void Pumpkin(double x,double y,double s,double spin){
  At(x,y,s,s,spin);
  Stroke("4B6026",4,"M0,-10 Q-4,-17 4,-20");
  O("FFA022/D84A10",0,0,18,14);O("FFBC3B/FF6215",0,0,12,14);
  Path("441340","M-13,-1 L-9,-8 -5,-2Z M13,-1 L9,-8 5,-2Z M-11,3 Q0,16 11,3 L4,5 4,7 0,7 -1,4Z");
  End();
 }
 void Egg(double x,double y,double s,double spin,int color){
  At(x,y,s,s,spin);
  Path(color%3==0?"FFF1BC/FFA834":color%3==1?"FFDCEC/FF6598":"DCFBFF/2FCCD1","M0,-17 C12,-17 22,16 0,16 C-22,16 -12,-17 0,-17");
  Stroke("FFF9E8",3,"M-12,1 L-6,-4 0,1 6,-4 12,1 M-10,9 L10,9");
  Dot("FFFFFF",-3,-10,1.7);Dot("FFFFFF",3,-10,1.7);End();
 }
 void Blossom(double x,double y,double r,int n){
  At(x,y,r,r);
  for(int i=0;i<5;i++)Dot(n%3==0?"FF9ABC":n%3==1?"FFF0E3":"C5B0FF",Si(i*1.26)*.55,Co(i*1.26)*.55,.47);
  Dot("FFD654",0,0,.4);End();
 }
 void MovingSky(){
  for(int i=0;i<8;i++){
   double x=(clock*(23+i*3)+i*287)%1590-75,y=235+Math.Sin(i*11+clock*.52)*39+(i%3)*63;
   if(Mode==1){
    At(x,y,.88,.85+.37*Si(clock*8+i));Path("24102F","M-31,-8 Q-22,-17 -5,-4 L-5,-10 0,-6 6,-10 6,-4 Q26,-18 32,-8 Q18,-8 18,3 Q7,1 1,11 Q-3,1 -14,3 Q-21,-9 -31,-8Z");End();
   }else if(Mode==2){
    At(x,y+169,.35+Co(clock*7+i)*.29,.75);
    O("F35498",-9,0,10,14);O("FFA7B7",9,0,10,14);O("593962",0,0,2,11);End();
   }else if(Mode==3){
    At(x,y,1,.6+Si(clock*4+i)*.33);Stroke("18284B",3,"M-18,-5 Q-6,-7 0,3 Q6,-7 18,-5");End();
   }else if(Mode==4){
    L("8FE3EDFF",1.6,x-89,y-24,x,y);Spark(x,y,8,"FEF4FF");
   }
  }
 }
 void Particles(int start,int end){

  int count=26;
  for(int i=0;i<count;i++){
   double x=(i*157+clock*8+Si(clock*.65+i)*26+1440)%1440,y=(i*107+clock*(22+i%13))%hgt;
   if(Mode==1){Dot("@FFFFC693/00FF6232",x,hgt-y,5);Dot("FFFFAF6A",x,hgt-y,1.35);}
   else if(Mode==2){At(x,y,1,1,clock*55+i*45);O("C0FFD7DF",0,0,2.5,5);End();}
   else if(Mode==3){d.DrawEllipse(B("20B8FFFF"),P("94FCFFFF",1),Pt(x,hgt-y),3+i%7,3+i%7);}
   else Spark(x,y,4+Si(clock+i)*3,"AFBFFFFF");
  }
 }
}
