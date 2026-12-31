using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Manager {
    readonly string profile=Path.Combine(Path.GetDirectoryName(Machine.Root),"career.txt");
    int stage,jobs;
    bool sandbox,accepted,isTest;
    Machine trainingRun;
    string target="",notice="";
    readonly Label rank=new Label{AutoSize=true,ForeColor=Redwood.Green};
    readonly Label mission=new Label{Width=600,Height=148,BackColor=Redwood.Surface,Padding=new Padding(12)};
    readonly Label history=new Label{Width=595,Height=115};
    readonly Label news=new Label{Width=600,Height=44,ForeColor=Redwood.Green};
    readonly Label contract=new Label{Width=590,Height=155,Padding=new Padding(12),BackColor=Redwood.Surface};
    Button labMode,careerMode,labStart,go,take,enterLab,enterCareer;
    bool modeChosen;
    readonly Panel sidebar=new Panel();
    void BuildModeSwitch(Control header){
        var pair=new Panel{Size=new Size(191,38),Margin=new Padding(1,0,0,8),AccessibleName="Mode"};
        header.Controls.Add(pair);
        labMode=Add(pair,"Lab",()=>ChooseMode(true));
        careerMode=Add(pair,"Career",()=>ChooseMode(false));
        foreach(var button in new[]{labMode,careerMode}){
            button.AutoSize=false;
            button.Padding=Padding.Empty;
        }
        labMode.SetBounds(0,0,95,38);
        careerMode.SetBounds(95,0,96,38);
        labStart=Add(header,"Lab start",()=>Navigate("simlab"));
        labStart.AutoSize=false;labStart.Size=new Size(191,36);
        labStart.Margin=new Padding(1,0,0,8);labStart.Padding=Padding.Empty;
        labStart.AccessibleName="Choose Practice or Watch";labStart.Visible=false;
    }
    void ChooseMode(bool lab){
        if(modeChosen&&lab==sandbox)return;
        if(provisioning!=null){Navigate("wizard");return;}
        trainingRun=null;
        sandbox=lab;modeChosen=true;
        Redwood.Style(labMode,lab);
        Redwood.Style(careerMode,!lab);
        labMode.AccessibleName=lab?"Lab, selected":"Lab";
        careerMode.AccessibleName=lab?"Career":"Career, selected";
        sidebar.Visible=true;labStart.Visible=lab;
        careerHeader.Height=54;currentTask.Visible=false;showTask.Text="Show task";
        RenderCareer();
        Navigate(lab?"simlab":"career");
    }
    void BuildModePicker(Bitmap logo){
        var page=Page("modes","Cloud Simulator");
        var appTitle=page.Controls[0];
        var heading=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
        heading.Controls.Add(new PictureBox{Width=64,Height=64,Image=logo,SizeMode=PictureBoxSizeMode.Zoom});
        appTitle.Margin=new Padding(12,15,0,0);heading.Controls.Add(appTitle);
        heading.AutoSize=false;heading.Size=new Size(782,90);heading.Padding=new Padding(12,9,0,0);heading.BackColor=Bar;heading.ForeColor=Color.White;heading.Paint+=Contours;
        page.Controls.Add(heading);
        Action center=()=>page.Padding=new Padding(Math.Max(20,(page.ClientSize.Width-800)/2),Math.Max(20,(page.ClientSize.Height-510)/3),10,10);
        page.Resize+=(s,e)=>center();center();
        page.Controls.Add(new Label{Text="Choose a mode",Font=new Font("Segoe UI",15),AutoSize=true,Margin=new Padding(5,4,0,20)});
        var options=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
        page.Controls.Add(options);
        Func<string,string,Action,Button> card=(title,body,action)=>{
            var panel=new FlowLayoutPanel{Width=375,Height=220,BackColor=Redwood.Surface,Padding=new Padding(15),Margin=new Padding(5,0,15,12),FlowDirection=FlowDirection.TopDown,WrapContents=false};
            panel.Paint+=CardEdge;options.Controls.Add(panel);
            panel.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI",14,FontStyle.Bold),AutoSize=true});
            panel.Controls.Add(new Label{Text=body,Width=325,Height=94,Margin=new Padding(4,10,0,0),ForeColor=Redwood.Muted});
            return Add(panel,"Open "+title,action,true);
        };
        enterLab=card("Lab","Choose Practice to build and troubleshoot, or Watch for a guided demo. Local VMs and all lab tools are available without training tasks or XP.",()=>ChooseMode(true));
        enterCareer=card("Career","Complete tasks, earn XP and unlock contracts. Progress is saved on this computer.",()=>ChooseMode(false));
        enterCareer.Text=stage>0?"Resume career":"Start career";
        Note(page,"Both modes share instances and disks. Switch modes in the left menu.");
        pickerTheme=ThemeButton(page);
        sidebar.Visible=false;
        Navigate("modes");
    }
    readonly string[] tasks={
        "Use the wizard to create a Linux instance. Choose Debian 12 or CirrOS.",
        "Click Start and wait for the instance to show Running.",
        "Open the instance console and wait for the first frame.",
        "Return to the list, wait for the guest to boot, then click Stop. Wait for Stopped.",
        "Create another instance with 2 vCPUs, 2048 MiB RAM and a 12 GiB disk. Clear Start after creation.",
        "Open Disks and ISOs and find the disk for your instance.",
        "Start the configured instance and wait for Running."
    };
    static Label Lesson(){
        return new Label{AutoSize=true,MaximumSize=new Size(595,0),Margin=new Padding(6,7,6,12),ForeColor=Redwood.Muted,UseMnemonic=false};
    }
    readonly Label careerLesson=Lesson(),wizardLesson=Lesson(),practiceLesson=Lesson();
    readonly string[] lessons={
        "An instance is a virtual computer. A Linux image is the template for its first disk. Two instances can use the same image and still keep separate files.",
        "Start powers on the virtual machine. Running means the virtual hardware is active. Linux may still be loading inside it.",
        "The console is the virtual monitor and keyboard. The first picture confirms that the display works. Click inside to type and press Esc to release the keyboard.",
        "Closing the console leaves the computer running. Stop requests a shutdown. Saved files stay on the disk, but anything left only in memory is lost.",
        "A vCPU runs instructions, RAM holds active work and the disk keeps files. This configuration costs 20 + 8 + 12 = 40 training credits. Leave it stopped to inspect its disk.",
        "The boot disk holds Linux and your files. An ISO is removable media, like a virtual DVD. Find your instance by name and check that its disk capacity is 12 GiB.",
        "Start the instance you just inspected. It boots from the existing disk. When its state changes to Running, you unlock contracts.",
        "A contract specifies the exact resources a customer needs. Match all three values, then start the new instance and open its console to earn XP."
    };
    readonly string[] wizardTips={
        "Name the instance so you can find it later. The image supplies Linux. CirrOS is small and quick to try. Debian includes more tools.",
        "Virtual CPUs run instructions. Memory (RAM) is temporary workspace. The boot disk stores files after shutdown. 1024 MiB equals 1 GiB. Watch the credit total as you change the values.",
        "Creating an instance gives it a separate disk. Start after creation also powers it on. Leave this unchecked if you need to inspect the disk before the first boot."
    };
    Machine Target(){return Vms.FirstOrDefault(m=>Path.GetFileName(m.Dir)==target);}
    int Budget {get{return stage<4?40:stage<7?50:60;}}
    static int Cost(int cpu,int ram,int disk){return cpu*10+2*((ram+511)/512)+disk;}
    int JobCpu {get{return jobs%2+1;}}
    int JobRam {get{return 1536+512*(jobs%3);}}
    int JobDisk {get{return 12+4*(jobs%4);}}
    string Brief {get{return "Contract #"+(jobs+1).ToString("000")+"   •   "+new[]{"Library","Design studio","Data lab"}[jobs%3]+
        "\r\nCreate and start a new Linux instance. Open its console.\r\n"+
        JobCpu+" vCPU     /     "+JobRam+" MiB RAM     /     "+JobDisk+" GiB disk\r\nReward  •  200 XP";}}
    void LoadCareer(){
        if(!File.Exists(profile))return;
        try{
            var data=File.ReadAllLines(profile);
            int level=int.Parse(data[0]),count=int.Parse(data[1]);
            if(level<0||level>7||count<0||count>1000000||data.Length!=5)throw new InvalidDataException();
            stage=level;jobs=count;target=data[2];sandbox=data[3]=="1";accepted=stage==7&&data[4]=="1";
        }catch(Exception){notice="Could not load your profile. Check career.txt.";sandbox=true;}
    }
    void SaveCareer(){
        try{
            var tmp=profile+".tmp";
            File.WriteAllLines(tmp,new[]{stage.ToString(),jobs.ToString(),target,sandbox?"1":"0",accepted?"1":"0"});
            if(File.Exists(profile))File.Replace(tmp,profile,profile+".bak");else File.Move(tmp,profile);
        }catch(Exception e){notice="Could not save progress. "+e.Message;}
        RenderCareer();
    }
    readonly Panel careerHeader=new Panel{Dock=DockStyle.Top,Height=54,BackColor=Redwood.Header};
    readonly Label careerLine=new Label{AutoSize=true,ForeColor=Color.White,Location=new Point(16,7)};
    readonly ProgressBar careerMeter=new ProgressBar{Maximum=7,Height=8,Left=17,Top=34,Width=420};
    readonly Label currentTask=new Label{ForeColor=Color.White,Left=16,Top=54,Height=118,Visible=false};
    Button showTask;
    void BuildCareerHeader(){
        careerHeader.Controls.AddRange(new Control[]{careerLine,careerMeter,currentTask});
        showTask=Add(careerHeader,"Show task",()=>{
            bool expand=careerHeader.Height==54;
            careerHeader.Height=expand?178:54;
            currentTask.Visible=expand;
            showTask.Text=expand?"Hide":"Show task";
        });
        Action layout=()=>{
            showTask.Location=new Point(careerHeader.Width-showTask.Width-15,6);
            careerMeter.Width=Math.Max(80,showTask.Left-37);
            currentTask.Width=Math.Max(80,careerHeader.Width-32);
        };
        careerHeader.Resize+=(s,e)=>layout();showTask.SizeChanged+=(s,e)=>layout();
        Controls.Add(careerHeader);Controls.SetChildIndex(careerHeader,1);layout();
    }
    void RenderCareer(){
        careerHeader.Visible=modeChosen&&!sandbox;
        if(modeChosen&&currentView!=null&&groups.ContainsKey(BaseView(currentView))){
            string category=groups[BaseView(currentView)];
            foreach(var pair in nav)pair.Value.Visible=groups[pair.Key]==category&&Available(pair.Key);
        }
        resetCareer.Visible=!sandbox&&cloud!=null&&(stage>0||jobs>0||cloud.Practice>0||accepted);
        if(sandbox)return;
        int points=100*stage+200*jobs+(cloud==null?0:100*cloud.Practice);
        string role=stage<4?"Trainee":stage<7?"Junior Cloud Engineer":"Cloud Engineer";
        rank.Text="Completed contracts    /    "+jobs;
         careerMeter.Value=stage;
        careerLine.Text=(sandbox?"Sandbox    /    ":"Career    /    ")+role+"    •    Level "+(stage<4?1:stage<7?2:3)+"    •    "+points+" XP    •    "+stage+" of 7 tasks";

        string title=stage<4?"01    First instance":stage<7?"02    Resources and storage":"Campaign complete";
        string current=stage<7?tasks[stage]:accepted?Brief:"Open Contracts and accept a task.";
        var vm=Target();
        if(vm==null&&stage!=0&&stage!=4&&stage!=7)
            current=stage<4?"Create a replacement instance using the wizard.":tasks[4];
        if(vm!=null&&!vm.Running&&(stage==2||stage==3))current="Start the instance again. "+current;
        if(vm!=null&&vm.Running&&trainingRun!=vm)current="Stop the instance and start it again in Career.";
        if(stage<7)current+="\r\n\r\nBudget per instance    /    "+Budget+" training credits";
        mission.Text=sandbox?"LAB\r\n\r\nAll lab tools are available. Tasks and XP are paused.":
            title+(vm==null?"":"     /     "+vm.Name)+"\r\n\r\n"+current;
        currentTask.Text=sandbox?"Lab   •   Tasks and XP are paused.":
            stage==7&&accepted?Brief:title+(vm==null?"":"   /   "+vm.Name)+"\r\n"+current.Split(new[]{"\r\n"},StringSplitOptions.None)[0];
        careerLesson.Text=lessons[stage];
        if(stage<7)currentTask.Text+="\r\n"+careerLesson.Text;
        history.Text="";
        string[] labels={"Create instance","Start VM","Open console","Stop instance","Configure resources","Check the disk","Start instance"};
        for(int i=stage<4?0:4;i<(stage<4?4:7);i++)
            history.Text+=(i<stage?"✓    ":i==stage?"→    ":"○    ")+labels[i]+"     ·     100 XP\r\n";
        news.Text=notice;history.Visible=!sandbox;

        go.Text=sandbox?"Lab":stage==7?"Contracts":"Continue task";
        contract.Text=Brief+(accepted?"\r\nAccepted"+(vm==null?"":"   /   "+vm.Name):"");
        take.Text=accepted?"Continue":"Accept contract";
    }
    void AdvanceCareer(){
        stage++;
        if(stage==4||stage==7){target="";trainingRun=null;}
        notice=stage==4?"+100 XP   •   Promotion! Chapter 2 and Disks and ISOs unlocked.":
            stage==7?"+100 XP   •   Campaign complete. Contracts unlocked.":"+100 XP   •   Task complete.";
        SaveCareer();
        if(!isTest&&(stage==4||stage==7))MessageBox.Show(this,notice,"Career");
    }
    bool Fits(Machine vm,int cpu,int ram,int disk){return vm.Cpu==cpu&&vm.Ram==ram&&vm.Disk==disk;}
    void InstanceCreated(Machine vm,bool boot){
        if(sandbox)return;
        if(Cost(vm.Cpu,vm.Ram,vm.Disk)>Budget)return;
        if(Target()==null&&((stage>0&&stage<4)||((stage==5||stage==6)&&Fits(vm,2,2048,12)))){target=Path.GetFileName(vm.Dir);SaveCareer();return;}
        if(stage==0){target=Path.GetFileName(vm.Dir);AdvanceCareer();return;}
        if(stage==4&&!boot&&Fits(vm,2,2048,12)){target=Path.GetFileName(vm.Dir);AdvanceCareer();return;}
        if(stage==7&&accepted&&Fits(vm,JobCpu,JobRam,JobDisk)){
            target=Path.GetFileName(vm.Dir);SaveCareer();return;
        }
        if(stage==4||accepted){notice="This instance does not meet the requirements. Check resources and startup settings.";RenderCareer();}
    }
    void StartTracked(Machine vm){
        if(cloud==null)throw new Exception("Check your infrastructure configuration.");
        vm.StartIn(cloud);
        if(!sandbox&&target==Path.GetFileName(vm.Dir))trainingRun=vm;
    }
    void CheckCareer(){
        if(!modeChosen||sandbox||stage==0||stage==4||stage==7)return;
        var vm=Target();
        if(vm==null||vm!=trainingRun||Cost(vm.Cpu,vm.Ram,vm.Disk)>Budget)return;
        if(stage==1&&vm.State=="Running")AdvanceCareer();
        else if(stage==3&&vm.P!=null&&vm.State=="Stopped")AdvanceCareer();
        else if(stage==6&&vm.State=="Running"&&Fits(vm,2,2048,12))AdvanceCareer();
    }
    void ConsoleSeen(Machine vm){
        if(sandbox||vm!=trainingRun||vm.State!="Running"||target!=Path.GetFileName(vm.Dir))return;
        if(stage==2&&Cost(vm.Cpu,vm.Ram,vm.Disk)<=Budget)AdvanceCareer();
        else if(stage==7&&accepted&&Fits(vm,JobCpu,JobRam,JobDisk)){
            jobs++;accepted=false;target="";notice="Contract complete   •   +200 XP";SaveCareer();
        }
    }
    void Archived(Machine vm){
        if(sandbox||target!=Path.GetFileName(vm.Dir))return;
        target="";notice="Create a replacement instance for this task.";SaveCareer();
    }
    Button resetCareer;
    void ResetCareer(Func<string,bool> confirm){
        if(!modeChosen||sandbox||cloud==null)return;
        if(provisioning!=null){news.Text="Wait for instance creation to finish before resetting.";return;}
        if(!confirm("Reset career progress? This clears all XP, tasks, exercises and contracts.\r\n\r\nYour instances, disks, networks and files will stay in place. This cannot be undone in the app."))return;
        var clean=cloud.SnapshotModel();
        clean.Practice=0;
        clean.IncidentFrom=clean.IncidentTo="";
        var tmp=profile+".reset";
        try{
            File.WriteAllLines(tmp,new[]{"0","0","","0","0"});
            clean.Commit();
            try{
                if(File.Exists(profile))File.Replace(tmp,profile,profile+".bak");
                else File.Move(tmp,profile);
            }catch{cloud.Commit();throw;}
        }catch(Exception e){
            news.Text="Could not reset career. "+e.Message;
            return;
        }
        cloud.Practice=0;
        cloud.IncidentFrom=cloud.IncidentTo="";
        stage=jobs=0;target="";accepted=false;trainingRun=null;
        enterCareer.Text="Start career";
        notice="Career reset. Your resources are unchanged.";
        RenderCareer();
        ((ScrollableControl)pages.Controls["career"]).AutoScrollPosition=Point.Empty;
    }
    void ContinueCareer(){
        if(sandbox){Navigate("vms");return;}
        if(stage==7){Navigate("jobs");return;}
        if(stage==0||stage==4||Target()==null){OpenWizard();return;}
        if(stage==5){Navigate("storage");return;}
        Navigate("vms");
        foreach(ListViewItem item in list.Items)if(item.Tag==Target()){item.Selected=true;item.EnsureVisible();break;}
    }
    void BuildCareer(bool test){
        isTest=test;
        LoadCareer();BuildCareerHeader();
        var page=Page("career","My career");
        page.Controls.Add(rank);page.Controls.Add(mission);page.Controls.Add(careerLesson);
        var buttons=new FlowLayoutPanel{AutoSize=true};page.Controls.Add(buttons);
        go=Add(buttons,"Continue",ContinueCareer,true);

        page.Controls.Add(news);page.Controls.Add(history);
        resetCareer=MenuButton(page,"Reset career progress…",220,()=>ResetCareer(Confirm));
        resetCareer.ForeColor=Redwood.Muted;
        resetCareer.Padding=Padding.Empty;
        var board=Page("jobs","Contracts");board.Controls.Add(contract);Note(board,lessons[7]);
        take=Add(board,"Accept",()=>{
            if(stage!=7||sandbox)return;
            accepted=true;SaveCareer();
            if(Target()==null)OpenWizard();else{Navigate("vms");foreach(ListViewItem item in list.Items)if(item.Tag==Target())item.Selected=true;}
        },true);
        RenderCareer();
    }
}
