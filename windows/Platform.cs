using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// Data-only models. Every change is replayed against a fresh project before commit.
sealed partial class SimProject {
    readonly Dictionary<string,string> policies=new Dictionary<string,string>();
    readonly Dictionary<string,int> secrets=new Dictionary<string,int>();
    readonly Dictionary<string,string> bindings=new Dictionary<string,string>();
    readonly Dictionary<string,int> versions=new Dictionary<string,int>();
    readonly Dictionary<string,string> tunnels=new Dictionary<string,string>();
    readonly Dictionary<string,string> standby=new Dictionary<string,string>();
    readonly Dictionary<string,string> denyPath=new Dictionary<string,string>();
    readonly Dictionary<string,int> ttl=new Dictionary<string,int>(),expires=new Dictionary<string,int>();
    readonly Dictionary<string,string> cache=new Dictionary<string,string>();
    readonly Dictionary<string,int> limits=new Dictionary<string,int>();
    readonly Dictionary<string,string> mirrors=new Dictionary<string,string>();
    readonly Dictionary<string,List<string>> objects=new Dictionary<string,List<string>>();
    readonly Dictionary<string,string> buckets=new Dictionary<string,string>();
    readonly Dictionary<string,string> workers=new Dictionary<string,string>();
    readonly Dictionary<string,Queue<string>> queues=new Dictionary<string,Queue<string>>();
    readonly Dictionary<string,int> delivered=new Dictionary<string,int>(),retries=new Dictionary<string,int>();
    readonly Dictionary<string,Queue<string>> dead=new Dictionary<string,Queue<string>>();
    readonly Dictionary<string,string> desired=new Dictionary<string,string>();
    readonly Dictionary<string,int> rules=new Dictionary<string,int>();
    readonly Dictionary<string,decimal> ledger=new Dictionary<string,decimal>();
    readonly Dictionary<string,int> snapshots=new Dictionary<string,int>();
    internal readonly List<string> Samples=new List<string>();
    internal decimal Extras;
    internal int Hits,Misses,Denied;
    int work;
    internal sealed class Recovery {
        internal string Primary,Secondary;
        internal int Delay,Started=-1,Completed=-1,Lost,Target,MaxAge;
    }
    readonly List<Recovery> recovery=new List<Recovery>();
    static string Pair(string a,string b){return string.CompareOrdinal(a,b)<=0?a+"/"+b:b+"/"+a;}
    bool PathOpen(Node a,Node b){
        string state;
        if(tunnels.TryGetValue(Pair(a.Subnet,b.Subnet),out state)&&state=="down")return false;
        return a.Subnet==b.Subnet||(routes.Contains(a.Subnet+">"+b.Subnet)&&routes.Contains(b.Subnet+">"+a.Subnet));
    }
    bool Permitted(string op,string target){
        if(Actor=="owner")return true;
        if(op=="record")op="write";
        string group=members[Actor],effect;
        if(policies.TryGetValue(group+"/"+op+"/"+target,out effect))return effect=="allow";
        if(policies.TryGetValue(group+"/"+op+"/all",out effect))return effect=="allow";
        if(Role=="admin")return true;
        if(op=="ping"||op=="probe"||op=="http")return true;
        return Role=="operator"&&new[]{"start","stop","load","tick","transfer","invoke","consume"}.Contains(op);
    }
    void Require(string op,string name){Check(Permitted(op,name),"Access denied for "+Actor+" on "+op+" "+name+".");}
    bool Healthy(Node n){
        string secret;
        return Active(n)&&n.Open&&n.Ready>0&&(!bindings.TryGetValue(n.Name,out secret)||versions[n.Name]==secrets[secret]);
    }
    internal int ReadyCount(Node n){return Active(n)?n.Ready:0;}
    void Schedule(){
        var hosts=Nodes.Values.Where(v=>v.Kind=="vm"&&Active(v)).OrderBy(v=>v.Name,StringComparer.Ordinal).ToArray();
        var cpu=hosts.ToDictionary(v=>v.Name,v=>v.Cpu);
        var ram=hosts.ToDictionary(v=>v.Name,v=>v.Ram);
        foreach(var app in Nodes.Values.OrderBy(v=>v.Name,StringComparer.Ordinal)){
            app.Placement="";
            if(app.Cluster==""){app.Ready=app.Replicas;continue;}
            app.Ready=0;
            if(!Active(app))continue;
            work+=hosts.Length;
            Check(work<=4000000,"Too many placement operations. Shorten this project.");
            foreach(var h in hosts){
                if(h.Pool!=app.Cluster||h.Region!=app.Region)continue;
                int count=Math.Min(app.Replicas-app.Ready,Math.Min(cpu[h.Name]/app.Cpu,ram[h.Name]/app.Ram));
                if(count<=0)continue;
                app.Ready+=count;cpu[h.Name]-=count*app.Cpu;ram[h.Name]-=count*app.Ram;
                app.Placement+=h.Name+" × "+count+"  ";
                if(app.Ready==app.Replicas)break;
            }
        }
    }
    void Charge(string name,decimal cost){
        decimal value;ledger.TryGetValue(name,out value);ledger[name]=value+cost;
    }
    void Invoke(Node n){
        Require("invoke",n.Name);
        Invocations+=.0002m;Charge(n.Name,.0002m);
    }
    bool CanServe(string target){
        string pool;Node n;
        if(balances.TryGetValue(target,out pool))return Nodes.Values.Any(v=>v.Pool==pool&&AvailableService(v));
        return Nodes.TryGetValue(target,out n)&&AvailableService(n);
    }
    void Http(string host,string path){
        Check(dns.ContainsKey(host),"Create a DNS record first.");Key(path);
        string denied;
        if(denyPath.TryGetValue(host,out denied)&&denied==path){Denied++;Log("ALERT  WAF 403 "+host+"/"+path);return;}
        string key=host+"/"+path;int end;
        if(expires.TryGetValue(key,out end)&&Hour<end){Hits++;Log("CDN HIT "+key+" via "+cache[key]);return;}
        Misses++;
        string name=Resolve(host);Node dest;
        if(!Nodes.TryGetValue(name,out dest)||!AvailableService(dest)){Log("ALERT  HTTP 503 "+host);return;}
        if(dest.Kind=="function")Invoke(dest);
        int cacheHours;
        if(ttl.TryGetValue(host,out cacheHours)&&cacheHours>0){cache[key]=name;expires[key]=Hour+cacheHours;}
        Log("HTTP 200 "+key+" via "+name);
    }
    void Purge(string host){
        foreach(var key in cache.Keys.Where(k=>k.StartsWith(host+"/",StringComparison.Ordinal)).ToArray()){
            cache.Remove(key);expires.Remove(key);
        }
    }
    void Sync(Node source,Node copy){
        copy.Records=new Dictionary<string,string>(source.Records);copy.Data=source.Data;copy.Generation=source.Generation;copy.Synced=Hour;
    }
    void Replicate(){
        foreach(var m in mirrors){
            var src=Get(m.Value);var dst=Get(m.Key);
            if(Healthy(src)&&Healthy(dst)&&PathOpen(src,dst)){if(src.Generation!=dst.Generation)Sync(src,dst);else dst.Synced=Hour;}
        }
    }
    void Failover(){
        foreach(var r in recovery){
            if(r.Completed>=0)continue;
            var src=Get(r.Primary);var dst=Get(r.Secondary);
            if(Healthy(src)){r.Started=-1;continue;}
            if(r.Started<0){r.Started=Hour;Log("ALERT  failover pending "+src.Name);}
            if(Hour-r.Started<r.Delay||!Healthy(dst))continue;
            r.Completed=Hour;r.Lost=src.Generation-dst.Generation;
            mirrors.Remove(dst.Name);
            foreach(var host in dns.Keys.Where(k=>dns[k]==src.Name).ToArray())dns[host]=dst.Name;
            src.On=false;src.Fenced=true;
            int age=r.Lost==0?0:Math.Max(0,r.Started-dst.Synced);
            Log((Hour-r.Started>r.Target||age>r.MaxAge?"ALERT  objective missed  ":"Recovered  ")+dst.Name+
                "  RTO "+(Hour-r.Started)+" h  •  data gap "+age+" h  •  lost writes "+r.Lost);
        }
    }
    decimal ExtraRate {get{return buckets.Count*.001m+objects.Values.Sum(v=>v.Count)*.0001m+tunnels.Values.Count(v=>v=="up")*.01m+balances.Count*.005m;}}
    void Accrue(int hours){
        foreach(var v in Nodes.Values){
            decimal c=Active(v)?hours*v.Compute:0,st=hours*v.Storage;
            Compute+=c;Storage+=st;Charge(v.Name,c+st);
        }
        Extras+=hours*ExtraRate;Hour+=hours;
    }
    void AdvanceTime(int hours){
        int end=Hour+hours;
        while(Hour<end){
            int next=end;
            foreach(var r in recovery.Where(r=>r.Started>=0&&r.Completed<0&&r.Started+r.Delay>Hour))next=Math.Min(next,r.Started+r.Delay);
            foreach(var rule in snapshots){
                int due=(Hour/rule.Value+1)*rule.Value;
                if(due<=end)next=Math.Min(next,due);
            }
            work+=Nodes.Count+snapshots.Count+1+snapshots.Keys.Sum(k=>Get(k).Records.Count);Check(work<=4000000,"Too many scheduled changes. Shorten this project.");
            Accrue(next-Hour);
            Replicate();Failover();
            foreach(var pair in snapshots)if(Hour%pair.Value==0){
                var n=Get(pair.Key);
                if(Healthy(n))Backup(n);
            }
        }
        Trend.Add(Total);
        var running=Nodes.Values.Where(Active).ToArray();
        Samples.Add("h"+Hour+"    Running "+running.Length+" / "+Nodes.Count+"    CPU "+(running.Length==0?0:(int)running.Average(v=>v.Load))+"%    Credits "+Total.ToString("F4"));
    }
    void Backup(Node n){
        n.SavedRecords=new Dictionary<string,string>(n.Records);n.Snap=n.Disk+n.Extra;n.Backup=n.Data;n.HasBackup=true;n.BackupGeneration=n.Generation;n.Saved=Hour;
    }
    void ApplyDesired(string name){
        var a=desired[name].Split(' ');
        var n=Get(name);
        n.Cpu=Number(a[0],1,128);n.Ram=Number(a[1],1,512);n.Replicas=Number(a[2],1,100);
        n.Max=Math.Max(n.Max,n.Replicas);n.Min=Math.Min(n.Min,n.Replicas);n.On=a[3]=="on";
        Check(!n.Fenced||!n.On,"Former primary is fenced.");
    }
    internal string Drift(string name){
        var n=Get(name);
        var actual=n.Cpu+" "+n.Ram+" "+n.Replicas+" "+(n.On?"on":"off");
        return actual==desired[name]?"In sync":actual+" → "+desired[name];
    }
    void PlatformCommand(string op,string x,string[] a){
        Node n;string y=a.Length>2?Key(a[2]):"";
        switch(op){
            case "policy":
                Count(a,5);Check(roles.ContainsKey(x),"Create a group first.");
                Check(new[]{"start","stop","load","transfer","invoke","consume","write","ping","probe","http","snapshot","remove"}.Contains(y),"Unsupported action.");
                Check(a[3]=="all"||Nodes.ContainsKey(a[3])||dns.ContainsKey(a[3])||queues.ContainsKey(a[3]),"Unknown policy target.");
                Check(new[]{"allow","deny","inherit"}.Contains(a[4]),"Use allow, deny or inherit.");
                var key=x+"/"+y+"/"+a[3];if(a[4]=="inherit")policies.Remove(key);else policies[key]=a[4];break;
            case "secret":
                Count(a,2);int ver;secrets.TryGetValue(x,out ver);secrets[x]=ver+1;break;
            case "bind":
                Count(a,3);Get(x);Check(secrets.ContainsKey(y),"Create a secret identifier first.");bindings[x]=y;versions[x]=secrets[y];break;
            case "vpn":
                Count(a,4);Check(a[3]=="up"||a[3]=="down","Use up or down.");
                int left=Number(x,0,255),right=Number(y,0,255);Check(left!=right,"Choose distinct subnets.");
                tunnels[Pair(left.ToString(),right.ToString())]=a[3];break;
            case "standby":
                Count(a,3);Check(dns.ContainsKey(x)&&(Nodes.ContainsKey(y)||balances.ContainsKey(y)),"Select a DNS record and fallback target.");standby[x]=y;break;
            case "cdn":
                Count(a,3);Check(dns.ContainsKey(x),"Unknown record.");ttl[x]=Number(y,0,720);Purge(x);break;
            case "waf":
                Count(a,3);Check(dns.ContainsKey(x),"Unknown record.");if(y=="off")denyPath.Remove(x);else denyPath[x]=y;break;
            case "record":
                Count(a,4);n=Get(x);
                Check(n.Kind=="database"&&Healthy(n)&&!mirrors.ContainsKey(x),"Select an available primary database.");
                Check(n.Records.Count<256||n.Records.ContainsKey(y),"Maximum 256 records per database.");
                n.Records[y]=Key(a[3]);if(y=="default")n.Data=a[3];n.Generation++;Replicate();break;
            case "replicate":
                Count(a,3);n=Get(x);var copy=Get(y);
                Check(n!=copy&&n.Kind=="database"&&copy.Kind=="database"&&Healthy(n)&&Healthy(copy)&&PathOpen(n,copy),"Choose two connected healthy databases.");
                Check(!mirrors.ContainsKey(x)&&!mirrors.ContainsValue(y)&&!mirrors.ContainsKey(y)&&!copy.Fenced,"Invalid replication chain.");
                mirrors[y]=x;Sync(n,copy);break;
            case "failover":
                Count(a,6);Check(mirrors.ContainsKey(y)&&mirrors[y]==x,"Create a replica first.");
                Check(!recovery.Any(r=>r.Primary==x&&r.Completed<0)&&Get(x).Region!=Get(y).Region,"Use one standby in another region.");
                recovery.Add(new Recovery{Primary=x,Secondary=y,Delay=Number(a[3],0,720),Target=Number(a[4],0,720),MaxAge=Number(a[5],0,720)});break;
            case "backup":
                Count(a,3);Get(x);if(y=="0")snapshots.Remove(x);else snapshots[x]=Number(y,1,8760);break;
            case "bucket":
                Count(a,3);Check(!buckets.ContainsKey(x),"Bucket exists.");buckets[x]=y;break;
            case "put":case "rollback":
                Count(a,4);Check(buckets.ContainsKey(x)&&!down.Contains(buckets[x]),"Bucket unavailable.");
                string k=x+"/"+y;
                if(!objects.ContainsKey(k))objects[k]=new List<string>();
                var list=objects[k];list.Add(op=="put"?Key(a[3]):list[Number(a[3],1,list.Count)-1]);break;
            case "schedule":
                Count(a,3);n=Get(x);
                Check((n.Kind=="deployment"||n.Kind=="container")&&Nodes.Values.Any(v=>v.Pool==y&&v.Kind=="vm"),"Select a deployment or container and a VM pool.");
                n.Cluster=y;break;
            case "rollout":
                Count(a,3);n=Get(x);Check(n.Cluster!=""&&Healthy(n)&&n.Ready==n.Replicas,"Workload must be fully scheduled.");
                n.Previous=n.Image;n.Image=y;break;
            case "undo":
                Count(a,2);n=Get(x);Check(n.Previous!="","No prior image.");n.Image=n.Previous;n.Previous="";break;
            case "queue":
                Count(a,3);Check(Get(y).Kind=="function"&&!queues.ContainsKey(x),"Use a new queue and a function.");
                workers[x]=y;queues[x]=new Queue<string>();dead[x]=new Queue<string>();delivered[x]=retries[x]=0;break;
            case "send":case "consume":case "redrive":
                Count(a,op=="send"?3:2);Check(queues.ContainsKey(x),"Unknown queue.");
                var q=queues[x];
                if(op=="send")q.Enqueue(y);
                else if(op=="redrive"){Check(dead[x].Count>0,"No dead letters.");q.Enqueue(dead[x].Dequeue());}
                else{
                    Check(q.Count>0,"Empty queue.");n=Get(workers[x]);
                    if(Healthy(n)){Invoke(n);delivered[x]++;retries[x]=0;Log("Delivered "+q.Dequeue());}
                    else if(++retries[x]>=3){dead[x].Enqueue(q.Dequeue());retries[x]=0;Log("ALERT  dead letter "+x);}
                    else Log("ALERT  retry "+x);
                }break;
            case "want":
                Count(a,6);Get(x);Number(y,1,128);Number(a[3],1,512);Number(a[4],1,100);
                Check(a[5]=="on"||a[5]=="off","Use on or off.");
                desired[x]=string.Join(" ",a.Skip(2).Select(v=>v.TrimStart('0')));break;
            case "reconcile":
                Count(a,2);
                if(x=="all"){foreach(var name in desired.Keys)ApplyDesired(name);}
                else{Check(desired.ContainsKey(x),"Declare desired state first.");ApplyDesired(x);}break;
            case "alarm":Count(a,3);Get(x);limits[x]=Number(y,1,100);break;
            case "autoscale":
                Count(a,3);Get(x);rules[x]=Number(y,1,100);break;
            default:throw new InvalidDataException("Unknown command "+op);
        }
    }
}
