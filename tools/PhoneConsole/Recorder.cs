using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NAudio.Wave;
using NAudio.CoreAudioApi;
partial class ConsoleForm {
 readonly string folder=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\..\test"));
 readonly string state=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"call.state");
 Button record,play;
 Label info;
 WasapiCapture recorder;
 MMDevice phone;
 WaveFileWriter writer;
 string pending,last;
 bool stopping,closing,inCall;
 DateTime started;
 WaveFileReader reader;
 WaveOutEvent output;
 void SetupRecorder(){
  info=TextAt(this,"电话录音  ·  CABLE Output",28,557,380,36,true);
  record=Place(this,new Button{Text="开始采集",BackColor=teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat},418,557,148,36);
  play=Place(this,new Button{Text="播放上一段",BackColor=Color.White,FlatStyle=FlatStyle.Flat},578,557,156,36);
  ButtonAt("打开录音文件夹",746,557,168,delegate{Directory.CreateDirectory(folder);System.Diagnostics.Process.Start("explorer.exe","\""+folder+"\"");});
  if(Directory.Exists(folder))last=Directory.GetFiles(folder,"phone-*.wav").OrderByDescending(x=>File.GetLastWriteTimeUtc(x)).FirstOrDefault();
  play.Enabled=last!=null;
  record.Click+=(s,e)=>{if(recorder!=null)EndCapture();else BeginCapture();};
  play.Click+=(s,e)=>PlayLast();
 }
 void BeginCapture(){
  StopReplay();
  try{
   Directory.CreateDirectory(folder);
   phone=devices.GetDevice(CableId);
   recorder=new WasapiCapture(phone,true,40);
   pending=Path.Combine(folder,"phone-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".wav");
   writer=new WaveFileWriter(pending,recorder.WaveFormat);
   recorder.DataAvailable+=(s,e)=>writer.Write(e.Buffer,0,e.BytesRecorded);
   recorder.RecordingStopped+=(s,e)=>BeginInvoke(new Action(()=>Finish(e.Exception)));
   started=DateTime.Now;inCall=File.Exists(state);
   recorder.StartRecording();
   record.Text="停止并保存";record.BackColor=Color.Firebrick;play.Enabled=false;
   status.Text="仅采集电话线路。通话结束时自动保存，也可手动停止。";
  }catch(Exception ex){Finish(ex);}
 }
 void RecordTick(){
  if(recorder==null || stopping)return;
  bool active=File.Exists(state);
  if(inCall && !active){EndCapture();return;}
  inCall=active;
  info.Text=(active?"●  电话采集中  ":"●  采集中，请摘机  ")+(DateTime.Now-started).ToString(@"hh\:mm\:ss");
  if(writer.Length>1900000000L)EndCapture();
 }
 void EndCapture(){
  if(stopping)return;
  stopping=true;record.Enabled=false;
  recorder.StopRecording();
 }
 static string Boost(ref string path){
  using(var r=new AudioFileReader(path)){
   float[] b=new float[16384];int n;float peak=0;
   while((n=r.Read(b,0,b.Length))>0)
    for(int i=0;i<n;i++)peak=Math.Max(peak,Math.Abs(b[i]));
   if(peak<0.0001f)return "信号接近静音，请检查电话输入。";
   if(peak>=0.5f)return "原始电平充足。";
   float gain=Math.Min(8f,0.7f/peak);
   string dest=Path.ChangeExtension(path,"level.wav");
   r.Position=0;
   using(var w=new WaveFileWriter(dest,r.WaveFormat)){
    while((n=r.Read(b,0,b.Length))>0){
     for(int i=0;i<n;i++)b[i]*=gain;
     w.WriteSamples(b,0,n);
    }
   }
   path=dest;return "试听版已放大 "+gain.ToString("0.0")+" 倍，原件已保留。";
  }
 }
 void Finish(Exception error){
  try{
   if(recorder!=null)recorder.Dispose();
   if(phone!=null)phone.Dispose();
   if(writer!=null)writer.Dispose();
   if(error!=null)throw error;
   last=pending;
   string level=Boost(ref last);info.Text=Path.GetFileName(last);
   status.Text="已保存。"+level;
  }catch(Exception ex){info.Text="录音异常";status.Text=ex.Message;}
  finally{
   recorder=null;phone=null;writer=null;stopping=false;
   record.Enabled=true;record.Text="开始采集";record.BackColor=teal;play.Enabled=last!=null;
   if(closing)Close();
  }
 }
 void StopReplay(){
  var old=output;output=null;
  if(old!=null)old.Dispose();
  if(reader!=null)reader.Dispose();
  reader=null;play.Text="播放上一段";
 }
 void PlayLast(){
  if(output!=null){StopReplay();return;}
  try{
   using(var d=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)){
    if(d.DeviceFriendlyName=="VB-Audio Virtual Cable")throw new Exception("请先选择耳机或音箱作为默认输出。");
   }
   reader=new WaveFileReader(last);
   var player=output=new WaveOutEvent();
   player.PlaybackStopped+=(s,e)=>{if(output==player && !IsDisposed)BeginInvoke(new Action(()=>{if(output==player)StopReplay();}));};
   player.Init(reader);player.Play();play.Text="停止播放";
  }catch(Exception ex){StopReplay();status.Text=ex.Message;}
 }
 bool DeferClose(){
  StopReplay();
  if(recorder==null)return false;
  closing=true;EndCapture();return true;
 }
}
