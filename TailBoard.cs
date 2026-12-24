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
 public bool Gpu;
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
  info.Text="日志需绝对路径  ·  nvitop 只需服务器";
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
 ComboBox mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
 Button hint=new Button{Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,ForeColor=Board.mint};
 GpuChart chart=new GpuChart{Dock=DockStyle.Fill,Visible=false};
 bool details;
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
 public bool Ready(){return Valid(item.Host)&&(item.Gpu || (item.Path.StartsWith("/")&&item.Path.IndexOfAny(new char[]{'\r','\n','\0'})<0));}
 public Pane(Board b,Entry data){
  board=b;item=data;Dock=DockStyle.Fill;Padding=new Padding(9);Margin=new Padding(6);BackColor=Color.FromArgb(27,39,55);
  var row=new TableLayoutPanel{Dock=DockStyle.Top,Height=37,ColumnCount=5,RowCount=1};
  foreach(int w in new int[]{92,135,0,70,40})row.ColumnStyles.Add(new ColumnStyle(w==0?SizeType.Percent:SizeType.Absolute,w==0?100:w));
  host.Items.AddRange(b.hosts.ToArray());host.Text=data.Host;path.Text=data.Path;
  host.Dock=path.Dock=DockStyle.Fill;
  host.BackColor=path.BackColor=Board.dark;host.ForeColor=path.ForeColor=Color.White;
  toggle=Board.Btn("连接",Switch,64);
  mode.Items.AddRange(new string[]{"日志","nvitop"});
  mode.SelectedIndex=item.Gpu?1:0;
  var field=new Panel{Dock=DockStyle.Fill};
  field.Controls.Add(path);field.Controls.Add(hint);
  row.Controls.Add(mode);row.Controls.Add(host);row.Controls.Add(field);row.Controls.Add(toggle);row.Controls.Add(Board.Btn("×",()=>b.Remove(this),34));
  var foot=new Panel{Dock=DockStyle.Bottom,Height=32};
  follow=Board.Btn("暂停滚动",()=>{auto=!auto;follow.Text=auto?(item.Gpu?"暂停刷新":"暂停滚动"):(item.Gpu?"恢复刷新":"回到最新");Flush();},85);follow.Dock=DockStyle.Right;
  state.Dock=DockStyle.Fill;state.TextAlign=ContentAlignment.MiddleLeft;state.AutoEllipsis=true;
  foot.Controls.Add(state);foot.Controls.Add(follow);
  log.Dock=DockStyle.Fill;log.ReadOnly=true;log.WordWrap=false;log.DetectUrls=false;log.BorderStyle=BorderStyle.None;
  log.Font=new Font("Consolas",10);log.BackColor=Board.dark;log.ForeColor=Color.FromArgb(211,225,237);
  hint.Click+=(s,e)=>{details=!details;ShowChart();};
  Controls.Add(chart);Controls.Add(log);Controls.Add(row);Controls.Add(foot);
  ShowMode();
  mode.SelectedIndexChanged+=(s,e)=>{
   bool restart=item.Live;
   Stop();
   item.Gpu=mode.SelectedIndex==1;
   ShowMode();
   if(restart && Ready())Start();
   b.Save();
  };
  EventHandler edit=(s,e)=>{if(item.Live)Stop();item.Host=host.Text.Trim();item.Path=path.Text.Trim();b.Save();};
  host.TextChanged+=edit;path.TextChanged+=edit;
  KeyEventHandler enter=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Start();b.Save();}};
  host.KeyDown+=enter;path.KeyDown+=enter;
  timer.Tick+=(s,e)=>Flush();timer.Start();Disposed+=(s,e)=>timer.Dispose();
 }
 void ShowChart(){
  chart.Visible=item.Gpu&&!details&&chart.Count>0;
  log.Visible=!item.Gpu||details||chart.Count==0;
  hint.Text=details?"返回 GPU 概览":"查看进程与原文";
 }
 void ResetView(){
  log.Clear();chart.UpdateData("");details=false;ShowChart();
 }
 void ShowMode(){
  lock(gate)buffer.Clear();
  ResetView();
  path.Visible=!item.Gpu;hint.Visible=item.Gpu;
  auto=true;follow.Text=item.Gpu?"暂停刷新":"暂停滚动";
  Status(item.Gpu?"填写服务器，连接后显示 GPU 和进程":"填写服务器和日志绝对路径");
 }
 void Status(string msg){state.Text=msg;state.ForeColor=item.Live?Board.mint:Color.LightSteelBlue;}
 void Switch(){if(item.Live)Stop();else Start();board.Save();}
 public void Stop(){
  generation++;item.Live=false;toggle.Text="连接";Status("已停止");
  try{if(proc!=null&&!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}
  proc=null;
 }
 public void Start(){
  Stop();if(!Ready()){Status(item.Gpu?"请填写 SSH 别名或 user@host":"请填 SSH 别名或 user@host，以及 / 开头的日志路径");return;}
  lock(gate)buffer.Clear();ResetView();auto=true;follow.Text=item.Gpu?"暂停刷新":"暂停滚动";item.Live=true;toggle.Text="停止";Run(generation);
 }
 static string Quote(string arg){return "\""+Regex.Replace(arg, @"(\\*)""", m=>new string((char)92,2*m.Groups[1].Length+1)+(char)34)+"\"";}
 internal static string Command(Entry item){
  // ASCII record separator marks a complete snapshot, even across SSH reads.
  if(item.Gpu)return @"base=
if command -v conda >/dev/null 2>&1; then
  base=$(conda info --base 2>/dev/null) || base=
elif [ -n ""${CONDA_EXE:-}"" ] && [ -x ""$CONDA_EXE"" ]; then
  base=$(""$CONDA_EXE"" info --base 2>/dev/null) || base=
fi
init=
if [ -r ""$HOME/.bashrc"" ]; then
  init=$(awk -F '""' '$2 ~ /^\/.*\/etc\/profile[.]d\/conda[.]sh$/ {print $2; exit}' ""$HOME/.bashrc"")
  init=${init%/etc/profile.d/conda.sh}
fi
for root in ""$base"" ""$init"" ""$HOME/miniconda3"" ""$HOME/anaconda3"" ""$HOME/miniforge3"" ""$HOME/mambaforge"" /opt/conda /opt/miniconda3 /opt/anaconda3 /opt/miniforge3; do
  if [ -n ""$root"" ] && [ -x ""$root/bin/nvitop"" ]; then
    PATH=""$root/bin:$PATH""
    break
  fi
done
export PATH=""$PATH:$HOME/.local/bin""
command -v nvitop >/dev/null || { echo 'nvitop unavailable: check Conda base and SSH PATH' >&2; exit 127; }
while :; do nvitop --once --no-unicode 2>&1; rc=$?; printf '\036' || exit 1; [ $rc -eq 0 ] || exit 1; sleep 3; done".Replace("\r", "");
  return "tail -n 120 -F -- '"+item.Path.Replace("'","'\\''")+"'";
 }
 async void Run(int id){
  string command=Command(item);
  string args="-T -n -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=10 -o ServerAliveInterval=15 -o ServerAliveCountMax=2 "+item.Host+" "+Quote(command);
  while(id==generation){
   Status("连接中  ·  "+item.Host);
   using(var p=new Process()){
    proc=p;p.StartInfo=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe"),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
    try{
     p.Start();
     await Task.WhenAll(Read(p.StandardOutput,id,item.Gpu),Read(p.StandardError,id));
     if(id!=generation)return;
     p.WaitForExit();
     if(p.ExitCode!=255){int exit=p.ExitCode;Stop();Status(item.Gpu?(exit==127?"未找到 nvitop，请检查 Conda base 和 SSH PATH":"nvitop 已退出，请检查 GPU 和驱动"):"远端命令结束，请检查日志路径及 tail");board.Save();return;}
    }catch(Exception ex){if(id!=generation)return;Stop();Status(ex.Message);board.Save();return;}
    proc=null;
   }
   Status("连接中断  ·  15 秒后重试");await Task.Delay(15000);
  }
 }
 internal static string LatestFrame(StringBuilder pending,string chunk){
  pending.Append(chunk);
  if(pending.Length>400000)pending.Remove(0,pending.Length-400000);
  string all=pending.ToString();
  int end=all.LastIndexOf('\x1e');
  if(end<0)return null;
  int begin=end==0?0:all.LastIndexOf('\x1e',end-1)+1;
  pending.Remove(0,end+1);
  return all.Substring(begin,end-begin);
 }
 async Task Read(StreamReader reader,int id,bool snapshots=false){
  var pending=new StringBuilder();
  char[] c=new char[4096];int n;
  while((n=await reader.ReadAsync(c,0,c.Length).ConfigureAwait(false))>0){
   lock(gate){
    if(id!=generation)return;
    if(snapshots){
     string frame=LatestFrame(pending,new string(c,0,n));
     if(frame==null)continue;
     buffer.Clear();buffer.Append(frame);
    }else buffer.Append(c,0,n);
    if(buffer.Length>200000)buffer.Remove(0,buffer.Length-150000);
   }
  }
 }
 void Flush(){
  if(!auto)return;
  string s;lock(gate){s=buffer.ToString();buffer.Clear();}
  if(s.Length==0)return;
  if(log.TextLength>350000){log.Select(0,150000);log.SelectedText="";}
  string clean=Regex.Replace(s,"\x1b\\[[0-9;?]*[a-zA-Z]","").Replace("\r\n","\n").Replace('\r','\n');
  if(item.Gpu){
   int pos=log.GetCharIndexFromPosition(new Point(1,1));
   log.Text=clean;log.SelectionStart=Math.Min(pos,log.TextLength);log.ScrollToCaret();
   chart.UpdateData(clean);ShowChart();
   if(item.Live&&proc!=null)Status("nvitop  ·  "+DateTime.Now.ToString("HH:mm:ss")+"    "+item.Host);
   return;
  }
  log.AppendText(clean);
  log.SelectionStart=log.TextLength;log.ScrollToCaret();
  if(item.Live&&proc!=null)Status("最近输出  ·  "+DateTime.Now.ToString("HH:mm:ss")+"    "+item.Host);
 }
}


