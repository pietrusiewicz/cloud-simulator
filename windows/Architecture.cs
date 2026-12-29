using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;

sealed partial class SimProject {
    internal readonly Dictionary<string,string> Needs=new Dictionary<string,string>();
    internal readonly Dictionary<string,Point> Positions=new Dictionary<string,Point>();
    internal IEnumerable<string> Hosts {get{return dns.Keys.OrderBy(n=>n,StringComparer.Ordinal);}}
    internal bool IsHost(string key){return key!=null&&dns.ContainsKey(key);}
    internal bool IsBalancer(string key){return key!=null&&balances.ContainsKey(key);}
    internal bool AvailableService(Node n){
        if(!Healthy(n))return false;
        string next;
        while(Needs.TryGetValue(n.Name,out next)){
            Node child;
            if(!Nodes.TryGetValue(next,out child)||!Healthy(child)||!PathOpen(n,child))return false;
            n=child;
        }
        return true;
    }
    void Dependency(string a,string b){
        Get(a);Get(b);
        string current=b;
        do{Check(current!=a,"This connection would create a dependency cycle.");}while(Needs.TryGetValue(current,out current));
        Needs[a]=b;
    }
    internal string Wire(string a,string b){
        Check(a!=b,"Pick two different resources.");
        if(IsHost(a)){Check(!IsHost(b),"Choose a service or balancer.");return "dns "+a+" "+b;}
        if(IsBalancer(a))return "lb "+a+" "+Get(b).Pool;
        var src=Get(a);var dst=Get(b);
        string routesToAdd="";
        if(src.Subnet!=dst.Subnet){
            if(!routes.Contains(src.Subnet+">"+dst.Subnet))routesToAdd+="route "+src.Subnet+" "+dst.Subnet+"\n";
            if(!routes.Contains(dst.Subnet+">"+src.Subnet))routesToAdd+="route "+dst.Subnet+" "+src.Subnet+"\n";
        }
        if(src.Kind=="database"&&dst.Kind=="database")return routesToAdd+"replicate "+a+" "+b;
        return routesToAdd+"depends "+a+" "+b;
    }
    internal sealed class Link {
        internal string A,B,Kind;
        internal bool Up;
        internal Link(string a,string b,string kind,bool up){A=a;B=b;Kind=kind;Up=up;}
    }
    internal IEnumerable<Link> Links(){
        foreach(var d in dns){
            var dest=CanServe(d.Value)||!standby.ContainsKey(d.Key)?d.Value:standby[d.Key];
            yield return new Link(d.Key,dest,"DNS",CanServe(dest));
        }
        foreach(var l in balances)foreach(var n in Nodes.Values.Where(n=>n.Pool==l.Value))
            yield return new Link(l.Key,n.Name,"pool",AvailableService(n));
        foreach(var d in Needs)yield return new Link(d.Key,d.Value,"requires",AvailableService(Get(d.Key)));
        foreach(var m in mirrors)yield return new Link(m.Value,m.Key,"replica",Healthy(Get(m.Value))&&Healthy(Get(m.Key))&&PathOpen(Get(m.Value),Get(m.Key)));
        foreach(var w in workers)yield return new Link("queue:"+w.Key,w.Value,"queue",AvailableService(Get(w.Value)));
    }
    internal sealed class Tile {
        internal string Id,Type,Detail,Group;
        internal Rectangle Box;
        internal bool Up;
        internal Tile(string id,string type,string detail,string group,bool up){Id=id;Type=type;Detail=detail;Group=group;Up=up;}
    }
    internal List<Tile> Tiles(){
        var result=new List<Tile>();
        foreach(var d in dns)result.Add(new Tile(d.Key,"DNS"+(denyPath.ContainsKey(d.Key)?" / WAF":"")+(ttl.ContainsKey(d.Key)&&ttl[d.Key]>0?" / CDN":""),d.Value,"Ingress",CanServe(d.Value)||standby.ContainsKey(d.Key)&&CanServe(standby[d.Key])));
        foreach(var l in balances)result.Add(new Tile(l.Key,"BALANCER",l.Value+"   •   "+ReadyPool(l.Value).Length+" ready","Traffic",CanServe(l.Key)));
        foreach(var w in workers)result.Add(new Tile("queue:"+w.Key,"QUEUE",queues[w.Key].Count+" waiting","Messaging",AvailableService(Get(w.Value))));
        foreach(var n in Nodes.Values.OrderBy(v=>v.Kind=="database"?2:Needs.ContainsKey(v.Name)?0:1).ThenBy(v=>v.Region).ThenBy(v=>v.Subnet).ThenBy(v=>v.Name,StringComparer.Ordinal))
            result.Add(new Tile(n.Name,n.Kind.ToUpperInvariant(),n.Ip+"   "+(AvailableService(n)?State(n):Healthy(n)?"Dependency":State(n)),n.Region+"    /    10.0."+n.Subnet+".0/24",AvailableService(n)));
        int col=0;
        foreach(var group in result.GroupBy(n=>n.Group)){
            int row=0;
            foreach(var tile in group){
                Point location;
                if(!Positions.TryGetValue(tile.Id,out location))location=new Point(28+col*237,102+row*119);
                tile.Box=new Rectangle(location,new Size(190,74));row++;
            }
            col++;
        }
        return result;
    }
    internal string NewAddress(int subnet){
        var used=new HashSet<string>(Nodes.Values.Select(v=>v.Ip));
        for(int i=1;i<=254;i++)if(!used.Contains("10.0."+subnet+"."+i))return i.ToString();
        throw new Exception("Choose a subnet with available addresses.");
    }
    internal string DependencyError(Node n){
        string id;
        while(Needs.TryGetValue(n.Name,out id)){
            Node child;
            if(!Nodes.TryGetValue(id,out child))return "Missing dependency "+id;
            if(!PathOpen(n,child))return "No round trip from "+n.Name+" to "+id;
            if(!Healthy(child))return id+" is "+State(child);
            n=child;
        }
        return "";
    }
}
