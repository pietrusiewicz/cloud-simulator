using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// A project is a bounded, replayable text file. No external commands or network requests.
sealed partial class SimProject {
    internal class Node {
        public string Name,Kind,Region,Subnet,Pool,Ip,PublicIp="",Data="",Image="";
        public Dictionary<string,string> Records=new Dictionary<string,string>(),SavedRecords=new Dictionary<string,string>();
        public int Ready=1,Generation,BackupGeneration,Saved,Synced;
        public bool Fenced;
        public string Cluster="",Placement="",Previous="";
        public int Cpu,Ram,Disk,Extra,Snap,Load,Max=1,Min=1,Replicas=1;
        public string Backup=""; public bool HasBackup,On=true,Open=true;
        public decimal Compute {get{return Kind=="function"||Cluster!=""?0:Replicas*(Cpu*.01m+Ram*.002m);}}
        public decimal Storage {get{return (Disk+Extra)*.0001m+Snap*.00005m;}}
    }
    internal readonly Dictionary<string,Node> Nodes=new Dictionary<string,Node>();
    readonly Dictionary<string,string> dns=new Dictionary<string,string>(),members=new Dictionary<string,string>(),roles=new Dictionary<string,string>();
    readonly Dictionary<string,string> balances=new Dictionary<string,string>();
    readonly HashSet<string> down=new HashSet<string>();
    internal readonly List<string> Events=new List<string>();
    internal readonly List<decimal> Trend=new List<decimal>();
    internal string Actor="owner",Source="";
    internal int Hour,Requests;
    readonly Dictionary<string,int> cursors=new Dictionary<string,int>();
    readonly HashSet<string> routes=new HashSet<string>();
    internal decimal Compute,Storage,Traffic,Budget,Invocations;
    internal decimal Total {get{return Compute+Storage+Traffic+Invocations+Extras;}}
    internal bool Active(Node n){return n.On&&!down.Contains(n.Region);}
    internal decimal Rate {get{return ExtraRate+Nodes.Values.Sum(n=>n.Storage+(Active(n)?n.Compute:0));}}
    internal string State(Node n){return n.Fenced?"Fenced":!n.On?"Stopped":!Active(n)?"Outage":!n.Open?"Blocked":n.Ready==0?"Pending":!Healthy(n)?"Stale key":n.Ready<n.Replicas?"Partial":"Running";}
    internal string Role {get{return Actor=="owner"?"admin":roles[members[Actor]];}}
    internal void Log(string s){Events.Add("h"+Hour+"  "+Actor+"  "+s);}
    static void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
    static int Number(string s,int min,int max){
        int n;Check(int.TryParse(s,out n)&&n>=min&&n<=max,"Expected "+min+" to "+max+".");return n;
    }
    static string Key(string s){
        Check(Regex.IsMatch(s,@"^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,47}$"),"Use a short name without spaces.");return s;
    }
    internal Node Get(string name){Node n;Check(Nodes.TryGetValue(name,out n),"Unknown resource "+name);return n;}
    static void Count(string[] a,int n){Check(a.Length==n,"Check arguments for "+a[0]+".");}
    internal static SimProject Parse(string source){
        Check(source.Length<=256000&&System.Text.Encoding.UTF8.GetByteCount(source)<=256000,"Project exceeds 256 KB of text.");
        var p=new SimProject();int line=0;
        foreach(var raw in source.Split('\n')){
            Check(++line<=3000,"Too many lines.");
            var s=raw.Trim();if(s==""||s.StartsWith("#"))continue;
            try{
                decimal previous=p.Total;
                p.Execute(s);
                if(p.Budget>0&&p.Total>=p.Budget&&(previous<p.Budget||s.StartsWith("budget ")))p.Log("ALERT  project budget reached");
                string op=s.Split(' ','\t')[0];
                if(new[]{"create","start","stop","remove","schedule","fail","recover","restore","load","scale","reconcile"}.Contains(op))p.Schedule();
                p.Failover();
            }
            catch(Exception e){throw new InvalidDataException("Line "+line+" — "+e.Message);}
        }
        p.Source=source.TrimEnd();return p;
    }
    string Resolve(string host){
        string dest;if(!dns.TryGetValue(host,out dest))dest=host;
        string pool;
        if(standby.ContainsKey(host)&&!CanServe(dest))dest=standby[host];
        if(!balances.TryGetValue(dest,out pool))return dest;
        var ready=ReadyPool(pool);
        if(ready.Length==0)return "";
        int at;cursors.TryGetValue(dest,out at);cursors[dest]=at+1;
        return ready[at%ready.Length].Name;
    }
    void Execute(string s){
        var a=s.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        Check(a.Length>=2,"Missing arguments.");string op=a[0],x=op=="position"&&a[1].StartsWith("queue:",StringComparison.Ordinal)?"queue:"+Key(a[1].Substring(6)):Key(a[1]);
        if(op=="as"){Count(a,2);Check(x=="owner"||members.ContainsKey(x),"Unknown user.");Actor=x;Log("selected");return;}
        Require(op,x);
        if(op=="http"){Count(a,3);Http(x,a[2]);return;}
        if(op=="ping"){
            Count(a,3);var src=Get(x);var dst=Get(a[2]);
            bool path=PathOpen(src,dst);
            Log((Healthy(src)&&Healthy(dst)&&path?"OK  ":"ALERT  no path  ")+s);return;
        }
        if(op=="probe"){
            Count(a,2);var name=Resolve(x);Node dest;Requests++;
            if(!Nodes.TryGetValue(name,out dest))dest=Nodes.Values.FirstOrDefault(v=>v.PublicIp==x);
            if(dest==null||!AvailableService(dest)){Log("ALERT  "+x+" unreachable");return;}
            if(dest.Kind=="function")Invoke(dest);
            Log(x+" → "+dest.Name+" OK"+(dest.Kind=="function"?" • invoked":""));return;
        }

        Node n;
        switch(op){
            case "depends":Count(a,3);Dependency(x,a[2]);break;
            case "detach":Count(a,2);Check(Needs.Remove(x),"Select a resource with a dependency.");break;
            case "layout":Count(a,2);Check(x=="auto","Use layout auto.");Positions.Clear();break;
            case "position":
                Count(a,4);Check(Nodes.ContainsKey(x)||IsHost(x)||IsBalancer(x)||x.StartsWith("queue:")&&queues.ContainsKey(x.Substring(6)),"Unknown tile.");
                Positions[x]=new Point(Number(a[2],0,60000),Number(a[3],0,150000));break;
            case "route":case "unroute":
                Count(a,3);string edge=Number(x,0,255)+">"+Number(a[2],0,255);
                if(op=="route")routes.Add(edge);else routes.Remove(edge);break;
            case "group":
                Count(a,3);Check(new[]{"admin","operator","viewer"}.Contains(a[2]),"Invalid role.");roles[x]=a[2];break;
            case "user":
                Count(a,3);Check(x!="owner"&&roles.ContainsKey(a[2]),"Choose a group and a non-reserved user.");members[x]=a[2];break;
            case "create":
                Count(a,12);
                Check(new[]{"vm","database","container","deployment","function"}.Contains(x),"Unknown kind.");
                string pool=Key(a[2]);Check(!Nodes.Values.Any(v=>v.Pool==pool),"Use a new pool name.");int count=Number(a[3],1,500);
                Check(Nodes.Count+count<=1000,"Maximum 1000 resources per project.");
                int subnet=Number(a[8],0,255),first=Number(a[9],1,254);
                Check(first+count<=255,"Address range exceeds /24.");
                for(int i=0;i<count;i++){
                    string id=count==1?pool:pool+"-"+(i+1);
                    string ip="10.0."+subnet+"."+(first+i);
                    Check(!Nodes.ContainsKey(id)&&!dns.ContainsKey(id)&&!balances.ContainsKey(id),"Name already used: "+id);
                    Check(!Nodes.Values.Any(v=>v.Ip==ip),"Address already used: "+ip);
                    Nodes.Add(id,new Node{Name=id,Pool=pool,Kind=x,Cpu=Number(a[4],1,128),Ram=Number(a[5],1,512),
                        Disk=Number(a[6],0,4096),Region=Key(a[7]),Subnet=subnet.ToString(),Ip=ip,Extra=Number(a[10],0,4096),Image=Key(a[11])});
                }break;
            case "start":case "stop":Count(a,2);Check(!Get(x).Fenced||op=="stop","Former primary is fenced.");Get(x).On=op=="start";break;
            case "allow":case "block":Count(a,2);Get(x).Open=op=="allow";break;
            case "public":
                Count(a,3);string ip4="192.0.2."+Number(a[2],1,254);
                Check(!Nodes.Values.Any(v=>v.PublicIp==ip4),"Public IP in use.");Get(x).PublicIp=ip4;break;
            case "lb":case "dns":
                Count(a,3);Check(!Nodes.ContainsKey(x),"Name already used.");
                if(op=="lb"){Check(!dns.ContainsKey(x)&&Nodes.Values.Any(v=>v.Pool==a[2]),"Choose an existing pool.");balances[x]=a[2];}
                else{Check(!balances.ContainsKey(x)&&(Nodes.ContainsKey(a[2])||balances.ContainsKey(a[2])),"Choose a resource or balancer.");dns[x]=a[2];}break;
            case "scale":
                Count(a,4);n=Get(x);n.Min=Number(a[2],1,100);n.Max=Number(a[3],n.Min,100);n.Replicas=Math.Min(n.Max,Math.Max(n.Min,n.Replicas));break;
            case "load":
                Count(a,3);n=Get(x);Check(Active(n),"Start the resource first.");n.Load=Number(a[2],0,100);
                int limit=limits.ContainsKey(x)?limits[x]:80,target=rules.ContainsKey(x)?rules[x]:60;
                if(n.Load>=limit)Log("ALERT  high CPU on "+x);
                n.Replicas=Math.Max(n.Min,Math.Min(n.Max,(n.Replicas*n.Load+target-1)/target));break;
            case "write":
                Count(a,3);n=Get(x);Check(Healthy(n)&&n.Kind=="database","Select a running database.");Check(!mirrors.ContainsKey(x),"Replica is read-only.");n.Data=Key(a[2]);n.Records["default"]=n.Data;n.Generation++;Replicate();break;
            case "snapshot":
                Count(a,2);n=Get(x);Check(Active(n),"Resource unavailable.");Backup(n);break;
            case "restore":
                Count(a,3);n=Get(x);Check(n.HasBackup&&!n.Fenced&&!mirrors.ContainsKey(x),"Select an unfenced primary with a snapshot.");n.Generation=n.BackupGeneration;n.Region=Key(a[2]);n.Data=n.Backup;n.Records=new Dictionary<string,string>(n.SavedRecords);n.On=true;Replicate();break;
            case "fail":case "recover":
                Count(a,2);Check(Nodes.Values.Any(v=>v.Region==x)||down.Contains(x),"Unknown region.");
                if(op=="fail"){down.Add(x);Log("ALERT  region down "+x);}else down.Remove(x);break;
            case "remove":
                Count(a,2);Get(x);
                Check(!mirrors.ContainsKey(x)&&!mirrors.ContainsValue(x)&&!workers.ContainsValue(x),"Resource has dependants.");
                snapshots.Remove(x);desired.Remove(x);rules.Remove(x);bindings.Remove(x);versions.Remove(x);limits.Remove(x);
                Needs.Remove(x);Positions.Remove(x);Nodes.Remove(x);break;
            case "budget":Count(a,2);Budget=Number(x,0,100000000);break;
            case "transfer":Count(a,3);Check(Healthy(Get(x)),"Transfer unavailable.");decimal amount=Number(a[2],1,100000)*.02m;Traffic+=amount;Charge(x,amount);break;
            case "tick":
                Count(a,2);int hours=Number(x,1,8760);
                AdvanceTime(hours);break;
            default:PlatformCommand(op,x,a);break;
        }
        Log(s);
    }
}

