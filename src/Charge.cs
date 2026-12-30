// Independent TM2424 battery limit utility. No main app, arbitrary WMI or command execution.
using System;
using System.Management;
using System.Security.Principal;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using Microsoft.Win32;
[assembly:AssemblyProduct("mibattery")]
[assembly:AssemblyTitle("mibattery Charge")]
[assembly:AssemblyVersion("1.1.0.0")]

static class Charge {
 const string key=@"Software\mibattery";
 static string Sid { get {return WindowsIdentity.GetCurrent().User.Value;} }
 static string TaskName {get{return "mibattery-Charge-"+Sid;}}
 static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"mibattery");}}
 static string Binary {get{return Path.Combine(Folder,"Charge.exe");}}
 [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus([Out]byte[] data);
 static bool Model(string cls,string field,string expected){
  using(var q=new ManagementObjectSearcher("SELECT "+field+" FROM "+cls))
  using(var rows=q.Get())foreach(ManagementObject row in rows)using(row)
   if(String.Equals(Convert.ToString(row[field]).Trim(),expected,StringComparison.OrdinalIgnoreCase))return true;
  return false;
 }
 // The MiInterface packet layout is documented in XiControl docs/01 and docs/12.
 internal static byte[] Frame(int target){
  if(target!=0 && target!=80 && target!=100)throw new ArgumentException();
  var bytes=new byte[32];bytes[1]=(byte)(target==0?250:251);
  bytes[3]=16;bytes[4]=2;bytes[6]=(byte)(target==80?1:0);
  return bytes;
 }
 internal static int Decode(byte[] reply,bool write){
  if(reply==null || reply.Length<7 || reply[1]!=128 || reply[3]!=16)return 0;
  if(write)return 1;
  switch(reply[6]){
   case 0:return 100;
   case 1:case 4:return 80;
   case 5:case 6:case 7:case 8:return 120-10*reply[6];
   default:return 0;
  }
 }
 static int Exchange(ManagementObject device,int target){
  using(var input=device.GetMethodParameters("MiInterface")){
   input["InData"]=Frame(target);
   using(var output=device.InvokeMethod("MiInterface",input,null))
    return Decode(output["OutData"] as byte[],target!=0);
  }
 }
 // Read before writing. Only the supported board and two explicit charge targets.
 static int Apply(int request){
  if(!Model("Win32_BaseBoard","Product","TM2424") || !Model("Win32_ComputerSystem","Model","Xiaomi Book Pro 14"))return 11;
  using(var q=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM MICommonInterface"))
  using(var rows=q.Get())foreach(ManagementObject dev in rows)using(dev){
   string path=Convert.ToString(dev["InstanceName"]);
   if(!path.EndsWith(@"\MIFS_0",StringComparison.OrdinalIgnoreCase))continue;
   int was=Exchange(dev,0);
   if(was==0)return 12;
   int target=request;
   if(request==101){
    var b=new byte[12];
    if(!GetSystemPowerStatus(b) || b[0]!=1)return 13;
    target=100;
   }
   if(target==0 || target==was)return was;
   if(Exchange(dev,target)!=1)return 14;
   System.Threading.Thread.Sleep(200);
   return Exchange(dev,0)==target?target:15;
  }
  return 16;
 }
 static dynamic Scheduler(){
  dynamic svc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
  svc.Connect();return svc;
 }
 static bool SafeFolder(){
  if(!Directory.Exists(Folder))return false;
  if((File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)return false;
  var owner=(SecurityIdentifier)Directory.GetAccessControl(Folder).GetOwner(typeof(SecurityIdentifier));
  return owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || owner.IsWellKnown(WellKnownSidType.LocalSystemSid);
 }
 static int Setup(bool remove){
  dynamic scheduler=Scheduler(),root=scheduler.GetFolder(@"\");
  if(remove){
   root.DeleteTask(TaskName,0);
   if(SafeFolder() && File.Exists(Binary))File.Delete(Binary);
   return 0;
  }
  int probe=Apply(0);
  if(probe<40)return probe;
  Directory.CreateDirectory(Folder);
  if(!SafeFolder())return 17;
  string source=Assembly.GetExecutingAssembly().Location;
  if(File.Exists(Binary)){
   if((File.GetAttributes(Binary)&FileAttributes.ReparsePoint)!=0 ||
      !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(Binary),File.ReadAllBytes(source)))return 18;
  }else File.Copy(source,Binary,false);
  dynamic task=scheduler.NewTask(0);
  task.RegistrationInfo.Description="mibattery · 按需校验 Xiaomi Book Pro 14 充电上限，无常驻进程";
  task.Principal.UserId=Sid;task.Principal.LogonType=3;task.Principal.RunLevel=1;
  task.Settings.DisallowStartIfOnBatteries=false;task.Settings.StopIfGoingOnBatteries=false;
  task.Settings.AllowDemandStart=true;task.Settings.ExecutionTimeLimit="PT30S";
  task.Settings.MultipleInstances=1;
  dynamic exec=task.Actions.Create(0);
  exec.Path=Binary;exec.Arguments="/sync";exec.WorkingDirectory=Folder;
  // Current interactive user can run and inspect, never edit the elevated action.
  string acl="D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;"+Sid+")";
  root.RegisterTaskDefinition(TaskName,task,6|16,Sid,null,3,acl);
  return 0;
 }
 static int Main(string[] args){
  int stamp=0;
  try{
   if(args.Length!=1)return 10;
   if(args[0]=="/read")return Apply(0);
   if(args[0]=="/install" || args[0]=="/remove")return Setup(args[0]=="/remove");
   if(args[0]!="/sync")return 10;
   using(var prefs=Registry.CurrentUser.OpenSubKey(key)){
    object obj=prefs==null?null:prefs.GetValue("ChargeRequest",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    if(!(obj is int))return 10;
    int request=(int)obj&255;stamp=(int)obj&0x7fffff00;
    if(stamp==0 || (request!=80 && request!=100 && request!=101 && request!=0))return 10;
    return stamp|Apply(request);
   }
  }catch(UnauthorizedAccessException){return stamp|19;}
   catch(ManagementException){return stamp|20;}
   catch(COMException){return stamp|21;}
   catch{return stamp|22;}
 }
}
