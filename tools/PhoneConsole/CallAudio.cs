using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using NAudio.CoreAudioApi;
class CallAudio {
 static string dir=AppDomain.CurrentDomain.BaseDirectory;
 static string file=dir+"call.state";
 const string cable="{0.0.1.00000000}.{1a8468ec-1c30-4e08-bd15-287de1413bd3}";
 static void Log(string s){File.AppendAllText(dir+"call.log",DateTime.Now.ToString("s")+" "+s+Environment.NewLine);}
 static string Id(MMDeviceEnumerator e,int i){using(var d=e.GetDefaultAudioEndpoint(i<3?DataFlow.Capture:DataFlow.Render,(Role)(i%3)))return d.ID;}
 static void Level(MMDeviceEnumerator e,bool start){
  try{
   string path=dir+"cable.level";
   using(var d=e.GetDevice(cable)){
    var v=d.AudioEndpointVolume;
    if(start){
     File.WriteAllText(path,v.MasterVolumeLevelScalar.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
     if(!v.Mute && v.MasterVolumeLevelScalar<0.99f)v.MasterVolumeLevelScalar=1f;
     Log("Cable level "+v.MasterVolumeLevelScalar+" mute="+v.Mute);
    }else if(File.Exists(path)){
     float prior=float.Parse(File.ReadAllText(path),System.Globalization.CultureInfo.InvariantCulture);
     if(prior<0.99f && v.MasterVolumeLevelScalar>0.999f)v.MasterVolumeLevelScalar=prior;
     File.Delete(path);
    }
   }
  }catch(Exception ex){Log("Level: "+ex.Message);}
 }
 static void Change(bool start){
 using(var e=new MMDeviceEnumerator()){
 var p=(IAudioPolicy)new PolicyClient();
 if(start){
 if(File.Exists(file))return;
 using(var d=e.GetDevice(cable))if(d.State!=DeviceState.Active)throw new Exception("Cable offline");
 string[] ids=new string[6];for(int i=0;i<6;i++)ids[i]=Id(e,i);
 File.WriteAllLines(file+".tmp",ids);File.Move(file+".tmp",file);
 }
 if(!File.Exists(file))return;
 var old=File.ReadAllLines(file);if(!start)Level(e,false);
 for(int i=0;i<3;i++){
 string next=start?cable:old[i];
 if(Id(e,i)!=next && (start || Id(e,i)==cable))p.SetDefaultEndpoint(next,i);
 }
 for(int i=0;i<6;i++)if(Id(e,i)!=(start && i<3?cable:old[i]))throw new Exception("Mismatch role "+i);
 if(start)Level(e,true);else File.Delete(file);
 Log(start?"connected: cable, speakers unchanged":"ended: six roles restored");
 }}
 static void Run(bool start){
 using(var m=new Mutex(false,"RetroPhoneCallAudio")){
 try{m.WaitOne();}catch(AbandonedMutexException){}
 try{Change(start);}catch(Exception ex){Log(ex.Message);if(start)Change(false);}finally{m.ReleaseMutex();}
 }}
 static void Main(){
 try{
 bool start=Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]).Equals("CallStart",StringComparison.OrdinalIgnoreCase);
 Run(start);
 if(start)while(File.Exists(file)){Thread.Sleep(750);if(Process.GetProcessesByName("MicroSIP").Length==0){Run(false);break;}}
 }catch(Exception ex){Log(ex.Message);}
 }
}
