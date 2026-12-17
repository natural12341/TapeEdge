using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace Tape {
class Job {
 public string Id,Title,State;
 public DateTime Time;
 public bool Active {get{return State=="В работе" && DateTime.UtcNow-Time<TimeSpan.FromMinutes(40);}}
}
class Meter {
 public double Used;
 public int Minutes;
 public DateTime Reset;
 public string Label {get{return Minutes==10080?"Неделя":Minutes==1440?"Сутки":Minutes%60==0?Minutes/60+" ч":Minutes+" мин";}}
 public bool Valid {get{return Reset>DateTime.UtcNow;}}
}
class Feed {
 public Job[] Jobs=new Job[0];
 public Meter[] Limits=new Meter[0];
 public DateTime Stamp;
 public int Running {get{return Jobs.Count(j=>j.Active);}}
 public Meter Current {get{return Limits.FirstOrDefault(l=>l.Valid);}}
}
class Codex {
 readonly string root=Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
 readonly JavaScriptSerializer json=new JavaScriptSerializer();
 readonly Dictionary<string,string> names=new Dictionary<string,string>();
 readonly Dictionary<string,Entry> cache=new Dictionary<string,Entry>();
 readonly Dictionary<string,Entry> ticks=new Dictionary<string,Entry>();
 class Entry {
  public long Version;
  public Job Job;
  public bool Skip;
  public DateTime Stamp;
  public Meter[] Limits;
 }
 long indexVersion;
 static object Val(Map m,string k){object o;return m!=null&&m.TryGetValue(k,out o)?o:null;}
 static string Str(Map m,string k){return Val(m,k) as string??"";}
 static string Tail(string path,int bytes,bool first){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return "";
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   int n=(int)Math.Min(f.Length,bytes);
   long offset=first?0:f.Length-n;
   f.Position=offset;
   byte[] b=new byte[n];int got=0,r;
   while(got<n&&(r=f.Read(b,got,n-got))>0)got+=r;
   string text=Encoding.UTF8.GetString(b,0,got);
   return offset==0?text:text.Substring(text.IndexOf('\n')+1);
  }
 }
 // Windows may keep the directory's last-write time frozen while Codex
 // holds its append handle. Compare open-file lengths and record times.
 Entry Clock(FileInfo f){
  Entry tick;
  long version=f.LastWriteTimeUtc.Ticks;
  try{
   using(var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))version^=stream.Length;
   if(ticks.TryGetValue(f.Name,out tick)&&tick.Version==version)return tick;
   var text=Tail(f.FullName,8192,false);
   var stamp=f.LastWriteTimeUtc;
   int n=text.LastIndexOf("{\"timestamp\":\"",StringComparison.Ordinal);
   if(n>=0){
    n+=14;int end=text.IndexOf('"',n);DateTime parsed;
    if(end>n&&end-n<48&&DateTime.TryParse(text.Substring(n,end-n),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out parsed))stamp=parsed;
   }else if(ticks.ContainsKey(f.Name))stamp=DateTime.UtcNow;
   return ticks[f.Name]=new Entry{Stamp=stamp,Version=version};
  }catch{return new Entry{Stamp=f.LastWriteTimeUtc,Version=version};}
 }
 void Index(){
  var path=Path.Combine(root,"session_index.jsonl");
  var stamp=File.GetLastWriteTimeUtc(path).Ticks;
  if(stamp==indexVersion||!File.Exists(path))return;
  foreach(string line in Tail(path,2097152,false).Split('\n')){
   if(line.Length<12||line.Length>16000)continue;
   try{var item=json.Deserialize<Map>(line);var name=Str(item,"thread_name").Replace('\r',' ').Replace('\n',' ').Trim();
    if(name.Length>0)names[Str(item,"id")]=name;
   }catch{}
  }
  indexVersion=stamp;
 }
 static Meter Limit(Map m){
  if(m==null||Val(m,"used_percent")==null||Val(m,"resets_at")==null)return null;
  var minutes=Convert.ToInt32(Val(m,"window_minutes"));
  if(minutes<=0)return null;
  return new Meter{Used=Math.Max(0,Math.Min(100,Convert.ToDouble(m["used_percent"]))),Minutes=minutes,Reset=DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(m["resets_at"])).UtcDateTime};
 }
 Entry Read(FileInfo file,string id,Entry old){
  var e=new Entry{Version=file.LastWriteTimeUtc.Ticks};
  if(old==null){
   string head=Tail(file.FullName,16384,true).Split('\n')[0];
   e.Skip=head.Contains("\"source\":{\"subagent\"")||head.Contains("\"source\":\"exec\"")||head.Contains("\"source\":\"memory");
   if(e.Skip)return e;
  }else if(old.Skip){e.Skip=true;return e;}
  var job=e.Job=new Job{Id=id,Time=file.LastWriteTimeUtc,State="Недавняя"};
  bool state=false;
  // Only process metadata of turn boundaries and usage records. Never deserialize chat messages.
  var lines=Tail(file.FullName,old==null?1048576:262144,false).Split('\n');
  for(int i=lines.Length-1;i>=0;i--){
   var line=lines[i];
   if(line.Length<50||line.Length>65536)continue;
   var part=line.Substring(0,Math.Min(line.Length,153));
   if(!part.Contains("\"type\":\"event_msg\""))continue;
   if(!state){
    if(part.Contains("\"type\":\"task_complete\""))job.State="Готово";
    else if(part.Contains("\"type\":\"turn_aborted\""))job.State="Прервана";
    else if(part.Contains("\"type\":\"task_started\"")||part.Contains("\"type\":\"token_count\""))job.State="В работе";
    state=job.State!="Недавняя";
   }
   if(e.Limits==null&&part.Contains("\"type\":\"token_count\"")){
    try{
     var row=json.Deserialize<Map>(line);
     var limits=Val(Val(row,"payload") as Map,"rate_limits") as Map;
     if(limits==null||!(Str(limits,"limit_id")==""||Str(limits,"limit_id")=="codex"))continue;
     var items=new[]{Limit(Val(limits,"primary") as Map),Limit(Val(limits,"secondary") as Map)}.Where(x=>x!=null).ToArray();
     if(items.Length==0)continue;
     DateTime ts;
     if(!DateTime.TryParse(Str(row,"timestamp"),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out ts))continue;
     e.Stamp=ts;e.Limits=items;
    }catch{}
   }
   if(state&&e.Limits!=null)break;
  }
  if(old!=null){
   if(e.Limits==null){e.Limits=old.Limits;e.Stamp=old.Stamp;}
   if(!state&&old.Job!=null)job.State=old.Job.State;
  }
  return e;
 }
 public Feed Scan(){
  var feed=new Feed();var jobs=new List<Job>();
  try{
   if(!Path.IsPathRooted(root)||new Uri(Path.GetFullPath(root)).IsUnc)return feed;
   Index();
   var dir=new DirectoryInfo(Path.Combine(root,"sessions"));
   if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return feed;
   var files=dir.GetDirectories().Where(Plain).OrderByDescending(x=>x.Name).Take(2)
   .SelectMany(y=>y.GetDirectories().Where(Plain).OrderByDescending(x=>x.Name)).Take(3)
   .SelectMany(m=>m.GetDirectories().Where(Plain).OrderByDescending(x=>x.Name)).Take(35)
   .SelectMany(d=>d.GetFiles("rollout-*.jsonl").Where(Plain)).Take(1200)
   .Select(f=>new {File=f,Tick=Clock(f)}).OrderByDescending(x=>x.Tick.Stamp).Take(36);
   foreach(var row in files){
    var file=row.File;
    try{
     var name=Path.GetFileNameWithoutExtension(file.Name);if(name.Length<36)continue;
     string id=name.Substring(name.Length-36);Guid guid;if(!Guid.TryParseExact(id,"D",out guid))continue;
     Entry e;cache.TryGetValue(id,out e);
     if(e==null||e.Version!=row.Tick.Version){
      cache[id]=e=Read(file,id,e);e.Version=row.Tick.Version;
      if(e.Job!=null)e.Job.Time=row.Tick.Stamp;
     }
     if(e.Skip)continue;
     string title;
     jobs.Add(new Job{Id=id,Title=names.TryGetValue(id,out title)?title:"Задача Codex · "+id.Substring(4,4),State=e.Job.State,Time=e.Job.Time});
     if(e.Stamp>feed.Stamp){feed.Limits=e.Limits;feed.Stamp=e.Stamp;}
     if(jobs.Count>=12&&feed.Limits.Length>0&&DateTime.UtcNow-e.Job.Time>TimeSpan.FromMinutes(40))break;
    }catch{}
   }
   if(cache.Count>120)cache.Clear();
  }catch{}
  feed.Jobs=jobs.OrderByDescending(x=>x.Active).ThenByDescending(x=>x.Time).ToArray();
  return feed;
 }
 static bool Plain(FileSystemInfo i){return (i.Attributes&FileAttributes.ReparsePoint)==0;}
 public static void Open(string id){
  Guid g;if(!Guid.TryParse(id,out g))return;
  var uri="codex://threads/"+g.ToString("D");
  var store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps","OpenAI.Codex_");
  foreach(var proc in Process.GetProcessesByName("Codex"))using(proc){
   try{
    string app=proc.MainModule.FileName;
    if(!app.StartsWith(store,StringComparison.OrdinalIgnoreCase)||!app.EndsWith(@"\app\Codex.exe",StringComparison.OrdinalIgnoreCase))continue;
    Process.Start(new ProcessStartInfo(app,uri){UseShellExecute=false});return;
   }catch{}
  }
  Process.Start(uri);
 }
}
}
