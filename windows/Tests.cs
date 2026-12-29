using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
static class Tests {
    static void Check(bool ok){if(!ok)throw new Exception("Failed check");}
    static void Wait(Func<bool> ok){
        for(int i=0;i<400;i++){if(ok())return;Thread.Sleep(100);}
        throw new TimeoutException();
    }
    public static void Run(){
        Check(Manager.Newer("2.2.1")&&!Manager.Newer("2.2.0")&&!Manager.Newer("0.1.0")&&!Manager.Newer("0.0.9")&&!Manager.Newer("bad"));
        Machine a=new Machine{Name="Test VM",Mode="TCG",Cpu=1,Ram=256,Disk=1,Iso="/tmp/test.iso"};
        Machine b=new Machine{Name="VM-02",Mode="Auto",Cpu=1,Ram=256,Disk=1,Iso=a.Iso};
        a.Create();b.Create();a.Ram=384;a.Save();a=Machine.Load(a.Dir);
        Check(a.Ram==384&&a.Dir!=b.Dir);
        try{
            Check(a.State=="Stopped");a.Start();b.Start();
            Wait(()=>a.Ready&&b.Ready);Check(a.State=="Running"&&a.Previous=="Starting");
            Wait(()=>File.ReadAllText(Path.Combine(a.Dir,"boot.log")).Contains("OK")&&File.ReadAllText(Path.Combine(b.Dir,"boot.log")).Contains("OK"));
            Manager.CheckKeys(a); Wait(()=>File.ReadAllText(Path.Combine(a.Dir,"boot.log")).Contains("OKx"));
            a.Send("system_reset"); Wait(()=>a.State=="Running"&&a.Previous=="Restarting");
            a.Send("system_powerdown");Check(a.State=="Stopping"||!a.Running);Thread.Sleep(400);
            if(a.Running)a.Send("quit");
            Wait(()=>!a.Running); Check(b.Running&&a.State=="Stopped");
            b.Send("quit");Wait(()=>!b.Running);
            a.Archive();try{a.Start();}catch(Exception){Check(a.State=="Failed");}Check(!Directory.Exists(a.Dir)&&File.Exists(Path.Combine(b.Dir,"disk.qcow2")));
            using(var form=new Manager(true)){form.Shown+=async(s,e)=>{try{form.CheckNavigation();form.CheckInfra();form.ShowGalleryTest();}catch(Exception failure){Console.Error.WriteLine(failure);Environment.Exit(1);}await System.Threading.Tasks.Task.Delay(1100);form.Refresh();using(var bmp=new System.Drawing.Bitmap(form.Width,form.Height)){using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(form.Location,System.Drawing.Point.Empty,bmp.Size);bmp.Save("/out/gallery.png");}form.Close();}; Application.Run(form);}
            Console.WriteLine("OK: version checks, settings, two ISO boots, QMP, archive, UI");
        }finally{foreach(var m in new[]{a,b}){Console.WriteLine(m.Error);if(m.Running)m.P.Kill();}}
    }
}

partial class Manager {
    internal static void CheckKeys(Machine vm){using(var view=new ScreenView(vm)){view.Key("x",true,true);view.Key("x",false,true);}}
    internal void ShowGalleryTest(){Navigate("gallery"); if(SelectedImage==null)throw new Exception("No selection");}
    void Visit(string id){
        hamburger.PerformClick();
        if(!drawer.Visible||!Offered(id))throw new Exception("Unavailable "+id);
        ((Button)categories.Controls[groups[BaseView(id)]]).PerformClick();
        ((Button)services.Controls.Find(id,true)[0]).PerformClick();
        if(drawer.Visible||currentView!=BaseView(id))throw new Exception("Open "+id);
    }
    internal void CheckNavigation(){
        if(!enterLab.Visible||!enterCareer.Visible||sidebar.Visible)throw new Exception("Missing mode choice");
        enterLab.PerformClick();
        CheckSimulation();
        if(!Offered("storage")||careerHeader.Visible||Offered("jobs")||Offered("career"))throw new Exception("Lab gated");
        Visit("archive");
        if(!archived.Visible||archived.Items.Count!=1||archived.Items[0].Text!="Test VM"||openArchived.Enabled)throw new Exception("Archive list");
        archived.Items[0].Selected=true;
        if(!openArchived.Enabled)throw new Exception("Archive selection");
        Visit("storage");
        if(!pages.Controls["storage"].Visible||stage!=0)throw new Exception("Lab disks");
        var original=Size;Size=MinimumSize;
        labMode.PerformClick();
        if(!pages.Controls["storage"].Visible||labMode.BackColor!=Redwood.Accent||careerMode.Right>careerMode.Parent.ClientSize.Width)throw new Exception("Lab switch");
        careerMode.PerformClick();
        if(Offered("simulation")||!careerHeader.Visible||careerMode.BackColor!=Redwood.Accent||!labMode.Visible)throw new Exception("Career switch");
        Size=original;
        foreach(string id in new[]{"career","archive","places","networks","routes","firewall","volumes","snapshots","buckets","monitor","map","home","gallery","vms","gallery","vms","guide","vms","updates","alerts"}){
            Visit(id);
            if(!pages.Controls[id].Visible)throw new Exception("Navigation: "+id);
            foreach(Control other in pages.Controls)if(other.Visible && other.Name!=id)throw new Exception("Overlapping pages");
        }
        ApplyVersion("2.2.0");
        if(badge.Visible||mark.Visible)throw new Exception("Unexpected badge");
        ApplyVersion("2.2.1");
        if(!badge.Visible||!mark.Visible)throw new Exception("Missing badge");
        mark.PerformClick();
        ApplyVersion("2.2.1");
        if(badge.Visible||mark.Visible||File.ReadAllText(seenFile)!="2.2.1")throw new Exception("Read state");
        Visit("updates");
        if(!download.Visible)throw new Exception("No download link");
        ApplyVersion("2.2.2");
        if(!badge.Visible)throw new Exception("Missing new alert");
        ApplyVersion("2.2.0");
        if(download.Visible)throw new Exception("Stale download");
        Visit("vms");
        Console.WriteLine("OK: navigation, badge, read state, later version, current version");
    }
}
