using System;
using NAudio.Wave;
using NAudio.CoreAudioApi;
using System.Threading;
class Tone{
 static void Main(){
 using(var e=new MMDeviceEnumerator())
 using(var d=e.GetDevice("{0.0.0.00000000}.{039468be-3527-45cd-9db9-71e5f089a947}"))
 using(var m=e.GetDevice("{0.0.1.00000000}.{2d04a627-d95e-444c-a6ac-1f07c365c584}")){
 Console.WriteLine(d.AudioClient.MixFormat+" -> "+m.AudioClient.MixFormat);
 for(int i=0;i<WaveIn.DeviceCount;i++)if(WaveIn.GetCapabilities(i).ProductName.Contains("Steam Streaming Microphone")){
 foreach(int rate in new[]{8000,48000}){
 using(var w=new WasapiOut(d,AudioClientShareMode.Shared,true,60))
 using(var c=new WaveInEvent{DeviceNumber=i,WaveFormat=new WaveFormat(rate,16,1),BufferMilliseconds=20}){
 int n=0,k=0,first=-1,last=0;bool above=false;
 c.DataAvailable+=(s,a)=>{for(int j=0;j<a.BytesRecorded;j+=2){int v=BitConverter.ToInt16(a.Buffer,j);if(v>200&&!above){if(first<0)first=n;last=n;k++;above=true;}if(v< -200)above=false;n++;}};
 w.Init(new NAudio.Wave.SampleProviders.SignalGenerator(48000,2){Frequency=500,Gain=.04}.ToWaveProvider());c.StartRecording();Thread.Sleep(200);w.Play();Thread.Sleep(1500);w.Stop();Thread.Sleep(500);c.StopRecording();Thread.Sleep(100);Console.WriteLine(rate+" samples "+n+" duration "+(last-first)/(double)rate+" hz "+(k-1.0)*rate/(last-first));}
 }} }}
}