class GpuChart : ScrollableControl {
 internal class Card {
  public string Id, Name, Temp, Power;
  public double Used, Total, Util;
 }
 List<Card> cards=new List<Card>();
 public int Count {get{return cards.Count;}}
 public GpuChart(){
  DoubleBuffered=true; AutoScroll=true; BackColor=Board.dark;
  Font=new Font("Segoe UI",9,FontStyle.Bold);
  ResizeRedraw=true;
 }
 static double GiB(string number,string unit){
  double n=double.Parse(number,System.Globalization.CultureInfo.InvariantCulture);
  return n*Math.Pow(1024,"BKMGT".IndexOf(unit[0])-3);
 }
 internal static List<Card> Parse(string text){
  var list=new List<Card>();
  Match id=null;
  foreach(string line in text.Split('\n')){
   var head=Regex.Match(line,@"^\|\s*(\d+)\s+(.+?)\s+(?:On|Off|N/A)\s*\|",RegexOptions.IgnoreCase);
   if(head.Success){id=head;continue;}
   if(id==null)continue;
   var m=Regex.Match(line,@"^\|[^|]*?(\d+C|N/A)\s+\S+\s+(\S+)\s*/[^|]*\|\s*(\d+(?:\.\d+)?)([KMGT]i?B|B)\s*/\s*(\d+(?:\.\d+)?)([KMGT]i?B|B)\s*\|\s*(\d+)%");
   if(!m.Success)continue;
   var v=m.Groups;
   list.Add(new Card{Id=id.Groups[1].Value,Name=id.Groups[2].Value,Temp=v[1].Value,Power=v[2].Value,
    Used=GiB(v[3].Value,v[4].Value),Total=GiB(v[5].Value,v[6].Value),Util=double.Parse(v[7].Value)});
   id=null;
  }
  return list;
 }
 public void UpdateData(string text){
  cards=Parse(text);
  AutoScrollMinSize=new Size(450,30+cards.Count*37);
  Invalidate();
 }
 static Color LoadColor(double n){
  return n>=80?Color.FromArgb(255,105,112):n>=30?Color.FromArgb(255,197,83):Color.FromArgb(85,222,157);
 }
 void LabelAt(Graphics g,string text,int x,int y,int width,Color color){
  TextRenderer.DrawText(g,text,Font,new Rectangle(x,y,width,20),color,
   TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
 }
 void Meter(Graphics g,int x,int y,int width,double val){
  using(var bg=new SolidBrush(Color.FromArgb(47,62,82)))
  using(var fg=new SolidBrush(LoadColor(val))){
   g.FillRectangle(bg,x,y,width,6);
   g.FillRectangle(fg,x,y,(int)Math.Round(width*Math.Min(100,val)/100),6);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  Graphics g=e.Graphics;
  int left=AutoScrollPosition.X+10, top=AutoScrollPosition.Y;
  int w=Math.Max(450,ClientSize.Width), mem=left+155, util=mem+(w-175)*55/100;
  Color dim=Color.FromArgb(165,185,208);
  LabelAt(g,"GPU   /   温度 · 功耗",left,top+4,150,dim);
  LabelAt(g,"显存   GiB",mem,top+4,140,dim);
  LabelAt(g,"GPU 利用率",util,top+4,120,dim);
  int y=top+27;
  foreach(Card c in cards){
   double pct=c.Total>0?100*c.Used/c.Total:0;
   LabelAt(g,"#"+c.Id+"  "+c.Name,left,y,150,Color.WhiteSmoke);
   LabelAt(g,c.Temp+"    "+c.Power,left,y+15,150,dim);
   LabelAt(g,string.Format("{0:0.#} / {1:0.#}   {2:0}%",c.Used,c.Total,pct),mem,y,util-mem-4,LoadColor(pct));
   LabelAt(g,c.Util+"%",util,y,115,LoadColor(c.Util));
   Meter(g,mem,y+23,util-mem-15,pct);
   Meter(g,util,y+23,left+w-util-22,c.Util);
   y+=37;
  }
 }
}
