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
 void SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id,int visible);
}
class Switch{
 static void Main(string[] a){
 string id="{0.0.1.00000000}.{2d04a627-d95e-444c-a6ac-1f07c365c584}";
 using(var e=new MMDeviceEnumerator()){
 var ids=Enumerable.Range(0,3).Select(i=>e.GetDefaultAudioEndpoint(DataFlow.Capture,(Role)i).ID).ToArray();
 var p=(IAudioPolicy)new PolicyClient();p.SetEndpointVisibility(id,a[0]=="on"?1:0);System.Threading.Thread.Sleep(800);
 for(int i=0;i<3;i++)if(e.GetDefaultAudioEndpoint(DataFlow.Capture,(Role)i).ID!=ids[i])p.SetDefaultEndpoint(ids[i],i);
 for(int i=0;i<WaveIn.DeviceCount;i++)Console.WriteLine(WaveIn.GetCapabilities(i).ProductName);
 }}}
