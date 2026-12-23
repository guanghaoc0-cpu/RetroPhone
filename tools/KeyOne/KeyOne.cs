using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Linq;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using A=System.Windows.Automation.AutomationElement;
partial class KeyOne{
 static string state=@"..\PhoneConsole\call.state", log=@"..\MicroSIP-Lite\MicroSIP_log.txt";
 static IntPtr win;
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr w,int n);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
 static void Note(string s){
  try{
   using(var fs=new FileStream("events.txt",FileMode.Append,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete))
   using(var sw=new StreamWriter(fs,new System.Text.UTF8Encoding(false)))sw.WriteLine(DateTime.Now.ToString("HH:mm:ss ")+s);
  }catch(IOException){}
 }
 static void Ready(){
 if(!File.Exists(state)||File.Exists("stop.flag"))throw new Exception("未接通");
 using(var e=new MMDeviceEnumerator())using(var d=e.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia))
 if(d.ID!="{0.0.1.00000000}.{1a8468ec-1c30-4e08-bd15-287de1413bd3}")throw new Exception("非电话输入");
 }
 static A[] Buttons(){
 for(int retry=0;;retry++){try{var r=A.FromHandle(win);
 return r.FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Button)).Cast<A>().Where(x=>!x.Current.IsOffscreen && x.Current.IsEnabled).ToArray();}catch(ElementNotAvailableException){if(retry==5)throw;Thread.Sleep(120);}}
 }
 static void Press(A b){Ready();object pattern;
 if(b.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)){((InvokePattern)pattern).Invoke();return;}
 if(b.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern)){((SelectionItemPattern)pattern).Select();return;}
 if(b.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pattern)){
  var expand=(ExpandCollapsePattern)pattern;
  if(expand.Current.ExpandCollapseState==ExpandCollapseState.Collapsed){expand.Expand();return;}
 }
 throw new InvalidOperationException("无法操作界面控件："+b.Current.Name);
 }
 static int owner,audioPid;
 [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
 static extern bool QueryFullProcessImageName(IntPtr process,int flags,System.Text.StringBuilder path,ref int length);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 static string ImagePath(int pid){
  IntPtr handle=OpenProcess(0x1000,false,pid);
  if(handle==IntPtr.Zero)return null;
  try{
   var path=new System.Text.StringBuilder(1024);
   int length=path.Capacity;
   return QueryFullProcessImageName(handle,0,path,ref length)?path.ToString():null;
  }finally{CloseHandle(handle);}
 }
 static int FindAudioProcess(bool activeOnly){
  using(var app=Process.GetProcessById(owner)){
   string image=ImagePath(app.Id) ?? app.MainModule.FileName;
   var ids=new System.Collections.Generic.HashSet<int>();
   foreach(var candidate in Process.GetProcessesByName(app.ProcessName)){
    using(candidate){
     try{
      if(String.Equals(ImagePath(candidate.Id),image,StringComparison.OrdinalIgnoreCase))ids.Add(candidate.Id);
     }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
    }
   }
   var candidates=new System.Collections.Generic.List<int>();
   using(var e=new MMDeviceEnumerator()){
    foreach(var flow in new[]{DataFlow.Render,DataFlow.Capture})
    foreach(var d in e.EnumerateAudioEndPoints(flow,DeviceState.Active)){
     using(d){
      var ss=d.AudioSessionManager.Sessions;
      for(int i=0;i<ss.Count;i++){
       using(var session=ss[i]){
        int id=(int)session.GetProcessID;
        if(ids.Contains(id) && (!activeOnly || session.State==NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive))candidates.Add(id);
       }
      }
     }
    }
   }
   foreach(int id in (activeOnly?candidates:candidates.Concat(ids)).Distinct()){
    try{
     Route.Apply(id,"read");
     return id;
    }catch(ArgumentException){}catch(COMException){}
   }
   return 0;
  }
 }
 static bool ours;
 static string[] endNames={"结束通话","挂断","挂断通话","停止通话","结束语音通话","离开通话"};
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 static bool DotLink(A x){
  string name=x.Current.Name;
  if(name=="Chat酱" || name=="Dot" || name.StartsWith("Chat酱 ") || name.StartsWith("Dot "))return true;
  if(!x.Current.ClassName.Contains("sidebar-item"))return false;
  var parent=TreeWalker.RawViewWalker.GetParent(x);
  if(parent==null||parent.Current.ControlType!=ControlType.ListItem)return false;
  name=parent.Current.Name;
  return name=="Chat酱"||name=="Dot"||name.StartsWith("Chat酱 ")||name.StartsWith("Dot ");
 }
 static void Hangup(){
  Process p=null;
  for(int i=0;i<24;i++){
   p=Process.GetProcessesByName("ChatGPT").FirstOrDefault(x=>x.Id==owner && x.MainWindowHandle!=IntPtr.Zero);
   if(p!=null)break;
   if(i==0)Process.Start("explorer.exe",@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");
   Thread.Sleep(300);
  }
  if(p==null)throw new Exception("原 ChatGPT 会话已退出，请确认 Dot 状态");
  win=p.MainWindowHandle;
  if(IsIconic(win))ShowWindow(win,9);
  if(GetForegroundWindow()!=win){SetForegroundWindow(win);Thread.Sleep(250);}
  bool opened=false,expanded=false;
  for(int i=0;i<14;i++){
   if(File.Exists(state)&&!File.Exists("stop.flag"))return;
   var buttons=Buttons();
   var end=buttons.SingleOrDefault(x=>endNames.Contains(x.Current.Name));
   var link=buttons.FirstOrDefault(DotLink);
   if(end!=null && (opened || buttons.Any(x=>x.Current.Name=="拖动通话控件") || (link!=null && link.Current.Name.Contains("正在通话")))){
    ((InvokePattern)end.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    for(int j=0;j<10;j++){
     Thread.Sleep(300);var after=Buttons();
     if(!after.Any(x=>endNames.Contains(x.Current.Name)) && after.Any(x=>x.Current.Name=="发起通话" || x.Current.Name=="Chat酱")){
      Note("已确认 Dot 挂断");return;
     }
    }
    Note("已请求挂断，请确认 Dot 状态");return;
   }
   if(!opened && link!=null){
    ((InvokePattern)link.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    Note("挂机时返回 Dot");opened=true;Thread.Sleep(550);continue;
   }
   if(!expanded && link==null){
    var side=buttons.FirstOrDefault(x=>x.Current.Name=="显示侧边栏"||x.Current.Name=="展开侧边栏");
    if(side!=null){((InvokePattern)side.GetCurrentPattern(InvokePattern.Pattern)).Invoke();expanded=true;}
   }
   if(opened && buttons.Any(x=>x.Current.Name=="发起通话") && i>3){Note("Dot 当前已空闲");return;}
   Thread.Sleep(300);
  }
  Note("未找到挂断按钮，请手动检查 Dot");
 }
 static void End(){
  if(owner==0){FinishIncomingVoice();return;}
  int pid=audioPid;
  try{if(ours){if(agyVoice)EndAgyVoice();else if(regularVoice)EndRegularVoice();else Hangup();}}
  finally{
   owner=0;ours=false;regularVoice=false;agyVoice=false;
   audioPid=0;try{if(pid!=0){Route.Apply(pid,"end");Note("已恢复应用输出");}}finally{FinishIncomingVoice();}
  }
 }
 static void Dot(A[] b){
  bool dotPage=false;
  for(int attempt=0;attempt<18 && !dotPage;attempt++){
   Ready();
   try{
    b=Buttons();
    if(b.Count(x=>x.Current.Name=="发起通话")==1){dotPage=true;break;}
    var link=b.FirstOrDefault(DotLink);
    if(link!=null){
     Press(link);dotPage=true;Note("进入 Chat酱");Thread.Sleep(600);break;
    }
    var sidebar=b.FirstOrDefault(x=>x.Current.Name=="显示侧边栏"||x.Current.Name=="展开侧边栏");
    if(sidebar!=null && attempt<3)Press(sidebar);
   }catch(ElementNotAvailableException){}
   Thread.Sleep(300);
  }
  if(!dotPage)throw new InvalidOperationException("普通 ChatGPT 模式未找到 Chat酱，请检查侧栏");
  for(int i=0;i<8;i++){
   Ready();
   A call;
   try{
    b=Buttons();
    call=b.SingleOrDefault(x=>x.Current.Name=="发起通话");
   }catch(ElementNotAvailableException){Thread.Sleep(250);continue;}
   if(call!=null){
    Ready();object pattern;
    if(call.TryGetCurrentPattern(TogglePattern.Pattern,out pattern)&&((TogglePattern)pattern).Current.ToggleState!=ToggleState.Off)throw new Exception("Dot 已在通话或状态未知");
    int existingAudio=FindAudioProcess(true);
    if(existingAudio==0)existingAudio=FindAudioProcess(false);
    if(existingAudio!=0)ConnectVoiceOutput(existingAudio);
    Ready();
    call=Buttons().SingleOrDefault(x=>x.Current.Name=="发起通话");
    if(call==null)throw new InvalidOperationException("音频切换后未找到发起通话");
    if(call.TryGetCurrentPattern(TogglePattern.Pattern,out pattern)){
     var toggle=(TogglePattern)pattern;
     if(toggle.Current.ToggleState!=ToggleState.Off)throw new InvalidOperationException("Dot 已在通话或状态未知");
     toggle.Toggle();
    }else Press(call);
    ours=true;Note("已点击发起通话");
    bool audioConfirmed=false;
    int preBoundPid=audioPid,sameHits=0;
    for(int j=0;j<40 && !audioConfirmed && File.Exists(state);j++){
     Thread.Sleep(220);
     int actualAudio=FindAudioProcess(true);
     if(actualAudio!=0 && File.Exists(state)){
      if(actualAudio!=audioPid){
       ConnectVoiceOutput(actualAudio);
       audioConfirmed=(audioPid==actualAudio);
      }else if(preBoundPid==0 || ++sameHits>=4){
       audioConfirmed=true;
      }
     }
    }
    Thread.Sleep(300);
    var controls=Buttons().Where(x=>x.Current.Name.Length<18 && System.Text.RegularExpressions.Regex.IsMatch(x.Current.Name,"通话|挂断|麦克风|静音|语音")).ToArray();
    foreach(var x in controls)Note("控件 "+x.Current.Name+" "+string.Join(",",x.GetSupportedPatterns().Select(y=>y.ProgrammaticName)));
    return;
   }
   Thread.Sleep(350);
  }
  Note("未找到发起通话按钮");
 }
 static void Run(int key){
  Ready();Process p=null;
 for(int i=0;i<45;i++){
  Ready();p=Process.GetProcessesByName("ChatGPT").SingleOrDefault(x=>x.MainWindowHandle!=IntPtr.Zero && x.MainWindowTitle=="ChatGPT");
  if(p!=null)break;
  if(i==0)Process.Start("explorer.exe",@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");
  Thread.Sleep(400);
 }
 if(p==null)throw new Exception("ChatGPT 未就绪");
 win=p.MainWindowHandle;if(IsIconic(win))ShowWindow(win,9);SetForegroundWindow(win);Thread.Sleep(300);
 var b=Buttons();for(int i=0;i<18 && b.Length<10;i++){Ready();Thread.Sleep(350);b=Buttons();}
 if(b.Any(x=>x.Current.Name=="显示侧边栏"||x.Current.Name=="展开侧边栏")){
  Press(b.First(x=>x.Current.Name=="显示侧边栏"||x.Current.Name=="展开侧边栏"));Thread.Sleep(400);b=Buttons();
 }
 if(key>10){owner=p.Id;regularVoice=true;try{OpenPin(key-10);}finally{if(!ours)End();}return;}
 var mode=b.Single(x=>x.Current.Name.StartsWith("切换模式，当前模式："));
 if(mode.Current.Name.EndsWith("Codex")){
  var expand=(ExpandCollapsePattern)mode.GetCurrentPattern(ExpandCollapsePattern.Pattern);
  if(expand.Current.ExpandCollapseState==ExpandCollapseState.Collapsed)expand.Expand();
  Thread.Sleep(350);
  var item=A.FromHandle(win).FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.MenuItem)).Cast<A>().Single(x=>!x.Current.IsOffscreen && x.Current.Name.StartsWith("ChatGPT "));
  Press(item);Thread.Sleep(700);
  b=Buttons();
 }
 if(!ChatMode(b))throw new Exception("未进入 ChatGPT");
 if(key==2){owner=p.Id;try{Dot(b);}finally{if(!ours)End();}return;}

 owner=p.Id;regularVoice=true;
 try{StartRegularVoice(b);}finally{if(!ours)End();}
 }
 [STAThread]static void Main(){
 Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
 bool first;using(var m=new Mutex(true,"RetroPhoneKeyOne",out first)){
 if(!first)return;
 File.Delete("stop.flag");
 if(!File.Exists(state)){string recovered=Route.RecoverOrphan();if(recovered!=null)Note(recovered);}
 long pos=File.Exists(log)?new FileInfo(log).Length:0;string lineBuffer="";Note("启动");char prefix='\0';long prefixAt=0;
 while(!File.Exists("stop.flag")){
 try{
 if(!File.Exists(state)){prefix='\0';prefixAt=0;if(armed)FinishPin();End();}
 if(TryStartIncomingVoice()){prefix='\0';prefixAt=0;}
 string s="";
 if(!File.Exists(log)){pos=0;lineBuffer="";}
 else{
  using(var f=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
  if(f.Length<pos){pos=0;lineBuffer="";}f.Position=pos;using(var r=new StreamReader(f)){s=r.ReadToEnd();pos=f.Position;}}
 }
 string completed="";
 if(s.Length>0){
  lineBuffer+=s;
  int nl=lineBuffer.LastIndexOf('\n');
  if(nl>=0){completed=lineBuffer.Substring(0,nl+1);lineBuffer=lineBuffer.Substring(nl+1);}
  if(lineBuffer.Length>64*1024)lineBuffer="";
 }
 foreach(System.Text.RegularExpressions.Match digit in System.Text.RegularExpressions.Regex.Matches(completed,"Received DTMF digit ([0-9*#]),")){
 if(!File.Exists(state)){for(int j=0;j<10 && !File.Exists(state);j++)Thread.Sleep(100);}
 if(!File.Exists(state)||ours)break;
 if(armed){
  if(Buttons().Any(x=>x.Current.Name=="取消听写"||x.Current.Name=="停止听写")){Note("正在听写，请先取消再重拨");break;}
  armed=false;
 }
 char ch=digit.Groups[1].Value[0];
 if(prefix=='0'){
  prefix='\0';prefixAt=0;
  if(ch=='*'||ch=='#'){Note("已取消拨号前缀");continue;}
  if(ch>='1' && ch<='9'){Note("拨号 0"+ch);Run(10+(ch-'0'));}
  else{Note("无效号码");break;}
 }else if(prefix=='1'){
  prefix='\0';prefixAt=0;
  if(ch=='#'){Note("拨号 1");Run(1);}
  else if(ch=='*'){Note("已取消拨号前缀");continue;}
  else if(ch>='1' && ch<='9'){Note("拨号 1"+ch);RunAgyPin(ch-'0');}
  else{Note("无效号码");break;}
 }else{
  if(ch=='0'){prefix='0';prefixAt=0;Note("等待第 2 位，挂机前有效");continue;}
  if(ch=='1'){prefix='1';prefixAt=DateTime.UtcNow.Ticks;Note("等待第 2 位（1 秒内或按 # 拨 1）");continue;}
  if(ch=='2'){Note("拨号 2");Run(2);}
  else if(ch=='3'){Note("拨号 3");RunAgy();}
  else{Note("无效号码");break;}
 }
 }
 if(prefix=='1' && (DateTime.UtcNow.Ticks-prefixAt)>=TimeSpan.FromSeconds(1).Ticks){
  prefix='\0';prefixAt=0;
  if(File.Exists(state) && !ours && !armed){Note("拨号 1");Run(1);}
 } }catch(Exception ex){Note(ex.GetType().Name+" "+ex.Message);Thread.Sleep(500);}
 Thread.Sleep(160);
 }End();Note("停止");
 }}
}
