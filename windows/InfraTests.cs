using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;

partial class Manager {
    static void Expect(bool ok,string what){if(!ok)throw new Exception("Cloud: "+what);}
    static void Reject(Action operation){
        try{operation();}catch(Exception){return;}
        throw new Exception("Expected rejected operation");
    }
    void CaptureCloud(string name){
        Refresh();Application.DoEvents();
        using(var bmp=new Bitmap(Width,Height)){
            using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(Location,Point.Empty,bmp.Size);
            bmp.Save("/out/"+name+".png");
        }
    }
    internal void CheckInfra(){
        labMode.PerformClick();
        var a=Vms.First();
        var b=new Machine{Name="api-01",Mode="TCG",Iso="/tmp/test.iso",Cpu=1,Ram=256,Disk=1};
        b.Create();InsertNew(b);
        string first=Infrastructure.Key(a),second=Infrastructure.Key(b);
        var c=cloud;
        var project=c.Create("project","Team");
        c.Project=project.Id;c.Region="Paris";c.Domain="AD-2";
        c.Locate(first);c.Locate(second);
        Expect(c.Place(first).Parent==project.Id&&c.Place(first).Zone=="AD-2","location");
        Reject(()=>c.Remove(project));
        var net=c.Network("Project Alpha","10.20.0.0/16");
        var web=c.Network("frontend","10.20.1.0/24",net,true);
        Expect(c.SuggestSubnet(net)=="10.20.0.0/24","next subnet");
        var db=c.Network("backend","10.20.2.0/24",net);
        Reject(()=>c.Network("overlap","10.20.1.0/25",net));
        Reject(()=>c.Network("outside","10.40.1.0/24",net));
        Reject(()=>c.Network("invalid","10.1.0.1/24"));
        var nic=c.Connect(first,web,"");
        Expect(nic.Value=="10.20.1.2","DHCP address");
        Reject(()=>c.Connect(second,web,nic.Value));Reject(()=>c.Connect(second,db,"10.20.2.1"));
        var other=c.Network("Second VCN","10.20.0.0/16");
        var isolated=c.Network("isolated","10.20.1.0/24",other);
        var i=c.Connect(second,isolated,nic.Value);
        Expect(c.Block(nic,i,"ICMP")=="VCN isolation","isolation");
        Reject(()=>c.Route(web,isolated));
        var n=c.Connect(second,db,"");
        c.Remove(isolated);c.Remove(other);
        c.Route(web,db);c.Route(db,web);
        Expect(c.Block(nic,n,"TCP/22")!=null,"default deny");
        c.Rule(web,false,"TCP",22,true);c.Rule(db,true,"TCP",22,true);
        Expect(c.Block(nic,n,"TCP/22")==null,"ssh");
        c.Rule(db,true,"TCP",22,false);Expect(c.Block(nic,n,"TCP/22")!=null,"denied");
        c.Rule(db,true,"TCP",22,true);
        c.Remove(c.Of("route").First());Expect(c.Block(nic,n,"TCP/22")!=null,"no route");
        c.Route(web,db);
        var nat=c.Create("gateway","nat-01",net.Id);
        var igw=c.Create("gateway","internet-01",net.Id);igw.Public=true;
        Reject(()=>c.Route(web,nat));c.Route(db,nat);c.Route(web,igw);
        c.Rule(db,false,"TCP",443,true);
        Expect(c.Internet(n,"TCP/443").StartsWith("NAT"),"NAT");
        Expect(c.Internet(nic,"TCP/22").StartsWith("Internet"),"IGW");
        var d=c.Disk("data",1);c.Attach(d,second);
        Reject(()=>c.Remove(d));Reject(()=>c.Locate(second));
        var path=Infrastructure.Data(d);
        var snap=c.Snapshot("data-01",path,d.Id,1);
        var clone=c.Disk("test",1,snap);
        var original=File.ReadAllBytes(path);
        File.AppendAllText(path,"test");
        Infrastructure.Copy(Infrastructure.Data(snap),path,true);
        Expect(original.SequenceEqual(File.ReadAllBytes(path))&&original.SequenceEqual(File.ReadAllBytes(Infrastructure.Data(clone))),"snapshot restore and clone");
        c.Remove(clone);File.Delete(Infrastructure.Data(clone));
        var bucket=c.Create("bucket","reports",c.Project);
        Directory.CreateDirectory(Infrastructure.Data(bucket));
        var obj=Path.Combine(Infrastructure.Data(bucket),"data.txt");
        Infrastructure.Copy("/tmp/test.iso",obj);
        Reject(()=>Infrastructure.Copy("/tmp/test.iso",obj));
        Expect(File.ReadAllBytes(obj).SequenceEqual(File.ReadAllBytes("/tmp/test.iso")),"objects");
        Store();cloud=Infrastructure.Load();
        Expect(cloud.Nic(first).Value==nic.Value&&cloud.Get(d.Id).Target==second,"persistence");
        using(var dialog=new Editor(this,"Test")){
            var selected=dialog.SelectOne("Select",Options("subnet"));
            dialog.Shown+=(s,e)=>{Expect(dialog.ClientSize.Height>80,"dialog layout");dialog.Close();};
            dialog.Run(this,()=>{});
            Expect(selected()==web.Id,"dialog selection");
        }
        b.StartIn(cloud);
        try{
            for(int t=0;t<200&&!b.Ready;t++)Thread.Sleep(60);
            Expect(b.Ready&&b.Arguments().Contains(d.Id)&&b.Arguments().Contains("127.0.0.1"),"actual boot with volume + network "+b.Error);
            OpenSim("Hybrid",Shop);Visit("simhybrid");hybridNode.SelectedItem="web-1";
            hybridGuest.SelectedIndex=Enumerable.Range(0,hybridGuest.Items.Count).First(slot=>((ChoiceItem)hybridGuest.Items[slot]).Id==second);
            linkProject=simName;BindGuest();Expect(sim.Get("web-1").On&&guestLinks.Count==1,"hybrid live");CaptureCloud("hybrid");
            var wide=Size;
            Size=MinimumSize;
            Visit("vms");
            typeFilter.SelectedIndex=2;
            Expect(list.Items.Count==1&&machineRows.Count==2&&b.Running,"state filter");
            ClearScope();
            Visit("subnets");Expect(inventories["networks"].Table.Items.Count==2,"subnets");
            hamburger.PerformClick();Expect(drawer.Visible,"drawer");
            ((Button)services.Controls.Find("star-networks",true)[0]).PerformClick();
            CaptureCloud("navigation");
            ((Button)categories.Controls[Favorites]).PerformClick();
            Expect(services.Controls.Find("networks",true).Length==1,"favorite");
            serviceSearch.Text="NAT gateways";
            Expect(services.Controls.Find("nat",true).Length==1,"service search");
            hamburger.PerformClick();Expect(!drawer.Visible,"dismiss");
            finder.Focus();finder.Text="10.20.1.2";
            Expect(matches.Visible&&matches.Items.Count==1,"search IP");
            OpenMatch();
            var inventory=inventories["networks"];
            Expect(inventory.Selected().Id==nic.Id,"network search result");
            inventory.Filter.Text="backend";
            Expect(inventory.Table.Items.Count==2,"local filter");
            finder.Focus();finder.Text="api-01";OpenMatch();
            Expect(Selected==b&&tabs.Visible,"instance search result");
            inventory.Filter.Clear();
            CaptureCloud("compact");
            Size=wide;
            finder.Focus();finder.Text="frontend";
            CaptureCloud("search");OpenMatch();
            foreach(string page in new[]{"home","places","networks","routes","firewall","monitor","volumes","snapshots","buckets","map"}){
                Visit(page);
                Expect(pages.Controls[page].Visible,page);
                if(page=="networks"||page=="map"||page=="home")CaptureCloud("cloud-"+page);
            }
            Expect(nodes.Count>=10&&stage==0&&!File.Exists(profile),"map and lab isolation");
            sidebarTheme.PerformClick();Expect(region.ForeColor.ToArgb()==Color.White.ToArgb(),"header contrast");CaptureCloud("cloud-dark");sidebarTheme.PerformClick();
        }finally{if(b.Running){b.Send("quit");b.P.WaitForExit(5000);}}
        SyncLocalGuests();Expect(!sim.Get("web-1").On,"hybrid follows shutdown");
        RunSim("http shop.test index");Expect(sim.Events.Last().Contains("web-2"),"hybrid failover");
        OpenSim("Development");Expect(guestLinks.Count==0,"isolated hybrid");
        CheckPractice();Expect(cloud.Practice==0&&!Offered("practice"),"practice paused");
        careerMode.PerformClick();Visit("practice");verifyPractice.PerformClick();verifyPractice.PerformClick();
        Expect(cloud.Practice==1&&Infrastructure.Load().Practice==1&&careerLine.Text.Contains("100 XP"),"one practice reward");
        Visit("career");
        stage=7;jobs=2;accepted=true;target=second;trainingRun=b;
        cloud.IncidentFrom=web.Id;Store();SaveCareer();
        Expect(resetCareer.Visible,"reset link");
        CaptureCloud("reset-career");
        ResetCareer(message=>false);
        Expect(jobs==2&&accepted&&cloud.Practice==1,"cancel reset");
        var count=cloud.Items.Count;
        ResetCareer(message=>true);
        var saved=Infrastructure.Load();
        Expect(saved.Practice==0&&saved.IncidentFrom==""&&saved.Items.Count==count&&saved.Get(d.Id).Target==second,"preserve resources");
        Expect(File.ReadAllLines(profile).SequenceEqual(new[]{"0","0","","0","0"})&&trainingRun==null&&target==""&&!accepted&&stage==0&&jobs==0,"reset saved");
        Expect(!Offered("jobs")&&!resetCareer.Visible&&careerLine.Text.Contains(" 0 XP"),"reset gates");
        labMode.PerformClick();
        cloud.Attach(cloud.Get(d.Id),"");Store();
        Expect(!cloud.Drives(second).Contains(d.Id),"detach");
        Console.WriteLine("OK infrastructure, actual VM boot, networking, regions, persistence, snapshots, buckets, map, zero XP");
    }
}
