using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

[ComImport,Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyClient {}
[Guid("f8679f50-850a-41cf-9c72-430f290290c8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioPolicy {
 void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat();
 void GetProcessingPeriod(); void SetProcessingPeriod(); void GetShareMode(); void SetShareMode();
 void GetPropertyValue(); void SetPropertyValue();
 void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,int role);
}
class MonitorRoute : IDisposable {
 WasapiCapture capture;
 WasapiOut player;
 public volatile bool Failed;
 public MonitorRoute(MMDevice source, MMDevice target) {
  try {
   capture=new WasapiCapture(source,true,40);
   var buffer=new BufferedWaveProvider(capture.WaveFormat) {
    BufferDuration=TimeSpan.FromMilliseconds(300), DiscardOnBufferOverflow=true
   };
   capture.DataAvailable+=(s,e)=>buffer.AddSamples(e.Buffer,0,e.BytesRecorded);
   capture.RecordingStopped+=(s,e)=>Failed=true;
   player=new WasapiOut(target,AudioClientShareMode.Shared,true,75);
   player.PlaybackStopped+=(s,e)=>Failed=true;
   player.Init(buffer);
   capture.StartRecording();
   player.Play();
  } catch { Dispose(); throw; }
 }
 public void Dispose(){
  try { if(capture!=null)capture.Dispose(); }
  finally { if(player!=null)player.Dispose(); }
 }
}
partial class ConsoleForm : Form {
 readonly MMDeviceEnumerator devices=new MMDeviceEnumerator();
 readonly Dictionary<CheckBox,MonitorRoute> routes=new Dictionary<CheckBox,MonitorRoute>();
 readonly Dictionary<DataFlow,ComboBox> choices=new Dictionary<DataFlow,ComboBox>();
 readonly Dictionary<DataFlow,string[]> original=new Dictionary<DataFlow,string[]>();
 readonly Panel grid=new Panel();
 readonly Label status=new Label();
 readonly List<MMDevice> endpoints=new List<MMDevice>();
 readonly Timer timer=new Timer{Interval=80};
 readonly Color ink=Color.FromArgb(24,48,57), teal=Color.FromArgb(0,112,100);
 readonly Font bold=new Font("Microsoft YaHei UI",10,FontStyle.Bold);
 string DefaultId(DataFlow flow,int role){
  using(var d=devices.GetDefaultAudioEndpoint(flow,(Role)role))return d.ID;
 }
 T Place<T>(Control parent,T c,int x,int y,int w,int h) where T:Control {
  c.SetBounds(x,y,w,h);parent.Controls.Add(c);return c;
 }
 Label TextAt(Control p,string title,int x,int y,int width,int height,bool strong=false){
  return Place(p,new Label{Text=title,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=strong?bold:Font},x,y,width,height);
 }
 void ButtonAt(string title,int x,int y,int width,Action action,bool primary=false){
  var b=Place(this,new Button{Text=title,FlatStyle=FlatStyle.Flat,BackColor=primary?teal:Color.White,ForeColor=primary?Color.White:ink,Cursor=Cursors.Hand},x,y,width,36);
  b.FlatAppearance.BorderColor=primary?teal:Color.LightGray;
  b.Click+=(s,e)=>{try{action();}catch(Exception err){status.Text=err.Message;}};
 }
 public ConsoleForm(){
  AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  Text="Retro Phone  ·  电话控制台";Font=new Font("Microsoft YaHei UI",10);
  ForeColor=ink;BackColor=Color.FromArgb(241,246,245);
  ClientSize=new Size(940,660);FormBorderStyle=FormBorderStyle.FixedSingle;
  MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  TextAt(this,"电话控制台",26,13,300,46).Font=new Font(Font.FontFamily,18,FontStyle.Bold);
  ButtonAt("刷新设备",652,20,116,RefreshDevices);
  ButtonAt("停止全部外放",780,20,134,StopAll,true);
  for(int i=0;i<2;i++){
   var panel=Place(this,new Panel{BackColor=Color.White},26+i*450,68,438,118);
   TextAt(panel,i==0?"当前输入":"当前输出",14,6,100,27,true).ForeColor=teal;
   volume[i]=TextAt(panel,"",116,6,306,27);
   volume[i].TextAlign=ContentAlignment.MiddleRight;
   live[i]=TextAt(panel,"",14,34,410,32,true);
   var track=Place(panel,new Panel{BackColor=Color.FromArgb(228,238,236)},16,79,320,12);
   bars[i]=Place(track,new Panel{BackColor=teal},0,0,0,12);
   peaks[i]=TextAt(panel,"",340,68,84,32);
   peaks[i].TextAlign=ContentAlignment.MiddleRight;
  }
  follow=Place(this,new CheckBox{Text="外放麦克风（跟随默认设备）"},350,21,280,34);
  follow.CheckedChanged+=(s,e)=>FollowDefault();
  TextAt(this,"Windows 默认设备",28,198,300,30,true);
  foreach(var flow in new[]{DataFlow.Capture,DataFlow.Render}){
   int x=flow==DataFlow.Capture?28:380;
   TextAt(this,flow==DataFlow.Capture?"输入":"输出",x,234,46,32);
   var box=Place(this,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DisplayMember="FriendlyName",DropDownWidth=420},x+48,236,290,32);
   choices.Add(flow,box);
   original.Add(flow,Enumerable.Range(0,3).Select(i=>DefaultId(flow,i)).ToArray());
  }
  ButtonAt("应用",738,231,76,()=>ChangeDefaults(false),true);
  ButtonAt("恢复",822,231,92,()=>ChangeDefaults(true));
  TextAt(this,"应用会切换系统默认设备。恢复可回到本次打开控制台时的设置。",28,274,880,28);
  TextAt(this,"声音外放",28,310,160,32,true);
  TextAt(this,"勾选才会从音箱播放。只看输入电平或录音，无需勾选。",151,310,760,32);
  grid.AutoScroll=true;grid.BackColor=Color.White;
  Place(this,grid,26,350,888,200);
  SetupRecorder();
  Place(this,status,28,598,884,44);status.ForeColor=teal;status.Font=bold;
  timer.Tick+=(s,e)=>{ UpdateLive();RecordTick();
   foreach(var b in routes.Where(r=>r.Value.Failed).Select(r=>r.Key).ToList()){
    b.Checked=false; status.Text="设备已断开或音频流中断，请刷新设备。";
   }
  };
  FormClosing+=(s,e)=>{if(DeferClose()){e.Cancel=true;return;}timer.Stop();StopMeter();StopAll();};
  FormClosed+=(s,e)=>{foreach(var d in endpoints)d.Dispose();devices.Dispose();};
  RefreshDevices();UpdateLive();SetupPages();timer.Start();
  if(phoneSpeaker!=null)phoneSpeaker.Checked=false;
  else status.Text="未找到原来的 Realtek 音箱或电话线路，未自动外放。";
 }
 readonly Label[] live=new Label[2],volume=new Label[2],peaks=new Label[2];
 readonly Panel[] bars=new Panel[2];
 readonly MMDevice[] current=new MMDevice[2];
 readonly Dictionary<string,CheckBox> cells=new Dictionary<string,CheckBox>();
 CheckBox follow,linked,phoneSpeaker;
 const string CableId="{0.0.1.00000000}.{1a8468ec-1c30-4e08-bd15-287de1413bd3}";
 const string SpeakerId="{0.0.0.00000000}.{5085845a-7339-4b38-8ebd-be779d54d65a}";
 WasapiCapture meter; string meterId;
 void StopMeter(){
  meterId=null;if(meter!=null){var old=meter;meter=null;old.Dispose();}
 }
 void UpdateMeter(){
  if(current[0]==null || !Visible || WindowState==FormWindowState.Minimized){StopMeter();return;}
  if(meter!=null && meterId==current[0].ID)return;StopMeter();
  try{
   meter=new WasapiCapture(current[0],true,60);
   meter.StartRecording();meterId=current[0].ID;
  }catch{StopMeter();status.Text="输入电平读取失败，请刷新设备。";}
 }
 int tick;
 void FollowDefault(){
  if(linked!=null){var old=linked;linked=null;old.Checked=false;}
  if(!follow.Checked)return;
  CheckBox box;
  if(current[0]==null || current[1]==null || !cells.TryGetValue(current[0].ID+current[1].ID,out box)){
   follow.Checked=false;status.Text="请选择可用的耳机或扬声器，避免声音回送至虚拟线缆。";return;
  }
  linked=box;box.Checked=true;
  if(!box.Checked)follow.Checked=false;
 }
 void UpdateLive(){
  bool poll=tick++%3==0,changed=false;
  for(int i=0;i<2;i++){
   try{
    var flow=i==0?DataFlow.Capture:DataFlow.Render;
    if(poll){
     string id=DefaultId(flow,1);
     if(i==0){
      var input=endpoints.FirstOrDefault(d=>d.ID==id);
      string title=input==null?"设备不可用，请刷新设备":(id==CableId?"电话 · CABLE Output":input.FriendlyName);
      if(live[0].Text!=title){
       live[0].Text=title;live[0].Refresh();
       try{System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"display.log"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+title+Environment.NewLine);}catch{}
      }
     }
     if(current[i]==null || current[i].ID!=id){
      var box=choices[flow];
      bool sync=box.SelectedItem==null || box.SelectedItem==current[i];
      current[i]=endpoints.FirstOrDefault(d=>d.ID==id);
      changed=true;
      if(current[i]==null)throw new Exception();
      if(sync && !box.DroppedDown)box.SelectedItem=current[i];
      if(i!=0)live[i].Text=current[i].FriendlyName;
     }
    }
    var dvc=current[i];if(dvc==null)continue;
    if(poll){
     var v=dvc.AudioEndpointVolume;
     volume[i].Text=(v.Mute?"已静音  ·  ":"")+(i==0?"输入音量 ":"系统音量 ")+Math.Round(v.MasterVolumeLevelScalar*100)+"%";
    }
    double value=Math.Min(1,Math.Max(0,dvc.AudioMeterInformation.MasterPeakValue));
    bars[i].Width=(int)(bars[i].Parent.ClientSize.Width*value);
    bars[i].BackColor=value>.95?Color.IndianRed:teal;
    peaks[i].Text="峰值 "+Math.Round(value*100)+"%";
   }catch{
    current[i]=null;changed=true;live[i].Text="设备不可用，请刷新设备";
    bars[i].Width=0;peaks[i].Text=volume[i].Text="";
   }
  }
  if(poll)UpdateMeter(); if(changed && follow.Checked)FollowDefault();
 }
 void ChangeDefaults(bool restore){
  var policy=(IAudioPolicy)new PolicyClient();
  var undo=new Stack<Action>();
  try{
   foreach(var pair in choices){
    var selected=(MMDevice)pair.Value.SelectedItem;
    if(!restore && selected.ID==DefaultId(pair.Key,1))continue;
    for(int i=0;i<3;i++){
     int role=i;string old=DefaultId(pair.Key,role);
     string next=restore?original[pair.Key][role]:selected.ID;

     if(old==next)continue;
     policy.SetDefaultEndpoint(next,role);
     undo.Push(()=>policy.SetDefaultEndpoint(old,role));
     if(DefaultId(pair.Key,role)!=next)throw new Exception("系统未接受设备切换");
    }
   }
   SyncDefaults();status.Text=restore?"已恢复打开时的默认设备":"已应用系统默认设备";
  }catch{
   while(undo.Count>0){try{undo.Pop()();}catch{}}
   SyncDefaults();throw;
  }finally{Marshal.ReleaseComObject(policy);}
 }
 void SyncDefaults(){
  foreach(var pair in choices){
   string id=DefaultId(pair.Key,1);
   pair.Value.SelectedItem=endpoints.FirstOrDefault(d=>d.ID==id);
  }
 }
 void StopAll(){
  follow.Checked=false;foreach(var b in routes.Keys.ToList())b.Checked=false;
  status.Text="已关闭监听，电话录音通道仍可使用。";
 }
 void RefreshDevices(){
  StopMeter();phoneSpeaker=null;StopAll();cells.Clear();current[0]=current[1]=null;tick=0;
  foreach(var b in choices.Values)b.Items.Clear();
  while(grid.Controls.Count>0)grid.Controls[0].Dispose();
  foreach(var d in endpoints)d.Dispose();endpoints.Clear();
  endpoints.AddRange(devices.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Active));
  foreach(var d in endpoints)choices[d.DataFlow].Items.Add(d);
  SyncDefaults();
  var outputs=endpoints.Where(d=>d.DataFlow==DataFlow.Render && d.DeviceFriendlyName!="VB-Audio Virtual Cable").OrderByDescending(d=>d.DeviceFriendlyName.Contains("Realtek")).ToList();
  var inputs=endpoints.Where(d=>d.DataFlow==DataFlow.Capture).OrderByDescending(d=>d.DeviceFriendlyName=="VB-Audio Virtual Cable").ToList();
  TextAt(grid,"   输入来源  →  播放设备",0,0,256,54,true);
  int width=Math.Max(150,620/Math.Max(1,outputs.Count));
  for(int j=0;j<outputs.Count;j++){
   var h=TextAt(grid,outputs[j].DeviceFriendlyName,258+j*width,0,width-3,54);
   h.TextAlign=ContentAlignment.MiddleCenter;
  }
  for(int i=0;i<inputs.Count;i++){
   var source=inputs[i];int y=55+52*i;
   bool phone=source.DeviceFriendlyName=="VB-Audio Virtual Cable";
   var label=TextAt(grid,phone?"   电话  ·  CABLE Output":"   "+source.DeviceFriendlyName,0,y,255,48,true);
   if(phone)label.ForeColor=teal;
   for(int j=0;j<outputs.Count;j++){
    var target=outputs[j];
    var check=Place(grid,new CheckBox{CheckAlign=ContentAlignment.MiddleCenter,AccessibleName=source.FriendlyName+" → "+target.FriendlyName,Cursor=Cursors.Hand,BackColor=phone?Color.FromArgb(222,244,236):Color.FromArgb(245,248,249)},258+j*width,y,width-3,48);
    if(source.ID==CableId && target.ID==SpeakerId)phoneSpeaker=check;cells[source.ID+target.ID]=check;
    check.CheckedChanged+=(s,e)=>{
     if(!check.Checked && linked==check){linked=null;follow.Checked=false;}
     if(check.Checked){
      try{routes.Add(check,new MonitorRoute(source,target));}
      catch(Exception ex){check.Checked=false;status.Text="启动失败："+ex.Message;return;}
     }else if(routes.ContainsKey(check)){
      var r=routes[check];routes.Remove(check);r.Dispose();
     }
     status.Text=String.Format("正在监听 {0} 条线路  ·  取消勾选即可停止对应声音",routes.Count);
    };
   }
  }
  status.Text="监听已关闭  ·  建议用耳机监听麦克风，避免啸叫";
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
  if(args.Contains("--check")){
   try { using(var e=new MMDeviceEnumerator()){
    var all=e.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Active);
    using(var route=new MonitorRoute(all.First(d=>d.DataFlow==DataFlow.Capture && d.DeviceFriendlyName=="VB-Audio Virtual Cable"),all.First(d=>d.DataFlow==DataFlow.Render && d.DeviceFriendlyName.Contains("Realtek")))){
     System.Threading.Thread.Sleep(700);Environment.ExitCode=route.Failed?2:0;
    }
   } } catch(Exception ex){System.IO.File.WriteAllText("check-error.txt",ex.ToString());Environment.ExitCode=3;}return;
  }
  Application.Run(new ConsoleForm());
 }
}
