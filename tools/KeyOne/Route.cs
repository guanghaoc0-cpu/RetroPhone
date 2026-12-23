using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using System.Diagnostics;
using System.Globalization;
// Windows 10 ABI: EarTrumpet IAudioPolicyConfigFactoryVariantForDownlevel
[Guid("2a59116d-6c4f-45e0-a74f-707e3fef9258"),InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
interface Policy{
void Slot0();void Slot1();void Slot2();void Slot3();void Slot4();void Slot5();void Slot6();void Slot7();void Slot8();void Slot9();void Slot10();void Slot11();void Slot12();void Slot13();void Slot14();void Slot15();void Slot16();void Slot17();void Slot18();
[PreserveSig]int Set(int pid,int flow,int role,IntPtr id);
[PreserveSig]int Get(int pid,int flow,int role,[MarshalAs(UnmanagedType.HString)]out string id);
}
class Route{
 [DllImport("combase.dll")]static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)]string s,int n,out IntPtr h);
 [DllImport("combase.dll")]static extern int WindowsDeleteString(IntPtr h);
 [DllImport("combase.dll")]static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Policy obj);
 static IntPtr H(string s){IntPtr h;Marshal.ThrowExceptionForHR(WindowsCreateString(s,s.Length,out h));return h;}
 const string target=@"\\?\SWD#MMDEVAPI#{0.0.0.00000000}.{039468be-3527-45cd-9db9-71e5f089a947}#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
 internal const string file="previous-output.txt";
 static void WriteAtomic(string[] lines){
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(tmp,lines);
   if(File.Exists(file))File.Delete(file);
   File.Move(tmp,file);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static void ReadProcessInfo(int pid,out string startTicks,out string processName){
  startTicks="";processName="";
  try{
   using(var proc=Process.GetProcessById(pid)){
    startTicks=proc.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
    processName=proc.ProcessName??"";
   }
  }catch{}
 }
 static bool IsProcessAlive(int pid){
  try{using(var proc=Process.GetProcessById(pid))return !proc.HasExited;}
  catch{return false;}
 }
 static void SetRole(Policy p,int pid,int role,string id){
  IntPtr v=string.IsNullOrEmpty(id)?IntPtr.Zero:H(id);
  try{Marshal.ThrowExceptionForHR(p.Set(pid,0,role,v));}finally{if(v!=IntPtr.Zero)WindowsDeleteString(v);}
 }
 public static string RecoverOrphan(){
  if(!File.Exists(file))return null;
  string[] lines;
  try{lines=File.ReadAllLines(file);}catch{return "输出路由标记无法读取，已保留待检查";}
  int pid;
  if(lines.Length>=4 && int.TryParse(lines[3],NumberStyles.Integer,CultureInfo.InvariantCulture,out pid)){
   long savedTicks=0;
   bool hasTicks=lines.Length>=5 && long.TryParse(lines[4],NumberStyles.Integer,CultureInfo.InvariantCulture,out savedTicks);
   string expectedName=lines.Length>=6 && !string.IsNullOrEmpty(lines[5])?lines[5]:"ChatGPT";
   try{
    using(var proc=Process.GetProcessById(pid)){
     if(!proc.HasExited &&
        string.Equals(proc.ProcessName,expectedName,StringComparison.OrdinalIgnoreCase) &&
        (!hasTicks || proc.StartTime.ToUniversalTime().Ticks==savedTicks)){
      try{Apply(pid,"end");return "启动恢复了残留的 "+expectedName+" 音频路由 ("+pid+")";}
      catch(Exception ex){return "残留路由恢复失败（已保留标记待重试）: "+ex.Message;}
     }
    }
   }catch{}
  }
  if(File.Exists(file))File.Delete(file);
  return "已清理过期或无 PID 的输出路由标记";
 }
 public static void Apply(int pid,string action){
  var h=H("Windows.Media.Internal.AudioPolicyConfig");var g=typeof(Policy).GUID;Policy p;
  try{Marshal.ThrowExceptionForHR(RoGetActivationFactory(h,ref g,out p));}finally{WindowsDeleteString(h);}
  try{
   if(action=="read" || action=="start"){
    string[] ids=new string[3];
    for(int i=0;i<3;i++){int hr=p.Get(pid,0,i,out ids[i]);if(hr<0 && hr!=unchecked((int)0x80070490))Marshal.ThrowExceptionForHR(hr);}
    if(action=="read")return;
    bool created=false;
    if(!File.Exists(file)){
     string ticks,name;ReadProcessInfo(pid,out ticks,out name);
     WriteAtomic(new[]{ids[0]??"",ids[1]??"",ids[2]??"",pid.ToString(CultureInfo.InvariantCulture),ticks,name});
     created=true;
    }
    var old=File.ReadAllLines(file);
    int applied=0;
    try{
     for(int i=0;i<3;i++){SetRole(p,pid,i,target);applied++;}
    }catch{
     bool rollbackFailed=false;
     for(int i=0;i<applied && i<old.Length;i++){
      try{SetRole(p,pid,i,old[i]);}catch{rollbackFailed=true;}
     }
     if(created && !rollbackFailed && File.Exists(file))try{File.Delete(file);}catch{}
     throw;
    }
    return;
   }
   if(action=="end"){
    if(!File.Exists(file))return;
    var old=File.ReadAllLines(file);
    var errors=new List<string>();
    for(int i=0;i<3 && i<old.Length;i++){
     try{SetRole(p,pid,i,old[i]);}
     catch(Exception ex){errors.Add("role "+i+": "+ex.Message);}
    }
    if(errors.Count==0 || !IsProcessAlive(pid)){
     if(File.Exists(file))File.Delete(file);
     return;
    }
    throw new InvalidOperationException("Failed to restore audio route: "+string.Join("; ",errors));
   }
  }finally{Marshal.ReleaseComObject(p);}
 }
}
