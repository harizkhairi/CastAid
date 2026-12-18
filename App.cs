using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using Windows.Devices.Radios;
using Forms=System.Windows.Forms;
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyTitle("CastAid")]
[assembly:AssemblyProduct("CastAid")]
[assembly:AssemblyDescription("Wi-Fi recovery and Bluetooth protection for wireless display")]
namespace CastAid {
 internal sealed class Panel {
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr wnd,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr wnd,int id);
    readonly Window win;
    readonly DispatcherTimer clock=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
    readonly Forms.NotifyIcon tray;
    readonly IntPtr handle;
    readonly bool registered;
    Status current,selected;
    string chosen;
    bool binding,querying;
    async void CheckMiracast(){
        if(previewMode || querying)return;
        querying=true;Label("Capability").Text="Miracast · Checking…";
        try{Label("Capability").Text="Miracast · "+await Task.Run(()=>Engine.Miracast());}
        finally{querying=false;}
    }
    void BindCards(Status s){
        var box=El<ComboBox>("Cards");
        if(!box.IsDropDownOpen){
            binding=true;
            box.ItemsSource=s.Cards;
            box.SelectedIndex=Array.FindIndex(s.Cards,a=>a.Id==s.Id);
            box.Visibility=s.Choose || s.Cards.Length>1?Visibility.Visible:Visibility.Collapsed;
            binding=false;
        }
        Label("Model").Text=s.Model??(s.Choose?"Select a Wi-Fi adapter":"No verified Wi-Fi adapter");
        Label("Model").ToolTip=Label("Model").Text;
    }
    bool closing,reading,working,arming,guardBusy,manual,previewMode;
    int cycle,failures,minutes=5,sessionLength;
    DateTime guardEnd,hideMessage;
    readonly int[] choices={5,15,30};
    string settingsFile=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CastAid","preferences.txt");
    bool Armed{get{return guardEnd>DateTime.UtcNow;}}
    bool Confirming{get{return selected!=null;}}
    bool InDetails{get{return El<Border>("Details").IsVisible || El<Border>("Details").Visibility==Visibility.Visible;}}
    T El<T>(string key) where T:class{return (T)win.FindName(key);}
    Button Btn(string key){return El<Button>(key);}
    TextBlock Label(string key){return El<TextBlock>(key);}
    static SolidColorBrush ColorOf(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    void Say(string text,bool warning=false){
        Label("Message").Foreground=ColorOf(warning?"#FFD49A":"#CBEEE6");
        Label("Message").Text=text;
        El<Border>("Feedback").Visibility=Visibility.Visible;
        Btn("More").Visibility=Visibility.Hidden;
        hideMessage=DateTime.UtcNow.AddSeconds(warning?14:6);
    }
    void Clear(){
        El<Border>("Feedback").Visibility=Visibility.Collapsed;
        Btn("More").Visibility=Visibility.Visible;
    }
    void Notice(string text){
        Say(text,true);
        if(!win.IsVisible && tray!=null && !closing)tray.ShowBalloonTip(4500,"CastAid",text,Forms.ToolTipIcon.Info);
    }
    static string ActionText(Fix fix){
        switch(fix){
            case Fix.Enable:return "Enable Wi-Fi";
            case Fix.StartService:return "Start Wi-Fi service";
            case Fix.RadioOn:return "Turn on Wi-Fi";
            case Fix.Restart:return "Restart Wi-Fi";
            default:return "Check again";
        }
    }
    void ShowBT(string state){
        Label("BT").Text=state;
        El<System.Windows.Shapes.Ellipse>("Bdot").Fill=ColorOf(state=="On"?"#82EBCE":"#FFC68E");
        Btn("BSettings").Content=state=="Off" && !Armed?"Turn on":"Settings   ↗";
        System.Windows.Automation.AutomationProperties.SetName(Btn("BSettings"),state=="Off" && !Armed?"Turn on Bluetooth":"Bluetooth settings");
    }
    bool Fault {get{return current!=null && (current.Id==null || current.Problem>0 || current.Wifi=="Off" || current.Wifi=="Disabled" || current.Service=="Stopped");}}
    bool AutoGuard{get{return El<CheckBox>("Auto").IsChecked==true;}}
    void Header(){
        bool down=Fault;
        string title="Cast to TV",sub="Choose a display in Windows.",action="Open Cast";
        if(working){title="Repairing Wi-Fi";sub="Checking your connection…";action="Please wait…";}
        else if(arming){title="Checking Bluetooth";sub="Waiting for Windows…";action="Please wait…";}
        else if(current==null){title="Checking Wi-Fi";sub="Reading your wireless devices…";action="Please wait…";}
        else if(current.Choose){title="Select Wi-Fi";sub="Choose an adapter before repair.";action="Choose adapter";}
        else if(down){
            title=current.Id==null?"Wi-Fi missing":current.Problem==22 || current.Wifi=="Off"?"Wi-Fi is off":current.Service=="Stopped"?"Service stopped":"Wi-Fi needs help";
            sub=current.Id==null?"Check for your adapter again.":"Restore Wi-Fi without airplane mode.";
            action=current.Plan==Fix.None && current.Id!=null?"Wi-Fi settings":ActionText(current.Plan);
        }else if(Armed){
            sub=failures>0?"Checking the Bluetooth radio…":"Bluetooth guard is active.";
        }else if(AutoGuard)sub="Includes a "+minutes+"-minute Bluetooth guard.";
        else if(current.Display=="Disconnected")sub="Wi-Fi is on. Choose a display.";
        Label("Headline").Text=title;Label("Sub").Text=sub;Label("MainText").Text=action;
        Btn("Primary").Background=ColorOf(down?"#FFD098":"#86F3DA");
        Btn("Primary").ToolTip=down?"Review Wi-Fi recovery":"Open the Windows Cast panel (Ctrl + K)";
        System.Windows.Automation.AutomationProperties.SetName(Btn("Primary"),action);
        El<System.Windows.Shapes.Path>("Arrow").Visibility=down || working || arming || current==null?Visibility.Collapsed:Visibility.Visible;
        El<StackPanel>("Keys").Visibility=down || working || arming || current==null || (AutoGuard && !Armed)?Visibility.Collapsed:Visibility.Visible;
    }
    void Display(Status s){
        current=s;BindCards(s);
        Label("Wifi").Text=s.Display;
        El<System.Windows.Shapes.Ellipse>("Wdot").Fill=ColorOf(s.Display=="Connected"?"#82EBCE":"#FFD49A");
        Label("WifiInfo").Text=ShortName(s.Adapter??"Adapter unavailable")+"  ·  Radio "+s.Wifi.ToLowerInvariant()+"\nWLAN AutoConfig  ·  "+s.Service+"\n"+
            (s.Id==null?"Device not detected":s.Problem>0?"Windows device error "+s.Problem:"No device error reported");
        Label("Trouble").Text=Advice(s);
        ShowBT(s.Bluetooth);
        Btn("Repair").Content=Fault?"Settings   ↗":ActionText(s.Plan);
        Btn("Repair").ToolTip=Fault?"Open Windows Wi-Fi settings":"Review the Wi-Fi restart before making changes";
        Buttons();
    }
    void Preferences(bool save){
        try{
            if(save){
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(settingsFile));
                System.IO.File.WriteAllLines(settingsFile,new[]{minutes.ToString(),AutoGuard?"yes":"no"});
            }else if(System.IO.File.Exists(settingsFile)){
                var lines=System.IO.File.ReadAllLines(settingsFile);
                int n;
                if(lines.Length==2 && int.TryParse(lines[0],out n) && Array.IndexOf(choices,n)>=0){
                    minutes=n;El<CheckBox>("Auto").IsChecked=lines[1]=="yes";
                }
            }
        }catch{Say("Could not save or load preferences. Settings apply for this session.",true);}
    }
    void Buttons(){
        bool ready=!working && !arming && current!=null;
        Btn("Refresh").IsEnabled=!working && !manual && !arming;
        Btn("Primary").IsEnabled=ready;
        Btn("Repair").IsEnabled=ready;
        Btn("Guard").IsEnabled=!arming && (Armed || (!working && current!=null && current.Bluetooth=="On"));
        Btn("More").IsEnabled=!working && !arming;
        Btn("BSettings").IsEnabled=!working && !arming;
        El<CheckBox>("Auto").IsEnabled=!working && !arming;
        Btn("Guard").ToolTip=Armed?"Stop protection (Ctrl + G)":current!=null && current.Bluetooth!="On"?"Turn Bluetooth on first":"Protect Bluetooth for "+minutes+" minutes (Ctrl + G)";
        foreach(int n in choices){
            var b=Btn("Min"+n);b.Tag=n==minutes?"yes":null;b.IsEnabled=!arming && !working;
            System.Windows.Automation.AutomationProperties.SetName(b,n+" minutes"+(n==minutes?", selected":""));
        }
        El<Border>("Duration").Visibility=Armed?Visibility.Collapsed:Visibility.Visible;
        El<Grid>("Live").Visibility=Armed?Visibility.Visible:Visibility.Collapsed;
        Label("GuardTitle").Text=Armed?"Guard active":"Bluetooth guard";
        if(Armed){
            Btn("Guard").Content="Stop guard";
            Label("GuardInfo").Text=failures>0?"Can’t reach Bluetooth. Retrying…":"Watching Bluetooth, even while CastAid is hidden.";
        }else{
            Btn("Guard").Content=arming?"Checking…":"Start guard";
            Label("GuardInfo").Text=current!=null && current.Bluetooth!="On"?"Turn on Bluetooth before starting the guard.":"Tries to turn Bluetooth back on if it switches off.";
        }
        UpdateTime();
        Header();
    }
    void UpdateTime(){
        var seconds=Math.Max(0,(int)Math.Ceiling((guardEnd-DateTime.UtcNow).TotalSeconds));
        string time=(seconds/60)+":"+(seconds%60).ToString("00");
        Label("Timer").Text=Armed?time:"";
        if(Armed){
            var bar=El<Border>("Remaining");
            var frame=bar.Parent as Border;
            bar.Width=Math.Max(1,(frame.ActualWidth>0?frame.ActualWidth:156)*Math.Min(1,seconds/(double)Math.Max(1,sessionLength)));
            Btn("Extend").IsEnabled=seconds<=3300;
        }
        string tip="CastAid"+(Armed?" · Guard "+time:"")+(current!=null?" · Wi-Fi "+current.Display:"");
        if(tray!=null && !closing && tray.Text!=tip)tray.Text=tip;
    }
    static string Advice(Status s){
        if(s.Choose)return "Choose a Wi-Fi adapter from the list. CastAid checks it again before repair.";
        if(s.Id==null)return "Windows did not identify a supported Wi-Fi adapter. Use Wi-Fi settings or check your driver.";
        if(s.Plan==Fix.None)return "Check Wi-Fi settings. CastAid could not verify a safe repair for this adapter.";
        if(s.Plan==Fix.StartService)return "Start the Windows Wi-Fi service, then try casting again.";
        if(s.Plan==Fix.RadioOn || s.Plan==Fix.Enable)return "Turn on Wi-Fi here to keep using your Bluetooth keyboard and mouse.";
        if(s.Problem>0)return "Windows reports an adapter fault. Restart Wi-Fi and try casting again.";
        if(!s.Linked)return "Join a network in Wi-Fi settings. If the Wi-Fi icon disappeared, review Restart Wi-Fi.";
        return "If the Wi-Fi icon disappears after casting, use Restart Wi-Fi. Leave airplane mode off.";
    }
    async Task<Status> Read(){
        string pref=chosen;
        var t=Task.Run(()=>Engine.Inspect(pref));
        if(await Task.WhenAny(t,Task.Delay(9500))!=t)throw new TimeoutException();
        return await t;
    }
    void Spin(){
        if(!SystemParameters.ClientAreaAnimation || previewMode)return;
        var a=new System.Windows.Media.Animation.DoubleAnimation(0,360,TimeSpan.FromMilliseconds(500));
        a.FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop;
        ((RotateTransform)El<System.Windows.Shapes.Path>("Spin").RenderTransform).BeginAnimation(RotateTransform.AngleProperty,a);
    }
    async void Refresh(bool guidance){
        if(reading || working || arming || closing || Confirming || El<ComboBox>("Cards").IsDropDownOpen)return;
        reading=true;manual=guidance;
        El<ComboBox>("Cards").IsEnabled=false;
        if(guidance && InDetails)CheckMiracast();
        if(guidance){Spin();Clear();}
        Buttons();
        try{
            var s=await Read();
            if(working||arming||closing||Confirming)return;
            Display(s);
            if(guidance && !InDetails)Say("Wi-Fi "+s.Display.ToLowerInvariant()+"  ·  Bluetooth "+s.Bluetooth.ToLowerInvariant(),Fault);
        }catch{
            if(working||Confirming)return;
            current=null;Label("Wifi").Text="Unknown";ShowBT("Unknown");Label("Trouble").Text="Press F5 to retry.";Label("WifiInfo").Text="No current reading";El<System.Windows.Shapes.Ellipse>("Wdot").Fill=ColorOf("#FFC68E");
            Say("No response from Windows. Press F5 to retry.",true);
        }finally{reading=false;manual=false;El<ComboBox>("Cards").IsEnabled=true;Buttons();}
    }
    void Details(bool open){
        El<Border>("Details").Visibility=open?Visibility.Visible:Visibility.Collapsed;
        El<Grid>("Home").IsEnabled=!open;
        if(open){CheckMiracast();Btn("Back").Focus();}else Btn("More").Focus();
    }
    static string ShortName(string label){
        return String.IsNullOrWhiteSpace(label)?"Wireless adapter":label.Length<=65?label:label.Substring(0,62)+"…";
    }
    void Review(){
        if(working || Confirming || InDetails || current==null || arming)return;
        if(current.Choose){Details(true);return;}
        if(current.Plan==Fix.None){if(current.Id==null)Refresh(true);else Launch("ms-settings:network-wifi");return;}
        selected=current;Clear();
        string action=ActionText(selected.Plan);
        Label("Ask").Text=action+"?";
        Label("Detail").Text=selected.Plan==Fix.Restart?
            "Your PC will briefly lose Wi-Fi and any active cast. Save online work before continuing.\n\nWindows will ask for permission to restart this Wi-Fi adapter.\n"+(selected.Adapter??"Wi-Fi")+" · "+ShortName(selected.Model):
            selected.Plan==Fix.StartService?"Windows will ask for permission to start WLAN AutoConfig so it can manage your Wi-Fi connection.":
            selected.Plan==Fix.Enable?"Windows will ask for permission to enable this Wi-Fi adapter.\n"+(selected.Adapter??"Wi-Fi")+" · "+ShortName(selected.Model):
            "Windows will turn on the Wi-Fi radio so you can choose your TV again.";
        Btn("Proceed").Content=action;
        El<Grid>("Home").IsEnabled=false;
        El<Border>("Confirm").Visibility=Visibility.Visible;
        Btn("Cancel").Focus();
    }
    void Cancel(){
        selected=null;
        El<Border>("Confirm").Visibility=Visibility.Collapsed;
        El<Grid>("Home").IsEnabled=true;
        Buttons();
        if(!working)Btn(Fault?"Primary":"Repair").Focus();
    }
    async void Repair(){
        if(!Confirming || working)return;
        Status prior=selected;
        working=true;Cancel();
        Say("Checking the Wi-Fi device before making changes…");
        try{
            var now=await Read();
            if(now.Id!=prior.Id || now.Plan!=prior.Plan || now.Plan==Fix.None || (now.Linked && !prior.Linked)){
                Display(now);Say("The device state changed. Review the new status and try again.",true);return;
            }
            int rc=0;
            if(now.Plan==Fix.RadioOn){
                if(!await Engine.Request()){Say("Radio access is blocked. Open Wi-Fi settings to turn it on.",true);return;}
                var radio=Engine.Only(await Engine.Radios(),RadioKind.WiFi);
                if(radio==null || now.Cards.Length!=1 || now.Adapter==null || radio.Name!=now.Adapter || !await Engine.TurnOn(radio)){
                    Say("Wi-Fi could not be turned on. Check Wi-Fi settings.",true);return;
                }
            }else{
                Say("Waiting for Windows to complete the Wi-Fi request…");
                rc=await Engine.Execute(now,now.Plan);
            }
            if(rc!=0){
                Say(rc==3010?"Windows requires a PC restart to finish the repair.":rc==-1?"Windows is taking longer than expected. Press F5 to recheck.":"Windows returned code "+rc+". Press F5 and check the Wi-Fi device.",true);
                return;
            }
            Say("Waiting for the Wi-Fi adapter to reconnect…");
            var timer=Stopwatch.StartNew();
            for(int i=0;i<10 && timer.ElapsedMilliseconds<20000;i++){
                await Task.Delay(1350);
                var after=await Read();Display(after);
                if(after.Id!=null && after.Id!=prior.Id){Say("Adapters changed. Press F5 and check the selected device.",true);return;}
                if(after.Id==prior.Id && after.Display=="Connected"){
                    Say("Wi-Fi is connected. Use Open Cast to try your TV again.");return;
                }
            }
            Say(current!=null && current.Wifi=="On" && current.Problem==0?
                "Wi-Fi is on. Open Wi-Fi settings to join your network.":
                "Wi-Fi is still unavailable. Press F5 or restart the PC if the adapter stays missing.",true);
        }catch(System.ComponentModel.Win32Exception ex){
            Say(ex.NativeErrorCode==1223?"Repair cancelled. No further action taken.":"Windows could not run the repair (code "+ex.NativeErrorCode+").",true);
        }catch{Say("Could not verify Wi-Fi. Press F5 to check the device again.",true);}
        finally{working=false;Buttons();if(!win.IsVisible && !closing)tray.ShowBalloonTip(4500,"CastAid",Label("Message").Text,Forms.ToolTipIcon.Info);}
    }
    void StopGuard(string message){
        guardEnd=DateTime.MinValue;failures=0;Buttons();
        if(!working && !Confirming && !InDetails)Say(message);
    }
    void Launch(string uri){
        try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}
        catch{if(InDetails)Details(false);Say("Open Windows Settings to check your connection.",true);}
    }
    async void Cast(){
        if(working || arming || Confirming || InDetails || current==null)return;
        if(Fault){Review();return;}
        if(AutoGuard && !Armed){
            if(current.Bluetooth!="On"){Say("Turn Bluetooth on for the guard, or use Win + K to cast without it.",true);return;}
            if(!await BeginGuard(false) || !Armed || closing || !win.IsVisible)return;
        }
        if(!win.IsVisible || closing)return;
        try{
            Hide();
            Process.Start(new ProcessStartInfo("ms-settings-connectabledevices:devicediscovery"){UseShellExecute=true});
        }catch{Open();Say("Windows couldn’t open Cast. Press Win + K to choose your display.",true);}
    }
    async void Guard(){
        if(arming||working||Confirming||InDetails)return;
        if(Armed){StopGuard("Guard stopped. Bluetooth stays as it is.");return;}
        if(current==null || current.Bluetooth!="On"){Say("Turn Bluetooth on first, then start the guard.",true);return;}
        await BeginGuard(false);
    }
    async Task<bool> BeginGuard(bool restore){
        if(guardBusy || arming || closing || working || Confirming)return false;
        arming=true;Buttons();
        Say("Checking Bluetooth access…");
        try{
            if(!await Engine.Request()){Say("Windows blocked radio control. Check Bluetooth settings.",true);return false;}
            var bt=Engine.Only(await Engine.Radios(),RadioKind.Bluetooth);
            if(bt==null){Say("Can’t identify one Bluetooth radio. Check Bluetooth settings.",true);return false;}
            if(restore){
                bool on=await Engine.TurnOn(bt);
                ShowBT(bt.State.ToString());if(current!=null)current.Bluetooth=bt.State.ToString();
                Say(on?"Bluetooth is on. Allow your keyboard and mouse to reconnect.":"Windows couldn’t turn Bluetooth on. Check the adapter.",!on);
                return on;
            }
            if(bt.State!=RadioState.On){Say("Bluetooth must be on before protection starts. Press F5.",true);return false;}
            sessionLength=minutes*60;guardEnd=DateTime.UtcNow.AddSeconds(sessionLength);failures=0;
            clock.Start();Clear();
            return true;
        }catch{Say("Couldn’t access Bluetooth. Check your Bluetooth settings.",true);return false;}
        finally{arming=false;Buttons();}
    }
    async void Watch(){
        if(guardBusy || !Armed || closing)return;
        guardBusy=true;
        try{
            var bt=Engine.Only(await Engine.Radios(),RadioKind.Bluetooth);
            if(!Armed || closing)return;
            if(bt==null){ShowBT("Unknown");throw new InvalidOperationException();}
            var before=bt.State;
            ShowBT(before.ToString());
            if(before==RadioState.Off){
                if(!await Engine.TurnOn(bt))throw new InvalidOperationException();
                if(!closing && Armed)Notice("Bluetooth is back on. Your keyboard and mouse can reconnect.");
            }else if(before!=RadioState.On)throw new InvalidOperationException();
            if(current!=null)current.Bluetooth="On";
            ShowBT("On");
            if(failures>0){failures=0;Buttons();}
        }catch{
            if(Armed && !closing){
                failures++;if(failures==1)Buttons();
                if(failures==3)Notice("Bluetooth is unavailable. Windows may be blocking recovery. Retrying…");
            }
        }finally{guardBusy=false;}
    }
    void Tick(){
        cycle++;
        if(guardEnd!=DateTime.MinValue && !Armed){
            bool lost=failures>0;
            StopGuard("Guard finished. Bluetooth settings left unchanged.");
            if(lost)Notice("Guard ended. Check that Bluetooth is on.");else if(!win.IsVisible && !closing)tray.ShowBalloonTip(3500,"CastAid","Bluetooth guard finished. Bluetooth settings were left unchanged.",Forms.ToolTipIcon.Info);
        }
        if(Armed){UpdateTime();Watch();}
        if(win.IsVisible && cycle%8==0 && !arming)Refresh(false);
        if(!working && !arming && DateTime.UtcNow>hideMessage)Clear();
        if(!win.IsVisible && !Armed && !working && !arming)clock.Stop();
    }
    void Hide(){
        if(Confirming)Cancel();
        if(InDetails)Details(false);
        win.Hide();
    }
    void Open(){
        if(closing)return;
        if(!win.IsVisible){
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Height-12)/570,(area.Width-12)/462));
            win.Height=570*scale;win.Width=462*scale;
            ((Grid)win.Content).LayoutTransform=new ScaleTransform(scale,scale);
            win.Left=Math.Max(area.Left,area.Right-win.Width-8);
            win.Top=Math.Max(area.Top,area.Bottom-win.Height-8);
            if(!working && !arming && DateTime.UtcNow>hideMessage)Clear();
            win.Show();
            if(SystemParameters.ClientAreaAnimation){
                var fade=new System.Windows.Media.Animation.DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(145));
                ((Grid)win.Content).BeginAnimation(UIElement.OpacityProperty,fade);
            }
        }
        win.Activate();clock.Start();Refresh(false);
    }
    void Exit(){
        if(working||arming){Open();Say("Wait for the current request to finish before exiting.",true);return;}
        closing=true;clock.Stop();
        if(registered)UnregisterHotKey(handle,301);
        tray.Visible=false;tray.Dispose();win.Close();Application.Current.Shutdown();
    }
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool done){
        if(msg==0x0312 && w.ToInt32()==301){Open();done=true;}
        return IntPtr.Zero;
    }
    Panel(bool preview){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("ui"))win=(Window)XamlReader.Load(stream);
        previewMode=preview;if(preview)return;
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Open CastAid",null,(s,e)=>Open());
        menu.Items.Add("Exit",null,(s,e)=>Exit());
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Text="CastAid",ContextMenuStrip=menu,Visible=true};
        win.Icon=Imaging.CreateBitmapSourceFromHIcon(tray.Icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Open();};
        win.Closing+=(s,e)=>{if(!closing){e.Cancel=true;Hide();}};
        El<Grid>("Heading").MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)win.DragMove();};
        Preferences(false);
        El<ComboBox>("Cards").SelectionChanged+=(s,e)=>{
            if(binding || reading || working || !InDetails)return;
            var card=El<ComboBox>("Cards").SelectedItem as Adapter;
            if(card==null || card.Id==chosen)return;
            chosen=card.Id;current=null;
            El<ComboBox>("Cards").IsDropDownOpen=false;
            Refresh(false);
        };
        Btn("Refresh").Click+=(s,e)=>Refresh(true);
        Btn("Close").Click+=(s,e)=>Hide();
        Btn("Primary").Click+=(s,e)=>Cast();
        Btn("Repair").Click+=(s,e)=>{if(Fault)Launch("ms-settings:network-wifi");else Review();};
        Btn("Proceed").Click+=(s,e)=>Repair();
        Btn("Cancel").Click+=(s,e)=>Cancel();
        Btn("Guard").Click+=(s,e)=>Guard();
        Btn("More").Click+=(s,e)=>Details(true);
        Btn("Back").Click+=(s,e)=>Details(false);
        Btn("Dismiss").Click+=(s,e)=>Clear();
        Btn("Settings").Click+=(s,e)=>Launch("ms-settings:network-wifi");
        Btn("BSettings").Click+=async (s,e)=>{
            if(current!=null && current.Bluetooth=="Off" && !Armed)await BeginGuard(true);
            else Launch("ms-settings:bluetooth");
        };
        foreach(var n in choices){
            int number=n;
            Btn("Min"+number).Click+=(s,e)=>{minutes=number;Clear();Buttons();Preferences(true);};
        }
        Btn("Extend").Click+=(s,e)=>{
            if(!Armed || (guardEnd-DateTime.UtcNow).TotalSeconds>3300)return;
            guardEnd=guardEnd.AddMinutes(5);sessionLength+=300;UpdateTime();Say("Five minutes added to the guard.");
        };
        El<CheckBox>("Auto").Click+=(s,e)=>{
            Preferences(true);Buttons();
            Say(AutoGuard?"Open Cast will start the guard. Win + K opens Cast without it.":"Open Cast will no longer start the guard.");
        };
        win.PreviewKeyDown+=(s,e)=>{
            if(El<ComboBox>("Cards").IsDropDownOpen)return;
            if(e.Key==Key.Escape){
                if(Confirming)Cancel();else if(InDetails)Details(false);else Hide();
                e.Handled=true;
            }
            if(e.Key==Key.F5){Refresh(true);e.Handled=true;}
            if(Keyboard.Modifiers==ModifierKeys.Control && !e.IsRepeat && !InDetails && !Confirming){
                if(e.Key==Key.K){if(!Fault)Cast();else Say("Check your Wi-Fi connection before casting.",true);e.Handled=true;}
                if(e.Key==Key.G){Guard();e.Handled=true;}
            }
        };
        handle=new WindowInteropHelper(win).EnsureHandle();
        HwndSource.FromHwnd(handle).AddHook(Hook);
        registered=RegisterHotKey(handle,301,0x4003,0x57);
        if(!registered){Label("Shortcut").Text="Open from tray";Label("GlobalKey").Text="Use tray icon";}
        clock.Tick+=(s,e)=>Tick();
        Buttons();
    }
