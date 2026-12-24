using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Threading;
using System.Threading.Tasks;

public class Entry {
 public string Host="", Path="";
 public bool Live;
}
class Board:Form {
 public static string dir=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TailBoard");
 static string file=Path.Combine(dir,"panels.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(List<Entry>));
 List<Pane> panes=new List<Pane>();
 TableLayoutPanel grid=new TableLayoutPanel();
 public List<string> hosts=new List<string>();
 Label info=new Label();
 public static Color dark=Color.FromArgb(15,22,33), mint=Color.FromArgb(96,226,194);
 public static Button Btn(string title, Action click,int w){
  Button b=new Button{Text=title,Width=w,Height=30,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(44,62,83),ForeColor=Color.White,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>click();return b;
 }
 public Board(){
  Text="TailBoard   /   SSH 日志看板";Font=new Font("Microsoft YaHei UI",9);BackColor=dark;ForeColor=Color.White;
  Size=new Size(1240,800);MinimumSize=new Size(640,430);StartPosition=FormStartPosition.CenterScreen;
  try{
   foreach(string l in File.ReadLines(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh","config")))
    if(Regex.IsMatch(l,@"^\s*Host\s+",RegexOptions.IgnoreCase))
     foreach(string h in Regex.Split(l.Split('#')[0].Trim(),@"\s+"))
      if(h.ToLowerInvariant()!="host" && Pane.Valid(h) && !hosts.Contains(h))hosts.Add(h);
  }catch(IOException){}catch(UnauthorizedAccessException){}
  var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=52,Padding=new Padding(8,7,0,0)};
  bar.Controls.Add(new Label{Text="TAILBOARD   /   日志看板",Font=new Font(Font,FontStyle.Bold),Width=188,Height=32,TextAlign=ContentAlignment.MiddleLeft,ForeColor=mint});
  bar.Controls.Add(Btn("＋ 添加窗口",()=>{Add(new Entry());Arrange();Save();grid.ScrollControlIntoView(panes[panes.Count-1]);},105));
  bar.Controls.Add(Btn("全部重连",()=>{foreach(var p in panes)if(p.Ready())p.Start();Save();},90));
  info.AutoSize=true;info.Margin=new Padding(12,10,0,0);bar.Controls.Add(info);
  grid.Dock=DockStyle.Fill;grid.AutoScroll=true;
  Controls.Add(grid);Controls.Add(bar);
  List<Entry> data=new List<Entry>();
  if(File.Exists(file))using(var f=File.OpenRead(file))data=(List<Entry>)xml.Deserialize(f);
  if(data.Count==0)for(int i=0;i<4;i++)data.Add(new Entry());
  foreach(var item in data)Add(item);
  info.Text="服务器或 user@host  ·  绝对路径  ·  回车连接";
  Shown+=(s,e)=>{Arrange();foreach(var p in panes)if(p.item.Live)p.Start();};
  ResizeEnd+=(s,e)=>Arrange();
  SizeChanged+=(s,e)=>{if(WindowState!=FormWindowState.Minimized)Arrange();};
  FormClosing+=(s,e)=>{Save();foreach(var p in panes)p.Stop();};
 }
 void Add(Entry item){panes.Add(new Pane(this,item));}
 public void Remove(Pane p){
  if(p.HasText() && MessageBox.Show("移除此窗口及其保存的路径？","TailBoard",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  p.Stop();panes.Remove(p);p.Dispose();if(panes.Count==0)Add(new Entry());Arrange();Save();
 }
 void Arrange(){
  int cols=ClientSize.Width>=1100 && panes.Count>1?2:1,rows=(panes.Count+cols-1)/cols;
  grid.SuspendLayout();grid.Controls.Clear();grid.ColumnStyles.Clear();grid.RowStyles.Clear();
  grid.ColumnCount=cols;grid.RowCount=rows;
  for(int i=0;i<cols;i++)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/cols));
  for(int i=0;i<rows;i++)grid.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(245,(grid.ClientSize.Height-2)/Math.Max(rows,1))));
  for(int i=0;i<panes.Count;i++)grid.Controls.Add(panes[i],i%cols,i/cols);
  grid.ResumeLayout();
 }
 public void Save(){
  try{
   Directory.CreateDirectory(dir);
   using(var stream=File.Create(file+".new"))xml.Serialize(stream,panes.ConvertAll(p=>p.item));
   if(File.Exists(file))File.Replace(file+".new",file,file+".bak");else File.Move(file+".new",file);
   info.Text="已保存  ·  重开自动恢复监控";info.ForeColor=mint;
  }catch(Exception ex){info.Text="保存失败 "+ex.Message;info.ForeColor=Color.Salmon;}
 }
 [STAThread] static void Main(){
  Application.EnableVisualStyles();
  using(var mutex=new Mutex(true,"Local\\TailBoardSingle",out boolCreated)){
   if(!boolCreated){MessageBox.Show("日志看板已打开");return;}
   try{Application.Run(new Board());}catch(Exception ex){MessageBox.Show(ex.Message+"\n"+dir);}
  }
 }
 static bool boolCreated;
}
class Pane:Panel {
 public Entry item;
 Board board;
 ComboBox host=new ComboBox();
 TextBox path=new TextBox();
 RichTextBox log=new RichTextBox();
 Label state=new Label();
 Button toggle,follow;
 Process proc;
 bool auto=true;
 volatile int generation;
 StringBuilder buffer=new StringBuilder();
 object gate=new object();
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=160};
 public static bool Valid(string h){return Regex.IsMatch(h,@"^(?:[\w.][\w.-]*@)?[\w:][\w.:-]*$");}
 public bool HasText(){return item.Host!=""||item.Path!="";}
 public bool Ready(){return Valid(item.Host)&&item.Path.StartsWith("/")&&item.Path.IndexOfAny(new char[]{'\r','\n','\0'})<0;}
 public Pane(Board b,Entry data){
  board=b;item=data;Dock=DockStyle.Fill;Padding=new Padding(9);Margin=new Padding(6);BackColor=Color.FromArgb(27,39,55);
  var row=new TableLayoutPanel{Dock=DockStyle.Top,Height=37,ColumnCount=4,RowCount=1};
  foreach(int w in new int[]{145,0,70,40})row.ColumnStyles.Add(new ColumnStyle(w==0?SizeType.Percent:SizeType.Absolute,w==0?100:w));
  host.Items.AddRange(b.hosts.ToArray());host.Text=data.Host;path.Text=data.Path;
  host.Dock=path.Dock=DockStyle.Fill;
  host.BackColor=path.BackColor=Board.dark;host.ForeColor=path.ForeColor=Color.White;
  toggle=Board.Btn("连接",Switch,64);
  row.Controls.Add(host);row.Controls.Add(path);row.Controls.Add(toggle);row.Controls.Add(Board.Btn("×",()=>b.Remove(this),34));
  var foot=new Panel{Dock=DockStyle.Bottom,Height=32};
  follow=Board.Btn("暂停滚动",()=>{auto=!auto;follow.Text=auto?"暂停滚动":"回到最新";Flush();},85);follow.Dock=DockStyle.Right;
  state.Dock=DockStyle.Fill;state.TextAlign=ContentAlignment.MiddleLeft;state.AutoEllipsis=true;
  foot.Controls.Add(state);foot.Controls.Add(follow);
  log.Dock=DockStyle.Fill;log.ReadOnly=true;log.WordWrap=false;log.DetectUrls=false;log.BorderStyle=BorderStyle.None;
  log.Font=new Font("Consolas",10);log.BackColor=Board.dark;log.ForeColor=Color.FromArgb(211,225,237);
  Controls.Add(log);Controls.Add(row);Controls.Add(foot);
  Status("待连接   /   左侧填服务器，右侧填日志绝对路径");
  EventHandler edit=(s,e)=>{if(item.Live)Stop();item.Host=host.Text.Trim();item.Path=path.Text.Trim();b.Save();};
  host.TextChanged+=edit;path.TextChanged+=edit;
  KeyEventHandler enter=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Start();b.Save();}};
  host.KeyDown+=enter;path.KeyDown+=enter;
  timer.Tick+=(s,e)=>Flush();timer.Start();Disposed+=(s,e)=>timer.Dispose();
 }
 void Status(string msg){state.Text=msg;state.ForeColor=item.Live?Board.mint:Color.LightSteelBlue;}
 void Switch(){if(item.Live)Stop();else Start();board.Save();}
 public void Stop(){
  generation++;item.Live=false;toggle.Text="连接";Status("已停止");
  try{if(proc!=null&&!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}
  proc=null;
 }
 public void Start(){
  Stop();if(!Ready()){Status("请填 SSH 别名或 user@host，以及 / 开头的日志路径");return;}
  lock(gate)buffer.Clear();log.Clear();auto=true;follow.Text="暂停滚动";item.Live=true;toggle.Text="停止";Run(generation);
 }
 static string Quote(string arg){return "\""+Regex.Replace(arg, @"(\\*)""", m=>new string((char)92,2*m.Groups[1].Length+1)+(char)34)+"\"";}
 async void Run(int id){
  string command="tail -n 120 -F -- '"+item.Path.Replace("'","'\\''")+"'";
  string args="-T -n -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=10 -o ServerAliveInterval=15 -o ServerAliveCountMax=2 "+item.Host+" "+Quote(command);
  while(id==generation){
   Status("连接中  ·  "+item.Host);
   using(var p=new Process()){
    proc=p;p.StartInfo=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe"),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
    try{
     p.Start();
     await Task.WhenAll(Read(p.StandardOutput,id),Read(p.StandardError,id));
     if(id!=generation)return;
     p.WaitForExit();
     if(p.ExitCode!=255){Stop();Status("远端命令结束，请检查日志路径及 tail");board.Save();return;}
    }catch(Exception ex){if(id!=generation)return;Stop();Status(ex.Message);board.Save();return;}
    proc=null;
   }
   Status("连接中断  ·  15 秒后重试");await Task.Delay(15000);
  }
 }
 async Task Read(StreamReader reader,int id){
  char[] c=new char[4096];int n;
  while((n=await reader.ReadAsync(c,0,c.Length).ConfigureAwait(false))>0){
   lock(gate){
    if(id!=generation)return;
    buffer.Append(c,0,n);
    if(buffer.Length>200000)buffer.Remove(0,buffer.Length-150000);
   }
  }
 }
 void Flush(){
  if(!auto)return;
  string s;lock(gate){s=buffer.ToString();buffer.Clear();}
  if(s.Length==0)return;
  if(log.TextLength>350000){log.Select(0,150000);log.SelectedText="";}
  log.AppendText(Regex.Replace(s,"\x1b\\[[0-9;?]*[a-zA-Z]","").Replace("\r\n","\n").Replace('\r','\n'));
  log.SelectionStart=log.TextLength;log.ScrollToCaret();
  if(item.Live&&proc!=null)Status("最近输出  ·  "+DateTime.Now.ToString("HH:mm:ss")+"    "+item.Host);
 }
}

