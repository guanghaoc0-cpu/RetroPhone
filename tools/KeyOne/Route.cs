using System;
using System.Runtime.InteropServices;
using System.IO;
using System.Diagnostics;
using System.Linq;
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
 const string file="previous-output.txt";
 public static void Apply(int pid,string action){
 var h=H("Windows.Media.Internal.AudioPolicyConfig");var g=typeof(Policy).GUID;Policy p;
 try{Marshal.ThrowExceptionForHR(RoGetActivationFactory(h,ref g,out p));}finally{WindowsDeleteString(h);}
 string[] ids=new string[3];
 for(int i=0;i<3;i++){int hr=p.Get(pid,0,i,out ids[i]);Console.WriteLine(hr+" "+ids[i]);if(hr<0 && hr!=unchecked((int)0x80070490))Marshal.ThrowExceptionForHR(hr);}
 if(action=="read")return;
 if(action=="start" && !File.Exists(file))File.WriteAllLines(file,ids);
 if(!File.Exists(file))return;
 var old=File.ReadAllLines(file);
 for(int i=0;i<3;i++){
 string next=action=="start"?target:old[i];
 IntPtr v=string.IsNullOrEmpty(next)?IntPtr.Zero:H(next);
 try{Marshal.ThrowExceptionForHR(p.Set(pid,0,i,v));}finally{if(v!=IntPtr.Zero)WindowsDeleteString(v);}
 }
 if(action=="end")File.Delete(file);
 }
}
