using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Manager {
    readonly Dictionary<string,Button> nav=new Dictionary<string,Button>();
    readonly Panel pages=new Panel{Dock=DockStyle.Fill};
    readonly Label checkState=new Label{AutoSize=true,ForeColor=Redwood.Muted,Margin=new Padding(6,14,6,12)};
    readonly Label summary=new Label{AutoSize=true,Margin=new Padding(6,18,6,16)};
    readonly Label badge=new Label{Text="1",BackColor=Redwood.Accent,ForeColor=Redwood.OnAccent,TextAlign=ContentAlignment.MiddleCenter,Size=new Size(22,22),Visible=false};
    readonly ListView disks=new ListView{View=View.Details,FullRowSelect=true,Height=245,Width=630};
    readonly string seenFile=Path.Combine(Path.GetDirectoryName(Machine.Root),"update-read.txt");
    NotifyIcon tray;
    Button download,mark;
    string offered,read;
    void OpenRelease(){Process.Start(new ProcessStartInfo(ReleaseSite){UseShellExecute=true});}
    void ApplyVersion(string value){
        Version v;
        if(!Version.TryParse(value,out v)||v.Build<0||v.Revision>=0)throw new FormatException();
        bool available=Newer(value);
        bool show=available&&value!=offered&&value!=read;
        offered=available?value:null;
        link.Visible=download.Visible=available;
        badge.Visible=mark.Visible=available&&read!=value;
        update.Text=available?"Update available "+v:"You are up to date "+Current;
        update.ForeColor=available?Redwood.Green:Redwood.Muted;
        bottomStatus.Text=update.Text;bottomStatus.ForeColor=update.ForeColor;
        checkState.Text=update.Text+"   •   Last checked at "+DateTime.Now.ToString("HH:mm");
        if(show&&tray!=null){
            try{
                tray.Visible=true;
                tray.ShowBalloonTip(8000,"Cloud Simulator "+v,"A new version is available. Click to open Updates.",ToolTipIcon.Info);
            }catch(System.ComponentModel.Win32Exception){ /* The in-app notice remains available. */ }
        }
        if(!available&&tray!=null)tray.Visible=false;
    }
    void MarkRead(){
        if(offered==null)return;
        File.WriteAllText(seenFile,offered);
        read=offered;badge.Visible=mark.Visible=false;
    }
    void UpdateOverview(){
        var vms=machineRows.Select(it=>(Machine)it.Tag).ToList();
        string text="Total VMs: "+vms.Count+"      Running: "+vms.Count(m=>m.Running)+"      Allocated RAM: "+vms.Where(m=>m.Running).Sum(m=>(long)m.Ram)+" MiB";
        if(summary.Text!=text)summary.Text=text;
    }
    void Navigate(string id){
        if(!modeChosen&&id!="modes")return;
        string service=id;
        if(!Available(BaseView(service)))return;
        if(shortcuts.ContainsKey(service))id=BaseView(service);
        pages.SuspendLayout();
        try{
            foreach(Control page in pages.Controls)if(page.Name!=id)page.Visible=false;
            pages.Controls[id].BringToFront();
            pages.Controls[id].Visible=true;
        }finally{pages.ResumeLayout(true);}
        SetTrail(id);
        mapVisible=id=="map";
        if(modeChosen){
            ShowContext(service=="wizard"||service=="objects"?BaseView(service):service);
            if(shortcuts.ContainsKey(service)){
                crumbs.Text="›    Connect machines    ›    "+CaptionFor(service);
                inventories[id].Filter.Clear();
            }
        }
        if(id=="home")CloudSummary();
        if(refreshCloud.ContainsKey(id))refreshCloud[id]();
        if(id=="career")RenderCareer();
        if(id=="vms")tabs.SelectedIndex=0;
        if(id=="gallery"){if(SelectedImage==null)catalog.Items[0].Selected=true;RefreshGallery();}
        if(id=="archive")RefreshArchive();
        if(id=="storage"){
            if(!sandbox&&stage==5&&Target()!=null&&File.Exists(Path.Combine(Target().Dir,"disk.qcow2")))AdvanceCareer();
            disks.Items.Clear();
            foreach(ListViewItem item in machineRows){
                var vm=(Machine)item.Tag;
                var file=new FileInfo(Path.Combine(vm.Dir,"disk.qcow2"));
                disks.Items.Add(new ListViewItem(new[]{vm.Name,vm.Disk+" GiB",file.Exists?(file.Length/1048576d).ToString("0.0")+" MiB":"Missing",Path.GetFileName(vm.Iso)??""}));
            }
        }
        foreach(var pair in nav){
            bool active=pair.Key==(id=="wizard"?"vms":id=="objects"?"buckets":id);
            pair.Value.BackColor=active?Redwood.Active:Redwood.Surface;
            pair.Value.ForeColor=active?Ink:Redwood.Muted;
            pair.Value.FlatAppearance.BorderSize=0;pair.Value.Invalidate();
        }
    }
    FlowLayoutPanel Page(string id,string title){
        var page=new FlowLayoutPanel{Name=id,Dock=DockStyle.Fill,Padding=new Padding(21,14,18,16),AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false};
        pages.Controls.Add(page);
        page.Controls.Add(new Label{Text=title,AutoSize=true,Font=new Font("Segoe UI",18,FontStyle.Bold),Margin=new Padding(5,5,5,9)});
        return page;
    }
    static void Note(Control parent,string text){
        parent.Controls.Add(new Label{Text=text,AutoSize=true,MaximumSize=new Size(610,0),Margin=new Padding(6,8,6,12),ForeColor=Redwood.Muted});
    }
    readonly ListView archived=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,Width=640,Height=245};
    readonly Label archiveStatus=new Label{AutoSize=true,ForeColor=Redwood.Muted,Margin=new Padding(6,5,0,10)};
    Button openArchived;
    void BuildArchive(){
        var page=Page("archive","Instance archive");
        Note(page,"Instances removed from the list appear here. Their disks still take up space on this computer.");
        archived.Columns.Add("Name",178);
        archived.Columns.Add("vCPU",64);
        archived.Columns.Add("RAM",101);
        archived.Columns.Add("Capacity",109);
        archived.Columns.Add("Disk file",153);
        page.Controls.Add(archiveStatus);
        page.Controls.Add(archived);FitTable(page,archived);
        var actions=new FlowLayoutPanel{AutoSize=true};
        page.Controls.Add(actions);
        openArchived=Add(actions,"Open instance folder",()=>{
            if(archived.SelectedItems.Count==0)return;
            var dir=(string)archived.SelectedItems[0].Tag;
            if(!Directory.Exists(dir)){RefreshArchive();return;}
            Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});
        },true);
        archived.SelectedIndexChanged+=(s,e)=>openArchived.Enabled=archived.SelectedItems.Count>0;
        Add(actions,"Refresh",RefreshArchive);
    }
    void RefreshArchive(){
        archived.BeginUpdate();
        try{
            archived.Items.Clear();
            openArchived.Enabled=false;
            if(Directory.Exists(Machine.ArchiveRoot)){
                foreach(string dir in Directory.GetDirectories(Machine.ArchiveRoot)){
                    string[] cells;
                    try{
                        var vm=Machine.Load(dir);
                        var disk=new FileInfo(Path.Combine(dir,"disk.qcow2"));
                        cells=new[]{vm.Name,vm.Cpu.ToString(),vm.Ram+" MiB",vm.Disk+" GiB",
                            disk.Exists?(disk.Length/1048576d).ToString("0.0")+" MiB":"Missing file"};
                    }catch(Exception){
                        cells=new[]{Path.GetFileName(dir),"—","—","—","Read error"};
                    }
                    archived.Items.Add(new ListViewItem(cells){Tag=dir});
                }
            }
            archiveStatus.Text=archived.Items.Count==0?"The archive is empty.":"Archived instances: "+archived.Items.Count;
        }catch(IOException){archiveStatus.Text="Could not read the archive.";}
        catch(UnauthorizedAccessException){archiveStatus.Text="Access to the archive was denied.";}
        finally{archived.EndUpdate();}
    }

    void BuildShell(Control machines,bool test){
        try{if(File.Exists(seenFile))read=File.ReadAllText(seenFile).Trim();}catch(IOException){}catch(UnauthorizedAccessException){}
        sidebar.Dock=DockStyle.Left;sidebar.Width=224;sidebar.BackColor=Redwood.Surface;
        var header=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(15,13,0,3)};

        sidebar.Controls.Add(context);sidebar.Controls.Add(header);
        Controls.Add(pages);Controls.Add(sidebar);
        BuildTabs(machines);

        Bitmap markImage;
        using(var stream=typeof(Manager).Assembly.GetManifestResourceStream("brand.png"))
        using(var source=Image.FromStream(stream))markImage=new Bitmap(source);
        var appIcon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        if(appIcon!=null)Icon=appIcon;
        Disposed+=(s,e)=>{markImage.Dispose();if(appIcon!=null)appIcon.Dispose();};
        BuildModeSwitch(header);
        BuildServices();
        var overview=Page("home","Infrastructure overview");
        BuildLanding(overview);
        if(cloud!=null)BuildCloud();
        BuildGallery();BuildWizard();BuildSimulation();BuildLabEntry();
        var storage=Page("storage","Disks and ISOs");
        disks.Columns.Add("Instance",170);disks.Columns.Add("Capacity",115);disks.Columns.Add("QCOW2 file",130);disks.Columns.Add("ISO image",205);
        storage.Controls.Add(disks);FitTable(storage,disks);
        Note(storage,"The QCOW2 file grows as data is written. Find removed instances in Archive.");
        Add(storage,"Instances folder",()=>Process.Start(new ProcessStartInfo(Machine.Root){UseShellExecute=true}));
        Add(storage,"Refresh",()=>Navigate("storage"));
        BuildArchive();
        var guide=Page("guide","Getting started");
        Note(guide,"Choose Locations, create a VCN and subnets, then connect stopped instances in Virtual networks. Use DHCP in the guest OS.");
        Note(guide,"To link two subnets, add routes in both directions. Allow outbound ICMP at the source and inbound ICMP at the destination in Firewall. Ping the other VM from the console.");
        Note(guide,"Stop the VM before attaching a disk or taking a snapshot. Bucket data stays local.");
        Note(guide,"1. Click Create instance. Enter a name and choose Debian 12 or CirrOS.");
        Note(guide,"2. Allocate resources, review the summary and click Create and start.");
        Note(guide,"3. Open Instances and choose Start or Console to return to an existing instance.");
        Add(guide,"Create instance",OpenWizard,true);
        var alerts=Page("alerts","Notifications");
        alerts.Controls.Add(checkState);
        mark=Add(alerts,"Mark as read",MarkRead);mark.Visible=false;
        Add(alerts,"Go to updates",()=>Navigate("updates"));
        Note(alerts,"Version 2.2.0  •  Lab includes Designer, Templates, Load tests and Local VM links. Install the full package for cloudctl.exe.");
        var updates=Page("updates","Updates");
        Note(updates,"Installed version: "+Current+"\r\nThe app checks for updates at startup and every six hours while running.");
        updates.Controls.Add(update);
        download=Add(updates,"Update now",InstallNow,true);download.Visible=false;
        Add(updates,"Check now",Updates);
        ConfigureUpdates(updates);
        if(!test&&!Machine.Unix){
            tray=new NotifyIcon{Icon=this.Icon,Text="Cloud Simulator"};
            EventHandler open=(s,e)=>{if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();Navigate("updates");};
            tray.BalloonTipClicked+=open;tray.DoubleClick+=open;
        }
        BuildCareer(test);BuildModePicker(markImage);
        BuildConsoleBar(markImage);BuildDrawer();
    }
}
