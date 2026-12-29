using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    readonly string[] practiceTitles={"Team network","Subnet connectivity","Data backup","Missing route"};
    readonly string[] practiceGoals={
        "Create a VCN with a public and a private subnet. Assign a different instance to each subnet. To change an assignment, select the VM in Virtual networks and detach it.",
        "Start two instances in different subnets of the same VCN. Add routes in both directions. Allow outbound and inbound ICMP, then ping one instance from the other.",
        "Attach a volume to a stopped VM. Take a snapshot of the volume and upload a file to a bucket in the same compartment.",
        "Start a ping between two running instances in different subnets. Delete one route between them and click “Record incident”. Check the topology, restore the route and ping again."
    };
    readonly string[] practiceTips={
        "A virtual cloud network (VCN) links machines in a private address space. A subnet groups some of those addresses. Public subnets here do not provide real internet access.",
        "Ping sends an ICMP request and waits for a reply. Routes tell packets where to go. Firewall rules decide whether they may pass. Check both directions.",
        "A volume acts like an extra disk. A snapshot captures it at one point in time. A bucket stores individual files as objects, independently of the VM.",
        "A missing route can break a connection even when both machines are running. Compare the path in the visualizer before and after the repair. A ping reply confirms the return path works."
    };
    readonly Label practiceText=new Label{Width=600,Height=176,BackColor=Redwood.Surface,Padding=new Padding(12)};
    readonly Label practiceResult=new Label{Width=595,Height=65,ForeColor=Redwood.Link};
    Button verifyPractice;
    void BuildPractice(){
        var page=Page("practice","Infrastructure exercises");
        Note(page,"Four tasks worth 100 XP each. Check your work in Career. Resource changes are visible in both modes.");
        page.Controls.Add(practiceText);page.Controls.Add(practiceLesson);
        var actions=new FlowLayoutPanel{AutoSize=true};page.Controls.Add(actions);
        verifyPractice=Add(actions,"Check task",CheckPractice,true);
        Add(actions,"Topology",()=>Navigate("map"));
        Add(actions,"Virtual networks",()=>Navigate("networks"));
        page.Controls.Add(practiceResult);
        refreshCloud["practice"]=()=>{practiceResult.Text="";ShowPractice();};
    }
    void ShowPractice(){
        int step=cloud.Practice;
        bool done=step>=practiceTitles.Length;
        practiceLesson.Text=done?"":practiceTips[step];practiceLesson.Visible=!done;
        verifyPractice.Visible=!done;
        verifyPractice.Text=step==3&&cloud.IncidentFrom==""?"Record incident":"Check task";
        practiceText.Text=done?"All exercises complete. You earned 400 XP.":
            (step+1)+" / 4    •    "+practiceTitles[step]+"\r\n\r\n"+practiceGoals[step]+
            (step==3&&cloud.IncidentFrom!=""?"\r\nRoute to repair: "+cloud.Label(cloud.IncidentFrom)+" → "+cloud.Label(cloud.IncidentTo):"");
    }
    bool ActivePair(Resource a,Resource b){
        var m=FindVm(a.Target);var n=FindVm(b.Target);
        return m!=null&&n!=null&&m.Running&&n.Running&&m.Lan!=null&&n.Lan!=null;
    }
    bool PingSeen(Resource a,Resource b){
        return ActivePair(a,b)&&cloud.Block(a,b,"ICMP")==null&&
            FindVm(a.Target).Lan.PingPeer==b.Target&&FindVm(b.Target).Lan.PingPeer==a.Target;
    }
    void CheckPractice(){
        if(sandbox||!modeChosen||cloud.Practice>=4)return;
        var pairs=(from a in cloud.Of("nic") from b in cloud.Of("nic")
            where a.Parent!=b.Parent&&cloud.Get(a.Parent).Parent==cloud.Get(b.Parent).Parent
            select new{a,b}).ToList();
        bool passed=false;
        switch(cloud.Practice){
            case 0:
                passed=pairs.Any(p=>cloud.Get(p.a.Parent).Public&&!cloud.Get(p.b.Parent).Public);
                break;
            case 1:
                passed=pairs.Any(p=>PingSeen(p.a,p.b));break;
            case 2:
                passed=cloud.Of("volume").Any(d=>d.Target!=""&&FindVm(d.Target)!=null&&System.IO.File.Exists(Infrastructure.Data(d))&&
                    cloud.Of("snapshot").Any(s=>s.Target==d.Id&&System.IO.File.Exists(Infrastructure.Data(s)))&&
                    cloud.Of("bucket").Any(b=>b.Parent==d.Parent&&System.IO.Directory.Exists(Infrastructure.Data(b))&&System.IO.Directory.EnumerateFiles(Infrastructure.Data(b)).Any()));
                break;
            case 3:
                if(cloud.IncidentFrom==""){
                    var broken=pairs.FirstOrDefault(p=>ActivePair(p.a,p.b)&&
                        cloud.Of("route").Any(r=>r.Parent==p.b.Parent&&r.Target==p.a.Parent)&&
                        !cloud.Of("route").Any(r=>r.Parent==p.a.Parent&&r.Target==p.b.Parent));
                    if(broken==null){practiceResult.Text="Start two instances with a route in only one direction between their subnets.";return;}
                    Change(()=>{cloud.IncidentFrom=broken.a.Parent;cloud.IncidentTo=broken.b.Parent;});
                    ShowPractice();practiceResult.Text="Incident recorded. Restore the route and ping again.";return;
                }
                passed=pairs.Any(p=>p.a.Parent==cloud.IncidentFrom&&p.b.Parent==cloud.IncidentTo&&(PingSeen(p.a,p.b)||PingSeen(p.b,p.a)));
                break;
        }
        if(!passed){practiceResult.Text="Requirements not met yet. Check resource assignments and status on the map.";return;}
        Change(()=>{cloud.Practice++;cloud.IncidentFrom=cloud.IncidentTo="";});
        practiceResult.Text="Task complete    •    +100 XP";RenderCareer();ShowPractice();
    }
}
