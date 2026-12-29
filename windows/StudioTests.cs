using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
partial class Manager {
    const string Shop=@"create vm web 2 2 4 40 Warsaw 1 10 0 Linux
create database sales 1 2 8 80 Paris 2 10 0 PostgreSQL
route 1 2
route 2 1
depends web-1 sales
depends web-2 sales
lb store web
dns shop.test store
waf shop.test admin
snapshot sales
budget 150
tick 12";
    void CheckDesigner(){
        OpenSim("Shop");RunSim(Shop);Visit("simdesign");FitCanvas();
        SendTraffic();Expect(sim.Events.Last().Contains("web-1"),"first backend");
        DesignRun("stop web-1");SendTraffic();Expect(sim.Events.Last().Contains("web-2"),"balancer");
        CaptureCloud("designer");
        var wide=Size;Size=MinimumSize;FitCanvas();CaptureCloud("designer-small");
        Size=wide;FitCanvas();sidebarTheme.PerformClick();CaptureCloud("designer-dark");sidebarTheme.PerformClick();
        foreach(var ext in new[]{"svg","png","pdf"})diagram.Export("/out/shop."+ext);
        DesignRun("stop sales");SendTraffic();Expect(sim.Events.Last().Contains("503"),"dependency cascade");
        Reject(()=>RunSim("depends sales web-1"));
        DesignRun("position sales 520 340");Expect(diagram.Hit(new Point(530,350)).Id=="sales","move");
        DesignRun("layout auto");Expect(sim.Positions.Count==0,"reset layout");
        DesignRun("start sales");DesignRun("unroute 1 2");SendTraffic();Expect(sim.Events.Last().Contains("503"),"broken link");
        DesignRun(sim.Wire("web-2","sales"));SendTraffic();Expect(sim.Events.Last().Contains("web-2"),"repaired");
        Visit("simtemplates");CaptureCloud("templates");
        Expect(SimProject.Parse(SaaS).Get("api").Ready==3,"SaaS scheduling");
        Expect(SimProject.Parse(Office+"\nvpn 1 2 down").Benchmark("work.test",10,1).Offline==10,"office dependency");
        Visit("simcompare");Expect(sim.ReferenceUsd==48&&sim.Unpriced==1,"monthly bundles");
        Visit("simterminal");string old=sim.Source;ShellRun("preview fail Warsaw");
        Expect(sim.Source==old,"terminal preview");ShellRun("run start web-1");ShellRun("list");CaptureCloud("terminal");
        Visit("simstress");stressRegion.SelectedItem="Warsaw";Stress();CaptureCloud("load");
        Expect(lastLoad[0].Ok==5400&&lastLoad[1].Offline==5400&&lastLoad[2].Ok==5400,"load phases");
        Expect(sim.Benchmark("shop.test",2000,2).Busy>0,"overload queue");
        Expect(sim.Get("web-1").On,"isolated trial");
        OpenSim("Office",Office);OpenSim("Shop");
        Visit("simcompare");priceOther.SelectedItem="Office";ShowPrices();
        Expect(prices.Items.Count==6&&priceInfo.Text.Contains("difference"),"price comparison");CaptureCloud("costs");
        OpenSim("Development");Visit("simulation");
        Console.WriteLine("OK designer, routing, dependency failure, layout and exports");
    }
}