partial class Manager {
    const string Demo=@"create vm web 3 2 4 20 Warsaw 1 10 5 Linux
create database db 1 2 8 40 Paris 2 10 0 PostgreSQL
create deployment api 1 2 4 8 Warsaw 1 20 0 Kubernetes
create container cache 1 1 2 4 Warsaw 1 21 0 Redis
create function resize 1 1 1 0 Paris 2 12 0 Worker
public web-1 10
lb frontend web
dns app.test frontend
probe app.test
route 1 2
route 2 1
ping web-1 db
scale api 1 4
load api 95
write db first
snapshot db
transfer web-1 10
budget 100
tick 24
group ops operator
user alex ops";
    static readonly string simRoot=Path.Combine(Path.GetDirectoryName(Machine.Root),"Simulations");
    SimProject sim=new SimProject();
    string simName="Development";
    readonly ComboBox projects=new ComboBox{Width=175,DropDownStyle=ComboBoxStyle.DropDown};
    readonly ListView fleet=new ListView{View=View.Details,FullRowSelect=true,Width=630,Height=223,MultiSelect=true,HideSelection=false};
    readonly TextBox plan=new TextBox{MaxLength=260000,Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Both,WordWrap=false,Width=625,Height=245};
    readonly TextBox simLog=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Width=625,Height=180};
    readonly TextBox operation=new TextBox{Width=260};
    readonly Label simTotals=Lesson(),billText=Lesson(),planTitle=Lesson(),simAdvice=Lesson();
    readonly Panel graph=new Panel{Width=620,Height=92,BackColor=Redwood.Surface};
    bool dirty;
    static FlowLayoutPanel SimLine(Control parent){
        var line=new FlowLayoutPanel{AutoSize=true,MaximumSize=new Size(635,0),Margin=Padding.Empty};
        parent.Controls.Add(line);return line;
    }
    static string SimFile(string name){
        if(!Regex.IsMatch(name,@"^[A-Za-z0-9][A-Za-z0-9_-]{0,39}$"))throw new Exception("Use letters, digits, underscores or dashes for project names.");
        return Path.Combine(simRoot,"project-"+name+".lab");
    }
    static string ReadSim(string path){
        if(new FileInfo(path).Length>256000)throw new Exception("Project too large.");
        return File.ReadAllText(path);
    }
    const string IncidentDemo=PlatformDemo+"\nunroute 2 1\nvpn 1 2 down\nload api 92\nping east west";
    bool simLoaded;
    void OpenExample(){
        int suffix=1;
        string name;
        do{name="Incident-"+suffix++;}while(File.Exists(SimFile(name)));
        OpenSim(name,IncidentDemo);
        if(simName==name){
            Navigate("simhealth");inspectMode.SelectedIndex=1;
            inspectFrom.SelectedItem="east";inspectTo.SelectedItem="west";
        }
    }
    void OpenSim(string name,string seed=null){
        string path=SimFile(name);
        bool exists=File.Exists(path);
        if(seed!=null&&exists)throw new IOException("Project already exists.");
        var next=SimProject.Parse(exists?ReadSim(path):seed??"");
        if(dirty&&!Confirm("Discard the edited plan and switch projects?")){projects.Text=simName;return;}
        if(!exists){
            Directory.CreateDirectory(simRoot);
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(file))writer.Write(next.Source);
        }
        if(simName!=name){guestLinks.Clear();trial.Clear();operation.Clear();checkpointName.Clear();ClearFleetFilters();fleet.SelectedItems.Clear();}
        sim=next;simName=name;projects.Text=name;simLoaded=true;RefreshSim();
    }
    void SaveSim(string source){
        var next=SimProject.Parse(source);
        StoreParsed(next);
    }
    void StoreParsed(SimProject next){
        Directory.CreateDirectory(simRoot);
        string path=SimFile(simName),tmp=path+".tmp";
        using(var gate=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            if(!File.Exists(path)||ReadSim(path).TrimEnd()!=sim.Source)
                throw new Exception("Project changed elsewhere. Reopen it before applying this change.");
            File.WriteAllText(tmp,next.Source);
            File.Replace(tmp,path,path+".bak");
        }
        sim=next;projects.Text=simName;RefreshSim();
    }
    void RunSim(string command){
        if(dirty)throw new Exception("Apply or discard the edited project plan first.");
        SaveSim(sim.Source+"\r\n"+command);
    }
    void SelectedSim(string verb){
        if(fleet.SelectedItems.Count==0)throw new Exception("Select one or more resources.");
        var ids=fleet.SelectedItems.Cast<ListViewItem>().Select(row=>row.Text).ToArray();
        if(verb=="remove"&&!Confirm("Remove "+ids.Length+" simulated resources and their snapshots?"))return;
        RunSim(string.Join("\r\n",ids.Select(id=>verb+" "+id)));
    }
    void RefreshSim(){
        var all=sim.Nodes.Values;
        simTotals.Text=simName+"   /   "+sim.Actor+" ("+sim.Role+")   /   Hour "+sim.Hour+
            "    •    "+all.Where(n=>sim.Active(n)&&n.Cluster==""&&n.Kind!="function").Sum(n=>n.Cpu*n.Replicas)+" vCPU    •    "+
            all.Where(n=>sim.Active(n)&&n.Cluster==""&&n.Kind!="function").Sum(n=>n.Ram*n.Replicas)+" GiB RAM    •    "+all.Sum(n=>n.Disk+n.Extra)+" GiB disk";
        simAdvice.Text=sim.Budget>0&&sim.Total>=sim.Budget?"Budget reached. Resources remain available.":"Simulation only. Use Instances for local Linux VMs.";
        simAdvice.ForeColor=sim.Budget>0&&sim.Total>=sim.Budget?Redwood.Red:Redwood.Muted;
        FleetSummary();
        fleet.Invalidate(true);
        billText.Text=simName+"    /    "+sim.Hour+" hours    /    "+sim.Total.ToString("F4")+" credits used\r\n"+
            "Compute "+sim.Compute.ToString("F4")+"    •    Storage "+sim.Storage.ToString("F4")+"    •    Transfer "+sim.Traffic.ToString("F4")+"    •    Calls "+sim.Invocations.ToString("F4")+"    •    Services "+sim.Extras.ToString("F4")+"\r\n"+
            "Next 730 hours at current rates   "+(730*sim.Rate).ToString("F2")+" credits, excluding new transfers.\r\n"+
            "Project budget   "+(sim.Budget==0?"Off":sim.Budget.ToString())+(sim.Budget>0&&sim.Total>=sim.Budget?"    •    ALERT":"");
        simLog.Lines=sim.Events.AsEnumerable().Reverse().Take(200).ToArray();
        graph.Invalidate();
        planTitle.Text=simName+"    /    Edit the full history. Apply replays it from hour zero.";
        plan.Text=sim.Source.Replace("\r","").Replace("\n","\r\n");dirty=false;
    }
    void BuildSimulation(){
        var page=Page("simulation","Simulation");
        var line=SimLine(page);
        projects.AccessibleName="Project";projects.Text=simName;line.Controls.Add(projects);
        projects.DropDown+=(s,e)=>{
            string previousName=projects.Text;
            projects.Items.Clear();projects.Items.AddRange(new[]{"Development","Testing","Production"});
            if(Directory.Exists(simRoot))foreach(var path in Directory.GetFiles(simRoot,"project-*.lab")){
                var name=Path.GetFileNameWithoutExtension(path).Substring(8);
                if(!projects.Items.Contains(name))projects.Items.Add(name);
            }
            projects.Text=previousName;
        };
        Add(line,"Open / new",()=>OpenSim(projects.Text.Trim()));
        Add(line,"+ Simulate",()=>Navigate("simcreate"),true);
        var demoButton=Add(line,"Incident demo",OpenExample);
        hints.SetToolTip(demoButton,"Create a separate project and trace the broken connection.");
        Add(line,"Guided demo",()=>Navigate("simguided"));
        Add(line,"NOC / Monitoring Lab",()=>Navigate("simmonitor"));

        BuildFleet(page);
        var clock=SimLine(page);
        Add(clock,"+1 hour",()=>RunSim("tick 1"));Add(clock,"+1 day",()=>RunSim("tick 24"));
        Add(clock,"+730 hours",()=>RunSim("tick 730"));Add(clock,"Billing and events",()=>Navigate("simbill"));
        page.Controls.Add(simAdvice);
        var cmd=SimLine(page);cmd.Controls.Add(operation);operation.AccessibleName="Simulation command";
        var execute=Add(cmd,"Run",()=>{RunSim(operation.Text);operation.Clear();},true);
        operation.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;execute.PerformClick();}};
        Add(cmd,"Commands",()=>Navigate("simplan"));
        Note(page,"Try budget 100 or fail Warsaw. Open Billing and events for results.");
        var bill=Page("simbill","Billing and events");
        bill.Controls.Add(billText);bill.Controls.Add(graph);
        graph.Paint+=(s,e)=>{
            var values=sim.Trend.AsEnumerable().Reverse().Take(48).Reverse().ToArray();
            float max=(float)Math.Max(.0001m,values.LastOrDefault());
            using(var brush=new SolidBrush(Redwood.Accent))
                for(int i=0;i<values.Length;i++){
                    int h=(int)(80*(float)values[i]/max);
                    e.Graphics.FillRectangle(brush,10+i*12,85-h,9,h);
                }
        };
        Note(bill,"Accumulated credits at the last 48 clock advances. Fictional hourly rates per replica: 0.01/vCPU and 0.002/GiB RAM. Disk: 0.0001/GiB even when stopped. Snapshot: 0.00005/GiB. Manual transfer: 0.02/GiB. Functions: 0.0002 per invocation instead of hourly compute.");
        bill.Controls.Add(simLog);Add(bill,"Back to simulation",()=>Navigate("simulation"));
        var editor=Page("simplan","Project plan");editor.Controls.Add(planTitle);editor.Controls.Add(plan);
        plan.TextChanged+=(s,e)=>dirty=plan.Text.Replace("\r","").TrimEnd()!=sim.Source.Replace("\r","").TrimEnd();
        var tools=SimLine(editor);
        Add(tools,"Preview",()=>MessageBox.Show(this,sim.Compare(SimProject.Parse(plan.Text)),"Plan changes"));
        Add(tools,"Apply",()=>{
            if(sim.Source!=""&&!Confirm(sim.Compare(SimProject.Parse(plan.Text))+"\r\n\r\nReplace the active simulation?"))return;
            SaveSim(plan.Text);Navigate("simulation");
        },true);
        Add(tools,"Discard",RefreshSim);
        Add(tools,"Example",()=>{if(!dirty||Confirm("Replace draft with example?"))plan.Text=Demo.Replace("\r","").Replace("\n","\r\n");});
        Add(tools,"Import",()=>{
            using(var f=new OpenFileDialog{Filter="Simulation plan|*.lab;*.txt"}){
                if(f.ShowDialog(this)==DialogResult.OK&&(!dirty||Confirm("Replace draft?")))plan.Text=ReadSim(f.FileName).Replace("\r","").Replace("\n","\r\n");
            }
        });
        Add(tools,"Export",()=>{
            using(var f=new SaveFileDialog{Filter="Simulation plan|*.lab",FileName=simName+".lab"}){
                if(f.ShowDialog(this)==DialogResult.OK){
                    if(Path.GetFullPath(f.FileName).StartsWith(Path.GetFullPath(simRoot)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                        throw new Exception("Export outside the active Simulations folder.");
                    SimProject.Parse(plan.Text);File.WriteAllText(f.FileName,plan.Text);
                }
            }
        });
        Add(tools,"Clear",()=>{if(Confirm("Clear all simulated resources and history in "+simName+"?"))SaveSim("");});
        var scenarios=SimLine(editor);
        Add(scenarios,"Regional failover example",()=>{if(!dirty||Confirm("Replace draft?"))plan.Text=PlatformDemo.Replace("\r","").Replace("\n","\r\n");});
        Add(scenarios,"Previous save",()=>{
            var path=SimFile(simName)+".bak";
            if(!File.Exists(path))throw new Exception("No previous save for this project.");
            if(!dirty||Confirm("Replace draft?"))plan.Text=ReadSim(path).Replace("\r","").Replace("\n","\r\n");
        });
        Note(editor,@"Try Example, then Apply. Each command runs locally in order. Names are case sensitive.
create kind pool count cpu ram disk region subnet firstIP extraDisk image
Kinds: vm, database, container, deployment, function. Sizes in GiB.
start NAME / stop NAME / snapshot NAME / restore NAME REGION / remove NAME
route SUBNET SUBNET / unroute SUBNET SUBNET / ping FROM TO (needs routes both ways)
public NAME lastOctet / lb NAME POOL / dns HOST TARGET / probe HOST
block NAME / allow NAME / fail REGION / recover REGION / write DATABASE VALUE
scale NAME min max / load NAME percent / tick HOURS / transfer NAME GiB / budget CREDITS
group TEAM viewer|operator|admin / user NAME TEAM / as NAME / as owner
Roles model permissions only. Project files are editable by the local user.");
        BuildGuidedDemo();BuildMonitoringLab();BuildSimWizard();BuildPlatform();BuildDiagnosis();BuildCheckpoints();BuildDesigner();BuildTemplates();BuildTerminal();BuildPrices();BuildStress();BuildHybrid();

        foreach(string key in new[]{"simulation","simcreate","simplan","simbill","simtools","simhealth","simhistory","simdesign","simtemplates","simterminal","simcompare","simhybrid","simstress"})refreshCloud[key]=()=>{
            try{
                if(!simLoaded)OpenSim(simName);
                if(currentView=="simterminal")RefreshTerminal();
                if(currentView=="simcompare")RefreshPrices();
                if(currentView=="simhybrid")RefreshHybrid();
                if(currentView=="simstress"){
                    FillNames(stressHost,sim.Hosts,0);
                    FillNames(stressRegion,sim.Nodes.Values.Select(n=>n.Region).Distinct(),0);
                    lastLoad=new SimProject.LoadResult[0];stressBars.Invalidate();stressReport.Clear();
                }
                if(currentView=="simdesign")LoadCanvas(true);
                if(currentView=="simtools")RefreshPlatform();
                if(currentView=="simhealth")RefreshDiagnosis();
                if(currentView=="simhistory")RefreshCheckpoints();
                if(currentView=="simulation")FilterFleet();
            }catch(Exception e){simAdvice.Text=e.Message;planTitle.Text=e.Message;MessageBox.Show(this,e.Message,"Simulation");}
        };
    }
    void BuildSimWizard(){
        var page=Page("simcreate","Simulate resources");
        Note(page,"Create a pool without booting guests. For a real guest use Run machines → Instances.");
        var fields=new List<Control>();
        Action<string,Control> field=(title,c)=>{
            var r=SimLine(page);
            r.Controls.Add(new Label{Text=title,Width=205,Height=27,TextAlign=ContentAlignment.MiddleLeft});
            c.Width=205;c.AccessibleName=title;r.Controls.Add(c);fields.Add(c);
        };
        Func<int,int,int,NumericUpDown> num=(v,min,max)=>new NumericUpDown{Minimum=min,Maximum=max,Value=v};
        Func<string[],ComboBox> choose=items=>{
            var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};box.Items.AddRange(items);box.SelectedIndex=0;return box;
        };
        var shape=choose(new[]{"Small","Standard","Large","Custom"});
        field("Shape",shape);
        field("Service",choose(new[]{"vm","database","container","deployment","function"}));
        field("Pool name",new TextBox{Text="web"});
        field("Count",num(1,1,254));
        var cpu=num(1,1,128);var ram=num(2,1,512);var disk=num(20,0,4096);
        field("vCPU",cpu);field("RAM (GiB)",ram);field("Boot disk (GiB)",disk);
        field("Region",choose(Infrastructure.Regions));field("Subnet 10.0.x.0/24",num(1,0,255));
        field("First IP (last octet)",num(10,1,254));field("Extra disk (GiB)",num(0,0,4096));
        field("Image label",new TextBox{Text="Linux"});
        var estimate=Lesson();page.Controls.Add(estimate);
        Func<string> command=()=>"create "+string.Join(" ",fields.Skip(1).Select(c=>c.Text.Trim()));
        Action preview=()=>{
            try{
                var cost=SimProject.Parse(command()).Rate;
                estimate.Text=cost.ToString("F4")+" credits/hour     •     "+(cost*730).ToString("F2")+" credits per 730 hours";
            }catch(Exception e){estimate.Text=e.Message;}
        };
        bool preset=false;
        shape.SelectedIndexChanged+=(s,e)=>{
            int i=shape.SelectedIndex;if(i<0||i>2)return;
            preset=true;cpu.Value=1<<i;ram.Value=2<<i;disk.Value=20<<i;preset=false;preview();
        };
        foreach(var c in fields.Skip(1))c.TextChanged+=(s,e)=>preview();
        foreach(var c in new[]{cpu,ram,disk})c.ValueChanged+=(s,e)=>{if(!preset)shape.SelectedIndex=3;};
        preview();
        var buttons=SimLine(page);
        Add(buttons,"Create pool",()=>{
            if(fields.Any(c=>c.Text.Trim().Any(char.IsWhiteSpace)))throw new Exception("Use single-word names.");
            RunSim(command());Navigate("simulation");
        },true);
        Add(buttons,"Cancel",()=>Navigate("simulation"));
    }
    void CheckSimulation(){
        Visit("simulation");
        CheckGuidedDemo();CheckMonitoringLab();CheckDesigner();CheckPlatform();CheckOperations();
        int before=machineRows.Count;
        RunSim(Demo);
        Expect(sim.Nodes.Count==7&&sim.Get("api").Replicas==2&&sim.Traffic==.2m,"demo");
        RunSim("fail Paris\nrestore db Warsaw\nprobe app.test\ntick 730");
        Expect(sim.Get("db").Data=="first"&&sim.Total>100&&sim.Events.Last().Contains("ALERT"),"recovery and alert");
        CaptureCloud("simulation");
        OpenSim("Testing");
        RunSim("create vm node 100 1 2 20 Paris 2 1 0 Linux\ntick 1");
        Expect(sim.Total==1.6m&&machineRows.Count==before,"100 nodes without QEMU");
        fleetSearch.Text="node-100";
        Expect(fleet.Items.Count==1&&fleet.Items[0].Text=="node-100","fleet search");
        fleetSearch.Clear();fleetRegion.SelectedItem="Paris";Expect(fleet.Items.Count==100,"fleet region");
        RunSim("stop node-1\ntick 1");
        fleetScope.SelectedItem="Powered off";Expect(fleet.Items.Count==1,"fleet filtered state");ClearFleetFilters();
        Expect(sim.Total==3.186m,"retained disk");
        Reject(()=>RunSim("create vm dup 1 1 2 20 Paris 2 1 0 Linux"));
        OpenSim("Development");
        Expect(sim.Hour==754&&sim.Nodes.Count==7,"isolated projects");
        Reject(()=>RunSim("as alex\nremove db"));
        Expect(sim.Get("db").Data=="first","atomic rejection");
        RunSim("ping web-1 db");Expect(sim.Events.Last().Contains("OK"),"routed ping");
        RunSim("probe resize");Expect(sim.Invocations==0&&sim.Events.Last().Contains("unreachable"),"outage prevents invocation");
        RunSim("recover Paris\nrestore db Paris\nunroute 1 2\nping web-1 db");
        Expect(sim.Events.Last().Contains("no path"),"route removal");
        RunSim("probe 192.0.2.10");Expect(sim.Events.Last().Contains("web-1 OK"),"public address");
        RunSim("probe resize");Expect(sim.Invocations==.0002m,"invocation");
        RunSim("stop web-2\nprobe app.test");Expect(sim.Events.Last().Contains("web-1 OK")||sim.Events.Last().Contains("web-3 OK"),"health routing");
        Reject(()=>RunSim("as alex\nfail Paris"));
        Visit("simcreate");CaptureCloud("sim-create");Visit("simplan");Visit("simbill");CaptureCloud("billing");
        Console.WriteLine("OK simulated fleet, billing, recovery, roles and persistence");
    }
}
