using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    const string PlatformDemo=@"create vm workers 2 2 4 20 Warsaw 1 1 0 Linux
create deployment api 1 1 2 5 Warsaw 1 10 0 api-v1
create database east 1 2 4 20 Warsaw 1 11 0 Postgres
create database west 1 2 4 20 Paris 2 11 0 Postgres
create function process 1 1 1 0 London 2 15 0 Worker
route 1 2
route 2 1
vpn 1 2 up
dns db.test east
write east v1
replicate east west
failover east west 2 3 1
schedule api workers
scale api 2 6
lb public workers
dns app.test public
cdn app.test 4
waf app.test private
queue tasks process
bucket files Paris
put files notes one
group ops operator
user alex ops
budget 100
tick 12";
    static SimProject Scenario(string extra){return SimProject.Parse(PlatformDemo+"\n"+extra);}
    void CheckPlatform(){
        var p=Scenario("policy ops stop east deny\nas alex\nstop workers-1");
        Expect(!p.Active(p.Get("workers-1")),"operator");
        Reject(()=>Scenario("policy ops stop east deny\nas alex\nstop east"));
        Reject(()=>Scenario("as alex\npolicy ops stop east allow"));
        p=Scenario("secret svc\nbind east svc\nsecret svc\nprobe east");
        Expect(p.State(p.Get("east"))=="Stale key"&&p.Events.Last().Contains("unreachable"),"secret rotation");
        p=Scenario("vpn 1 2 down\nping east west");
        Expect(p.Events.Last().Contains("no path"),"vpn");
        p=Scenario("http app.test home\nhttp app.test home\nhttp app.test private\ntick 4\nhttp app.test home");
        Expect(p.Hits==1&&p.Misses==2&&p.Denied==1,"cache and firewall");
        p=Scenario("standby app.test west\nstop workers-1\nstop workers-2\nprobe app.test");
        Expect(p.Events.Last().Contains("west OK"),"standby");
        p=Scenario("put files notes two\nrollback files notes 1\nbackup east 4\ntick 5");
        Expect(p.Rows("Data").Any(r=>r[2].Contains("v3  one"))&&p.Get("east").Saved==16,"storage versions");
        Reject(()=>Scenario("write west invalid"));
        p=Scenario("record east tier gold\nsnapshot east\nrecord east tier silver\nrestore east Warsaw");
        Expect(p.Get("west").Records["tier"]=="gold","snapshot replicated");
        p=Scenario("secret service\nbind api service\nsecret service\nbind api service");
        Expect(p.State(p.Get("api"))=="Running","refresh binding");
        p=Scenario("policy ops stop all deny"+"\npolicy ops stop workers-1 allow\nas alex\nstop workers-1");
        Expect(!p.Get("workers-1").On,"specific grant");
        Reject(()=>Scenario("policy ops stop all deny\nas alex\nstop workers-1"));
        p=Scenario("fail Warsaw\ntick 1\nrecover Warsaw\ntick 3");
        Expect(!p.Get("east").Fenced,"transient outage");
        p=Scenario("fail Warsaw\nfail Paris\ntick 6\nrecover Paris");
        Expect(p.Get("east").Fenced&&p.Events.Any(e=>e.Contains("objective missed")),"delayed promotion");
        p=Scenario("want api 1 2 3 on");
        Expect(p.Drift("api")!="In sync","detect drift");
        p=Scenario("rollout api v2\nundo api\nload api 100\nstop workers-2");
        Expect(p.Get("api").Image=="api-v1"&&p.Get("api").Ready==2&&p.Get("api").Replicas==4,"pod capacity");
        p=Scenario("send tasks first\nstop process\nconsume tasks\nconsume tasks\nconsume tasks\nstart process\nredrive tasks\nconsume tasks");
        Expect(p.Invocations==.0002m&&p.Events.Any(e=>e.Contains("dead letter")),"queue recovery");
        p=Scenario("want api 1 2 3 on\nreconcile all\nreconcile all");
        Expect(p.Drift("api")=="In sync"&&p.Get("api").Replicas==3,"reconcile");
        p=Scenario("alarm api 40\nautoscale api 30\nload api 50\ntick 24");
        Expect(p.Events.Any(e=>e.Contains("high CPU"))&&p.Samples.Count==2&&p.Get("api").Replicas==4,"metrics");
        Expect(p.Extras==.0161m*36,"shared costs");
        p=Scenario("vpn 1 2 down\nwrite east v2\ntick 4\nfail Warsaw\ntick 1");
        Expect(p.Get("west").Data=="v1"&&!p.Get("east").Fenced,"replication lag");
        p=SimProject.Parse(p.Source+"\ntick 4\nrecover Warsaw\nprobe db.test");
        Expect(p.Get("east").Fenced&&p.Events.Last().Contains("west OK")&&p.Events.Any(e=>e.Contains("objective missed")&&e.Contains("lost writes 1")),"timed failover");
        Reject(()=>SimProject.Parse(p.Source+"\nstart east"));
        Expect(Scenario("").Compare(Scenario("remove api")).Contains("removed 1"),"compare");
        OpenSim("ServiceTests");RunSim(PlatformDemo);
        Visit("simtools");
        foreach(string area in toolsByArea.Keys){
            areaChoice.SelectedItem=area;
            for(int i=0;i<toolChoice.Items.Count;i++)toolChoice.SelectedIndex=i;
            Expect(servicesTable.Items.Count>0||area=="Automation","render "+area);
        }
        areaChoice.SelectedItem="Network";toolChoice.SelectedItem="HTTP request";
        var source=sim.Source;args[0].Text="app.test";ServiceAction(false);
        Expect(sim.Source==source&&toolMessage.Text.Contains("HTTP 200"),"preview "+toolMessage.Text+" "+toolChoice.Text);
        ServiceAction(true);Expect(sim.Misses==1&&args[0].Text=="app.test","apply HTTP");
        CaptureCloud("services");
        areaChoice.SelectedItem="Recovery";toolChoice.SelectedItem="Region outage";
        args[0].Text="Warsaw";ServiceAction(true);RunSim("tick 3");RefreshPlatform();
        Expect(sim.Get("east").Fenced,"GUI recovery");CaptureCloud("recovery");
        OpenSim("Development");Visit("simulation");
        var large=SimProject.Parse(string.Join("\n",Enumerable.Range(1,4).Select(i=>"create vm fleet"+i+" 250 1 1 10 Warsaw "+i+" 1 0 Test"))+"\ntick 730");
        Expect(large.Nodes.Count==1000&&large.Total==9490m,"1000 instance budget");
        Reject(()=>SimProject.Parse(large.Source+"\ncreate vm extra 1 1 1 1 Warsaw 10 5 0 Test"));
        Console.WriteLine("OK platform 0.9 through 1.5 scenarios and forms");
    }
}