#if PREVIEW
    internal static void Render(){
        var panel=new Panel(true);
        var s=new Status{Wifi="On",Bluetooth="On",Problem=0,Linked=true,Adapter="Wi-Fi 2",Service="Running",Model="Wireless adapter",Id=@"PCI\VEN_1234&DEV_1000\4&ABC&0&00E1"};
        panel.Label("Capability").Text="Miracast · Not verified";panel.Display(s);
        panel.Save("view.png");
        panel.Review();panel.Save("ask.png");panel.Cancel();
        panel.sessionLength=300;panel.guardEnd=DateTime.UtcNow.AddSeconds(223);panel.Buttons();
        
        panel.Save("guard.png");panel.Details(true);panel.Save("details.png");panel.Details(false);panel.guardEnd=DateTime.MinValue;s.Wifi="Off";s.Linked=false;panel.Display(s);panel.Save("off.png");s.Id=null;s.Bluetooth="Off";panel.Display(s);panel.Save("missing.png");
    }
    void Save(string path){
        var g=(Grid)win.Content;
        g.Measure(new Size(462,570));g.Arrange(new Rect(0,0,462,570));g.UpdateLayout();
        var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(462,570,96,96,PixelFormats.Pbgra32);
        bmp.Render(g);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using(var f=System.IO.File.Create(path))png.Save(f);
    }
#endif
    [STAThread]static int Main(string[] args){
#if PREVIEW
        bool preview=args.Length==1 && args[0]=="--render";
#else
        bool preview=false;
#endif
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
#if PREVIEW
            if(preview){Render();return 0;}
#endif
            bool first;
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CastAid.Open.7CD411A5",out first)){
                bool silent=args.Length==1 && args[0]=="--tray";
                if(!first){if(!silent)show.Set();return 0;}
                var p=new Panel(false);
                var hook=ThreadPool.RegisterWaitForSingleObject(show,(s,t)=>app.Dispatcher.BeginInvoke(new Action(p.Open)),null,-1,false);
                app.Startup+=(s,e)=>{if(!silent)p.Open();};
                try{app.Run();}finally{hook.Unregister(null);}
            }
            return 0;
        }catch(Exception ex){
            if(preview)Console.WriteLine(ex);else MessageBox.Show(ex.GetBaseException().Message,"CastAid");
            return 1;
        }
    }
 }
}
