using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Net;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Timer=System.Windows.Forms.Timer;

partial class Manager:Form {
    const string ReleaseSite="https://pietrusiewicz.github.io/cloud-simulator/";
    static readonly Version Current=new Version("2.2.0");
    static Color Ink {get{return Redwood.Ink;}}
    readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
    readonly Label bottomStatus=new Label{AutoSize=true,Margin=new Padding(8,12,4,0)};
    readonly Label update=new Label{AutoSize=true,Margin=new Padding(8,12,4,0)};
    readonly TextBox details=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
    readonly Timer timer=new Timer{Interval=600},periodic=new Timer{Interval=21600000};
    Button link;
    bool checking;
    Machine Selected{get{return list.SelectedItems.Count==0?null:(Machine)list.SelectedItems[0].Tag;}}
    static FlowLayoutPanel Row(){return new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(4)};}
    static Button Add(Control row,string text,Action action,bool primary=false){
        var b=new Button{Text=text,AutoSize=true,Padding=new Padding(7,5,7,5),FlatStyle=FlatStyle.Flat,
          ForeColor=Ink};
        Redwood.Style(b,primary);
        b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"Cloud Simulator");}};
        row.Controls.Add(b);return b;
    }
    static bool Confirm(string msg){return MessageBox.Show(msg,"Cloud Simulator",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
    void With(Action<Machine> fn){
        if(Selected==null)throw new Exception("Select an instance from the list.");
        fn(Selected);RefreshList();
    }
    static void Stopped(Machine vm){if(vm.Running)throw new Exception("Shut down the instance before changing settings.");}
    void InsertNew(Machine vm){
        if(currentView=="vms")ClearScope();
        Insert(vm);
        if(cloud!=null)Change(()=>cloud.Locate(Infrastructure.Key(vm)));
    }
    void Insert(Machine vm){
        var item=new ListViewItem(new[]{vm.Name,"","","","","",""}){Tag=vm};
        machineRows.Add(item);list.Items.Add(item);item.Selected=true;item.Focused=true;
    }
    Button startInstance,stopInstance,restartInstance,consoleInstance,forceInstance;
    void RefreshList(){
        if(rebuildingList)return;
        SyncRows();
        foreach(ListViewItem item in machineRows){
            var vm=(Machine)item.Tag;
            item.UseItemStyleForSubItems=false;
            var state=vm.State;
            var stateColor=state=="Running"?Redwood.Green:state=="Failed"?Redwood.Red:state=="Stopped"?Redwood.Muted:Redwood.Link;
            if(item.SubItems[1].ForeColor!=stateColor)item.SubItems[1].ForeColor=stateColor;
            var cells=new[]{vm.Name,state,vm.Cpu.ToString(),vm.Ram+" MiB",vm.Disk+" GiB",vm.Mode,vm.Profile=="debian"?"Debian 12":vm.Profile=="cirros"?"CirrOS":"Custom"};
            for(int j=0;j<cells.Length;j++)if(item.SubItems[j].Text!=cells[j])item.SubItems[j].Text=cells[j];
        }
        CheckCareer();UpdateOverview();
        if(mapVisible){
            if(mapFingerprint!=MapState())RebuildMap();
            else if(focusNode!=null)DescribeNode();
        }
        var a=Selected;
        startInstance.Enabled=a!=null&&!a.Running;
        stopInstance.Enabled=restartInstance.Enabled=a!=null&&a.State=="Running";
        consoleInstance.Enabled=a!=null&&a.Running;
        forceInstance.Enabled=consoleInstance.Enabled&&a.Ready;
        string text=a==null?"Choose Create instance to launch a preconfigured VM without installing an OS.":
          a.Transition+"     •     "+(a.Profile=="cirros"?"CirrOS • login: cirros / password: gocubsgo":a.Profile=="debian"?"Debian 12 • automatic local login after setup": "ISO: "+(String.IsNullOrEmpty(a.Iso)?"detached":a.Iso))+"\r\nDisk: "+Path.Combine(a.Dir,"disk.qcow2")+"\r\n"+a.Error;
        if(details.Text!=text)details.Text=text;
    }
    string NextName(string prefix){
        int i=1;string name;
        do{name=prefix+"-"+(i++).ToString("00");}
        while(machineRows.Any(item=>item.Text.Equals(name,StringComparison.OrdinalIgnoreCase)));
        return name;
    }
    void Edit(Machine old){
        if(old!=null)Stopped(old);
        var vm=old??new Machine{Name=NextName("Linux")};
        using(var f=new Form{Text=old==null?"New VM • x86-64":"VM settings",Font=Font,ClientSize=new Size(572,416),StartPosition=FormStartPosition.CenterParent,BackColor=Redwood.Page,ForeColor=Ink,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
            var name=new TextBox{Text=vm.Name??"Linux-01",MaxLength=40};
            var cpu=new NumericUpDown{Minimum=1,Maximum=64,Value=vm.Cpu};
            var ram=new NumericUpDown{Minimum=128,Maximum=131072,Increment=256,Value=vm.Ram};
            var disk=new NumericUpDown{Minimum=1,Maximum=2048,Value=vm.Disk,Enabled=old==null};
            var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
            mode.Items.AddRange(new[]{"Auto","WHPX","TCG"});mode.SelectedItem=vm.Mode;
            var iso=new TextBox{Text=vm.Iso,ReadOnly=true};
            Control[] fields={name,cpu,ram,disk,mode,iso};
            string[] labels={"Name","vCPU","RAM (MiB)","Disk (GiB)","Acceleration","ISO image"};
            for(int i=0;i<fields.Length;i++){
                f.Controls.Add(new Label{Text=labels[i],Left=18,Top=24+i*40,Width=125});
                fields[i].SetBounds(146,20+i*40,400,29);f.Controls.Add(fields[i]);
            }
            var actions=Row();actions.Dock=DockStyle.None;actions.Location=new Point(139,249);f.Controls.Add(actions);
            Add(actions,"Select ISO",()=>{using(var dlg=new OpenFileDialog{Filter="ISO images|*.iso"})if(dlg.ShowDialog()==DialogResult.OK){iso.Text=dlg.FileName;}});
            Add(actions,"Detach",()=>{iso.Clear();});
            f.Controls.Add(new Label{Text="Auto tries WHPX first, then TCG. Detach the ISO after setup.\r\nThe VM uses BIOS and has no internet access.",Left=18,Top=306,Width=540,Height=46});
            var save=Add(f,old==null?"Create VM":"Save",()=>{
                string title=name.Text.Trim();
                if(machineRows.Any(it=>it.Tag!=old&&String.Equals(it.Text,title,StringComparison.OrdinalIgnoreCase)))throw new Exception("Name already in use.");
                if(iso.Text!=""&&!File.Exists(iso.Text))throw new Exception("ISO file missing.");
                var next=new Machine{Name=title,Cpu=(int)cpu.Value,Ram=(int)ram.Value,Disk=(int)disk.Value,Mode=mode.Text,Iso=iso.Text,Dir=vm.Dir,Profile=vm.Profile};
                if(old==null){next.Create();InsertNew(next);}
                else{next.Save();list.SelectedItems[0].Tag=next;}
                RefreshList();f.Close();
            },true);save.Location=new Point(146,352);f.AcceptButton=save;
            Redwood.Inputs(f);f.ShowDialog(this);
        }
    }
    public static bool Newer(string text){
        Version v;return Version.TryParse(text.Trim(),out v)&&v.Build>=0&&v.Revision<0&&v>Current;
    }
    async void Updates(){
        if(checking||staged!=null)return;checking=true;
        try{
            update.Text=bottomStatus.Text=checkState.Text="Checking for updates…";
            using(var client=new WebClient()){
                string value=(await client.DownloadStringTaskAsync(ReleaseSite+"windows-version.txt?t="+DateTime.UtcNow.Ticks)).Trim();
                if(IsDisposed)return;
                ApplyVersion(value);
                if(Newer(value)&&automatic.Checked)await Prepare(Version.Parse(value));
            }
        }catch(Exception){if(!IsDisposed){update.Text="Could not check for updates.";checkState.Text=bottomStatus.Text=update.Text;}}
        finally{checking=false;}
    }
    [DllImport("kernel32.dll")]static extern bool GetPhysicallyInstalledSystemMemory(out ulong kib);
    static string Host(){
        string text=Environment.ProcessorCount+" CPU";
        if(!Machine.Unix){
            ulong kib;if(GetPhysicallyInstalledSystemMemory(out kib))text+="   •   "+kib/1048576+" GiB RAM";
        }
        return text+"   •   "+new DriveInfo(Path.GetPathRoot(Machine.Root)).AvailableFreeSpace/1073741824+" GiB free";
    }
    public Manager(bool test=false){
        Directory.CreateDirectory(Machine.Root);
        Text="Cloud Simulator "+Current+"   /   Windows x64";
        Font=new Font("Segoe UI",10);MinimumSize=new Size(940,600);ClientSize=new Size(1200,760);
        StartPosition=FormStartPosition.CenterScreen;BackColor=Redwood.Page;ForeColor=Ink;
        var body=new TableLayoutPanel{MinimumSize=new Size(0,440),Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(15)};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<6;i++)body.RowStyles.Add(i==2?new RowStyle(SizeType.Percent,100):i==4?new RowStyle(SizeType.Absolute,98):new RowStyle(SizeType.AutoSize));
        LoadCloud();BuildShell(body,test);
        var top=Row();top.Padding=new Padding(4);body.Controls.Add(top,0,0);
        top.Controls.Add(new Label{Text="Instances",Font=new Font("Segoe UI",17,FontStyle.Bold),AutoSize=true,ForeColor=Ink});
        top.Controls.Add(new Label{Text=Host(),AutoSize=true,Margin=new Padding(22,10,0,0)});

        var tools=Row();body.Controls.Add(tools,0,1);
        createInstance=Add(tools,"+ Create instance",OpenWizard,true);
        Add(tools,"Custom ISO",()=>Edit(null));
        Add(tools,"Settings",()=>With(vm=>Edit(vm)));
        Add(tools,"Remove from list",()=>With(vm=>{
            Stopped(vm);
            var id=Infrastructure.Key(vm);
            if(cloud==null||cloud.Of("volume").Any(n=>n.Target==id))throw new Exception("Detach volumes first and check the infrastructure configuration.");
            if(Confirm("Move "+vm.Name+" and its disk to the archive?")){vm.Archive();Archived(vm);ForgetRow(list.SelectedItems[0]);
                Change(()=>cloud.Items.RemoveAll(n=>(n.Kind=="nic"||n.Kind=="place")&&n.Target==id));}
        }));
        

        list.BackColor=Redwood.Surface;list.ForeColor=Ink;list.BorderStyle=BorderStyle.FixedSingle;
        details.BackColor=Redwood.Surface;details.ForeColor=Redwood.Muted;details.BorderStyle=BorderStyle.FixedSingle;
        list.Columns.Add("Name",170);list.Columns.Add("Instance state",145);list.Columns.Add("vCPU",70);
        list.Columns.Add("RAM",115);list.Columns.Add("Disk",95);list.Columns.Add("Mode",83);list.Columns.Add("Image",110);
        TableStyle(list);body.Controls.Add(list,0,2);
        list.Resize+=(s,e)=>{
            int remaining=list.ClientSize.Width-24;
            var weights=new[]{23,18,8,13,11,10,17};
            for(int i=0;i<weights.Length;i++)list.Columns[i].Width=Math.Max(54,remaining*weights[i]/100);
        };
        var actions=Row();body.Controls.Add(actions,0,3);
        startInstance=Add(actions,"Start",()=>With(StartTracked),true);
        stopInstance=Add(actions,"Stop",()=>With(m=>{m.Send("system_powerdown");}));
        restartInstance=Add(actions,"Restart",()=>With(m=>{if(Confirm("Reset the instance? Unsaved changes may be lost.")){m.Send("system_reset");}}));
        consoleInstance=Add(actions,"Console",()=>With(OpenConsole));
        forceInstance=Add(actions,"Force stop",()=>With(m=>{if(Confirm("Power off the VM immediately? You may lose data."))m.Send("quit");}));
        body.Controls.Add(details,0,4);
        var bottom=Row();body.Controls.Add(bottom,0,5);
        Add(bottom,"Check for updates",Updates);
        bottom.Controls.Add(bottomStatus);
        link=Add(bottom,"Update now",InstallNow,true);link.Visible=false;
        foreach(var dir in Directory.GetDirectories(Machine.Root)){
            if(!File.Exists(Path.Combine(dir,"machine.xml")))continue;
            try{Insert(Machine.Load(dir));}catch(Exception e){MessageBox.Show(dir+"\r\n"+e.Message);}
        }
        list.SelectedIndexChanged+=(s,e)=>RefreshList();
        timer.Tick+=(s,e)=>{RefreshList();SyncLocalGuests();};timer.Start();RefreshList();
        Redwood.Inputs(this);serviceSearch.BackColor=serviceSearch.Parent.BackColor;finder.BackColor=finder.Parent.BackColor;finder.ForeColor=Color.White;RenderCareer();if(test)bottomStatus.Text=update.Text="Test mode";
        if(!test){Shown+=(s,e)=>Updates();periodic.Tick+=(s,e)=>Updates();periodic.Start();}
        FormClosing+=(s,e)=>{
            if(e.CloseReason==CloseReason.UserClosing&&machineRows.Any(it=>((Machine)it.Tag).Running)){
                e.Cancel=true;MessageBox.Show("Shut down all instances before closing the application.");}
            if(!e.Cancel&&dirty&&e.CloseReason==CloseReason.UserClosing&&!Confirm("Discard unsaved changes in Project plan and close?"))e.Cancel=true;
        };
        FormClosed+=(s,e)=>{OnExitUpdate(e.CloseReason);periodic.Dispose();timer.Dispose();if(tray!=null)tray.Dispose();};
    }
    [STAThread] static int Main(string[] args){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        if(args.Contains("--monitoring-lab-test")){MonitoringLab.SelfTest();return 0;}
        if(args.Contains("--guided-demo-test")){GuidedDemo.SelfTest();return 0;}
        Application.EnableVisualStyles();
        if(Machine.Unix&&args.Contains("--tests")){Tests.Run();return 0;}
        if(Machine.Unix&&args.Contains("--smoke")){Environment.ExitCode=1;Application.Run(new CloudSimulator(true));return Environment.ExitCode;}
        bool first;
        using(var mutex=new Mutex(true,"CloudSimulatorManager",out first)){
            if(!first){MessageBox.Show("Cloud Simulator is already running.");return 1;}
            Application.Run(new Manager());
        }
        return 0;
    }
}
