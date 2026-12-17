using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
[assembly: System.Reflection.AssemblyTitle("TapeEdge")]
[assembly: System.Reflection.AssemblyProduct("TapeEdge")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.2.0")]
namespace Tape {
class Edge:Form{
 internal readonly View ui=new View();
 Codex data=new Codex();
 readonly Music music=new Music();
 readonly Timer clock=new Timer{Interval=45};
 readonly Stopwatch time=Stopwatch.StartNew();
 readonly NotifyIcon tray=new NotifyIcon();
 internal System.Threading.EventWaitHandle summon;
 readonly string prefs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TapeEdge","layout.txt");
 bool loading,reading,closing,dirty=true,menu,waiting;
 long last,hideAt,clearAt,nextMusic,nextScan,lastPaint,showAt;
 float scale,open,spread;
 int desired=-1;
 string display;
 int pressed=-1;
 Point origin;
 bool dragging;
 static Screen[] Screens(){return Screen.AllScreens.OrderBy(s=>s.DeviceName).ToArray();}
 void MoveTo(Screen s,int place){
  display=s.DeviceName;ui.place=place;waiting=false;
  Position();Save();dirty=true;
 }
 void DockAt(Point p,bool commit){
  var s=Screen.FromPoint(p);var r=s.WorkingArea;
  int place=p.Y<r.Top+r.Height*.32?0:p.Y>r.Top+r.Height*.68?2:1;
  if(display!=s.DeviceName||ui.place!=place){
   display=s.DeviceName;ui.place=place;Position();PaintFrame();
  }
  if(commit)Save();
 }
 Bitmap front;
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{
  get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x8000000;return p;}
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
  base.WndProc(ref m);
  if((m.Msg==0x7e||m.Msg==0x2e0||m.Msg==0x1a)&&IsHandleCreated&&!closing)BeginInvoke((Action)Position);
 }
 public Edge(){
  AutoScaleMode=AutoScaleMode.None;Text="TapeEdge";TopMost=true;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  try{
   var v=File.ReadAllText(prefs).Split(',');
   int y=int.Parse(v[0]),z=int.Parse(v[1]);if(y>=0&&y<3&&z>=0&&z<3){ui.place=y;ui.zoom=z;}
   if(v.Length>=3)display=v[2];else ui.place=1;
   ui.codexEnabled=v.Length>=4&&v[3]=="yes";
  }catch{}
  if(Environment.GetCommandLineArgs().Contains("--second-right")){
   var target=Screens().FirstOrDefault(s=>s.DeviceName.EndsWith("DISPLAY2"))??Screens().FirstOrDefault(s=>!s.Primary)??Screen.PrimaryScreen;
   display=target.DeviceName;ui.place=1;Save();
  }
  var cm=new ContextMenuStrip();
  cm.Items.Add("Настройки",null,(s,e)=>SelectPanel(3,true));
  var where=new ToolStripMenuItem("Перенести на монитор");
  cm.Items.Add(where);
  cm.Opening+=(s,e)=>{
   where.DropDownItems.Clear();
   var list=Screens();
   for(int i=0;i<list.Length;i++){
    var sc=list[i];
    where.DropDownItems.Add("Монитор "+(i+1)+(sc.Primary?" · основной":""),null,(sender,args)=>{MoveTo(sc,1);SelectPanel(3,true);});
   }
  };
  cm.Items.Add("Вернуть к правому краю здесь",null,(s,e)=>{MoveTo(Screen.FromPoint(Cursor.Position),1);SelectPanel(3,true);});
  cm.Items.Add("Свернуть",null,(s,e)=>Collapse());
  cm.Items.Add(new ToolStripSeparator());
  cm.Items.Add("Выйти из TapeEdge",null,(s,e)=>Close());
  cm.Opened+=(s,e)=>menu=true;cm.Closed+=(s,e)=>menu=false;
  tray.Text="TapeEdge";tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.ContextMenuStrip=cm;
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left){if(ui.pinned>=0)Collapse();else SelectPanel(3,true);}};
  MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)cm.Show(Cursor.Position);};
  clock.Tick+=(s,e)=>Step();
  Shown+=(s,e)=>{
   Position();tray.Visible=true;
   if(Environment.GetCommandLineArgs().Contains("--summon"))TogglePlayer();
   clock.Start();Step();
  };
 }
 void TogglePlayer(){
  if(ui.pinned==0){Collapse();return;}
  waiting=false;showAt=0;nextMusic=0;
  if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  if(!Visible)Show();
  TopMost=true;
  SelectPanel(0,true);
 }
 public void Position(){
  var screens=Screens();
  var sc=screens.FirstOrDefault(x=>x.DeviceName==display)??Screen.PrimaryScreen;
  ui.monitors=screens.Length;ui.monitor=Array.FindIndex(screens,x=>x.DeviceName==sc.DeviceName);
  var r=sc.WorkingArea;
  using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f*View.sizes[ui.zoom];
  scale=Math.Min(scale,Math.Min(r.Height/(float)View.H,r.Width/(float)View.W));
  int w=(int)Math.Ceiling(View.W*scale),h=(int)Math.Ceiling(View.H*scale);
  if(front!=null)front.Dispose();
  front=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
  Bounds=new Rectangle(r.Right-w,r.Top+(r.Height-h)*ui.place/2,w,h);dirty=true;
 }
 void PaintFrame(){
  ui.Render(front,scale);Surface.Paint(this,front);lastPaint=time.ElapsedMilliseconds;dirty=false;
 }
 void Save(){
  try{Directory.CreateDirectory(Path.GetDirectoryName(prefs));File.WriteAllText(prefs,ui.place+","+ui.zoom+","+(display??Screen.PrimaryScreen.DeviceName)+","+(ui.codexEnabled?"yes":"no"));}catch{Alert("Настройки не сохранились");}
 }
 void Alert(string s){ui.message=s;clearAt=time.ElapsedMilliseconds+2500;dirty=true;}
 async void ReadFeed(){
  if(reading)return;reading=true;
  var source=data;
  try{var feed=await Task.Run(()=>source.Scan());if(ui.codexEnabled&&source==data){ui.feed=feed;if(open>0)dirty=true;}}catch{}finally{reading=false;}
 }
 async void Poll(){
  if(loading)return;loading=true;
  try{
   Track t=await music.PollAsync();if(closing)return;
   if(!Object.ReferenceEquals(ui.song.Cover,t.Cover)){
    if(ui.cover!=null)ui.cover.Dispose();ui.cover=null;
    if(t.Cover!=null)try{
     using(var stream=new MemoryStream(t.Cover))using(var img=Image.FromStream(stream))ui.cover=new Bitmap(img,150,150);
    }catch{}
   }
   ui.song=t;if(open>0)dirty=true;
  }finally{loading=false;}
 }
 async void ControlSong(Transport command,double pos){
  if(!await music.SendAsync(command,pos))Alert("Плеер не принял команду");
  nextMusic=0;
 }
 void SelectPanel(int n,bool pin){
  ui.pinned=pin?n:-1;desired=n;hideAt=time.ElapsedMilliseconds+330;
  ui.message=null;dirty=true;
 }
 void Collapse(){desired=ui.pinned=-1;waiting=true;hideAt=0;dirty=true;}
 static float Approach(float v,float target,float step){return v<target?Math.Min(target,v+step):Math.Max(target,v-step);}
 public void Step(){
  if(front==null||closing||dragging)return;
  if(summon!=null&&summon.WaitOne(0))TogglePlayer();
  long now=time.ElapsedMilliseconds;float dt=Math.Min(40,Math.Max(1,now-last));last=now;
  var cursor=Cursor.Position;
  Input(new PointF((cursor.X-Left)/scale,(cursor.Y-Top)/scale),now,dt);
  if(open>0){
   if(now>=nextMusic){nextMusic=now+800;Poll();}
   if(ui.codexEnabled&&now>=nextScan){nextScan=now+5000;ReadFeed();}
   if(now-lastPaint>800)dirty=true;
  }
  if(ui.message!=null&&now>=clearAt){ui.message=null;dirty=true;}
  if(dirty)PaintFrame();
 }
 public void Input(PointF p,long now,float dt){
  bool dot=p.X>=387&&p.X<=406&&Math.Abs(p.Y-229)<=18;
  bool rail=open>.1f&&p.X>=330&&p.X<=407&&p.Y>=68&&p.Y<=Math.Max(388,ui.mid+ui.height/2+52);
  bool inside=dot||rail||ui.OnPanel(p);
  if(!inside){waiting=false;showAt=0;}
  if(dot&&showAt==0)showAt=now+55;
  bool trigger=inside&&!waiting&&(open>0||dot&&now>=showAt);
  if(trigger||menu||ui.pinned>=0)hideAt=now+245;
  bool show=ui.pinned>=0||(!waiting&&now<hideAt);
  int hit=open>=.97f?ui.Hit(p):-1;
  if(ui.hover!=hit){ui.hover=hit;dirty=true;}
  if(!menu&&ui.pinned<0){
   if(!show)desired=-1;
   else if(hit>=0&&hit<3&&p.X<397)desired=hit;
  }
  if(ui.pinned>=0)desired=ui.pinned;
  float before=open,old=spread,prevY=ui.mid,prevH=ui.height;
  open=Approach(open,show||spread>0?1:0,dt/(show?245f:205f));
  if(desired>=0&&open>.94f){
   if(spread==0){ui.section=desired;ui.mid=View.centers[desired];ui.height=View.heights[desired];}
   float delta=View.centers[desired]-ui.mid;
   if(ui.section!=desired&&Math.Abs(delta)>24)spread=Approach(spread,.32f,dt/125);
   if(spread<=.38f||Math.Abs(delta)<24)ui.section=desired;
   if(ui.section==desired)spread=Approach(spread,1,dt/200);
   float ease=1-(float)Math.Exp(-dt/53);
   ui.mid+=delta*ease;ui.height+=(View.heights[desired]-ui.height)*ease;
   if(Math.Abs(delta)<.3)ui.mid=View.centers[desired];
   if(Math.Abs(ui.height-View.heights[desired])<.3)ui.height=View.heights[desired];
  }else if(desired<0){
   spread=Approach(spread,0,dt/155);
   if(spread==0)ui.section=-1;
  }
  ui.dock=View.Ease(open);ui.extent=View.Ease(spread);
  bool moving=before!=open||old!=spread||prevY!=ui.mid||prevH!=ui.height;
  if(moving)dirty=true;
  clock.Interval=moving?15:open>0?32:55;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  if(pressed!=-1&&(e.Button&MouseButtons.Left)!=0){
   var p=Cursor.Position;
   if(!dragging&&(Math.Abs(p.X-origin.X)>7||Math.Abs(p.Y-origin.Y)>7)){
    dragging=true;Collapse();open=spread=ui.dock=ui.extent=0;ui.section=-1;PaintFrame();
   }
   if(dragging){Cursor=Cursors.SizeAll;DockAt(p,false);return;}
  }
  Cursor=open<.95f?Cursors.SizeAll:ui.Hit(new PointF(e.X/scale,e.Y/scale))>=0?Cursors.Hand:Cursors.Default;
 }
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);
  if(e.Button!=MouseButtons.Left||pressed==-1)return;
  int id=pressed;pressed=-1;Capture=false;
  if(dragging){dragging=false;DockAt(Cursor.Position,true);Cursor=Cursors.Default;return;}
  if(id==-2){hideAt=time.ElapsedMilliseconds+800;waiting=false;return;}
  if(ui.pinned==id){if(id==3)Collapse();else SelectPanel(id,false);}else SelectPanel(id,true);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
  var pt=new PointF(e.X/scale,e.Y/scale);int id=ui.Hit(pt);
  if(open<.95f||pt.X>=336){
   origin=Cursor.Position;pressed=open<.95f||id<0?-2:id;Capture=true;return;
  }
  if(id<0)return;
  if(spread<.8f||ui.section!=desired)return;
  if(id==4)SelectPanel(desired,ui.pinned<0);
  if(id==5)Collapse();
  if(id==10||id==11)try{Music.OpenPlayer();}catch{Alert("Открой Яндекс Музыку через «Пуск»");}
  if(id>=12&&id<=14)ControlSong(new[]{Transport.Previous,Transport.Toggle,Transport.Next}[id-12],0);
  if(id==15)ControlSong(Transport.Seek,Math.Max(0,Math.Min(1,(pt.X-36)/232)));
  if(id>=20&&id<23&&ui.feed.Jobs.Length>id-20)try{Codex.Open(ui.feed.Jobs[id-20].Id);}catch{Alert("Открой приложение Codex");}
  if(id>=30&&id<=35){if(id<=32)ui.place=id-30;else ui.zoom=id-33;Save();Position();}
  if(id>=40&&id-40<Screens().Length)MoveTo(Screens()[id-40],ui.place);
  if(id==36)Close();
  if(id==60){
   ui.codexEnabled=!ui.codexEnabled;
   data=new Codex();ui.feed=new Feed();nextScan=0;dirty=true;Save();
  }
  if(id>=61&&id<=64){
   string[] links={"https://tips.tips/000483753","https://github.com/natural12341/TapeEdge/blob/main/PRIVACY.md","https://github.com/natural12341/TapeEdge/blob/main/TERMS.md","mailto:mif@ai-forge.ru"};
   try{Process.Start(new ProcessStartInfo(links[id-61]){UseShellExecute=true});}catch{Alert("Не удалось открыть ссылку");}
  }
 }
 protected override void OnFormClosed(FormClosedEventArgs e){
  closing=true;clock.Stop();clock.Dispose();tray.Visible=false;tray.Dispose();music.Dispose();
  if(front!=null)front.Dispose();if(ui.cover!=null)ui.cover.Dispose();base.OnFormClosed(e);
 }
 [STAThread] public static void Main(string[] args){
  Surface.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if CHECK
  if(args.Length==1&&args[0]=="--check"){Audit.Run();return;}
#endif
  using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\TapeEdge_ShowPlayer_05")){
   bool fresh;using(var gate=new System.Threading.Mutex(true,@"Local\TapeEdge_MF_01",out fresh)){
    if(fresh)Application.Run(new Edge{summon=wake});
    else if(!args.Contains("--startup"))wake.Set();
   }
  }
 }
}
}

