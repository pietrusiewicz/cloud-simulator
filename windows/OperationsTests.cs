using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    void CheckOperations(){
        OpenSim("Operations");RunSim(PlatformDemo);
        string initial=sim.Source;
        Visit("simhistory");MakeCheckpoint("Baseline");RefreshCheckpoints();
        Reject(()=>MakeCheckpoint("Baseline"));Reject(()=>MakeCheckpoint("../other"));
        experimentRegion.SelectedItem="Warsaw";trial.Text="fail Warsaw\r\ntick 3";
        PreviewExperiment(initial+"\n"+trial.Text,"Region outage");
        Expect(sim.Source==initial&&!sim.Get("east").Fenced&&commitTrial.Enabled,"dry run");
        CaptureCloud("experiment");
        CommitExperiment();Expect(sim.Get("east").Fenced,"experiment applied");
        PreviewExperiment(ReadSim(CheckpointFile("Baseline")),"Restore");
        CommitExperiment();Expect(sim.Source==initial&&!sim.Get("east").Fenced,"restore");
        PreviewExperiment(initial+"\ntick 1","stale");RunSim("tick 2");Reject(CommitExperiment);
        Visit("simhealth");inspectMode.SelectedIndex=2;inspectHost.SelectedItem="app.test";
        inspectPath.Text="private";Expect(shownChecks.Last().Result=="403","WAF trace");
        inspectPath.Text="index";string target=shownChecks.Last().Item;
        RefreshDiagnosis();Expect(shownChecks.Last().Item==target&&sim.Misses==0,"read-only HTTP trace");
        CaptureCloud("http");
        RunSim("http app.test index");Expect(sim.Events.Last().Contains(target),"routing parity");
        RefreshDiagnosis();Expect(shownChecks.Last().Item=="Cache","cache hit trace");
        RunSim("unroute 2 1\nvpn 1 2 down");
        Visit("simhealth");inspectMode.SelectedIndex=1;inspectFrom.SelectedItem="east";inspectTo.SelectedItem="west";
        Expect(findings.Items.Count==5&&proposed.Text=="vpn 1 2 up","VPN diagnosis");
        Reject(ApplyRepair);ReviewRepair();CaptureCloud("diagnostics");ApplyRepair();
        Expect(proposed.Text=="route 2 1","missing reverse route");ReviewRepair();ApplyRepair();
        Expect(sim.Trace("east","west").All(f=>f.Result=="OK"),"resolved");
        RunSim("ping east west");Expect(sim.Events.Last().Contains("OK"),"ping after repair");
        RunSim("block west\nload api 98\nsecret webkey\nbind workers-1 webkey\nsecret webkey");
        inspectMode.SelectedIndex=0;
        Expect(sim.Findings().Any(f=>f.Result=="Stale key")&&sim.Findings().Any(f=>f.Result=="High CPU"),"live issues");
        Visit("simulation");CaptureCloud("fleet");sidebarTheme.PerformClick();CaptureCloud("fleet-dark");
        Visit("simhealth");CaptureCloud("health-dark");sidebarTheme.PerformClick();
        var wide=Size;Size=MinimumSize;Visit("simulation");CaptureCloud("fleet-small");Size=wide;
        OpenExample();
        Expect(currentView=="simhealth"&&inspectFrom.Text=="east"&&inspectTo.Text=="west"&&simName=="Incident-1"&&sim.Trace("east","west").Count(e=>e.Result!="OK")==2,"isolated demo");
        OpenExample();Expect(simName=="Incident-2","new project");
        OpenSim("Operations");Expect(sim.Get("west").Open==false,"existing project preserved");
        Visit("simulation");OpenSim("Large");
        RunSim(string.Join("\n",Enumerable.Range(1,4).Select(i=>"create vm set"+i+" 250 1 1 10 Warsaw "+i+" 1 0 Test")));
        Expect(fleet.Items.Count==1000,"large inventory");
        fleetSearch.Text="10.0.4.250";Expect(fleet.Items.Count==1,"large inventory IP");
        OpenSim("GuardTest");RunSim("tick 1");File.WriteAllText(SimFile(simName),"tick 3");
        Reject(()=>RunSim("tick 2"));Expect(ReadSim(SimFile(simName))=="tick 3","external save preserved");
        OpenSim("Development");Expect(!File.Exists(CheckpointFile("Baseline")),"project checkpoint isolation");
        Console.WriteLine("OK inventory, checkpoint restore, stale preview and network repairs");
    }
}
