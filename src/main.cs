using System.Text;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using NAudio.Wave;using NAudio.CoreAudioApi;

class Boot {
 public static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ScreencapWin");
 public static string exe=Path.Combine(root,"ffmpeg-7.1.exe");
 static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr mode); [STAThread] static void Main(){
  try{if(!SetProcessDpiAwarenessContext(new IntPtr(-4)))SetProcessDPIAware();}catch{SetProcessDPIAware();}
  Application.EnableVisualStyles();
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
   if(new AssemblyName(e.Name).Name!="NAudio")return null;
   using(var r=Resource("audio"))using(var m=new MemoryStream()){r.CopyTo(m);return Assembly.Load(m.ToArray());}
  };
  try{
   Directory.CreateDirectory(root);
   if(!File.Exists(exe)||new FileInfo(exe).Length!=87638016){
    string tmp=exe+Guid.NewGuid();
    using(var z=new ZipArchive(Resource("wheel")))
    using(var f=z.Entries.First(x=>x.Name.EndsWith(".exe")).Open())
    using(var w=File.Create(tmp))f.CopyTo(w);
    if(File.Exists(exe))File.Replace(tmp,exe,null);else File.Move(tmp,exe);
   }
   Application.Run(new Bar());
  }catch(Exception ex){MessageBox.Show(ex.ToString(),"录屏启动失败");}
 }
}
class Track {
 WasapiCapture cap;
 FileStream file;
 Stopwatch clock;
 int rate,align;
 public string input;
 public volatile string error;
 bool ending;
 public Track(bool system,string name,string dir,Stopwatch time){
  clock=time;
  try{
   cap=system?new WasapiLoopbackCapture():new WasapiCapture();
   var fmt=cap.WaveFormat;
   rate=fmt.SampleRate;align=fmt.BlockAlign;
   string format=fmt.BitsPerSample==32?"f32le":fmt.BitsPerSample==16?"s16le":"s24le";
   input=" -f "+format+" -ar "+rate+" -ac "+fmt.Channels+" -i "+name;
   file=File.Create(Path.Combine(dir,name));
   cap.DataAvailable+=(s,e)=>{
    lock(this){
     if(ending||error!=null)return;
     try{
      long pos=(long)(clock.Elapsed.TotalSeconds*rate)*align-e.BytesRecorded;
      if(pos-file.Position>rate*align/12)file.Position=pos;
      file.Write(e.Buffer,0,e.BytesRecorded);
     }catch(Exception ex){error=ex.Message;}
    }
   };
   cap.RecordingStopped+=(s,e)=>{if(!ending)error=e.Exception==null?"音频设备已断开":e.Exception.Message;};
   cap.StartRecording();
  }catch(Exception ex){Close();throw new Exception((system?"系统声音":"麦克风")+"无法启动，请检查默认设备和权限。\n"+ex.Message);}
 }
 public void Close(){
  lock(this){ending=true;}
  try{if(cap!=null){cap.StopRecording();cap.Dispose();}}catch(Exception ex){error=ex.Message;}
  if(file!=null)using(file){if(file.Length==0)file.Write(new byte[align*1024],0,align*1024);}
 }
}
class Session {
 public string dir,output;
 public int mode,n;
 public Rectangle rect;
 public Stopwatch timer=new Stopwatch(),part;
 public Process p;
 public List<Track> tracks=new List<Track>();
 public volatile bool ready;public Pump pump;public List<TargetWin> wins;public int zoom;
 public string Fault {get{if(pump!=null&&pump.error!=null)return pump.error;return tracks.Select(t=>t.error).FirstOrDefault(e=>e!=null);}}
 public Session(string path,Rectangle r,int m){
  rect=r;mode=m;
  string stamp=DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
  output=Path.Combine(path,"recording_"+stamp+".mp4");
  dir=Path.Combine(path,".tmp_"+stamp+"_"+Guid.NewGuid().ToString("N").Substring(0,5));
  Directory.CreateDirectory(dir);
 }
 object gate=new object();
 Process Run(string args){
  var proc=new Process();
  proc.StartInfo=new ProcessStartInfo(Boot.exe,"-hide_banner -loglevel warning -nostats -y "+args){
   WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true};
  proc.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)try{lock(gate)File.AppendAllText(Path.Combine(dir,"日志.txt"),e.Data+"\r\n");}catch{}};
  proc.OutputDataReceived+=(s,e)=>{if(e.Data!=null&&e.Data.StartsWith("frame="))ready=true;};
  proc.Start();proc.BeginErrorReadLine();proc.BeginOutputReadLine();return proc;
 }
 void ConvertFile(string args){
  using(var job=Run(args)){if(!job.WaitForExit(1800000)){job.Kill();throw new Exception("封装超时");}job.WaitForExit();if(job.ExitCode!=0)throw new Exception("视频封装失败，请查看日志。");}
 }
 public void Start(){
  ready=false;part=new Stopwatch();
  try{
   if((mode&1)!=0)tracks.Add(new Track(true,"sys"+n,dir,part));
   if((mode&2)!=0)tracks.Add(new Track(false,"mic"+n,dir,part));
   var b=rect;
   part.Start();
   string input=wins.Count>0||zoom>0?"-nostdin -f rawvideo -pixel_format bgra -video_size "+b.Width+"x"+b.Height+" -framerate 30 -use_wallclock_as_timestamps 1 -i pipe:0":"-f gdigrab -framerate 30 -draw_mouse 1 -offset_x "+b.X+" -offset_y "+b.Y+" -video_size "+b.Width+"x"+b.Height+" -i desktop";p=Run("-progress pipe:1 -stats_period 0.2 "+input+" -vf pad=ceil(iw/2)*2:ceil(ih/2)*2 -c:v libx264 -preset ultrafast -crf 18 -pix_fmt yuv420p -g 60 -fps_mode cfr -r 30 v"+n+".mkv");
   if(wins.Count>0||zoom>0){pump=new Pump{box=rect,proc=p,wins=wins,zoom=zoom};pump.worker=Task.Factory.StartNew(pump.Run,TaskCreationOptions.LongRunning);} timer.Start();
   while(!ready&&!p.HasExited&&part.ElapsedMilliseconds<10000)System.Threading.Thread.Sleep(40);
   if(!ready||p.HasExited||Fault!=null)throw new Exception(Fault??"没有收到画面，请检查显示器。");
  }catch{Halt();throw;}
 }
 void Halt(){
  timer.Stop();
  if(pump!=null){pump.stop=true;if(!pump.worker.Wait(5000)&&!p.HasExited){try{p.StandardInput.BaseStream.Close();}catch{}}}else if(p!=null&&!p.HasExited)try{p.StandardInput.Write("q");p.StandardInput.Flush();}catch{}
  foreach(var t in tracks)try{t.Close();}catch(Exception e){t.error=e.Message;}
  if(p!=null){if(!p.WaitForExit(15000))p.Kill();p.WaitForExit();}
 }
 public void Pause(){
  bool dead=p.HasExited&&(pump==null||!pump.ended);
  Halt();
  int code=p.ExitCode;p.Dispose();p=null;
  if(dead||code!=0||Fault!=null)throw new Exception(Fault??"采集意外结束，请检查磁盘空间和显示器。");
  pump=null;string audio=String.Concat(tracks.Select(t=>t.input));
  if(tracks.Count>0)audio+=" -filter_complex \""+(tracks.Count==2?"[1:a][2:a]amix=inputs=2:normalize=0,alimiter=limit=0.96,":"[1:a]")+"apad=whole_dur="+(1+(int)part.Elapsed.TotalSeconds)+"[a]\" -map 0:v -map \"[a]\" -shortest -ar 48000 -ac 2 -c:a aac -b:a 192k";
  string seg="seg"+n+".mp4";
  ConvertFile("-i v"+n+".mkv"+audio+" -c:v copy "+seg);
  File.AppendAllText(Path.Combine(dir,"list.txt"),"file '"+seg+"'\n");
  foreach(var f in new[]{"v"+n+".mkv","sys"+n,"mic"+n})try{File.Delete(Path.Combine(dir,f));}catch{} tracks.Clear();n++;
 }
 public void Save(){
  if(p!=null)Pause();
  if(n>1)ConvertFile("-f concat -safe 0 -i list.txt -c copy result.mp4");
  File.Move(Path.Combine(dir,n>1?"result.mp4":"seg0.mp4"),output);
  try{foreach(string f in Directory.GetFiles(dir))if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^(v\d+\.mkv|seg\d+\.mp4|sys\d+|mic\d+|日志\.txt|list\.txt)$"))File.Delete(f);Directory.Delete(dir);}catch{}
 }
}
class Bar:Form {
 [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
 [DllImport("user32")] static extern bool ReleaseCapture();
 [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h,int msg,int a,int b);
 string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Screencap");
 string config=Path.Combine(Boot.root,"settings.txt");
 string[] modes={"静音","系统声音","麦克风","系统 + 麦克风"};
 int mode,x=6,full;
 bool configured,busy,mini,closing;
 Screen selected=Screen.PrimaryScreen;
 Session rec;
 Label monitor,sound,start,pause,folder,status,clock,fold,exit;
 ToolTip tips=new ToolTip();
 Color panel=Color.FromArgb(26,30,42),button=Color.FromArgb(46,53,71),red=Color.FromArgb(210,51,72);
 float scale;
 int D(int v){return (int)Math.Round(v*scale);}
 Label Item(string text,int width,string tip,Action click){
  Label l=new Label{Text=text,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.White,BackColor=click==null?panel:button,AutoEllipsis=true,Cursor=click==null?Cursors.SizeAll:Cursors.Hand,Bounds=new Rectangle(D(x),D(6),D(width),D(34))};
  if(click!=null){l.MouseClick+=(s,e)=>{if(((MouseEventArgs)e).Button==MouseButtons.Left)click();};l.MouseEnter+=(s,e)=>l.ForeColor=Color.Aquamarine;l.MouseLeave+=(s,e)=>l.ForeColor=Color.White;}
  else l.MouseDown+=Drag;
  Controls.Add(l);tips.SetToolTip(l,tip);x+=width+4;return l;
 }
 void Drag(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,161,2,0);}}
 void Note(string value){status.Text=value;tips.SetToolTip(status,value);}
 void Store(){try{File.WriteAllLines(config,new[]{configured?path:"",mode.ToString(),zoom.ToString()});}catch{Note("未能保存设置");}}
 void Choose(){
  if(rec!=null||busy)return;
  using(var d=new FolderBrowserDialog{Description="选择录屏保存目录",SelectedPath=path}){
   if(d.ShowDialog(this)==DialogResult.OK){path=d.SelectedPath;configured=true;Store();Note(path);}
  }
 }
 void Folder(){
  if(!configured&&rec==null){Choose();return;}
  try{Directory.CreateDirectory(path);Process.Start("explorer.exe","\""+path+"\"");}catch(Exception e){MessageBox.Show(this,e.Message);}
 }
 Rectangle? region;
 List<TargetWin> wins=new List<TargetWin>();
 int zoom;Label lens;Glass glass=new Glass();
 void Change(bool apps){
  using(var f=new Options(region??selected.Bounds,wins,apps)){
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   if(apps){wins=f.picks;region=null;monitor.Text="窗口 × "+wins.Count+" ▾";Note("跟随勾选的窗口");}
   else{region=f.box;wins.Clear();monitor.Text="区域 ▾";Note(region.Value.Width+" × "+region.Value.Height);}
  }
 }
 void Magnify(){
  var menu=new ContextMenuStrip();
  foreach(int value in new[]{0,2,3,4}){
   var item=new ToolStripMenuItem(value==0?"关闭放大镜":"跟随鼠标   "+value+" 倍"){Checked=zoom==value};
   item.Click+=(s,e)=>{zoom=value;lens.Text=value==0?"放大镜 ▾":"放大 "+value+"× ▾";lens.BackColor=value==0?button:Color.Teal;Store();};menu.Items.Add(item);
  }
  menu.Show(lens,0,lens.Height);
 }
 Rectangle CaptureBox(){
  if(wins.Count==0)return region??selected.Bounds;
  var b=wins.Select(w=>w.Bounds).FirstOrDefault(r=>r.Width>0&&r.Height>0);
  if(b.Width<=0)throw new Exception("请还原已勾选的窗口，或重新选择。");
  return b;
 }
 void Displays(){
  var menu=new ContextMenuStrip();
  int i=0;foreach(var sc in Screen.AllScreens){
   var b=sc.Bounds;string title="屏幕 "+(++i)+(sc.Primary?"  主屏":"")+"   "+b.Width+" × "+b.Height;
   var item=new ToolStripMenuItem(title){Checked=region==null&&wins.Count==0&&sc.DeviceName==selected.DeviceName};
   item.Click+=(s,e)=>{selected=sc;region=null;wins.Clear();monitor.Text=title.Substring(0,4)+" ▾";Note(title);};menu.Items.Add(item);
  }
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add(new ToolStripMenuItem("自定义区域 / 鼠标框选…",null,(s,e)=>Change(false)){Checked=region.HasValue});
  menu.Items.Add(new ToolStripMenuItem("跟踪软件窗口…",null,(s,e)=>Change(true)){Checked=wins.Count>0});
  menu.Show(monitor,0,monitor.Height);
 }
 void Audio(){
  var menu=new ContextMenuStrip();
  foreach(string name in modes){
   var item=new ToolStripMenuItem(name){Checked=name==modes[mode]};
   item.Click+=(s,e)=>{mode=Array.IndexOf(modes,name);sound.Text=name+" ▾";Store();Note("声音 · "+name);};menu.Items.Add(item);
  }
  menu.Show(sound,0,sound.Height);
 }
 void Fold(){
  mini=!mini;Width=mini?D(46):full;
  foreach(Control c in Controls)c.Visible=!mini||c==fold;
  fold.Text=mini?(rec==null?"▣":rec.p==null?"Ⅱ":"●"):"−";
  var area=Screen.FromControl(this).WorkingArea;
  Left=Math.Max(area.Left,Math.Min(Left,area.Right-Width));
 }
 void Sync(){
  bool active=rec!=null,paused=active&&rec.p==null;
  monitor.Enabled=lens.Enabled=sound.Enabled=!active&&!busy;
  start.Enabled=folder.Enabled=!busy;pause.Enabled=active&&!busy;
  start.Text=active?"■  停止":"●  录制";start.BackColor=active?red:Color.FromArgb(16,115,108);
  pause.Text=paused?"继续":"暂停";pause.BackColor=paused?Color.DarkGoldenrod:button;
  fold.BackColor=active&&!paused?red:button;
  if(mini)fold.Text=active?(paused?"Ⅱ":"●"):"▣";
 }
 async Task Act(bool toggle){
  if(busy)return;
  busy=true;Sync();
  try{
   if(rec==null){
    Note("正在启动…");
    rec=new Session(path,CaptureBox(),mode){wins=wins,zoom=zoom};
    await Task.Run(()=>rec.Start());Note("录制中 · "+modes[mode]);
   }else if(toggle){
    if(rec.p==null){Note("正在继续…");await Task.Run(()=>rec.Start());Note("录制中 · "+modes[mode]);}
    else{Note("正在暂停…");await Task.Run(()=>rec.Pause());Note("已暂停");}
   }else{
    Note("正在保存…");await Task.Run(()=>rec.Save());
    Note("已保存 · "+(new FileInfo(rec.output).Length/1048576.0).ToString("0.0")+" MB");
    tips.SetToolTip(status,rec.output);rec=null;
   }
  }catch(Exception ex){
   string msg=ex.Message+(rec==null?"":"\n临时文件位置\n"+rec.dir);
   rec=null;Note("录制失败");MessageBox.Show(this,msg,"录屏",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  }finally{busy=false;Sync();if(closing)BeginInvoke(new Action(Close));}
 }
 public Bar(){
  try{var lines=File.ReadAllLines(config);if(lines[0].Length>0){path=lines[0];configured=true;}mode=Math.Max(0,Math.Min(3,int.Parse(lines[1])));if(lines.Length>2&&new[]{"2","3","4"}.Contains(lines[2]))zoom=int.Parse(lines[2]);}catch{}
  using(var g=CreateGraphics())scale=g.DpiX/96f;
  AutoScaleMode=AutoScaleMode.None;Font=new Font("Microsoft YaHei UI",D(13),FontStyle.Regular,GraphicsUnit.Pixel);
  FormBorderStyle=FormBorderStyle.None;BackColor=panel;TopMost=true;Text="录屏增强版";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);StartPosition=FormStartPosition.Manual;
  fold=Item("−",34,"折叠或展开",Fold);
  monitor=Item("录制范围 ▾",99,"全屏、区域框选或跟踪软件窗口",Displays);
  lens=Item(zoom==0?"放大镜 ▾":"放大 "+zoom+"× ▾",92,"半透明放大鼠标周围的内容，效果写入视频",Magnify);if(zoom>0)lens.BackColor=Color.Teal;
  sound=Item(modes[mode]+" ▾",117,"选择录音来源",Audio);
  start=Item("",80,"开始或停止录制",async ()=>await Act(false));
  pause=Item("",55,"暂停或继续",async ()=>await Act(true));
  folder=Item("目录",55,"首次点击设置，之后点击打开。右键更改目录",Folder);
  folder.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)Choose();};
  clock=Item("00:00",72,"拖动调整位置",null);clock.ForeColor=Color.Salmon;
  status=Item("",144,"",null);status.ForeColor=Color.LightSteelBlue;Note(path);
  exit=Item("×",34,"停止并退出",Close);
  full=D(x+2);ClientSize=new Size(full,D(46));
  Left=selected.WorkingArea.Left+(selected.WorkingArea.Width-full)/2;Top=selected.WorkingArea.Top+D(28);
  MouseDown+=Drag;Shown+=(s,e)=>SetWindowDisplayAffinity(Handle,17);
  FormClosing+=async(s,e)=>{if(busy||rec!=null){e.Cancel=true;closing=true;if(!busy)await Act(false);}};
  var live=new Timer{Interval=33};
  live.Tick+=(s,e)=>{var pump=rec==null?null:rec.pump;glass.Display(pump==null||pump.stop||pump.zoom==0?null:pump);};live.Start();
  FormClosed+=(s,e)=>{live.Stop();glass.Dispose();};
  var tick=new Timer{Interval=250};
  tick.Tick+=async(s,e)=>{
   var t=rec==null?TimeSpan.Zero:rec.timer.Elapsed;
   clock.Text=((int)t.TotalMinutes).ToString("00")+":"+t.Seconds.ToString("00");
   if(!busy&&rec!=null&&rec.p!=null&&rec.pump!=null&&wins.Count>0)status.Text=rec.pump.waiting?"等待窗口恢复":"录制中 · 窗口";
   if(!busy&&rec!=null&&rec.p!=null&&(rec.p.HasExited||rec.Fault!=null||(rec.pump!=null&&rec.pump.ended)))await Act(false);
  };
  tick.Start();Sync();
 }
}





