using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

// Only immutable IDs are used for references and filenames. Names are display labels.
public class Resource {
    public string Id=Guid.NewGuid().ToString("N"),Kind,Name,Parent="",Target="",Value="",Zone="";
    public int Size;
    public bool Public;
    internal Resource Clone(){return (Resource)MemberwiseClone();}
    public override string ToString(){return Name;}
}

public class Infrastructure {
    public int Practice;
    public string IncidentFrom="",IncidentTo="";
    public List<Resource> Items=new List<Resource>();
    public string Region="Warsaw",Domain="AD-1",Project="default";
    public static readonly string[] Regions={"Warsaw","Frankfurt","Paris","London"};
    public static readonly string[] Domains={"AD-1","AD-2","AD-3"};
    static readonly XmlSerializer Xml=new XmlSerializer(typeof(Infrastructure));
    static readonly string Root=Path.Combine(Path.GetDirectoryName(Machine.Root),"Infrastructure");
    static readonly string FileName=Path.Combine(Root,"cloud.xml");
    internal Infrastructure SnapshotModel(){
        var copy=(Infrastructure)MemberwiseClone();
        copy.Items=Items.Select(n=>n.Clone()).ToList();
        return copy;
    }
    public static Infrastructure Load(){
        if(!File.Exists(FileName)){
            var fresh=new Infrastructure();
            fresh.Items.Add(new Resource{Kind="project",Name="Default",Id="default"});
            return fresh;
        }
        Infrastructure data;
        using(var file=File.OpenRead(FileName))data=(Infrastructure)Xml.Deserialize(file);
        // Earlier previews stored localized region labels in both placement and resource records.
        data.Region=RegionName(data.Region);
        foreach(var item in data.Items){
            if(item.Kind=="place")item.Value=RegionName(item.Value);
            else item.Zone=RegionName(item.Zone);
            if(item.Kind=="project"&&item.Id=="default"&&item.Name=="Domyślny")item.Name="Default";
        }
        return data;
    }
    static string RegionName(string name){
        switch(name){
            case "Warszawa":return "Warsaw";
            case "Paryż":return "Paris";
            case "Londyn":return "London";
            default:return name;
        }
    }
    public void Commit(){
        Directory.CreateDirectory(Root);
        var tmp=FileName+".tmp";
        using(var file=File.Create(tmp))Xml.Serialize(file,this);
        if(File.Exists(FileName))File.Replace(tmp,FileName,FileName+".bak");
        else File.Move(tmp,FileName);
    }
    public IEnumerable<Resource> Of(string kind){return Items.Where(r=>r.Kind==kind);}
    public Resource Get(string id){return Items.First(r=>r.Id==id);}
    public string Label(string id){var r=Items.FirstOrDefault(x=>x.Id==id);return r==null?"—":r.Name;}
    public static string Key(Machine m){return Path.GetFileName(m.Dir);}
    public Resource Nic(string vm){return Of("nic").FirstOrDefault(n=>n.Target==vm);}
    public Resource Place(string vm){
        return Of("place").FirstOrDefault(n=>n.Target==vm)??new Resource{Kind="place",Target=vm,Value=Regions[0],Zone=Domains[0],Parent="default"};
    }
    public void Locate(string vm){
        if(Nic(vm)!=null||Of("volume").Any(v=>v.Target==vm))throw new Exception("Detach the network and volumes first.");
        Items.RemoveAll(p=>p.Kind=="place"&&p.Target==vm);
        Items.Add(new Resource{Kind="place",Parent=Project,Target=vm,Value=Region,Zone=Domain});
    }
    public Resource Create(string kind,string name,string parent=""){
        name=name.Trim();
        if(!Regex.IsMatch(name,@"^[\p{L}0-9][\p{L}0-9_. -]{0,39}$"))throw new Exception("Enter a name of up to 40 characters without slashes.");
        if(Of(kind).Any(r=>String.Equals(r.Name,name,StringComparison.OrdinalIgnoreCase)))throw new Exception("This name is already in use.");
        var node=new Resource{Kind=kind,Name=name,Parent=parent,Zone=Region};
        Items.Add(node);return node;
    }
    public static uint Ip(string value){
        var parts=value.Split(new[]{'.'});
        if(parts.Length!=4)throw new Exception("Invalid IPv4 address.");
        uint ip=0;
        foreach(var part in parts){
            byte b;
            if(!byte.TryParse(part,out b)||b.ToString()!=part)throw new Exception("Invalid IPv4 address.");
            ip=(ip<<8)|b;
        }
        return ip;
    }
    public static string Address(uint ip){return (ip>>24)+"."+((ip>>16)&255)+"."+((ip>>8)&255)+"."+(ip&255);}
    public struct Range {
        public uint Start,End,Mask;
        public Range(string cidr){
            var parts=cidr.Split(new[]{'/'});
            int bits;
            if(parts.Length!=2||!int.TryParse(parts[1],out bits)||bits<8||bits>29)throw new Exception("Enter a CIDR range from /8 to /29.");
            Start=Ip(parts[0]);Mask=uint.MaxValue<<(32-bits);End=Start|~Mask;
            if((Start&Mask)!=Start)throw new Exception("The network address should start at "+Address(Start&Mask)+".");
            if(!((Start>>24)==10||((Start>>20)==0xac1&&bits>=12)||((Start>>16)==0xc0a8&&bits>=16)))
                throw new Exception("Use a private range within 10/8, 172.16/12 or 192.168/16.");
        }
    }
    public string SuggestSubnet(Resource vcn){
        var range=new Range(vcn.Value);
        uint step=Math.Min(256u,range.End-range.Start+1);
        int bits=24;for(uint n=step;n<256;n*=2)bits++;
        var taken=Of("subnet").Where(s=>s.Parent==vcn.Id).Select(s=>new Range(s.Value)).OrderBy(r=>r.Start);
        uint next=range.Start;
        foreach(var r in taken){
            if(next+step<=r.Start)break;
            if(next<=r.End)next=(r.End+step)&~(step-1);
        }
        return next<=range.End?Address(next)+"/"+bits:"";
    }
    public Resource Network(string name,string cidr,Resource vcn=null,bool visible=false){
        var range=new Range(cidr);
        if(vcn!=null){
            var outer=new Range(vcn.Value);
            if(range.Start<outer.Start||range.End>outer.End)throw new Exception("The subnet must be inside the VCN.");
            foreach(var s in Of("subnet").Where(s=>s.Parent==vcn.Id)){
                var other=new Range(s.Value);
                if(range.Start<=other.End&&other.Start<=range.End)throw new Exception("Subnets in a VCN cannot overlap.");
            }
        }
        var n=Create(vcn==null?"vcn":"subnet",name,vcn==null?Project:vcn.Id);
        n.Value=cidr;n.Public=visible;if(vcn!=null)n.Zone=vcn.Zone;return n;
    }
    public Resource Connect(string vm,Resource subnet,string address){
        var place=Place(vm);
        if(place.Parent!=Get(subnet.Parent).Parent||place.Value!=subnet.Zone)throw new Exception("Select the same region and compartment as the VCN.");
        var range=new Range(subnet.Value);
        var used=new HashSet<uint>(Of("nic").Where(n=>n.Parent==subnet.Id&&n.Target!=vm).Select(n=>Ip(n.Value)));
        uint ip=range.Start+2;
        if(address!="")ip=Ip(address);else while(used.Contains(ip))ip++;
        if(ip<=range.Start+1||ip>=range.End||used.Contains(ip))throw new Exception("This address is in use, reserved or outside the subnet.");
        Items.RemoveAll(n=>n.Kind=="nic"&&n.Target==vm);
        var nic=new Resource{Kind="nic",Name=Address(ip),Value=Address(ip),Parent=subnet.Id,Target=vm};
        Items.Add(nic);return nic;
    }
    public void Route(Resource from,Resource to){
        if(from.Id==to.Id||from.Parent!=to.Parent)throw new Exception("The route must lead to a different destination in the same VCN.");
        if(to.Kind=="gateway"&&from.Public!=to.Public)throw new Exception("An internet gateway needs a public subnet. NAT needs a private subnet.");
        if(Of("route").Any(x=>x.Parent==from.Id&&x.Target==to.Id))throw new Exception("This route already exists.");
        Items.Add(new Resource{Kind="route",Parent=from.Id,Target=to.Id});
    }
    public void Rule(Resource subnet,bool inbound,string protocol,int port,bool allow){
        string key=protocol+(protocol=="ICMP"?"":"/"+port);
        Items.RemoveAll(x=>x.Kind=="rule"&&x.Parent==subnet.Id&&x.Public==inbound&&x.Name==key);
        Items.Add(new Resource{Kind="rule",Parent=subnet.Id,Public=inbound,Name=key,Value=allow?"allow":"deny"});
    }
    bool Permitted(string sub,bool incoming,string service){
        return Of("rule").Any(x=>x.Parent==sub&&x.Public==incoming&&x.Name==service&&x.Value=="allow");
    }
    public string Block(Resource a,Resource b,string service){
        if(a==null||b==null)return "Missing network interface";
        var src=Get(a.Parent);var dst=Get(b.Parent);
        if(src.Parent!=dst.Parent)return "VCN isolation";
        if(src!=dst&&!Of("route").Any(x=>x.Parent==src.Id&&x.Target==dst.Id))return "No route to "+dst.Name;
        if(src!=dst&&!Of("route").Any(x=>x.Parent==dst.Id&&x.Target==src.Id))return "No return route to "+src.Name;
        if(!Permitted(src.Id,false,service))return "Outbound blocked • "+src.Name;
        if(!Permitted(dst.Id,true,service))return "Inbound blocked • "+dst.Name;
        return null;
    }
    public string Internet(Resource a,string service){
        var route=Of("route").FirstOrDefault(x=>x.Parent==a.Parent&&Get(x.Target).Kind=="gateway");
        if(route==null)return "No route to the gateway";
        if(!Permitted(a.Parent,false,service))return "Outbound blocked";
        var gw=Get(route.Target);
        return (gw.Public?"Internet Gateway":"NAT • outbound only")+" → "+gw.Name+" • simulated";
    }
    public void Remove(Resource n){
        if(n.Id=="default"||n.Id==Project||Items.Any(x=>x.Parent==n.Id||x.Target==n.Id))throw new Exception("Resource in use. Remove its dependencies or change the active compartment first.");
        if(n.Kind=="volume"&&n.Target!="")throw new Exception("Detach the volume first.");
        if(n.Id==IncidentFrom||n.Id==IncidentTo)IncidentFrom=IncidentTo="";
        Items.Remove(n);
    }
    public static string Data(Resource r){
        Guid id;
        if(!Guid.TryParseExact(r.Id,"N",out id))throw new InvalidDataException();
        return Path.Combine(Root,id.ToString("N")+(r.Kind=="bucket"?"":".qcow2"));
    }
    public static void Copy(string source,string destination,bool replace=false){
        var tmp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.Copy(source,tmp);
            if(replace)File.Replace(tmp,destination,destination+".bak");
            else File.Move(tmp,destination);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public Resource Disk(string name,int size,Resource source=null){
        var disk=Create("volume",name,Project);disk.Size=size;disk.Value=Domain;
        Directory.CreateDirectory(Root);
        if(source==null){
            using(var p=Process.Start(new ProcessStartInfo(Machine.Tool("qemu-img"),"create -f qcow2 "+disk.Id+".qcow2 "+size+"G"){
                WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true})){
                p.WaitForExit();if(p.ExitCode!=0)throw new IOException("Could not create the volume.");
            }
        }else{disk.Size=source.Size;Copy(Data(source),Data(disk));}
        return disk;
    }
    public void Attach(Resource disk,string vm){
        if(vm!=""&&disk.Target!="")throw new Exception("Detach the volume before changing instances.");
        var p=Place(vm);
        if(vm!=""&&(disk.Zone!=p.Value||disk.Value!=p.Zone||disk.Parent!=p.Parent))throw new Exception("The region, availability domain and compartment must match.");
        disk.Target=vm;
    }
    public string Drives(string vm){
        return String.Concat(Of("volume").Where(v=>v.Target==vm).Select(v=>" -drive \"if=virtio,format=qcow2,file="+Data(v).Replace(",",",,")+"\""));
    }
    public Resource Snapshot(string name,string path,string source,int size){
        var snap=Create("snapshot",name);snap.Target=source;snap.Size=size;
        Directory.CreateDirectory(Root);Copy(path,Data(snap));File.SetLastWriteTimeUtc(Data(snap),DateTime.UtcNow);return snap;
    }
}
