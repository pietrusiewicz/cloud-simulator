using System.Linq;
using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
class LanTest {
    static void Main(){
        var c=Infrastructure.Load();
        var v=c.Network("test","10.40.0.0/16");
        var a=c.Network("a","10.40.1.0/24",v);
        var b=c.Network("b","10.40.2.0/24",v);
        c.Route(a,b);c.Route(b,a);c.Rule(a,false,"ICMP",0,true);c.Rule(b,true,"ICMP",0,true);
        c.Rule(a,false,"TCP",22,true);c.Rule(b,true,"TCP",22,true);
        var na=c.Connect(Guid.NewGuid().ToString("N"),a,"");
        var nb=c.Connect(Guid.NewGuid().ToString("N"),b,"");
        using(var pa=new VirtualLan(c,na))
        using(var pb=new VirtualLan(c,nb)){
            Func<string,VirtualLan,Process> boot=(id,p)=>Process.Start("qemu-system-x86_64","-accel tcg -m 384 -display none -serial file:"+id+".log -drive file="+id+".img,format=qcow2,if=ide -cdrom seed.iso"+p.Arguments);
            var y=boot("b",pb);var x=boot("a",pa);
            try{
                for(int i=0;i<150;i++){
                    Thread.Sleep(1000);
                    if(i%10==0)Console.WriteLine(pa.Last+" / "+pb.Last);
                    if(File.Exists("a.log")&&File.ReadAllText("a.log").Contains("KP_CONNECTED"))break;
                }
                if(!File.ReadAllText("a.log").Contains("KP_CONNECTED"))throw new Exception("No ping");
                c.Rule(b,true,"ICMP",0,false);VirtualLan.Apply(c);Thread.Sleep(6000);
                if(pa.Dropped==0||!File.ReadAllText("a.log").Contains("KP_BLOCKED"))throw new Exception("No block");
                c.Rule(b,true,"ICMP",0,true);int sent=pa.Passed;VirtualLan.Apply(c);Thread.Sleep(4000);
                if(pa.Passed==sent)throw new Exception("Rule recovery failed");
                int dropped=pa.Dropped;var route=c.Of("route").First();c.Remove(route);VirtualLan.Apply(c);Thread.Sleep(2500);
                if(c.Block(na,nb,"ICMP")==null||pa.Dropped==dropped)throw new Exception("Missing route not detected");
                c.Route(a,b);
                int prev=pa.Passed;
                c.Rule(b,true,"ICMP",0,true);VirtualLan.Apply(c);Thread.Sleep(5000);
                if(pa.PingPeer!=nb.Target||pa.Passed<=prev||!File.ReadAllText("a.log").Contains("SSH-2.0"))throw new Exception("No recovery or SSH");
                Console.WriteLine("OK guest DHCP, routed ICMP, block, recovery, SSH banner");
            }finally{if(!x.HasExited)x.Kill();if(!y.HasExited)y.Kill();}
        }
    }
}
