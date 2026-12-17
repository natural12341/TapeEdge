using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
namespace Tape {
class View {
 public const int W=406,H=458;
 public float dock,extent,mid=204,height=160;
 public int section=-1,pinned=-1,hover=-1,place=1,zoom=1;
 public Feed feed=new Feed();
 public Track song=new Track();
 public Image cover;
 public string message;
 public Dictionary<int,RectangleF> zones=new Dictionary<int,RectangleF>();
 public static Color ink=C("08090B"),ivory=C("F5F6F7"),gray=C("A3A6AE"),dim=C("26272C"),mint=C("54E6BD"),lilac=C("B19AFF"),gold=C("FFCD5D");
 public static Color C(string hex){return Color.FromArgb(255,Color.FromArgb(Convert.ToInt32(hex,16)));}
 public static Color[] tones={gold,lilac,mint,ivory};
 public static float[] rows={121,204,287,360},centers={121,204,252,211},heights={148,196,166,360};
 public bool codexEnabled=false;
 public static float[] sizes={.88f,1,1.18f};
 public static float Ease(float a){a=Math.Max(0,Math.Min(1,a));return a*a*(3-2*a);}
 Graphics g;
 void Fill(Color c,float x,float y,float w,float h,float r){
  if(w<=0||h<=0)return;
  using(var b=new SolidBrush(c))using(var p=Round(x,y,w,h,r))g.FillPath(b,p);
 }
 static GraphicsPath Round(float x,float y,float w,float h,float r){
  r=Math.Min(Math.Min(w,h)/2,r);var p=new GraphicsPath();
  p.AddArc(x,y,2*r,2*r,180,90);p.AddArc(x+w-2*r,y,2*r,2*r,270,90);p.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);p.AddArc(x,y+h-2*r,2*r,2*r,90,90);p.CloseFigure();return p;
 }
 void Dot(Color c,float x,float y,float r){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 void Line(Color c,float w,params float[] coords){
  var pts=new PointF[coords.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new PointF(coords[i*2],coords[i*2+1]);
  using(var p=new Pen(c,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(p,pts);
 }
 void Text(string s,float x,float cy,float w,float px,Color c,bool bold=false,int align=0){
  using(var f=new Font(bold?"Segoe UI Semibold":"Segoe UI",px,FontStyle.Regular,GraphicsUnit.Pixel))
  using(var fmt=new StringFormat{Alignment=(StringAlignment)align,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
  using(var b=new SolidBrush(c))g.DrawString(s??"",f,b,new RectangleF(x,cy-px,w,2*px),fmt);
 }
 void Ring(float x,float y,float r,Color color,float part){
  using(var p=new Pen(dim,4))g.DrawEllipse(p,x-r,y-r,r*2,r*2);
  if(part>0)using(var p=new Pen(color,4){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(p,x-r,y-r,r*2,r*2,-90,359.99f*Math.Min(1,part));
 }
 void Shape(float x,float top,float bottom,float right,float radius,float neck){
  float r=Math.Min(radius,(right-x)*.48f);
  using(var p=new GraphicsPath())using(var b=new SolidBrush(ink)){
   p.StartFigure();
   p.AddBezier(right,top-neck,right,top-neck*.37f,right-neck*.37f,top,right-neck,top);
   p.AddLine(right-neck,top,x+r,top);
   p.AddBezier(x+r,top,x+r*.38f,top,x,top+.38f*r,x,top+r);
   p.AddLine(x,top+r,x,bottom-r);
   p.AddBezier(x,bottom-r,x,bottom-.38f*r,x+.38f*r,bottom,x+r,bottom);
   p.AddLine(x+r,bottom,right-neck,bottom);
   p.AddBezier(right-neck,bottom,right-.37f*neck,bottom,right,bottom+.37f*neck,right,bottom+neck);
   p.CloseFigure();g.FillPath(b,p);
  }
 }
 static GraphicsPath EdgeCurve(float x,float y,float inset,float rad,bool flip){
  var path=new GraphicsPath();
  float start=Math.Min(inset,y),gap=y-start,corner=Math.Min(Math.Min(22,gap*.5f),(336-x)*.44f);
  path.AddBezier(407,start-25,407,start-9,398,start,382,start);
  if(corner>.05f){
   path.AddLine(382,start,336+corner,start);
   path.AddBezier(336+corner,start,336+corner*.4f,start,336,start+corner*.4f,336,start+corner);
   path.AddLine(336,start+corner,336,y-corner);
   path.AddBezier(336,y-corner,336,y-.4f*corner,336-.4f*corner,y,336-corner,y);
  }
  path.AddLine(corner>.05f?336-corner:382,y,x+rad,y);
  path.AddBezier(x+rad,y,x+.38f*rad,y,x,y+.38f*rad,x,y+rad);
  if(flip){using(var m=new Matrix(1,0,0,-1,0,0))path.Transform(m);path.Reverse();}
  return path;
 }
 void Expanded(){
  float x=336-322*extent,h=height*(.45f+.55f*extent),y=mid-h/2,rad=Math.Min(24,(336-x)*.45f);
  using(var a=EdgeCurve(x,y,73,rad,false))
  using(var b=EdgeCurve(x,-y-h,-335,rad,true))
  using(var brush=new SolidBrush(ink)){
   a.AddPath(b,true);a.CloseFigure();g.FillPath(brush,a);
  }
 }
 public static string Span(int seconds){return seconds/60+":"+(seconds%60).ToString("00");}
 float Fraction(){return song.Duration.TotalSeconds>0?(float)(song.Position.TotalSeconds/song.Duration.TotalSeconds):0;}
 void SettingsIcon(){
  Dot(hover==3||section==3?dim:ink,0,0,22);
  var color=hover==3?Color.White:C("E2E4E7");
  var outline=new PointF[36];
  float[] radii={10.2f,10.2f,7.95f,7.95f,7.95f,10.2f};
  float[] degrees={-9,9,16,30,44,51};
  for(int t=0;t<6;t++)for(int j=0;j<6;j++){
   var angle=(60*t+degrees[j]-90)*Math.PI/180;
   outline[6*t+j]=new PointF((float)Math.Cos(angle)*radii[j],(float)Math.Sin(angle)*radii[j]);
  }
  using(var pen=new Pen(color,1.7f){LineJoin=LineJoin.Round}){
   g.DrawPolygon(pen,outline);
   g.DrawEllipse(pen,-3.15f,-3.15f,6.3f,6.3f);
  }
 }
 void Rail(){
  float x=371;int n=feed.Running;
  for(int i=0;i<3;i++){
   float y=rows[i];Color tone=tones[i];
   if(hover==i||section==i&&extent>.05f)Dot(C("1B1C20"),x,y,19);
   float measure=i==0?Fraction():i==1?(n>0?Math.Min(n,3)/3f:0):feed.Current==null?0:1-(float)feed.Current.Used/100;
   if(i==2&&feed.Current!=null&&measure<.15f)tone=C("FF7E70");
   Ring(x,y,20,tone,measure);
   if(i==0){
    Line(ivory,2,x-5,y+5,x-5,y-6,x+6,y-8,x+6,y+3);
    Line(ivory,1.5f,x-5,y-3,x+6,y-5);
    Dot(ivory,x-7,y+5,3);Dot(ivory,x+4,y+3,3);
   }else if(i==1){
    using(var p=Round(x-11,y-8,22,16,5))using(var pen=new Pen(ivory,1.6f))g.DrawPath(pen,p);
    Line(ivory,1.8f,x-6,y-3,x-3,y,x-6,y+3);Line(ivory,1.8f,x,y+3,x+5,y+3);
   }else{
    using(var pen=new Pen(ivory,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(pen,x-10,y-8,20,20,150,240);
    Line(ivory,2,x,y+2,x+5,y-4);Dot(ivory,x,y+2,2);
   }
   var label=i==0?(song.Connected?Span((int)song.Position.TotalSeconds):"Музыка"):i==1?(n>0?n+" акт.":"Задачи"):feed.Current==null?"—":Math.Round(measure*100)+"%";
   Text(label,336,y+35,70,12.5f,ivory,true,1);
   zones[i]=new RectangleF(336,y-36,70,81);
  }
  float gearY=360;
  var a=g.Save();g.TranslateTransform(371,gearY);
  SettingsIcon();g.Restore(a);
  zones[3]=new RectangleF(346,gearY-25,50,50);
 }
 void Button(int id,float x,float y,float w,float h,string label,bool selected=false){
  zones[id]=new RectangleF(x,y,w,h);
  Fill(selected?ivory:hover==id?C("303238"):C("1C1D22"),x,y,w,h,Math.Min(14,h/2));
  Text(label,x,y+h/2-1,w,13,selected?ink:ivory,true,1);
 }
 void Header(string title,Color tone){
  Dot(tone,38,24,3.4f);Text(title,48,23,229,14,ivory,true);
  int id=section==3?5:4;zones[id]=new RectangleF(284,5,39,37);
  if(hover==id)Dot(dim,304,24,14);
  var c=pinned==section||hover==id?tone:gray;var a=g.Save();g.TranslateTransform(304,24);
  if(id==5){Line(c,1.6f,-4,-4,4,4);Line(c,1.6f,-4,4,4,-4);}
  else{
   if(pinned<0)g.RotateTransform(26);
   Line(c,1.6f,-4,-7,4,-7);Line(c,1.6f,-3,-7,-3,-1,-5,2,5,2,3,-1,3,-7);
   Line(c,1.6f,0,2,0,8);if(pinned==section)Fill(c,-3,-6,6,8,1);
  }
  g.Restore(a);
 }
 void Player(){
  Header("Яндекс Музыка",gold);
  Fill(C("242119"),34,48,65,65,13);
  if(cover!=null){
   var st=g.Save();using(var crop=Round(34,48,65,65,13))g.SetClip(crop,CombineMode.Intersect);
   g.DrawImage(cover,34,48,65,65);g.Restore(st);
  }else{
   for(int i=0;i<5;i++){float h=new[]{10,24,34,19,12}[i];Fill(gold,49+8*i,80-h/2,4,h,2);}
  }
  zones[10]=new RectangleF(32,44,68,72);
  if(!song.Connected){
   Text("Нет воспроизведения",110,58,210,16,ivory,true);
   Button(10,113,80,164,32,"Открыть плеер",true);
   Text(string.IsNullOrEmpty(song.Error)?"Запусти трек в Яндекс Музыке":"Нет доступа к медиасессии",32,130,290,12,gray);return;
  }
  Text(song.Title,110,52,212,16,ivory,true);Text(song.Artist,110,73,212,13,gray);
  zones[11]=new RectangleF(109,40,210,43);
  for(int k=-1;k<=1;k++){
   float x=207+k*49;int id=13+k;bool ok=k<0?song.CanPrevious:k>0?song.CanNext:song.CanToggle;
   zones[id]=new RectangleF(x-20,83,40,36);
   var color=!ok?gray:k==0?ink:ivory;
   var st=g.Save();g.TranslateTransform(x,101);
   if(k==0)Dot(hover==id?gold:ivory,0,0,16);else if(hover==id)Dot(dim,0,0,15);
   if(k<0)g.ScaleTransform(-1,1);
   if(k==0&&song.Playing){Fill(ink,-5,-6,3.4f,12,1);Fill(ink,1.6f,-6,3.4f,12,1);}
   else{
    using(var b=new SolidBrush(color))g.FillPolygon(b,new[]{new PointF(-4,-6),new PointF(6,0),new PointF(-4,6)});
    if(k!=0)Line(color,2,6,-5,6,5);
   }
   g.Restore(st);
  }
  float pos=Fraction();
  Fill(dim,36,128,232,4,2);Fill(gold,36,128,pos*232,4,2);
  if(song.CanSeek){zones[15]=new RectangleF(34,120,236,21);if(hover==15)Dot(gold,36+pos*232,130,5);}
  Text(Span((int)song.Duration.TotalSeconds),270,129,46,12,gray,false,2);
 }
 void Jobs(){
  Header("Задачи Codex",lilac);
  if(!codexEnabled){Consent();return;}
  if(feed.Jobs.Length==0){Text("Нет недавних задач",32,95,276,15,gray);return;}
  for(int i=0;i<Math.Min(3,feed.Jobs.Length);i++){
   var job=feed.Jobs[i];float y=45+i*48;
   zones[20+i]=new RectangleF(26,y-3,296,47);
   if(hover==20+i)Fill(C("19191E"),26,y-3,296,47,10);
   Dot(job.Active?lilac:job.State=="Готово"?mint:gray,39,y+12,3);
   Text(job.Title,49,y+11,250,14,ivory,true);
   var when=job.Time.ToLocalTime();
   Text((job.State=="В работе"&&!job.Active?"Недавняя":job.State)+"  ·  "+when.ToString(when.Date==DateTime.Today?"HH:mm":"dd.MM  HH:mm"),49,y+30,248,12,gray);
   Line(hover==20+i?ivory:gray,1.5f,304,y+14,309,y+19,304,y+24);
  }
 }
 void Limits(){
  Header("Лимиты Codex",mint);
  if(!codexEnabled){Consent();return;}
  if(feed.Current==null){Text("Нет свежих данных",32,71,286,17,ivory,true);Text("Обновится после ответа Codex",32,100,286,13,gray);return;}
  int index=0;
  foreach(var l in feed.Limits.Where(v=>v.Valid).Take(2)){
   float y=feed.Limits.Count(v=>v.Valid)>1?57+index*51:78;
   float part=(float)(1-l.Used/100);
   var c=part<.15?C("FF7E70"):mint;
   Text(l.Label,32,y-1,78,15,ivory,true);
   Text("до "+l.Reset.ToLocalTime().ToString("d MMM, HH:mm",new CultureInfo("ru-RU")),110,y,126,12.5f,gray);
   Text(Math.Round(100*part)+"%",239,y-3,79,22,c,true,2);
   Fill(dim,36,y+17,280,5,2.5f);Fill(c,36,y+17,part*280,5,2.5f);index++;
  }
  Text("Остаток на "+feed.Stamp.ToLocalTime().ToString("dd.MM в HH:mm"),32,145,288,12,gray);
 }
 public int monitor=0,monitors=1;
 void ActionText(int id,string caption,float x,float y,float width,Color tone){
  zones[id]=new RectangleF(x,y,width,25);
  Text(caption,x,y+12,width,12.5f,hover==id?ivory:tone,true,1);
  if(hover==id)Line(tone,1,x+8,y+24,x+width-8,y+24);
 }
 void Consent(){
  Text("Показывать названия чатов, статусы",32,54,288,14,ivory);
  Text("и лимиты из локальных файлов Codex?",32,74,288,14,ivory);
  Button(60,34,93,282,30,"Включить Codex");
  ActionText(62,"Конфиденциальность",34,126,282,gray);
 }
 void Options(){
  Header("Настройки",ivory);
  Text("Положение справа",32,51,260,13,gray);Text("Масштаб",32,117,260,13,gray);
  for(int i=0;i<3;i++){
   Button(30+i,34+i*96,66,90,32,new[]{"Сверху","По центру","Снизу"}[i],place==i);
   Button(33+i,34+i*96,132,90,32,(int)Math.Round(100*sizes[i])+"%",zoom==i);
  }
  Text("Монитор",32,184,100,13,gray);
  for(int m=0;m<monitors;m++){float width=186f/monitors;Button(40+m,134+m*width,168,width-5,32,""+(m+1),monitor==m);}
  Button(60,34,209,282,29,codexEnabled?"Локальные данные Codex · вкл":"Локальные данные Codex · выкл");
  ActionText(61,"Поддержать автора ↗",29,245,162,mint);
  ActionText(64,"Связаться ↗",195,245,124,ivory);
  ActionText(62,"Конфиденциальность",29,273,162,gray);
  ActionText(63,"Условия",195,273,124,gray);
  Button(36,34,309,282,32,"Закрыть виджет");
 }
 public int Hit(PointF pt){
  foreach(var kv in zones)if(kv.Value.Contains(pt))return kv.Key;return -1;
 }
 public bool OnPanel(PointF p){
  return section>=0&&extent>.1f&&p.X>=334-320*extent&&p.X<=339&&Math.Abs(p.Y-mid)<=height/2+7;
 }
 public void Render(Bitmap b,float scale){
  zones.Clear();
  using(g=Graphics.FromImage(b)){
   g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.ScaleTransform(scale,scale);
   float d=dock;
   float left=388-52*d,top=214-141*d,bot=244+91*d;
   if(section>=0&&extent>.005)Expanded();else Shape(left,top,bot,407,12+14*d,7+18*d);
   if(d<.55f)Dot(Color.FromArgb((int)(255*(1-d/.55f)),ivory),397-21*d,229,3);
   if(d>.32f){
    var s=g.Save();float z=(d-.32f)/.68f;
    g.TranslateTransform(406,229);g.ScaleTransform(z,z);g.TranslateTransform(-406,-229);Rail();g.Restore(s);
   }
   if(section>=0&&extent>.005){
    float wide=322*extent,h=height*(.45f+.55f*extent),x=336-wide,y=mid-h/2;
    if(extent>.15f){
     var s=g.Save();g.SetClip(new RectangleF(x+3,y+1,333-x,h-2));
     float dx=x-14,dy=mid-heights[section]/2;
     g.TranslateTransform(dx,dy);
     if(section==0)Player();else if(section==1)Jobs();else if(section==2)Limits();else Options();
     // GDI+ transforms pixels, but not our pointer rectangles. Move every panel
     // target into window space using the exact same transform as the artwork.
     foreach(int id in zones.Keys.Where(id=>id>=4).ToArray()){
      var r=zones[id];r.Offset(dx,dy);
      zones[id]=RectangleF.Intersect(r,new RectangleF(x+3,y+1,333-x,h-2));
     }
     if(!String.IsNullOrEmpty(message)){Fill(dim,28,40,296,45,12);Text(message,34,61,284,13,ivory,true,1);}
     g.Restore(s);
    }
   }
  }
 }
}
}


