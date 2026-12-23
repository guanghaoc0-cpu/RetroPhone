using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.CoreAudioApi;
class CallAudio {
 static string dir=AppDomain.CurrentDomain.BaseDirectory;
 static string file=dir+"call.state";
 static string restoreFile=dir+"call.restore";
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
 static void WriteAtomic(string path,string[] lines){
 string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 File.WriteAllLines(tmp,lines);
 if(File.Exists(path))File.Delete(path);
 File.Move(tmp,path);
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static void Change(bool start){
 using(var e=new MMDeviceEnumerator()){
 var p=(IAudioPolicy)new PolicyClient();
 try{
 if(start){
 if(File.Exists(file))return;
 using(var d=e.GetDevice(cable))if(d.State!=DeviceState.Active)throw new Exception("Cable offline");
 string[] ids=new string[6];for(int i=0;i<6;i++)ids[i]=Id(e,i);
 if(File.Exists(restoreFile)){
  try{
   var pending=File.ReadAllLines(restoreFile);
   for(int i=0;i<3 && i<pending.Length;i++)if(!string.IsNullOrEmpty(pending[i]) && pending[i]!=cable)ids[i]=pending[i];
  }catch(Exception ex){Log("restoreFile read: "+ex.Message);}
 }
 WriteAtomic(file,ids);
 if(File.Exists(restoreFile))try{File.Delete(restoreFile);}catch{}
 for(int i=0;i<3;i++){
 if(Id(e,i)!=cable)p.SetDefaultEndpoint(cable,i);
 }
 for(int i=0;i<3;i++)if(Id(e,i)!=cable)throw new Exception("Mismatch role "+i);
 Level(e,true);
 Log("connected: cable, speakers unchanged");
 return;
 }
 string source=File.Exists(file)?file:(File.Exists(restoreFile)?restoreFile:null);
 if(source==null)return;
 var old=File.ReadAllLines(source);
 Level(e,false);
 bool anyFailed=false;
 var notes=new List<string>();
 for(int i=0;i<3 && i<old.Length;i++){
 try{
 string cur=Id(e,i),next=old[i];
 if(cur==next)continue;
 if(cur!=cable){notes.Add("role "+i+" changed by user");continue;}
 p.SetDefaultEndpoint(next,i);
 if(Id(e,i)!=next){anyFailed=true;notes.Add("role "+i+" restore mismatch");}
 }catch(Exception ex){anyFailed=true;notes.Add("role "+i+" "+ex.Message);}
 }
 if(anyFailed){
  WriteAtomic(restoreFile,old);
  if(File.Exists(file))File.Delete(file);
  Log("ended with pending restore (saved call.restore): "+string.Join("; ",notes));
 }else{
  if(File.Exists(file))File.Delete(file);
  if(File.Exists(restoreFile))File.Delete(restoreFile);
  Log(notes.Count==0?"ended: capture roles restored":"ended: "+string.Join("; ",notes));
 }
 }finally{Marshal.ReleaseComObject(p);}
 }}
 static void Run(bool start){
 using(var m=new Mutex(false,"RetroPhoneCallAudio")){
 try{m.WaitOne();}catch(AbandonedMutexException){}
 try{Change(start);}catch(Exception ex){Log(ex.Message);if(start){try{Change(false);}catch(Exception rx){Log("rollback: "+rx.Message);}}}finally{m.ReleaseMutex();}
 }}
 static void Main(){
 try{
 bool start=Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]).Equals("CallStart",StringComparison.OrdinalIgnoreCase);
 Run(start);
 if(start)while(File.Exists(file)){Thread.Sleep(750);if(!PhoneCallRequest.Running("MicroSIP","../MicroSIP-Lite")){Run(false);break;}}
 }catch(Exception ex){Log(ex.Message);}
 }
}
