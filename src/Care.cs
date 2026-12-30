using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

partial class Mibattery {
 const int CareToggle=0x8104,CareDone=0x8105,CareInstalled=0x8106;
 static readonly Guid supplyId=new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
 [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h,ref Guid setting,int flags);
 static bool installed,care,once,releasePending,restoreOnExit;
 static int serial,seenSource,lastLimit,attempt;
 static string careText="";
 static readonly object taskLock=new object();
 static string TaskName {get{return "mibattery-Charge-"+WindowsIdentity.GetCurrent().User.Value;}}
 static dynamic ChargeTask(){
  dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
  service.Connect();
  return service.GetFolder(@"\").GetTask(TaskName);
 }
 static bool Ready(){
  try{return File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"mibattery","Charge.exe")) &&
   (bool)ChargeTask().Enabled;}catch{return false;}
 }
 // An on-demand, fixed command in Program Files. The nonce prevents accepting a stale result.
 static int Request(int value){
  dynamic job=ChargeTask();
  int token=(Guid.NewGuid().GetHashCode()&0x7fffff00)|256;
  using(var k=Registry.CurrentUser.CreateSubKey(config)){
   if((Pref("ChargeRequest",0)&0x7fffff00)==token)token^=512;
   k.SetValue("ChargeRequest",token|value);
  }
  job.Run(null);
  for(int i=0;i<65;i++){
   Thread.Sleep(150);
   int result=(int)job.LastTaskResult;
   if((result&0x7fffff00)==token)return result&255;
  }
  return 23;
 }
 static int SyncLimit(int value){
  try{
   int result=Request(value);
   // On some TM2424 revisions a successful SET has no matching command echo.
   // Never assume the write succeeded. Query the actual limit in a separate call.
   if(result==14 || result==15){Thread.Sleep(300);result=Request(0);}
   return result;
  }catch{return 24;}
 }
 static void Status(string text){
  careText=text;
  using(var k=Registry.CurrentUser.CreateSubKey(config)){
   k.SetValue("ChargeReady",installed?1:0);
   k.SetValue("ChargeStatus",text);
   k.SetValue("ChargeSeen",lastLimit);
  }
  Icon(1);
 }
 static void InitCare(){
  installed=Ready();care=Pref("Care",1)!=0;once=false;
  releasePending=!care && Pref("ReleasePending",0)!=0;
  seenSource=Power();
  Guid id=supplyId;RegisterPowerSettingNotification(handle,ref id,0);
  if(!installed){
   Status("点击授权 · 默认 80%");
   if(File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"mibattery","Charge.exe")))
    SetTimer(handle,(IntPtr)5,10000,IntPtr.Zero);
  }
  else if(care || releasePending)QueueCare();
  else Status("已关闭");
 }
 internal static int Desired(bool enabled,bool travel,int source,bool release){
  if(!enabled)return release?100:0;
  return travel && source==120?101:80;
 }
 static void ToggleCare(bool enable){
  if(!installed)return;
  once=false;restoreOnExit=false;care=enable;releasePending=!enable;
  using(var k=Registry.CurrentUser.CreateSubKey(config)){
   k.SetValue("Care",enable?1:0);k.SetValue("ReleasePending",enable?0:1);
  }
  QueueCare();
 }
 static void ToggleOnce(){
  if(!care || !installed || (!once && Power()!=120))return;
  once=!once;restoreOnExit=true;QueueCare();
 }
 static void QueueCare(bool retry=false){
  if(testing || !installed || ending)return;
  int p=Power();
  if(p!=120)once=false;
  int request=Desired(care,once,p,releasePending);
  if(request==0)return;
  if(!retry)attempt=0;
  KillTimer(handle,(IntPtr)4);
  int version=Interlocked.Increment(ref serial);
  Status("正在核对充电上限…");
  ThreadPool.QueueUserWorkItem(delegate{
   lock(taskLock){
    if(version!=Volatile.Read(ref serial))return;
    int result=SyncLimit(request);
    PostMessage(handle,CareDone,(IntPtr)version,(IntPtr)result);
   }
  });
 }
 static void FinishCare(int version,int result){
  if(version!=serial || ending)return;
  if(once && Power()==60){once=false;QueueCare();return;}
  int expected=care && !once?80:100;
  lastLimit=result>=40 && result<=100?result:0;
  if(result!=expected){
   if(attempt++==0){SetTimer(handle,(IntPtr)4,3500,IntPtr.Zero);return;}
   if(once){once=false;warning="临时充满失败，正在恢复养护";QueueCare();return;}
   warning="充电上限未确认，请检查养护设置";
   Status("未生效 · "+(lastLimit>0?"实测 "+lastLimit+"%":"错误 "+result));return;
  }
  if(result==80)restoreOnExit=false;
  if(releasePending){
   releasePending=false;
   using(var k=Registry.CurrentUser.CreateSubKey(config))k.SetValue("ReleasePending",0);
  }
  Status(once?"临时 100% · 拔电恢复":care?"80% · 自动恢复":"已关闭");
 }
 static void SourceEvent(IntPtr a,IntPtr b){
  if(testing || !installed || ending)return;
  int code=(int)a,p=Power();
  bool explicitChange=code==0x8013 && b!=IntPtr.Zero && (Guid)Marshal.PtrToStructure(b,typeof(Guid))==supplyId
    && Marshal.ReadInt32(b,16)==4;
  if(explicitChange)p=Target(Marshal.ReadInt32(b,20));
  OnSource(p,explicitChange || code==7 || code==18 || code==6);
 }
 static void OnSource(int p,bool recheck){
  if(p==60 && once){once=false;QueueCare();}
  if(recheck || (p!=0 && p!=seenSource)){
   if(p!=0)seenSource=p;
   SetTimer(handle,(IntPtr)3,2200,IntPtr.Zero);
  }
 }
 static void EndCare(){
  if(testing || !installed)return;
  Interlocked.Increment(ref serial);
  if(!restoreOnExit && !once && !(care && lastLimit==100))return;
  once=false;
  var restore=System.Threading.Tasks.Task.Run(delegate{lock(taskLock){return SyncLimit(80);}});
  restore.Wait(4000);
 }
 static void CarePanel(){
  var box=El<System.Windows.Controls.CheckBox>("care");
  bool ready=Pref("ChargeReady",0)==1;
  box.IsChecked=ready && Pref("Care",1)==1;
  box.Tag=Registry.GetValue(@"HKEY_CURRENT_USER\"+config,"ChargeStatus","点击授权 · 默认 80%");
  if(pickTheme>=0){box.IsChecked=true;box.Tag="80% · 自动恢复";}
 }
 static async void ClickCare(){
  var box=El<System.Windows.Controls.CheckBox>("care");
  bool enable=box.IsChecked==true;
  box.IsEnabled=false;
  try{
   if(Pref("ChargeReady",0)!=1){
    if(System.Windows.MessageBox.Show(w,"安装按需运行的充电组件？\n\n仅支持 Xiaomi Book Pro 14（TM2424）。组件安装在 Program Files，通过当前用户的计划任务核对并设置充电上限。默认 80%，无需常驻。","养护充电",System.Windows.MessageBoxButton.OKCancel)!=System.Windows.MessageBoxResult.OK)return;
    var psi=new ProcessStartInfo(Path.Combine(Path.GetDirectoryName(Exe),"Charge.exe"),"/install"){
     UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
    using(var proc=Process.Start(psi)){
     await System.Threading.Tasks.Task.Run(()=>proc.WaitForExit());
     if(proc.ExitCode!=0)throw new Exception("未安装，请检查机型和权限 ("+proc.ExitCode+")");
    }
    if(!Signal(CareInstalled))throw new Exception("请重新启动托盘");
   }else if(!PostMessage(Tray(),CareToggle,enable?(IntPtr)1:IntPtr.Zero,IntPtr.Zero))throw new Exception("请重新启动托盘");
   await System.Threading.Tasks.Task.Delay(250);
  }catch(Exception e){Note("充电设置未更改。"+e.Message);}
  finally{box.IsEnabled=true;CarePanel();}
 }
}
