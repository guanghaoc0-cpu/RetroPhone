using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Linq;
partial class ConsoleForm {
 void SetupPages(){
  var old=Controls.Cast<Control>().ToArray();
  ClientSize=new Size(956,708);
  var tabs=Place(this,new TabControl{ItemSize=new Size(180,36),SizeMode=TabSizeMode.Fixed},4,4,948,700);
  var dial=new TabPage("呼叫与按键"){BackColor=BackColor};
  var audio=new TabPage("音频调试"){BackColor=BackColor};
  tabs.TabPages.AddRange(new[]{dial,audio});
  foreach(var c in old)audio.Controls.Add(c);
  string root=AppDomain.CurrentDomain.BaseDirectory;
  string dir=Path.GetFullPath(Path.Combine(root,@"..\KeyOne"));
  TextAt(dial,"电话控制台",32,20,480,54,true).Font=new Font(Font.FontFamily,20,FontStyle.Bold);
  var card=Place(dial,new Panel{BackColor=Color.White},34,84,860,124);
  var line=TextAt(card,"正在检查电话",24,12,512,56,true);
  line.Font=new Font(Font.FontFamily,16,FontStyle.Bold);line.ForeColor=teal;
  var desc=TextAt(card,"",24,74,512,36);
  SetupRingTest(card);
  var key=Place(dial,new Panel{BackColor=Color.White},34,220,860,246);
  var digit=TextAt(key,"1",24,16,62,62,true);digit.BackColor=teal;digit.ForeColor=Color.White;digit.Font=new Font(Font.FontFamily,26);digit.TextAlign=ContentAlignment.MiddleCenter;
  TextAt(key,"新建 ChatGPT 实时语音对话",110,26,472,40,true);
  var second=TextAt(key,"2",24,98,62,62,true);
  second.TextAlign=digit.TextAlign;second.Font=digit.Font;second.BackColor=teal;second.ForeColor=Color.White;
  TextAt(key,"打开 Dot（Chat酱）并发起通话",110,108,520,40,true);
  var pinKey=TextAt(key,"01–09",24,174,110,54,true);
  pinKey.BackColor=teal;pinKey.ForeColor=Color.White;pinKey.TextAlign=ContentAlignment.MiddleCenter;
  TextAt(key,"按置顶顺序听写，挂机直接发送",150,181,480,40,true);
  var toggle=Place(key,new Button{BackColor=teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat},658,66,172,48);
  var callChat=Place(key,new Button{Text="来电接 ChatGPT",BackColor=Color.White,FlatStyle=FlatStyle.Flat},658,125,172,40);
  callChat.Click+=(s,e)=>RingVoiceFromConsole("chatgpt");
  var callDot=Place(key,new Button{Text="来电接 Chat酱",BackColor=Color.White,FlatStyle=FlatStyle.Flat},658,176,172,40);
  callDot.Click+=(s,e)=>RingVoiceFromConsole("dot");
  var summary=TextAt(dial,"",34,467,856,106);
  TextAt(dial,"按 1 或 2 可用听筒双向通话，挂机结束语音。置顶拨号在挂机后发送听写。",34,574,868,48);
  Func<bool> active=()=>Process.GetProcessesByName("KeyOne").Any(p=>{p.Dispose();return true;});
  toggle.Click+=(s,e)=>{try{
   if(active())File.WriteAllText(Path.Combine(dir,"stop.flag"),"stop");
   else Process.Start(Path.Combine(dir,"KeyOne.exe"));
  }catch(Exception ex){summary.Text=ex.Message;}};
  Action update=()=>{
   bool up=File.Exists(Path.Combine(root,"call.state"));
   line.Text=up?"通话中  ·  电话麦克风":Process.GetProcessesByName("MicroSIP").Length>0?"待机  ·  MicroSIP 已运行":"请启动 MicroSIP";
   desc.Text=up?"挂回听筒即可恢复之前的输入设备":"摘机自动接通，挂机自动断开";
   toggle.Text=active()?"停用按键":"启用按键";
   try{var rows=File.ReadAllLines(Path.Combine(dir,"events.txt"));summary.Text=string.Join(Environment.NewLine,rows.Skip(Math.Max(0,rows.Length-4)));}catch(IOException){}
  };
  int frames=0;timer.Tick+=(s,e)=>{if(++frames%12==0)update();};update();
 }
}
