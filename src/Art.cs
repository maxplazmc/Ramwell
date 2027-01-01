using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

partial class Valley : FrameworkElement {
 const double PI=Math.PI;
 static double Si(double n){return Math.Sin(n);}
 static double Co(double n){return Math.Cos(n);}
 static double Limit(double a,double low,double high){return Math.Max(low,Math.Min(high,a));}
 static Point Pt(double x,double y){return new Point(x,y);}
 DrawingContext d;
 readonly Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
 readonly Dictionary<string,Pen> pens=new Dictionary<string,Pen>();
 readonly Dictionary<string,Geometry> shapes=new Dictionary<string,Geometry>();
 Brush B(string value){
  Brush b;if(colors.TryGetValue(value,out b))return b;
  bool radial=value.StartsWith("@");
  var parts=value.TrimStart('@').Split('/');
  if(parts.Length==1)b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+parts[0]));
  else{
   GradientBrush g=radial?(GradientBrush)new RadialGradientBrush():new LinearGradientBrush{StartPoint=Pt(0,0),EndPoint=Pt(0,1)};
   for(int i=0;i<parts.Length;i++)g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#"+parts[i]),(double)i/(parts.Length-1)));
   b=g;
  }
  b.Freeze();colors[value]=b;return b;
 }
 Pen P(string c,double w){
  string k=c+":"+w;
  Pen p;if(!pens.TryGetValue(k,out p)){p=new Pen(B(c),w){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};p.Freeze();pens.Add(k,p);}
  return p;
 }
 Geometry G(string s){Geometry g;if(!shapes.TryGetValue(s,out g)){g=Geometry.Parse(s);g.Freeze();shapes[s]=g;}return g;}
 void Path(string c,string s){d.DrawGeometry(B(c),null,G(s));}
 void Stroke(string c,double w,string s){d.DrawGeometry(null,P(c,w),G(s));}
 void Poly(string c,params double[] points){
  var g=new StreamGeometry();
  using(var v=g.Open()){v.BeginFigure(Pt(points[0],points[1]),true,true);for(int i=2;i<points.Length;i+=2)v.LineTo(Pt(points[i],points[i+1]),true,false);}
  g.Freeze();d.DrawGeometry(B(c),null,g);
 }
 void O(string c,double x,double y,double xR,double yR){d.DrawEllipse(B(c),null,Pt(x,y),xR,yR);}
 void Dot(string c,double x,double y,double r){O(c,x,y,r,r);}
 void R(string c,double x,double y,double width,double height,double r=0){d.DrawRoundedRectangle(B(c),null,new Rect(x,y,width,height),r,r);}
 void L(string c,double w,double x,double y,double a,double b){d.DrawLine(P(c,w),Pt(x,y),Pt(a,b));}
 void At(double x,double y,double sx=1,double sy=1,double angle=0){
  double cs=Co(angle*PI/180),sn=Si(angle*PI/180);
  d.PushTransform(new MatrixTransform(cs*sx,sn*sx,-sn*sy,cs*sy,x,y));
 }
 void End(){d.Pop();}
 void Spark(double x,double y,double size,string color){
  At(x,y,size,size);Path(color,"M0,-1 Q.07,-.1 .78,0 Q.07,.1 0,1 Q-.07,.1 -.78,0 Q-.07,-.1 0,-1Z");End();
 }
 void Star(double x,double y,double r,double turn){
  Dot("@8CFFCB54/21FFC444/00FFCA72",x,y,r*2.6);
  At(x,y,r/20,r/20,turn);
  Path("FFF3A8/FFB330","M-2,-17 Q0,-22 2,-17 L7,-8 17,-6 Q22,-5 18,-1 L11,6 12,16 Q12,20 8,18 L0,13 -9,18 Q-13,20 -12,15 L-11,6 -18,-1 Q-22,-5 -17,-6 L-7,-8Z");
  Path("FFFBCD","M0,-16 L2,-4 -14,-3 -5,-6Z");End();
 }
 BitmapSource ribbon;
 public static BitmapSource LoadPicture(string key){
  using(var s=typeof(Valley).Assembly.GetManifestResourceStream(key)){
   var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=s;bmp.EndInit();bmp.Freeze();return bmp;
  }
 }
 BitmapSource Landscape(bool full){return ribbon??(ribbon=LoadPicture("banner"+Mode));}
 public BitmapSource Thumbnail(int m){return LoadPicture("thumb"+m);}
}
