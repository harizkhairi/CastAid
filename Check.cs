using System;
using System.Collections.Generic;
namespace CastAid {
 class Check {
    static void Assert(bool result){if(!result)throw new Exception("Test failed");}
    [STAThread]static int Main(string[] args){
        string a=@"PCI\VEN_8086&DEV_1234&SUBSYS_12345678\4&1234&0&00E0";
        string b=@"USB\VID_0BDA&PID_1234&MI_01\7&9F30&0&0001";
        string c=@"PCI\VEN_14C3&DEV_1111\3&1A2B&0&00E1";
        string d=@"PCI\VEN_17CB&DEV_0011\3&1A2B&0&00E1";
        foreach(var id in new[]{a,b,c,d,@"SD\VID_1234&PID_1234\4&ABC&0&1"}){
            Assert(Engine.Eligible(id,true,false,71,9));
            Assert(!Engine.Eligible(id,true,false,6,14));
            Assert(!Engine.Eligible(id,true,false,71,10));
            Assert(!Engine.Eligible(id,true,true,71,9));
            Assert(!Engine.Eligible(id,false,false,71,9));
        }
        foreach(var id in new[]{null,"","*",a+"\"",b+" /force","BTH\\MS_BTHPAN","ROOT\\NET","SWD\\WIFIDIRECT"})Assert(!Engine.Valid(id));
        var cards=new List<Adapter>{new Adapter{Id=a,Name="Wi-Fi",Label="A"},new Adapter{Id=b,Name="Wi-Fi 2",Label="B"}};
        var s=new Status{Wifi="On",Service="Running"};
        Engine.Select(s,cards,null);Assert(s.Choose && s.Plan==Fix.None);
        Engine.Select(s,cards,b);Assert(s.Plan==Fix.Restart && s.Id==b);
        Assert(Engine.Command(s,s.Plan).Arguments=="/restart-device \""+b+"\" /class Net");
        s.Problem=22;Assert(s.Plan==Fix.Enable);
        s.Problem=0;s.Wifi="Off";Assert(s.Plan==Fix.None);
        cards.RemoveAt(0);Engine.Select(s,cards,null);Assert(s.Plan==Fix.RadioOn);
        s.Service="Stopped";Assert(s.Plan==Fix.StartService);
        var gone=new Status();Engine.Select(gone,cards,a);Assert(gone.Plan==Fix.None);
        Assert(Engine.Capability(" Wireless Display Supported: Yes (Graphics Driver: Yes, Wi-Fi Driver: Yes)")=="Supported by drivers");
        Assert(Engine.Capability(" Wireless Display Supported: No")=="Unsupported by drivers");
        Assert(Engine.Capability("")=="Not verified");
        Console.WriteLine("PASS: physical Wi-Fi classification, target selection, command scope and Miracast parsing");
        if(args.Length>0 && args[0]=="--inspect"){
            var live=Engine.Inspect().GetAwaiter().GetResult();
            Console.WriteLine("Physical Wi-Fi adapters: "+live.Cards.Length+" / "+live.Model+" / "+live.Display+" / "+live.Service+" / Bluetooth "+live.Bluetooth);
            Console.WriteLine("Miracast: "+Engine.Miracast());
        }
        return 0;
    }
 }
}