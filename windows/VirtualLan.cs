using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

// One loopback socket per VM. No forwarding to host interfaces or the internet.
internal sealed class VirtualLan : IDisposable {
    static readonly object Gate=new object();
    static readonly List<VirtualLan> Ports=new List<VirtualLan>();
    static readonly byte[] Router={2,0,0,0,0,1};
    static readonly byte[] Broadcast={255,255,255,255,255,255};
    static Infrastructure config;
    readonly UdpClient socket;
    readonly byte[] mac;
    readonly string vm;
    readonly uint address,gateway,mask;
    readonly Dictionary<string,DateTime> replies=new Dictionary<string,DateTime>();
    internal readonly string Arguments;
    internal volatile string Last="Waiting for DHCP";
    internal volatile string PingPeer="";
    internal int Passed,Dropped;
    bool closed;
    internal static void Apply(Infrastructure data){
        lock(Gate){
            config=data.SnapshotModel();
            foreach(var p in Ports){p.replies.Clear();p.PingPeer="";}
        }
    }
    internal VirtualLan(Infrastructure data,Resource nic){
        vm=nic.Target;address=Infrastructure.Ip(nic.Value);
        var range=new Infrastructure.Range(data.Get(nic.Parent).Value);
        gateway=range.Start+1;mask=range.Mask;
        mac=Guid.Parse(vm).ToByteArray().Take(6).ToArray();mac[0]=2;
        socket=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        int host=((IPEndPoint)socket.Client.LocalEndPoint).Port,guest;
        using(var free=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))guest=((IPEndPoint)free.Client.LocalEndPoint).Port;
        socket.Connect(IPAddress.Loopback,guest);
        Arguments=" -netdev socket,id=lab,udp=127.0.0.1:"+host+",localaddr=127.0.0.1:"+guest+
            " -device virtio-net-pci,netdev=lab,romfile=,mac="+BitConverter.ToString(mac).Replace('-',':');
        lock(Gate){config=data.SnapshotModel();Ports.Add(this);}
        new Thread(Receive){IsBackground=true}.Start();
    }
    public void Dispose(){
        lock(Gate){if(closed)return;closed=true;Ports.Remove(this);socket.Close();}
    }
    void Receive(){
        var remote=new IPEndPoint(IPAddress.Any,0);
        while(true){
            try{
                var packet=socket.Receive(ref remote);
                lock(Gate){if(closed)return;Process(packet);}
            }catch(ObjectDisposedException){return;}
            catch(SocketException){lock(Gate){if(closed)return;}Thread.Sleep(30);}
            catch(Exception e){Last=e.Message;Dropped++;}
        }
    }
    static int Word(byte[] b,int i){return (b[i]<<8)|b[i+1];}
    static uint Read(byte[] b,int i){return ((uint)Word(b,i)<<16)|(uint)Word(b,i+2);}
    static void W(byte[] b,int i,int v){b[i]=(byte)(v>>8);b[i+1]=(byte)v;}
    static void Put(byte[] b,int i,uint v){W(b,i,(int)(v>>16));W(b,i+2,(int)v);}
    static void Checksum(byte[] b,int length){
        W(b,24,0);int sum=0;
        for(int i=14;i<14+length;i+=2)sum+=Word(b,i);
        while(sum>65535)sum=(sum&65535)+(sum>>16);
        W(b,24,~sum);
    }
    void Send(byte[] packet,byte[] dest){
        dest.CopyTo(packet,0);Router.CopyTo(packet,6);
        socket.Send(packet,packet.Length);
    }
    void Dhcp(byte[] request){
        // BOOTP after Ethernet, IPv4 and UDP. Accept discovery and request only.
        if(request.Length<285||request[42]!=1||Read(request,278)!=0x63825363)return;
        int kind=0;
        for(int i=282;i<request.Length;){
            int code=request[i++];if(code==255)break;if(code==0)continue;
            if(i>=request.Length)return;
            int len=request[i++];if(i+len>request.Length)return;
            if(code==53&&len==1)kind=request[i];i+=len;
        }
        if(kind!=1&&kind!=3)return;
        var b=new byte[342];
        W(b,12,2048);b[14]=69;W(b,16,b.Length-14);b[22]=64;b[23]=17;
        Put(b,26,gateway);Put(b,30,uint.MaxValue);Checksum(b,20);
        W(b,34,67);W(b,36,68);W(b,38,b.Length-34);
        b[42]=2;b[43]=1;b[44]=6;Array.Copy(request,46,b,46,8);
        Put(b,58,address);Put(b,62,gateway);mac.CopyTo(b,70);Put(b,278,0x63825363);
        b[282]=53;b[283]=1;b[284]=(byte)(kind==1?2:5);
        int offset=285;
        Action<byte,uint> option=(code,value)=>{b[offset++]=code;b[offset++]=4;Put(b,offset,value);offset+=4;};
        option(54,gateway);option(51,3600);option(1,mask);option(3,gateway);b[offset]=255;
        Send(b,Broadcast);Last=kind==1?"DHCP • offer":"DHCP • "+Infrastructure.Address(address);
    }
    void Process(byte[] b){
        if(b.Length<42||!mac.SequenceEqual(b.Skip(6).Take(6)))return;
        var src=config.Nic(vm);if(src==null)return;
        if(Word(b,12)==2054&&Word(b,20)==1){
            uint wanted=Read(b,38);
            if(wanted!=gateway&&!Ports.Any(p=>p!=this&&p.address==wanted&&config.Nic(p.vm).Parent==src.Parent))return;
            W(b,20,2);mac.CopyTo(b,32);Put(b,38,Read(b,28));Router.CopyTo(b,22);Put(b,28,wanted);Send(b,mac);return;
        }
        if(Word(b,12)!=2048||b[14]!=69||(Word(b,20)&0x3fff)!=0)return;
        if(b[23]==17&&Word(b,34)==68&&Word(b,36)==67){Dhcp(b);return;}
        if(Read(b,26)!=address||b[22]<2||Word(b,16)+14>b.Length)return;
        var vcn=config.Get(src.Parent).Parent;
        var dest=Ports.FirstOrDefault(p=>p!=this&&p.address==Read(b,30)&&config.Get(config.Nic(p.vm).Parent).Parent==vcn);
        if(dest==null){Dropped++;Last="No active destination in this VCN";return;}
        string proto=b[23]==6?"TCP":b[23]==17?"UDP":b[23]==1?"ICMP":null;
        if(proto==null)return;
        bool icmp=proto=="ICMP";
        if(icmp&&b[34]!=0&&b[34]!=8)return;
        int sport=icmp?Word(b,38):Word(b,34),dport=icmp?sport:Word(b,36);
        var service=icmp?proto:proto+"/"+dport;
        string flow=dest.vm+":"+proto+":"+sport+":"+dport;
        DateTime until;
        bool reply=replies.TryGetValue(flow,out until)&&until>DateTime.UtcNow&&(!icmp||b[34]==0);
        string reason=reply?null:config.Block(src,config.Nic(dest.vm),service);
        if(reason!=null){Last=reason;Dropped++;return;}
        if(!reply){
            if(dest.replies.Count>=4096)dest.replies.Clear();
            dest.replies[vm+":"+proto+":"+dport+":"+sport]=DateTime.UtcNow.AddMinutes(2);
        }
        b[22]--;Checksum(b,20);dest.Send(b,dest.mac);if(icmp&&b[34]==0){PingPeer=dest.vm;dest.PingPeer=vm;}Passed++;Last=service+" → "+Infrastructure.Address(dest.address);
    }
}
