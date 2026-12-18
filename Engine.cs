using System;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.ServiceProcess;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Devices.Radios;
using Windows.Foundation;
using System.IO;
using System.Collections.Generic;
using System.Management;

namespace CastAid {
 internal enum Fix { None, StartService, Enable, RadioOn, Restart }
 internal sealed class Adapter {
    public string Id,Name,Label;
    public bool Linked;
    public int Problem;
    public override string ToString(){return String.IsNullOrEmpty(Name)?Label:Name+" · "+Label;}
 }
 internal sealed class Status {
    public Adapter[] Cards=new Adapter[0];
    public string Model;
    public bool Choose {get{return Id==null && Cards.Length>0;}}
    public string Id, Adapter, Wifi="Unknown", Bluetooth="Unknown", Service="Unknown";
    public int Problem=-1;
    public bool Linked;
    public string Display {
        get{
            if(Choose)return "Select adapter";
            if(Id==null)return "Not detected";
            if(Problem==22)return "Disabled";
            if(Problem>0)return "Device error "+Problem;
            if(Service=="Stopped")return "Service off";
            if(Wifi=="Off" || Wifi=="Disabled")return Wifi;
            if(Linked)return "Connected";
            if(Wifi=="On")return "Disconnected";
            return "Check Wi-Fi";
        }
    }
    public Fix Plan {
        get{
            if(!Engine.Valid(Id) || Problem<0)return Fix.None;
            if(Problem==22)return Fix.Enable;
            if(Service=="Stopped")return Fix.StartService;
            if(Service=="StartPending" || Service=="StopPending")return Fix.None;
            if(Wifi=="Off" && Problem==0)return Cards.Length==1 && Adapter!=null ? Fix.RadioOn : Fix.None;
            return Fix.Restart;
        }
    }
 }
 internal static class Engine {
    // Restrict commands to exactly one hardware instance. Do not accept a hardware ID,
    // shell syntax, a wildcard, a virtual interface, or a Bluetooth PAN.
    internal static bool Valid(string id){
        return id!=null && id.Length<256 && Regex.IsMatch(id,
            @"\A(?:PCI\\VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}|USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}|SD\\[A-Z0-9_]+|SDIO\\[A-Z0-9_]+)[A-Z0-9_&.\-]*\\[A-Z0-9_&.\-]+\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    internal static bool Eligible(string id,bool hardware,bool virtualDevice,int type,int medium){
        return Valid(id) && hardware && !virtualDevice && type==71 && (medium==9 || medium==1 || medium==0);
    }
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint instance,string id,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint instance,uint flags);
    static int ProblemCode(string id){
        uint node,flags,problem;
        if(!Valid(id) || CM_Locate_DevNodeW(out node,id,0)!=0 || CM_Get_DevNode_Status(out flags,out problem,node,0)!=0)return -1;
        return (int)problem;
    }
    static ManagementObjectSearcher Query(string scope,string text){
        return new ManagementObjectSearcher(scope,text,new EnumerationOptions{Timeout=TimeSpan.FromSeconds(4),ReturnImmediately=true,Rewindable=false});
    }
    static List<Adapter> Discover(){
        var result=new List<Adapter>();
        try{
            using(var q=Query(@"root\StandardCimv2","SELECT Name,InterfaceDescription,InterfaceType,HardwareInterface,Virtual,NdisPhysicalMedium,PNPDeviceID,InterfaceOperationalStatus FROM MSFT_NetAdapter WHERE InterfaceType=71"))
            using(var rows=q.Get())foreach(ManagementObject x in rows)using(x){
                string id=x["PNPDeviceID"] as string;
                if(!Eligible(id,true.Equals(x["HardwareInterface"]),!false.Equals(x["Virtual"]),Convert.ToInt32(x["InterfaceType"]),Convert.ToInt32(x["NdisPhysicalMedium"])))continue;
                int problem=ProblemCode(id);
                if(problem<0)continue;
                result.Add(new Adapter{Id=id,Label=x["InterfaceDescription"] as string??"Wi-Fi",Name=x["Name"] as string,
                    Linked=Convert.ToInt32(x["InterfaceOperationalStatus"])==1,Problem=problem});
            }
        }catch(ManagementException){}catch(UnauthorizedAccessException){}
        // A disabled NIC can disappear from MSFT_NetAdapter. Require a present
        // network-class device with physical, wireless NDIS registry metadata.
        try{
            using(var q=Query(@"root\cimv2","SELECT Name,DeviceID,ConfigManagerErrorCode FROM Win32_PnPEntity WHERE PNPClass='Net' AND ConfigManagerErrorCode<>0"))
            using(var rows=q.Get())foreach(ManagementObject x in rows)using(x){
                string id=x["DeviceID"] as string;
                if(!Valid(id) || result.Any(a=>String.Equals(id,a.Id,StringComparison.OrdinalIgnoreCase)))continue;
                int problem=ProblemCode(id);
                if(problem<=0)continue;
                const string network="{4d36e972-e325-11ce-bfc1-08002be10318}";
                using(var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+id)){
                    if(key==null)continue;
                    string driver=key.GetValue("Driver") as string;
                    if(driver==null || !driver.StartsWith(network+@"\",StringComparison.OrdinalIgnoreCase) || !Regex.IsMatch(driver.Substring(39),@"^\d{4}$"))continue;
                    using(var card=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\"+driver)){
                        if(card==null)continue;
                        int flags=Convert.ToInt32(card.GetValue("Characteristics",0));
                        int type=Convert.ToInt32(card.GetValue("*IfType",0)),medium=Convert.ToInt32(card.GetValue("*PhysicalMediaType",0));
                        if(!Eligible(id,(flags&4)!=0,(flags&1)!=0,type,medium))continue;
                        result.Add(new Adapter{Id=id,Label=x["Name"] as string??"Wi-Fi",Problem=problem});
                    }
                }
            }
        }catch(Exception){}
        return result.GroupBy(a=>a.Id,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderBy(a=>a.Id,StringComparer.OrdinalIgnoreCase).ToList();
    }
    internal static void Select(Status s,List<Adapter> cards,string preferred){
        s.Cards=cards.ToArray();
        var a=cards.Find(c=>c.Id==preferred);
        if(a==null && cards.Count==1 && String.IsNullOrEmpty(preferred))a=cards[0];
        if(a==null)return;
        s.Id=a.Id;s.Adapter=a.Name;s.Model=a.Label;s.Linked=a.Linked;s.Problem=a.Problem;
    }
    internal static string Capability(string output){
        var lines=output.Split('\n').Where(l=>Regex.IsMatch(l,@"^\s*Wireless Display Supported\s*:",RegexOptions.IgnoreCase)).ToArray();
        if(lines.Length!=1)return "Not verified";
        string answer=lines[0].Substring(lines[0].IndexOf(':')+1).Trim();
        if(Regex.IsMatch(answer,@"^Yes\b",RegexOptions.IgnoreCase))return "Supported by drivers";
        if(Regex.IsMatch(answer,@"^No\b",RegexOptions.IgnoreCase))return "Unsupported by drivers";
        return "Not verified";
    }
    internal static string Miracast(){
        try{
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe"),"wlan show drivers"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,WorkingDirectory=Environment.SystemDirectory
            };
            using(var p=Process.Start(info)){
                var output=p.StandardOutput.ReadToEndAsync();
                if(!p.WaitForExit(6000)){try{p.Kill();}catch{}return "Not verified";}
                if(p.ExitCode==0 && output.Wait(1200))return Capability(output.Result);
            }
        }catch{}
        return "Not verified";
    }
    internal static async Task<T> Wait<T>(IAsyncOperation<T> op,int timeout=5500){
        var clock=Stopwatch.StartNew();
        while(op.Status==AsyncStatus.Started){
            if(clock.ElapsedMilliseconds>timeout){try{op.Cancel();}catch{}throw new System.TimeoutException("Radio query timed out.");}
            await Task.Delay(90);
        }
        return op.GetResults();
    }
    internal static async Task<Radio[]> Radios(){
        return (await Wait(Radio.GetRadiosAsync())).ToArray();
    }
    internal static Radio Only(Radio[] all,RadioKind kind){
        var found=all.Where(x=>x.Kind==kind).ToArray();
        return found.Length==1?found[0]:null;
    }
    internal static async Task<Status> Inspect(string preferred=null){
        var s=new Status();
        Select(s,Discover(),preferred);
        try{using(var service=new ServiceController("WlanSvc"))s.Service=service.Status.ToString();}catch{}
        try{
            var all=await Radios();
            var bt=Only(all,RadioKind.Bluetooth);
            var wi=Only(all,RadioKind.WiFi);
            if(bt!=null)s.Bluetooth=bt.State.ToString();
            if(wi!=null && s.Adapter==wi.Name && s.Cards.Length==1)s.Wifi=wi.State.ToString();
        }catch{}
        return s;
    }
    internal static async Task<bool> Request(){
        return await Wait(Radio.RequestAccessAsync(),30000)==RadioAccessStatus.Allowed;
    }
    // The only state this app ever requests from a radio is On.
    internal static async Task<bool> TurnOn(Radio radio){
        if(radio==null)return false;
        if(radio.State==RadioState.On)return true;
        if(radio.State!=RadioState.Off)return false;
        if(await Wait(radio.SetStateAsync(RadioState.On))!=RadioAccessStatus.Allowed)return false;
        for(int i=0;i<15 && radio.State!=RadioState.On;i++)await Task.Delay(200);
        return radio.State==RadioState.On;
    }
    internal static ProcessStartInfo Command(Status s,Fix fix){
        if(!Valid(s.Id) || s.Plan!=fix)throw new InvalidOperationException("Device changed.");
        string file, args;
        switch(fix){
            case Fix.Restart:case Fix.Enable:
                file="pnputil.exe";
                args=(fix==Fix.Restart?"/restart-device ":"/enable-device ")+"\""+s.Id+"\" /class Net";
                break;
            case Fix.StartService:file="sc.exe";args="start WlanSvc";break;
            default:throw new InvalidOperationException("No device command for this action.");
        }
        return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,file),args){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
        };
    }
    internal static async Task<int> Execute(Status s,Fix fix){
        if((fix==Fix.Enable || fix==Fix.Restart) && ProblemCode(s.Id)!=s.Problem)throw new InvalidOperationException("Device changed.");
        using(var p=Process.Start(Command(s,fix))){
            if(!await Task.Run(()=>p.WaitForExit(30000)))return -1;
            return p.ExitCode;
        }
    }
 }
}

