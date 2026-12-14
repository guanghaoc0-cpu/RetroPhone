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
 void GetMixFormat(); void GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)]string id,int def,out IntPtr fmt); void ResetDeviceFormat(); void SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)]string id,IntPtr fmt,IntPtr mix);
 void GetProcessingPeriod(); void SetProcessingPeriod(); void GetShareMode(); void SetShareMode();
 void GetPropertyValue(); void SetPropertyValue();
 void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,int role);
 void SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id,int visible);
}
class Match{
 static void Main(string[] args){
 string o="{0.0.0.00000000}.{039468be-3527-45cd-9db9-71e5f089a947}",m="{0.0.1.00000000}.{2d04a627-d95e-444c-a6ac-1f07c365c584}";
 var p=(IAudioPolicy)new PolicyClient();
 foreach(var id in new[]{o,m}){
 IntPtr ptr;p.GetDeviceFormat(id,0,out ptr);var b=new byte[18+Marshal.ReadInt16(ptr,16)];Marshal.Copy(ptr,b,0,b.Length);Console.WriteLine(BitConverter.ToString(b));string path=id==o?"before-return/render.fmt":"before-return/mic.fmt";if(!System.IO.File.Exists(path))System.IO.File.WriteAllBytes(path,b);
 if(args.Length==0)continue;
 if(args[0]=="restore" || (args[0]=="mic"?id==m:id==o)){
 var data=System.IO.File.ReadAllBytes(args[0]=="restore"?path:id==m?"before-return/render.fmt":"before-return/mic.fmt");
 IntPtr x=Marshal.AllocCoTaskMem(data.Length);Marshal.Copy(data,0,x,data.Length);
 try{p.SetDeviceFormat(id,x,IntPtr.Zero);Console.WriteLine("OK");}catch(Exception ex){Console.WriteLine(ex.Message);}
 }
 }}}
