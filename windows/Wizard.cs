using System.Threading;
using System.Threading.Tasks;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    readonly ComboBox systemChoice=new ComboBox{Width=350,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly TextBox instanceName=new TextBox{Width=350,MaxLength=40};
    readonly NumericUpDown cores=new NumericUpDown{Minimum=1,Maximum=64},
        memory=new NumericUpDown{Maximum=131072,Increment=256},volume=new NumericUpDown{Maximum=2048};
    readonly CheckBox launch=new CheckBox{AutoSize=true,Text="Start after creation",Checked=true};
    readonly Label[] stages=new Label[3];
    readonly FlowLayoutPanel[] steps=new FlowLayoutPanel[3];
    readonly Label warning=new Label{AutoSize=true,MaximumSize=new Size(600,0),ForeColor=Redwood.Red};
    readonly Label description=new Label{Width=555,Height=78,ForeColor=Redwood.Muted};
    readonly Label review=new Label{Width=555,Height=136,Padding=new Padding(10),BackColor=Redwood.Surface};
    Button forward,previous,cancelWizard,createInstance;
    CancellationTokenSource provisioning;
    GuestImage busyImage;
    readonly ProgressBar creationProgress=new ProgressBar{Width=590,Height=12,Visible=false};
    int step;
    string proposedName="";
    GuestImage Choice {get{return (GuestImage)systemChoice.SelectedItem;}}
    void OpenWizard(){
        if(provisioning!=null){Navigate("wizard");return;}
        systemChoice.SelectedIndex=0;
        instanceName.Text="";Defaults();launch.Checked=true;
        Navigate("wizard");ShowStep(0);
    }
    void Defaults(){
        var img=Choice;
        if(img==null)return;
        if(instanceName.Text==""||instanceName.Text==proposedName)
            instanceName.Text=proposedName=NextName(img.Key);
        memory.Minimum=img.Ram;memory.Value=img.Ram;volume.Minimum=img.Disk;volume.Value=img.Disk;
        cores.Value=img.Key=="debian"?2:1;
        description.Text=(img.Key=="debian"?"Recommended  •  ":"")+(img.Cached?"Local image":"Download required  •  "+img.SizeLabel)+"\r\n"+img.Description;
    }
    void UpdateBudget(){
        objective.Visible=!sandbox&&(stage<7||accepted);
        int cost=Cost((int)cores.Value,(int)memory.Value,(int)volume.Value);
        objective.ForeColor=cost>Budget?Redwood.Red:Redwood.Link;
        objective.Text=cost+" / "+Budget+" credits    •    "+(stage<4?"10 per vCPU, 2 per 512 MiB RAM (rounded up), 1 per GiB":
            stage<7?"Target  2 vCPUs   /   2048 MiB   /   12 GiB   /   no startup":
            "Destination  "+JobCpu+" vCPU   /   "+JobRam+" MiB   /   "+JobDisk+" GiB");
    }
    void ShowStep(int number){
        step=number;warning.Text="";
        wizardLesson.Visible=!sandbox;
        wizardLesson.Text=wizardTips[step];
        UpdateBudget();
        for(int i=0;i<3;i++){
            steps[i].Visible=i==step;
            stages[i].BackColor=i==step?Redwood.Accent:Redwood.Surface;
            stages[i].ForeColor=i==step?Redwood.OnAccent:i<step?Redwood.Green:Redwood.Muted;
        }
        previous.Enabled=step>0;
        forward.Text=step<2?"Next  →":launch.Checked?"Create and start":"Create instance";
        if(step==2)review.Text=instanceName.Text.Trim()+"    /    "+Choice.Name+
            "\r\n\r\n"+cores.Value+" vCPU     •     "+memory.Value+" MiB RAM     •     "+volume.Value+" GiB QCOW2"+
            "\r\nIsolated network without internet access     •     Auto acceleration\r\n"+
            (Choice.Cached?"Local image":"Downloading  •  "+Choice.SizeLabel);
    }
    void Advance(){
        var vm=new Machine{Name=instanceName.Text.Trim(),Cpu=(int)cores.Value,Ram=(int)memory.Value,Disk=(int)volume.Value};
        try{vm.Validate();}catch(Exception e){warning.Text=e.Message;return;}
        if(machineRows.Any(item=>item.Text.Equals(vm.Name,StringComparison.OrdinalIgnoreCase))){
            warning.Text="Name already in use. Choose another.";return;
        }
        if(step>0&&!sandbox&&(stage<7||accepted)&&Cost(vm.Cpu,vm.Ram,vm.Disk)>Budget){
            warning.Text="Over budget. Reduce resources or switch to Lab.";return;
        }
        if(step==2&&!sandbox&&stage==4&&(launch.Checked||!Fits(vm,2,2048,12))){
            warning.Text="Set 2 vCPUs, 2048 MiB RAM and a 12 GiB disk. Clear Start after creation.";return;
        }
        if(step==2&&!sandbox&&accepted&&!Fits(vm,JobCpu,JobRam,JobDisk)){
            warning.Text="Match the resources to the contract requirements.";return;
        }
        if(step<2){ShowStep(step+1);return;}
        if(galleryDownload==Choice){warning.Text="This image is downloading. Wait for it to finish.";return;}
        Provision(vm,Choice,launch.Checked);
    }
    async void Provision(Machine vm,GuestImage img,bool boot){
        if(provisioning!=null)return;
        bool eligible=!sandbox;
        var source=provisioning=new CancellationTokenSource();
        busyImage=img;createInstance.Text="Creating instance…";
        previous.Enabled=forward.Enabled=launch.Enabled=false;
        creationProgress.Visible=true;warning.ForeColor=Redwood.Link;
        cancelWizard.Text="Cancel download";RefreshGallery();
        try{
            await FetchImage(img,source,creationProgress,warning);
            if(IsDisposed)return;
            cancelWizard.Enabled=false;warning.Text="Provisioning  •  Creating instance disk…";
            await Task.Run(()=>vm.Create(img.FileName));
            if(IsDisposed)return;
            bool here=pages.Controls["wizard"].Visible;
            InsertNew(vm);if(eligible)InstanceCreated(vm,boot);provisioning=null;
            if(here)Navigate("vms");
            try{if(boot){StartTracked(vm);if(here)OpenConsole(vm);}}
            catch(Exception err){MessageBox.Show(err.Message,"Start instance");}
            RefreshList();
        }catch(Exception ex){
            if(!IsDisposed)warning.Text=source.IsCancellationRequested?"Download canceled.":ex.Message;
        }finally{
            busyImage=null;provisioning=null;source.Dispose();
            if(!IsDisposed){
                createInstance.Text="+ Create instance";cancelWizard.Text="Cancel";warning.ForeColor=Redwood.Red;
                previous.Enabled=forward.Enabled=launch.Enabled=cancelWizard.Enabled=true;
                creationProgress.Visible=false;RefreshGallery();
            }
        }
    }
    static void FieldRow(Control parent,string label,Control input){
        var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(4,8,4,8)};
        row.Controls.Add(new Label{Text=label,Width=190,Height=28,TextAlign=ContentAlignment.MiddleLeft});
        row.Controls.Add(input);parent.Controls.Add(row);
    }
    readonly Label objective=new Label{Width=600,Height=29,ForeColor=Redwood.Link};
    void BuildWizard(){
        var page=Page("wizard","Create instance");
        var strip=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
        page.Controls.Add(strip);page.Controls.Add(objective);page.Controls.Add(wizardLesson);
        string[] titles={"1    Name and image","2    Resources","3    Review"};
        for(int i=0;i<3;i++){
            stages[i]=new Label{Text=titles[i],Width=193,Height=42,TextAlign=ContentAlignment.MiddleCenter};
            strip.Controls.Add(stages[i]);
            steps[i]=new FlowLayoutPanel{Width=607,Height=225,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(8)};
            page.Controls.Add(steps[i]);
        }
        foreach(var field in new[]{cores,memory,volume})field.ValueChanged+=(s,e)=>UpdateBudget();
        systemChoice.Items.AddRange(GuestImage.All);
        systemChoice.SelectedIndexChanged+=(s,e)=>Defaults();
        FieldRow(steps[0],"Instance name",instanceName);
        FieldRow(steps[0],"Linux image",systemChoice);
        steps[0].Controls.Add(description);
        FieldRow(steps[1],"Virtual CPUs",cores);
        FieldRow(steps[1],"Memory (MiB)",memory);
        FieldRow(steps[1],"Boot disk (GiB)",volume);
        Note(steps[1],"Minimum memory and disk size depend on the selected image.");
        steps[2].Controls.Add(review);steps[2].Controls.Add(launch);
        launch.CheckedChanged+=(s,e)=>ShowStep(step);
        page.Controls.Add(creationProgress);page.Controls.Add(warning);
        var buttons=new FlowLayoutPanel{AutoSize=true,WrapContents=false};page.Controls.Add(buttons);
        previous=Add(buttons,"←  Back",()=>ShowStep(step-1));
        forward=Add(buttons,"Next",Advance,true);
        cancelWizard=Add(buttons,"Cancel",()=>{if(provisioning!=null)provisioning.Cancel();else Navigate("vms");});
    }
}
