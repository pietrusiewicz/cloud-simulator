using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;

sealed partial class SimProject {
    internal class LoadResult {
        internal int Sent,Ok,Busy,Offline,Hits;
        internal double P50,P95;
        internal string Report;
        internal readonly Dictionary<string,int> Served=new Dictionary<string,int>();
    }
    internal LoadResult Benchmark(string host,int rate,int seconds){
        Check(rate>=1&&rate<=2000&&seconds>=1&&seconds<=120,"Use 1–2,000 requests/s for 1–120 seconds.");
        Check(IsHost(host),"Choose an existing DNS record.");
        Require("http",host);
        string dest=dns[host];
        if(!CanServe(dest)&&standby.ContainsKey(host))dest=standby[host];
        string pool,rule;int end,cursor,cacheHours;
        var ready=balances.TryGetValue(dest,out pool)?ReadyPool(pool):Nodes.ContainsKey(dest)&&AvailableService(Get(dest))?new[]{Get(dest)}:new Node[0];
        cursors.TryGetValue(dest,out cursor);
        bool blocked=denyPath.TryGetValue(host,out rule)&&rule=="index";
        bool cached=expires.TryGetValue(host+"/index",out end)&&end>Hour;
        bool caching=ttl.TryGetValue(host,out cacheHours)&&cacheHours>0;
        var latencies=new List<double>();
        var next=new Dictionary<string,double>();
        var r=new LoadResult{Sent=rate*seconds};
        for(int i=0;i<r.Sent;i++){
            if(blocked){r.Offline++;continue;}
            if(cached){r.Hits++;latencies.Add(3);continue;}
            if(ready.Length==0){r.Offline++;continue;}
            var n=ready[(cursor+i)%ready.Length];
            if(n.Kind=="function")Require("invoke",n.Name);
            // Deterministic service queue with 250 ms maximum waiting time.
            double now=i*1000d/rate,free;
            next.TryGetValue(n.Name,out free);
            double wait=Math.Max(0,free-now);
            if(wait>250){r.Busy++;continue;}
            double duration=1000d/(50*n.Cpu*Math.Max(1,n.Ready)*Math.Max(.05,1-n.Load/100d));
            next[n.Name]=now+wait+duration;
            latencies.Add(wait+duration+8+(Needs.ContainsKey(n.Name)?12:0));
            int count;r.Served.TryGetValue(n.Name,out count);r.Served[n.Name]=count+1;
            if(caching)cached=true;
        }
        latencies.Sort();r.Ok=latencies.Count;
        if(r.Ok>0){r.P50=latencies[(int)Math.Ceiling(r.Ok*.5)-1];r.P95=latencies[(int)Math.Ceiling(r.Ok*.95)-1];}
        r.Report=host+"/index    •    "+r.Sent+" requests    •    "+(100d*r.Ok/r.Sent).ToString("F2")+"% served\r\n"+
            "OK "+r.Ok+"    /    Overload "+r.Busy+"    /    Unavailable or denied "+r.Offline+"    /    Cache hits "+r.Hits+
            "\r\n"+(r.Ok==0?"No successful responses":"p50 "+r.P50.ToString("F1")+" ms    •    p95 "+r.P95.ToString("F1")+" ms")+
            "\r\n"+string.Join("    ",r.Served.Select(k=>k.Key+"   "+k.Value));
        return r;
    }
}

