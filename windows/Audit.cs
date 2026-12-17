using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
namespace Tape{
static class Audit{
 static void Require(bool ok,string s){if(!ok)throw new Exception(s);}
 static void Save(View v,string file,PointF p,bool pointer){
  using(var b=new Bitmap(812,916,PixelFormat.Format32bppPArgb))
  using(var scene=new Bitmap(1040,1060)){
   v.Render(b,2);
   using(var g=Graphics.FromImage(scene)){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var brush=new LinearGradientBrush(new Point(0,0),new Point(640,1060),Color.Black,Color.Black)){
     brush.InterpolationColors=new ColorBlend{Colors=new[]{View.C("111421"),View.C("223B42"),View.C("43837C"),View.C("163137"),View.C("0D171F")},Positions=new[]{0f,.33f,.54f,.73f,1f}};
     g.FillRectangle(brush,0,0,1040,1060);
    }
    g.DrawImageUnscaled(b,228,72);
    if(pointer){
     var x=p.X*2+228;var y=p.Y*2+72;
     using(var wash=new SolidBrush(Color.FromArgb(95,Color.White)))g.FillEllipse(wash,x-14,y-14,28,28);
     using(var pen=new Pen(Color.FromArgb(190,Color.White),2))g.DrawEllipse(pen,x-14,y-14,28,28);
    }
   }
   scene.Save(file,ImageFormat.Png);
  }
 }
 static void Targets(View v){
  v.dock=v.extent=1;v.monitors=2;
  var checks=new[]{
   new[]{0,371,121,1,371,204,2,371,287,3,371,360,4,304,71,10,66,127,11,190,101,12,158,148,13,207,148,14,256,148,15,144,177},
   new[]{4,304,130,20,150,170,21,150,218,22,150,266},
   new[]{4,304,193},
   new[]{5,304,55,30,79,113,31,175,113,32,271,113,33,79,179,34,175,179,35,271,179,40,178,215,41,270,215,60,175,254,61,97,288,62,97,316,63,255,316,64,255,288,36,175,356}
  };
  int count=0;
  foreach(var scale in View.sizes)using(var b=new Bitmap((int)Math.Ceiling(406*scale),(int)Math.Ceiling(458*scale))){
   for(int i=0;i<4;i++){
    v.section=i;v.mid=View.centers[i];v.height=View.heights[i];v.Render(b,scale);
    var c=checks[i];
    for(int k=0;k<c.Length;k+=3){
     var point=new PointF((float)Math.Round(scale*c[k+1])/scale,(float)Math.Round(scale*c[k+2])/scale);
     Require(v.Hit(point)==c[k],"missed control "+c[k]);count++;
    }
   }
  }
  Console.WriteLine("Pointer hit checks: "+count);
  v.dock=v.extent=0;v.section=-1;
 }
 public static void Run(){
  var e=new Edge();var v=e.ui;
  v.codexEnabled=true;
  v.feed=new Feed{Stamp=DateTime.UtcNow,Limits=new[]{new Meter{Used=25,Minutes=10080,Reset=DateTime.UtcNow.AddDays(4)}},Jobs=new[]{
   new Job{Title="Панель для Windows",State="В работе",Time=DateTime.UtcNow},
   new Job{Title="Обновление портфолио",State="Готово",Time=DateTime.UtcNow.AddMinutes(-14)},
   new Job{Title="Экспорт иллюстраций",State="Готово",Time=DateTime.UtcNow.AddMinutes(-49)}}};
  v.song=new Track{Title="All Caps",Artist="Madvillain",Playing=true,Connected=true,CanSeek=true,CanNext=true,CanPrevious=true,CanToggle=true,Duration=TimeSpan.FromSeconds(133),Offset=TimeSpan.FromSeconds(52)};
  Targets(v);
  if(Environment.GetEnvironmentVariable("EDGE_HIT_ONLY")=="1")return;
  Directory.CreateDirectory("frames");
  PointF cursor=new PointF(182,229);
  int[] stops={0,10,26,47,63,102,112,148,158,195,206,224,233,269,277,328};
  PointF[] pos={new PointF(182,229),new PointF(182,229),new PointF(399,229),new PointF(399,229),new PointF(383,121),new PointF(383,121),new PointF(380,208),new PointF(380,208),new PointF(382,290),new PointF(382,290),new PointF(381,360),new PointF(381,360),new PointF(381,360),new PointF(381,360),new PointF(120,424),new PointF(120,424)};
  for(int i=0;i<328;i++){
   int k=0;while(i>=stops[k+1])k++;
   var a=pos[k];var b=pos[k+1];var t=View.Ease((i-stops[k])/(float)(stops[k+1]-stops[k]));
   cursor=new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
   if(i==221)v.pinned=3;if(i==268)v.pinned=-1;
   if(i==47)Require(v.dock>.99f&&v.extent==0,"rail must appear first");
   for(int j=0;j<2;j++)e.Input(cursor,100+i*32+j*16,16);
   Save(v,"frames/"+i.ToString("000")+".png",cursor,true);
   if(i==92||i==138||i==185||i==260){
    int id=i==92?0:i==138?1:i==185?2:3;
    Require(v.section==id&&v.extent>.99f,"wrong section "+i);
    Save(v,"panel"+id+".png",cursor,false);
   }
  }
  Require(v.dock==0,"did not close");
  Console.WriteLine("Pointer path and collapse OK");
  e.Position();using(var b=new Bitmap(406,458,PixelFormat.Format32bppPArgb)){
   v.Render(b,1);Surface.Paint(e,b);
  }
  Console.WriteLine("Layered window OK");e.Dispose();
 }
}
}