class TargetWin {
 public IntPtr h; public uint pid; public string title;
 public override string ToString(){return title;}
 public delegate bool Callback(IntPtr h,IntPtr data);
 [DllImport("user32")] static extern bool EnumWindows(Callback cb,IntPtr data);
 [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int len);
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Box b);
 [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
 [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32")] public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
 struct Box{public int l,t,r,b;}
 public bool Alive{get{uint id;return GetWindowThreadProcessId(h,out id)!=0&&id==pid;}}
 public Rectangle Bounds{get{
  Box b;int hidden;
  if(!Alive||!IsWindowVisible(h)||IsIconic(h)||!GetWindowRect(h,out b)|| (DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0))return Rectangle.Empty;
  return Rectangle.FromLTRB(b.l,b.t,b.r,b.b);
 }}
 public static List<TargetWin> All(){
  var list=new List<TargetWin>();int me=Process.GetCurrentProcess().Id;
  EnumWindows((h,data)=>{
   if(!IsWindowVisible(h))return true;
   uint id;GetWindowThreadProcessId(h,out id);if(id==me)return true;
   var s=new StringBuilder(512);if(GetWindowText(h,s,512)==0||s.ToString()=="Program Manager")return true;
   int hidden;if(DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0)return true;
   string app="";try{using(var p=Process.GetProcessById((int)id))app=p.ProcessName;}catch{}
   list.Add(new TargetWin{h=h,pid=id,title=app+"   ·   "+s.ToString()});return true;
  },IntPtr.Zero);return list;
 }
}
class RegionPick:Form {
 Point anchor;bool down;public Rectangle result;
 public RegionPick(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=SystemInformation.VirtualScreen;
  TopMost=true;ShowInTaskbar=false;DoubleBuffered=true;BackColor=Color.Black;Opacity=.44;Cursor=Cursors.Cross;
  KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
  MouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Left){Close();return;}anchor=e.Location;down=true;Capture=true;};
  MouseMove+=(s,e)=>{if(down){result=new Rectangle(Math.Min(e.X,anchor.X),Math.Min(e.Y,anchor.Y),Math.Abs(e.X-anchor.X),Math.Abs(e.Y-anchor.Y));Invalidate();}};
  MouseUp+=(s,e)=>{if(!down)return;down=false;if(result.Width>=32&&result.Height>=32){result.Offset(Left,Top);DialogResult=DialogResult.OK;}else Close();};
 }
 protected override void OnPaint(PaintEventArgs e){
  if(result.Width>0){e.Graphics.FillRectangle(Brushes.SteelBlue,result);using(var p=new Pen(Color.Cyan,4))e.Graphics.DrawRectangle(p,result);}
  var pt=PointToClient(Cursor.Position);string msg=down?result.Width+" × "+result.Height:"拖动框选录制范围    Esc 取消";
  using(var f=new Font("Microsoft YaHei UI",15,FontStyle.Bold))e.Graphics.DrawString(msg,f,Brushes.White,Math.Min(pt.X+14,Width-335),Math.Max(5,pt.Y-46));
 }
}
class Options:Form {
 public Rectangle box;public List<TargetWin> picks;NumericUpDown[] nums=new NumericUpDown[4];
 public Options(Rectangle b,List<TargetWin> prev,bool apps){
  Text=apps?"跟踪软件窗口":"自定义录制区域";Font=new Font("Microsoft YaHei UI",10);StartPosition=FormStartPosition.CenterScreen;TopMost=true;
  FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  int height=apps?410:206;ClientSize=new Size(554,height);
  var ok=new Button{Text="确定",Bounds=new Rectangle(430,height-50,102,34)};
  var cancel=new Button{Text="取消",Bounds=new Rectangle(322,height-50,98,34),DialogResult=DialogResult.Cancel};
  Controls.AddRange(new Control[]{ok,cancel});CancelButton=cancel;AcceptButton=ok;
  if(apps){
   var list=new CheckedListBox{CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false,Bounds=new Rectangle(20,54,512,245)};
   Controls.Add(new Label{Text="勾选一个或多个窗口，切换到已选窗口时自动跟随。",Bounds=new Rectangle(20,17,510,30)});
   Controls.Add(list);
   Action<List<TargetWin>> refresh=old=>{list.Items.Clear();foreach(var w in TargetWin.All())list.Items.Add(w,old.Any(v=>v.h==w.h&&v.pid==w.pid));};
   refresh(prev);
   var reload=new Button{Text="刷新列表",Bounds=new Rectangle(20,height-50,98,34)};
   reload.Click+=(s,e)=>refresh(list.CheckedItems.Cast<TargetWin>().ToList());Controls.Add(reload);
   Controls.Add(new Label{Text="最小化时请先还原窗口。系统声音仍会录入所有软件的声音。",Bounds=new Rectangle(20,312,520,40)});
   ok.Click+=(s,e)=>{picks=list.CheckedItems.Cast<TargetWin>().ToList();if(!picks.Any(w=>w.Bounds.Width>0)){MessageBox.Show(this,"请至少勾选一个已还原的窗口。");return;}DialogResult=DialogResult.OK;};
  }else{
   var v=SystemInformation.VirtualScreen;
   int[] vals={b.X,b.Y,b.Width,b.Height};string[] labels={"左上角 X","左上角 Y","宽度 (px)","高度 (px)"};
   for(int i=0;i<4;i++){
    Controls.Add(new Label{Text=labels[i],Bounds=new Rectangle(20+130*i,18,120,26)});
    nums[i]=new NumericUpDown{Bounds=new Rectangle(20+130*i,48,119,32),Minimum=i<2?-100000:32,Maximum=100000,Value=vals[i]};Controls.Add(nums[i]);
   }
   var draw=new Button{Text="鼠标框选",Bounds=new Rectangle(20,height-50,110,34)};Controls.Add(draw);
   Action<Rectangle> fill=r=>{int[] a={r.X,r.Y,r.Width,r.Height};for(int i=0;i<4;i++)nums[i].Value=a[i];};
   draw.Click+=(s,e)=>{Hide();using(var f=new RegionPick())if(f.ShowDialog()==DialogResult.OK)fill(f.result);Show();};
   int k=0;foreach(var size in new[]{new Size(1280,720),new Size(1920,1080),new Size(1080,1080),new Size(720,1280)}){
    var btn=new Button{Text=size.Width+" × "+size.Height,Bounds=new Rectangle(20+130*k++,96,119,32),Enabled=size.Width<=v.Width&&size.Height<=v.Height};
    btn.Click+=(s,e)=>fill(new Rectangle(Math.Min((int)nums[0].Value,v.Right-size.Width),Math.Min((int)nums[1].Value,v.Bottom-size.Height),size.Width,size.Height));Controls.Add(btn);
   }
   ok.Click+=(s,e)=>{box=new Rectangle((int)nums[0].Value,(int)nums[1].Value,(int)nums[2].Value,(int)nums[3].Value);
    if(!v.Contains(box)||!Screen.AllScreens.Any(sc=>sc.Bounds.IntersectsWith(box))){MessageBox.Show(this,"区域超出桌面，请调整坐标或尺寸。");return;}DialogResult=DialogResult.OK;};
  }
 }
}
class Glass:Form {
 [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800a0;return p;}}
 protected override bool ShowWithoutActivation{get{return true;}}
 public Glass(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
  DoubleBuffered=true;Opacity=.83;Size=new Size(164,164);
  using(var path=new GraphicsPath()){path.AddEllipse(ClientRectangle);Region=new Region(path);}
 }
 public void Display(Pump pump){
  Bitmap next=null;Point center=Point.Empty;
  if(pump!=null)lock(pump){next=pump.preview;pump.preview=null;center=pump.center;}
  if(next==null){if(pump==null||!pump.inside)Hide();return;}
  var old=BackgroundImage;BackgroundImage=next;if(old!=null)old.Dispose();
  Location=new Point(center.X-82,center.Y-82);
  if(!Visible){if(SetWindowDisplayAffinity(Handle,17))Show();}
  Invalidate();
 }
}
class Pump {
 [StructLayout(LayoutKind.Sequential)]struct Cur{public int size,flags;public IntPtr handle;public Point pt;}
 [StructLayout(LayoutKind.Sequential)]struct IconInfo{public int icon,x,y;public IntPtr mask,color;}
 [DllImport("user32")] static extern bool GetCursorInfo(ref Cur c);
 [DllImport("user32")] static extern bool GetIconInfo(IntPtr h,out IconInfo i);
 [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
 [DllImport("user32")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr h,int w,int height,int step,IntPtr brush,int flags);
 public volatile bool stop,inside,ended,waiting;
 public volatile string error;
 public Bitmap preview;public Point center;
 public Task worker;
 public List<TargetWin> wins;
 public Rectangle box;
 public int zoom;
 public Process proc;
 static void Pointer(Graphics g,Cur cur,int x,int y){
  IconInfo info;
  if(GetIconInfo(cur.handle,out info)){
   x-=info.x;y-=info.y;
   if(info.mask!=IntPtr.Zero)DeleteObject(info.mask);if(info.color!=IntPtr.Zero)DeleteObject(info.color);
  }
  var dc=g.GetHdc();try{DrawIconEx(dc,x,y,cur.handle,0,0,0,IntPtr.Zero,3);}finally{g.ReleaseHdc(dc);}
 }
 void Lens(Bitmap frame,Cur cur,Rectangle source,Rectangle dest){
  inside=false;
  if(cur.flags!=1||!source.Contains(cur.pt))return;
  int x=cur.pt.X-source.X,y=cur.pt.Y-source.Y;
  int cx=dest.X+(int)((double)x*dest.Width/source.Width),cy=dest.Y+(int)((double)y*dest.Height/source.Height);
  using(var g=Graphics.FromImage(frame))Pointer(g,cur,cx,cy);
  if(zoom==0)return;
  int d=Math.Min(164,Math.Min(dest.Width,dest.Height)),r=d/2;
  var area=new Rectangle(cx-r,cy-r,d,d);
  using(var lens=new Bitmap(164,164)){
   using(var g=Graphics.FromImage(lens)){
    g.Clear(Color.FromArgb(23,32,46));g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    float a=d/(2f*zoom);g.DrawImage(frame,new Rectangle(0,0,164,164),cx-a,cy-a,2*a,2*a,GraphicsUnit.Pixel);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var rim=new Pen(Color.FromArgb(18,38,52),6))g.DrawEllipse(rim,3,3,157,157);
    using(var rim=new Pen(Color.FromArgb(93,237,213),3))g.DrawEllipse(rim,3,3,157,157);
   }
   using(var g=Graphics.FromImage(frame))using(var clip=new GraphicsPath())using(var attr=new ImageAttributes()){
    clip.AddEllipse(area);g.SetClip(dest);g.SetClip(clip,CombineMode.Intersect);
    var matrix=new ColorMatrix();matrix.Matrix33=.84f;attr.SetColorMatrix(matrix);
    g.DrawImage(lens,area,0,0,164,164,GraphicsUnit.Pixel,attr);
   }
   lock(this){if(preview!=null)preview.Dispose();preview=(Bitmap)lens.Clone();center=cur.pt;inside=true;}
  }
 }
 public void Run(){
  Bitmap raw=null;
  try{
   var sink=proc.StandardInput.BaseStream;
   TargetWin target=null;
   using(var frame=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppRgb)){
    var bytes=new byte[checked(box.Width*box.Height*4)];
    var canvas=new Rectangle(Point.Empty,box.Size);
    var clock=Stopwatch.StartNew();long due=0;
    while(!stop){
     var src=box;var dest=canvas;
     var cur=new Cur{size=Marshal.SizeOf(typeof(Cur))};GetCursorInfo(ref cur);
     bool valid=true;
     if(wins.Count==0){
      using(var g=Graphics.FromImage(frame))g.CopyFromScreen(box.Location,Point.Empty,box.Size,CopyPixelOperation.SourceCopy);
     }else{
      var fg=TargetWin.GetForegroundWindow();
      var active=wins.FirstOrDefault(w=>w.h==fg&&w.Alive);
      if(active!=null)target=active;
      if(target==null||target.Bounds.Width<=0)target=wins.FirstOrDefault(w=>w.Bounds.Width>0);
      if(!wins.Any(w=>w.Alive)){ended=true;break;}
      src=target==null?Rectangle.Empty:target.Bounds;
      valid=src.Width>0&&src.Height>0&&src.Width<=16384&&src.Height<=16384;
      if(valid){
       if(raw==null||raw.Size!=src.Size){if(raw!=null)raw.Dispose();raw=new Bitmap(src.Width,src.Height,PixelFormat.Format32bppRgb);}
       using(var g=Graphics.FromImage(raw)){
        g.Clear(Color.Black);var dc=g.GetHdc();
        try{valid=TargetWin.PrintWindow(target.h,dc,2);}finally{g.ReleaseHdc(dc);}
       }
      }
      using(var g=Graphics.FromImage(frame)){
       g.Clear(Color.FromArgb(20,24,32));
       if(valid){
        double k=Math.Min((double)box.Width/src.Width,(double)box.Height/src.Height);
        int w=Math.Max(1,(int)Math.Round(k*src.Width)),h=Math.Max(1,(int)Math.Round(k*src.Height));
        dest=new Rectangle((box.Width-w)/2,(box.Height-h)/2,w,h);
        if(src.Size==box.Size)g.DrawImageUnscaled(raw,0,0);else g.DrawImage(raw,dest);
       }else g.DrawString("等待已选窗口恢复",SystemFonts.MessageBoxFont,Brushes.White,16,16);
      }
      waiting=!valid;
     }
     if(stop)break;if(valid)Lens(frame,cur,src,dest);else inside=false;
     var bits=frame.LockBits(canvas,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
     try{Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);}finally{frame.UnlockBits(bits);}
     sink.Write(bytes,0,bytes.Length);
     due=Math.Max(due+33333,clock.ElapsedMilliseconds*1000);
     int delay=(int)(due/1000-clock.ElapsedMilliseconds);if(delay>0)System.Threading.Thread.Sleep(delay);
    }
   }
  }catch(Exception e){if(!stop)error=e.Message;}
  finally{
   if(raw!=null)raw.Dispose();
   lock(this){if(preview!=null)preview.Dispose();preview=null;inside=false;}
   try{proc.StandardInput.BaseStream.Close();}catch{}
  }
 }
}