partial class Manager {
    const string SaaS=@"create vm workers 3 4 8 40 Warsaw 1 1 0 Linux
create deployment api 1 1 2 10 Warsaw 1 15 0 SaaS
schedule api workers
scale api 3 10
create database tenant 1 2 4 60 Frankfurt 2 1 0 PostgreSQL
create database replica 1 2 4 60 Paris 3 1 0 PostgreSQL
route 1 2
route 2 1
route 2 3
route 3 2
replicate tenant replica
failover tenant replica 1 2 1
depends api tenant
dns api.test api
backup tenant 24
tick 24";
    const string Office=@"create vm office 2 2 4 40 Warsaw 1 10 0 Linux
create vm files 1 2 8 120 London 2 2 0 Linux
route 1 2
route 2 1
vpn 1 2 up
depends office-1 files
depends office-2 files
lb remote office
dns work.test remote
group support operator
user alex support
budget 100
tick 8";
    void BuildTemplates(){
        var page=Page("simtemplates","Architecture templates");
        Note(page,"Each template opens a new project with its own bill and clock. The current project stays on disk.");
        Action<string,string,string,string> card=(title,name,details,source)=>{
            var panel=new FlowLayoutPanel{Width=610,Height=130,BackColor=Redwood.Surface,Padding=new Padding(10),WrapContents=false};
            panel.Paint+=CardEdge;page.Controls.Add(panel);
            var col=new FlowLayoutPanel{Width=414,Height=109,FlowDirection=FlowDirection.TopDown,WrapContents=false};
            panel.Controls.Add(col);
            col.Controls.Add(new Label{Text=title,Font=menuTitle,AutoSize=true});
            col.Controls.Add(new Label{Text=details,Width=400,Height=50,ForeColor=Redwood.Muted});
            col.Controls.Add(new Label{Text=SimProject.Parse(source).Rate.ToString("F4")+" credits/h",AutoSize=true,ForeColor=Redwood.Link});
            Add(panel,"Create project",()=>{
                int i=1;while(File.Exists(SimFile(name+"-"+i)))i++;
                string id=name+"-"+i;OpenSim(id,source);if(simName==id)Navigate("simdesign");
            },true);
        };
        card("Online store","Shop","Two web servers behind a balancer, a WAF rule and a shared database. Try stopping one server.",Shop);
        card("Multi-tenant SaaS","SaaS","Three workers, a scheduled API, database replication and a cross-region recovery policy.",SaaS);
        card("Branch office","Office","Remote file server and two client machines. Disable the VPN and inspect the service path.",Office);
        card("Regional failover","Failover","Two regions, database replication, queue, function and a cache. Compare recovery objectives.",PlatformDemo);
    }
    readonly ComboBox stressHost=SimChoice(166),stressRegion=SimChoice(150);
    readonly NumericUpDown requests=new NumericUpDown{Width=108,Minimum=1,Maximum=2000,Value=180};
    readonly NumericUpDown duration=new NumericUpDown{Width=94,Minimum=1,Maximum=120,Value=30};
    readonly TextBox stressReport=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Width=620,Height=270};
    readonly Panel stressBars=new Panel{Width=620,Height=85,BackColor=Redwood.Surface};
    SimProject.LoadResult[] lastLoad=new SimProject.LoadResult[0];
    string loadLabel;
    void Stress(){
        if(stressHost.SelectedIndex<0||stressRegion.SelectedIndex<0)throw new Exception("Create a DNS record and choose a region.");
        string regionName=stressRegion.Text;
        var failure=SimProject.Parse(sim.Source+"\nfail "+regionName);
        var recovered=SimProject.Parse(failure.Source+"\nrecover "+regionName);
        lastLoad=new[]{sim,failure,recovered}.Select(m=>m.Benchmark(stressHost.Text,(int)requests.Value,(int)duration.Value)).ToArray();
        loadLabel=simName+"    /    "+regionName+"    /    "+requests.Value+" req/s for "+duration.Value+" s";
        stressReport.Text=loadLabel+"\r\n\r\n"+string.Join("\r\n\r\n",lastLoad.Select((r,i)=>new[]{"Baseline","Outage","Region restored"}[i]+"    "+r.Report));
        stressBars.Invalidate();
    }
    void BuildStress(){
        var page=Page("simstress","Load and resilience");
        Note(page,"Select DNS host, failure region, requests per second and duration in seconds. Runs on isolated copies, without sending packets or changing the bill.");
        var line=SimLine(page);
        int i=0;
        foreach(Control c in new Control[]{stressHost,stressRegion,requests,duration}){
            c.AccessibleName=new[]{"DNS host","Failure region","Requests per second","Seconds"}[i++];
            hints.SetToolTip(c,c.AccessibleName);line.Controls.Add(c);
        }
        EventHandler changed=(s,e)=>{stressReport.Clear();lastLoad=new SimProject.LoadResult[0];stressBars.Invalidate();};
        stressHost.SelectedIndexChanged+=changed;stressRegion.SelectedIndexChanged+=changed;
        requests.ValueChanged+=changed;duration.ValueChanged+=changed;
        var buttons=SimLine(page);Add(buttons,"Run comparison",Stress,true);
        Add(buttons,"Save report",()=>{
            if(lastLoad.Length==0)throw new Exception("Run comparison first.");
            using(var f=new SaveFileDialog{FileName=simName+"-load.txt",Filter="Text|*.txt"})
                if(f.ShowDialog(this)==DialogResult.OK)File.WriteAllText(f.FileName,stressReport.Text);
        });
        page.Controls.Add(stressBars);page.Controls.Add(stressReport);
        stressBars.Paint+=(s,e)=>{
            for(int j=0;j<lastLoad.Length;j++){
                var r=lastLoad[j];int y=9+24*j;
                TextRenderer.DrawText(e.Graphics,new[]{"Baseline","Outage","Restored"}[j],menuFont,new Point(9,y),Redwood.Ink);
                using(var bad=new SolidBrush(Redwood.Red))e.Graphics.FillRectangle(bad,105,y+4,420,10);
                using(var good=new SolidBrush(Redwood.Green))e.Graphics.FillRectangle(good,105,y+4,420*r.Ok/r.Sent,10);
                TextRenderer.DrawText(e.Graphics,(r.Ok*100d/r.Sent).ToString("F1")+"%",menuFont,new Point(536,y),Redwood.Ink);
            }
        };
        Note(page,"Model only. Each ready vCPU serves 50 requests/s before CPU load. Requests waiting over 250 ms are dropped. Tests use /index with the simulated clock held fixed.");
    }
    readonly ComboBox hybridNode=SimChoice(195),hybridGuest=SimChoice(200);
    readonly Label hybridInfo=Lesson();
    readonly Dictionary<string,string> guestLinks=new Dictionary<string,string>();
    string linkProject;
    bool syncing;
    void BindGuest(){
        if(hybridGuest.SelectedIndex<0||hybridNode.SelectedIndex<0)throw new Exception("Choose a simulated VM and a local VM.");
        guestLinks[hybridNode.Text]=((ChoiceItem)hybridGuest.SelectedItem).Id;
        SyncLocalGuests();
    }
    void SyncLocalGuests(){
        if(syncing||!sandbox||simName!=linkProject||guestLinks.Count==0)return;
        syncing=true;
        try{
            var output=new List<string>();var edits=new List<string>();
            foreach(var pair in guestLinks.ToArray()){
                SimProject.Node n;
                if(!sim.Nodes.TryGetValue(pair.Key,out n)||n.Kind!="vm"){guestLinks.Remove(pair.Key);continue;}
                var vm=FindVm(pair.Value);bool up=vm!=null&&vm.Running&&vm.Ready&&vm.State=="Running";
                output.Add(pair.Key+"   ←   "+(vm==null?"Missing guest":vm.Name+"   /   "+vm.State));
                if(up!=n.On)edits.Add((up?"start ":"stop ")+pair.Key);
            }
            if(edits.Count!=0){
                RunSim(string.Join("\n",edits));
                if(currentView=="simdesign")LoadCanvas(false);
                if(currentView=="simhealth")RefreshDiagnosis();
                if(currentView=="simtools")RefreshPlatform();
                if(currentView=="simhistory")InvalidateTrial();
                if(currentView=="simcompare")ShowPrices();
                if(currentView=="simstress"){stressReport.Clear();lastLoad=new SimProject.LoadResult[0];stressBars.Invalidate();}
            }
            hybridInfo.Text=string.Join("\r\n",output);
        }catch(Exception e){guestLinks.Clear();hybridInfo.Text="Links paused. "+e.Message;}
        finally{syncing=false;}
    }
    void RefreshHybrid(){
        FillNames(hybridNode,sim.Nodes.Values.Where(n=>n.Kind=="vm").Select(n=>n.Name),0);
        hybridGuest.Items.Clear();
        foreach(var m in Vms)hybridGuest.Items.Add(Pick(Infrastructure.Key(m),m.Name+" / "+m.State));
        if(hybridGuest.Items.Count>0)hybridGuest.SelectedIndex=0;
        if(guestLinks.Count==0)hybridInfo.Text="No active links.";
        SyncLocalGuests();
    }
    void BuildHybrid(){
        var page=Page("simhybrid","Local VM links");
        Note(page,"Select a simulated VM and a local guest. Link mirrors the guest's power state into this simulation and records changes in its plan. A stopped guest takes its simulated backend offline.");
        var row=SimLine(page);row.Controls.Add(hybridNode);row.Controls.Add(hybridGuest);
        Add(row,"Link",()=>{linkProject=simName;BindGuest();},true);
        Add(row,"Unlink",()=>{guestLinks.Remove(hybridNode.Text);RefreshHybrid();});
        page.Controls.Add(hybridInfo);
        Note(page,"Session only. Switching projects clears links. Lab writes only simulation state. Start or stop the actual machine under Instances. No guest traffic or credentials are forwarded. Power state does not guarantee application health.");
        Add(page,"Instances",()=>Navigate("vms"));
        Add(page,"Designer",()=>Navigate("simdesign"));
    }
}
