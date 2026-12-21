using System;
using System.Linq;
using System.Threading;
using System.IO;
using System.Windows.Automation;
using A=System.Windows.Automation.AutomationElement;
partial class KeyOne{
 static string targetTitle;
 static bool armed; static int[] sessionButton;
 static A PinRow(A item){
  var walker=TreeWalker.RawViewWalker;
  for(var parent=walker.GetParent(item);parent!=null;parent=walker.GetParent(parent)){
   var ct=parent.Current.ControlType;
   if((ct==ControlType.Button || ct==ControlType.Group) && parent.Current.ClassName.Contains("sidebar-item"))return parent;
  }
  return null;
 }
 static A[] Pins(){
  var elements=A.FromHandle(win).FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Button)).Cast<A>().ToArray();
  var heading=Array.FindIndex(elements,x=>x.Current.Name=="置顶"||x.Current.Name=="Pinned");
  if(heading<0)return new A[0];
  var result=new System.Collections.Generic.List<A>();
  for(int i=heading+1;i<elements.Length && result.Count<9;i++){
   var button=elements[i];
   if(button.Current.Name=="项目"||button.Current.Name=="Projects"||button.Current.Name=="聊天"||button.Current.Name=="Chats"||button.Current.Name=="近期"||button.Current.Name=="最近"||button.Current.Name=="Recents"||button.Current.Name=="Recent")break;
   if(!new[]{"取消置顶聊天","取消置顶","取消置顶对话","取消置顶线程","Unpin","Unpin conversation","Unpin thread"}.Contains(button.Current.Name))continue;
   var row=PinRow(button);
   if(row==null)continue;
   A target=null;
   if(row.Current.ControlType==ControlType.Button){
    target=row;
   }else{
    var targets=row.FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Button)).Cast<A>().Where(x=>Title(x)==Title(row) && x.Current.ClassName.Contains("sidebar-item")).ToArray();
    if(targets.Length==1)target=targets[0];
    else break;
   }
   if(target!=null && !result.Any(r=>Automation.Compare(r,target)))result.Add(target);
  }
  return result.ToArray();
 }
 static string Title(A x){return System.Text.RegularExpressions.Regex.Replace(x.Current.Name," 新$","");}
 static void StartClean(){
 Ready();
 if(!Same())throw new Exception("目标尚未就绪");
 var box=Editor();
 if(Draft().Length!=0){
  Ready();
  if(!Same())return;
  try{((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue("");}
  catch(InvalidOperationException){}
  Thread.Sleep(280);
  if(Draft().Length!=0){
   box=Editor();box.SetFocus();Thread.Sleep(120);Ready();
   if(GetForegroundWindow()!=win || !Same() || !box.Current.HasKeyboardFocus)throw new Exception("输入框无焦点，停止清空");
   System.Windows.Forms.SendKeys.SendWait("^a");
   if(GetForegroundWindow()!=win || !box.Current.HasKeyboardFocus)return;
   System.Windows.Forms.SendKeys.SendWait("{BACKSPACE}");Thread.Sleep(300);
  }
  Note("已处理目标输入框草稿");
 }
 for(int i=0;i<10;i++){
  try{
  var b=Buttons();
  if(!Same() || Draft().Length!=0)throw new Exception("未确认输入框已清空");
  if(!b.Any(x=>x.Current.Name=="发送") && b.Any(x=>x.Current.Name=="听写")){
   var field=Editor();field.SetFocus();Thread.Sleep(100);Ready();
   if(GetForegroundWindow()==win && field.Current.HasKeyboardFocus && Same()){
    System.Windows.Forms.SendKeys.SendWait("^+d");Note("已调用听写快捷键");
   }else{Press(b.Single(x=>x.Current.Name=="听写"));Note("已调用听写按钮");}
   sessionButton=null;
   for(int k=0;k<12;k++){
    Thread.Sleep(300);try{
    var current=Buttons();
    var cancel=current.FirstOrDefault(x=>x.Current.Name=="取消听写");
    if(k==5 && cancel==null && current.Count(x=>x.Current.Name=="听写")==1 && Same() && Draft().Length==0){
     Press(Buttons().Single(x=>x.Current.Name=="听写"));Note("快捷键未生效，已改用按钮");
    }
    if(cancel!=null){sessionButton=cancel.GetRuntimeId();break;}}catch(ElementNotAvailableException){continue;}
   }
   armed=sessionButton!=null;Note(armed?"听写中，挂机发送":"未确认听写，可直接重拨");return;
  }
  }catch(ElementNotAvailableException){if(armed)return;}
  Thread.Sleep(220);
 }
 Note("未确认空白输入框，请检查附件");
 }
 static bool Same(){
 if(targetTitle==null){
 var b=Buttons();
 return b.Any(x=>x.Current.Name=="选择 ChatGPT 模型") && !b.Any(x=>x.Current.Name.StartsWith("跳转到用户消息")) && !b.Any(x=>x.Current.ClassName.Contains("color-text-emphasis") && x.Current.ClassName.Contains("sidebar-item") && x.Current.Name!="新聊天");
 }
 var matches=Pins().Where(x=>Title(x)==targetTitle).ToArray();
 if(matches.Length!=1)return false;
 if(matches[0].Current.ClassName.Contains("color-text-emphasis"))return true;
 var row=PinRow(matches[0]);
 return row!=null && row.Current.ClassName.Contains("color-text-emphasis");
 }
 static A Editor(){
 var walker=TreeWalker.ControlViewWalker;
 var edits=A.FromHandle(win).FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Edit)).Cast<A>().Where(x=>!x.Current.IsOffscreen && x.Current.ClassName.Contains("ProseMirror") && !x.Current.ClassName.Contains("content-")).ToArray();
 var mic=Buttons().Where(x=>x.Current.Name=="听写").ToArray();
 var linked=edits.Where(x=>mic.Any(y=>Automation.Compare(walker.GetParent(x),walker.GetParent(y)))).ToArray();
 if(linked.Length==1)return linked[0];
 if(edits.Length==1 && mic.Length==1 && edits[0].Current.BoundingRectangle.Bottom<=mic[0].Current.BoundingRectangle.Bottom+15)return edits[0];
 throw new InvalidOperationException("输入框正在切换");
 }
 static string Draft(){
 var box=Editor();
 return ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).Current.Value.Trim(' ','\r','\n','\t','\u200b');
 }
 static void ExpandPinnedIfCollapsed(){
  try{
   var header=A.FromHandle(win).FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Button)).Cast<A>().FirstOrDefault(x=>x.Current.Name=="置顶"||x.Current.Name=="Pinned");
   if(header==null)return;
   object pat;
   if(header.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pat)){
    var ec=(ExpandCollapsePattern)pat;
    if(ec.Current.ExpandCollapseState==ExpandCollapseState.Collapsed){ec.Expand();Thread.Sleep(300);}
   }
  }catch(ElementNotAvailableException){}
 }
 static void OpenPin(int number){
 ExpandPinnedIfCollapsed();
 var pins=Pins();
 if(number>pins.Length){Note("置顶编号不存在或列表折叠");return;}
 var pin=pins[number-1];targetTitle=Title(pin);
 if(pin.Current.IsOffscreen){
  object sp;
  if(pin.TryGetCurrentPattern(ScrollItemPattern.Pattern,out sp)){((ScrollItemPattern)sp).ScrollIntoView();Thread.Sleep(180);}
 }
 Press(pin);Note("已选择置顶 0"+number+" ("+targetTitle+")");Thread.Sleep(900);
 for(int i=0;i<16;i++){
 Ready();try{var b=Buttons();if(Same()){StartRegularVoice(b,true);return;}}catch(ElementNotAvailableException){}
 Thread.Sleep(350);
 }
 Note("未确认左侧置顶会话，停止");
 }
 static void FinishPin(){
 armed=false;
 if(File.Exists("stop.flag")||File.Exists(state))return;
 if(IsIconic(win))ShowWindow(win,9);
 SetForegroundWindow(win);
 bool stopped=false;
 for(int j=0;j<10;j++){
  var controls=Buttons();
  var direct=controls.SingleOrDefault(x=>x.Current.Name=="发送");
  if(sessionButton!=null && direct!=null && controls.Any(x=>x.Current.Name=="停止听写") && controls.Any(x=>x.Current.Name=="取消听写")){
   if(sessionButton==null || !controls.Any(x=>x.Current.Name=="取消听写" && sessionButton.SequenceEqual(x.GetRuntimeId())) || (targetTitle!=null && !Same()) || (targetTitle==null && controls.Any(x=>x.Current.Name.StartsWith("跳转到用户消息")))){Note("听写会话变化，未发送");return;}
   if(File.Exists(state)||File.Exists("stop.flag"))return;
   ((InvokePattern)direct.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
   Note("已点击听写中的发送");return;
  }
  var stop=controls.SingleOrDefault(x=>x.Current.Name=="停止听写"||x.Current.Name=="完成");
  if(stop!=null && controls.Any(x=>x.Current.Name=="取消听写"||x.Current.Name=="取消")){
   ((InvokePattern)stop.GetCurrentPattern(InvokePattern.Pattern)).Invoke();stopped=true;break;
  }
  Thread.Sleep(220);
 }
 if(!stopped){Note("未检测到听写确认，未发送");return;}
 Note("已停止听写，等待转写");
 string last=null;
 for(int i=0;i<60;i++){
  Thread.Sleep(350);if(File.Exists(state)||File.Exists("stop.flag"))return;
  A send;
  try{
   var b=Buttons();
   if(!b.Any(x=>x.Current.Name=="听写")||!b.Any(x=>x.Current.Name=="发送")||b.Any(x=>x.Current.Name=="停止听写"))continue;
   var text=Draft();
   if(text.Length==0||last!=text){last=text;continue;}
   if(!Same()){Note("目标变化，保留草稿");return;}
   if(Draft()!=text)continue;
   send=Buttons().Single(x=>x.Current.Name=="发送");
  }catch(Exception ex){if(i%10==0)Note("等待输入框 "+ex.GetType().Name);continue;}
  if(File.Exists(state)||File.Exists("stop.flag"))return;
  ((InvokePattern)send.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
  Note("已点击发送");return;
 }
 Note("转写未就绪，保留草稿");
 }
}
