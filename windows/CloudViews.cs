using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Manager {
    Infrastructure cloud;
    readonly Dictionary<string,Action> refreshCloud=new Dictionary<string,Action>();
    readonly Label[] dashboard=new Label[4];
    void BuildDashboard(FlowLayoutPanel page){
        var row=page;
        string[] labels={"VCN","Subnets","Volumes","Buckets"};
        string[] targets={"networks","networks","volumes","buckets"};
        for(int i=0;i<4;i++){
            int index=i;
            var tile=new Panel{Width=150,Height=88,Margin=new Padding(3,4,6,12),BackColor=Redwood.Page,Cursor=Cursors.Hand};
            var label=new Label{Text=labels[i],Location=new Point(11,10),AutoSize=true,ForeColor=Redwood.Muted};
            dashboard[i]=new Label{Location=new Point(9,34),AutoSize=true,ForeColor=Redwood.Link,Font=new Font("Segoe UI",15,FontStyle.Bold)};
            tile.Controls.Add(label);tile.Controls.Add(dashboard[i]);
            EventHandler open=(s,e)=>Navigate(targets[index]);
            tile.Click+=open;label.Click+=open;dashboard[i].Click+=open;
            row.Controls.Add(tile);
        }

    }
    readonly Label scopeLabel=new Label{AutoSize=true,Margin=new Padding(6,3,0,7),ForeColor=Redwood.Link};
    IEnumerable<Machine> Vms {get{return machineRows.Select(row=>(Machine)row.Tag);}}
    Machine FindVm(string id){return Vms.FirstOrDefault(m=>Infrastructure.Key(m)==id);}
    string VmName(string id){var m=FindVm(id);return m==null?(id==""?"Available":"Archive"):m.Name;}
    string LocationOf(string id){
        var p=cloud.Place(id);
        return p.Value+" / "+p.Zone+" / "+cloud.Label(p.Parent);
    }
    void LoadCloud(){
        try{cloud=Infrastructure.Load();}
        catch(Exception ex){MessageBox.Show("Could not load cloud.xml. Infrastructure tools are unavailable. "+ex.Message);}
    }
    void Store(){cloud.Commit();VirtualLan.Apply(cloud);UpdateScope();CloudSummary();}
    void Change(Action edit){
        var before=cloud.SnapshotModel();
        try{edit();Store();}
        catch{cloud=before;throw;}
    }
    void CloudSummary(){
        if(cloud==null||dashboard[0]==null)return;
        scopeLabel.Text="New resources   /   "+cloud.Region+"    •    "+cloud.Domain+"    •    "+cloud.Label(cloud.Project);
        dashboard[0].Text=cloud.Of("vcn").Count().ToString();
        dashboard[1].Text=cloud.Of("subnet").Count().ToString();
        dashboard[2].Text=cloud.Of("volume").Sum(x=>(long)x.Size)+" GiB";
        dashboard[3].Text=cloud.Of("bucket").Count().ToString();
    }
    // Dialog choices keep IDs separate from the labels shown to the user.
    sealed class ChoiceItem {
        internal string Id,Title;
        public override string ToString(){return Title;}
    }
    static ChoiceItem Pick(string id,string label){return new ChoiceItem{Id=id,Title=label};}
    IEnumerable<ChoiceItem> MachinesFor(bool stopped=false){
        return Vms.Where(m=>!stopped||!m.Running).Select(m=>Pick(Infrastructure.Key(m),m.Name+"   /   "+LocationOf(Infrastructure.Key(m))));
    }
    IEnumerable<ChoiceItem> Options(string kind){
        return cloud.Of(kind).Select(n=>Pick(n.Id,n.Name+(kind=="subnet"?"   /   "+cloud.Label(n.Parent)+"   "+n.Value:
            kind=="vcn"?"   /   "+n.Zone+"   "+n.Value:kind=="volume"?"   /   "+n.Zone+" "+n.Value:"")));
    }
    static ChoiceItem[] Choices(params string[] labels){return labels.Select(s=>Pick(s,s)).ToArray();}
    sealed class Editor:Form {
        readonly FlowLayoutPanel body=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
        internal Editor(Manager owner,string title){
            Text=title;Font=owner.Font;StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;MaximizeBox=false;
            BackColor=Redwood.Page;ForeColor=Redwood.Ink;Controls.Add(body);ClientSize=new Size(538,420);
        }
        internal void Hint(string text){body.Controls.Add(new Label{Text=text,AutoSize=true,MaximumSize=new Size(480,0),Margin=new Padding(4,4,0,10),ForeColor=Redwood.Muted});}
        void Field(string label,Control input){
            body.Controls.Add(new Label{Text=label,AutoSize=true,Margin=new Padding(3,6,0,2)});
            input.Width=475;input.AccessibleName=label;body.Controls.Add(input);
        }
        internal TextBox Input(string title,string value=""){var t=new TextBox{Text=value};Field(title,t);return t;}
        internal NumericUpDown Number(string title,int value,int max){
            var n=new NumericUpDown{Minimum=1,Maximum=max,Value=value};Field(title,n);return n;
        }
        internal Func<string> SelectOne(string title,IEnumerable<ChoiceItem> values,string current=null){
            var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
            foreach(var v in values)c.Items.Add(v);
            if(c.Items.Count==0){Dispose();throw new Exception("No options available for “"+title+"”. Check the required resources.");}
            c.SelectedIndex=Math.Max(0,c.Items.Cast<ChoiceItem>().ToList().FindIndex(v=>v.Id==current));
            Field(title,c);return ()=>((ChoiceItem)c.SelectedItem).Id;
        }
        internal void Run(Manager owner,Action save,string caption="Save"){
            var line=new FlowLayoutPanel{AutoSize=true,Margin=new Padding(0,12,0,0)};
            body.Controls.Add(line);
            AcceptButton=Add(line,caption,()=>{save();DialogResult=DialogResult.OK;},true);
            CancelButton=Add(line,"Cancel",()=>Close());
            Redwood.Inputs(this);
            ClientSize=new Size(538,Math.Min(580,body.GetPreferredSize(new Size(538,0)).Height+18));
            ShowDialog(owner);
        }
    }
    sealed class Inventory {
        internal FlowLayoutPanel Page,Actions;
        internal ListView Table;
        internal Label Status;
        internal Action Fill;
        internal TextBox Filter;
        internal int Total;
        internal Func<Resource,string[],bool> InScope;
        internal Resource Selected(){
            if(Table.SelectedItems.Count==0)throw new Exception("Select a row in the list.");
            return (Resource)Table.SelectedItems[0].Tag;
        }
        internal void Row(Resource n,params string[] cells){
            Total++;
            if(InScope(n,cells)&&cells.Any(v=>v!=null&&v.IndexOf(Filter.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0))
                Table.Items.Add(new ListViewItem(cells){Tag=n});
        }
        internal void Button(string caption,Action action,bool primary=false){
            Add(Actions,caption,()=>{action();Fill();},primary);
        }
    }
    Inventory InventoryPage(string id,string title,string hint,string headers,int[] widths,Action<Inventory> fill){
        var view=new Inventory{Page=Page(id,title),InScope=(n,cells)=>MatchesScope(id,n,cells)};
        inventories.Add(id,view);
        Note(view.Page,hint);
        view.Actions=new FlowLayoutPanel{Width=644,AutoSize=true,MaximumSize=new Size(644,0)};
        view.Page.Controls.Add(view.Actions);
        view.Table=new ListView{Width=646,Height=232,FullRowSelect=true,MultiSelect=false,HideSelection=false,View=View.Details};
        int i=0;foreach(var h in headers.Split(new[]{'|'}))view.Table.Columns.Add(h,widths[i++]);
        var filters=new Panel{Height=38,Width=646,Margin=new Padding(3,8,3,0)};
        filters.Controls.Add(new Label{Text="Filter",Left=0,Top=6,AutoSize=true,ForeColor=Redwood.Muted});
        view.Filter=new TextBox{Left=55,Top=3,Width=286,AccessibleName="Filter rows"};
        filters.Controls.Add(view.Filter);
        var count=new Label{Top=6,AutoSize=true,ForeColor=Redwood.Muted};
        filters.Controls.Add(count);
        var reset=Add(filters,"Clear",()=>view.Filter.Clear());
        reset.Padding=Padding.Empty;reset.AutoSize=false;reset.SetBounds(350,0,89,30);
        reset.FlatAppearance.BorderSize=0;reset.ForeColor=Redwood.Link;reset.BackColor=Redwood.Page;
        view.Page.Controls.Add(filters);
        view.Page.Controls.Add(view.Table);
        view.Table.Resize+=(s,e)=>{filters.Width=view.Table.Width;count.Left=filters.Width-128;};
        FitTable(view.Page,view.Table);
        view.Status=new Label{AutoSize=true,MaximumSize=new Size(630,0),ForeColor=Redwood.Muted,Margin=new Padding(6,6,0,4)};
        view.Page.Controls.Add(view.Status);
        refreshCloud[id]=view.Fill=()=>{
            var selected=view.Table.SelectedItems.Count>0?((Resource)view.Table.SelectedItems[0].Tag).Id:null;
            view.Table.BeginUpdate();
            try{
                view.Table.Items.Clear();view.Status.Text="";view.Total=0;fill(view);
                reset.Visible=view.Filter.Text.Length!=0;
                count.Text="Results  "+view.Table.Items.Count+" / "+view.Total;
                if(view.Table.Items.Count==0&&view.Total>0)view.Status.Text="No matching rows.";
                if(view.Table.Items.Count==0&&view.Status.Text=="")view.Status.Text="No resources yet. Use the buttons above to get started.";
                foreach(ListViewItem row in view.Table.Items)if(((Resource)row.Tag).Id==selected)row.Selected=true;
            }finally{view.Table.EndUpdate();}
        };
        view.Filter.TextChanged+=(s,e)=>view.Fill();
        return view;
    }
    void DeleteResource(Inventory view){
        var n=view.Selected();
        if(n.Kind=="nic")Stopped(FindVm(n.Target));
        if(!Confirm("Remove "+(n.Name==""?"the selected assignment":n.Name)+"?"))return;
        Change(()=>cloud.Remove(n));
    }
    void Scope(){
        using(var d=new Editor(this,"Location for new resources")){
            d.Hint("Regions and availability domains are simulated locally. Changing these settings does not move existing resources.");
            var region=d.SelectOne("Region",Choices(Infrastructure.Regions),cloud.Region);
            var zone=d.SelectOne("Availability domain",Choices(Infrastructure.Domains),cloud.Domain);
            var project=d.SelectOne("Compartment",Options("project"),cloud.Project);
            d.Run(this,()=>Change(()=>{cloud.Region=region();cloud.Domain=zone();cloud.Project=project();}));
        }
        CloudSummary();
    }
    void BuildCloud(){
        var places=InventoryPage("places","Regions and compartments","Choose the default location for new instances, VCNs, volumes and buckets. Stop instances before moving them.",
            "Resource|Type|Region|Domain|Compartment",new[]{145,105,110,85,176},v=>{
                foreach(var p in cloud.Of("project"))v.Row(p,p.Name,"Project","—","—",p.Id==cloud.Project?"Active":"");
                foreach(var m in Vms){
                    var p=cloud.Place(Infrastructure.Key(m));
                    v.Row(p,m.Name,"VM",p.Value,p.Zone,cloud.Label(p.Parent));
                }
                v.Status.Text="New resources    /    "+cloud.Region+"    •    "+cloud.Domain+"    •    "+cloud.Label(cloud.Project);
            });
        places.Button("Change location",Scope,true);
        places.Button("+ Compartment",()=>{
            using(var d=new Editor(this,"New compartment")){
                var name=d.Input("Name");d.Run(this,()=>Change(()=>cloud.Project=cloud.Create("project",name.Text).Id));
            }
        });
        places.Button("Move VM here",()=>{
            var p=places.Selected();if(p.Kind!="place")throw new Exception("Select an instance.");
            Stopped(FindVm(p.Target));Change(()=>cloud.Locate(p.Target));
        });
        places.Button("Delete compartment",()=>{
            if(places.Selected().Kind!="project")throw new Exception("Select a compartment.");DeleteResource(places);
        });
        BuildNetworks();BuildStorage();BuildTopology();BuildPractice();
    }
    void BuildNetworks(){
        var nets=InventoryPage("networks","Virtual cloud networks","Create a VCN and a subnet, then connect a stopped VM. DHCP assigns an address when the guest starts.",
            "Type|Name|CIDR / IP|Attachment|Region",new[]{94,135,150,145,98},v=>{
                foreach(var n in cloud.Of("vcn")){
                    v.Row(n,"VCN",n.Name,n.Value,cloud.Label(n.Parent),n.Zone);
                    foreach(var sub in cloud.Of("subnet").Where(s=>s.Parent==n.Id)){
                        v.Row(sub,sub.Public?"Public":"Private",sub.Name,sub.Value,n.Name,n.Zone);
                        foreach(var nic in cloud.Of("nic").Where(x=>x.Parent==sub.Id))
                            v.Row(nic,"     VM",VmName(nic.Target),nic.Value,sub.Name,n.Zone);
                    }
                }
                v.Status.Text="New VCNs    /    "+cloud.Region+"    •    "+cloud.Label(cloud.Project);
            });
        nets.Button("+ VCN",()=>{
            using(var d=new Editor(this,"New VCN")){
                d.Hint(cloud.Region+"   /   "+cloud.Label(cloud.Project));
                var name=d.Input("Name","vcn-"+(cloud.Of("vcn").Count()+1));var cidr=d.Input("IPv4 range","10.0.0.0/16");
                d.Run(this,()=>Change(()=>cloud.Network(name.Text,cidr.Text.Trim())));
            }
        },true);
        nets.Button("+ Subnet",()=>{
            using(var d=new Editor(this,"New subnet")){
                var parent=d.SelectOne("VCN",Options("vcn"));
                var name=d.Input("Name","subnet-"+(cloud.Of("subnet").Count()+1));
                var cidr=d.Input("IPv4 range",cloud.SuggestSubnet(cloud.Get(parent())));
                var type=d.SelectOne("Type",Choices("Private","Public"));
                d.Run(this,()=>Change(()=>cloud.Network(name.Text,cidr.Text.Trim(),cloud.Get(parent()),type()=="Public")));
            }
        });
        nets.Button("Connect VM",ConnectDialog);
        nets.Button("Detach / delete",()=>DeleteResource(nets));
        nets.Button("Test route",Probe);
        var routes=InventoryPage("routes","Gateways and routes","Add routes in both directions between subnets. Internet and NAT gateways simulate outbound access without connecting to the internet.",
            "Type|Source / name|Destination|VCN",new[]{124,183,177,139},v=>{
                foreach(var g in cloud.Of("gateway"))v.Row(g,g.Public?"Internet GW":"NAT",g.Name,"Simulation",cloud.Label(g.Parent));
                foreach(var r in cloud.Of("route"))v.Row(r,"Route",cloud.Label(r.Parent),cloud.Label(r.Target),cloud.Label(cloud.Get(r.Parent).Parent));
            });
        routes.Button("+ Gateway",()=>{
            using(var d=new Editor(this,"Network gateway")){
                var vcn=d.SelectOne("VCN",Options("vcn"));var name=d.Input("Name","gw-"+(cloud.Of("gateway").Count()+1));
                var type=d.SelectOne("Type",Choices("NAT","Internet Gateway"));
                d.Run(this,()=>Change(()=>{var g=cloud.Create("gateway",name.Text,vcn());g.Public=type()=="Internet Gateway";g.Zone=cloud.Get(vcn()).Zone;}));
            }
        });
        routes.Button("+ Route",()=>{
            using(var d=new Editor(this,"New route")){
                var from=d.SelectOne("Source subnet",Options("subnet"));
                var to=d.SelectOne("Destination subnet or gateway",Options("subnet").Concat(Options("gateway")));
                d.Run(this,()=>Change(()=>cloud.Route(cloud.Get(from()),cloud.Get(to()))));
            }
        },true);
        routes.Button("Delete",()=>DeleteResource(routes));routes.Button("Test route",Probe);
        var rules=InventoryPage("firewall","Firewall rules","Traffic is blocked by default. Allow outbound traffic at the source and inbound traffic at the destination. Replies are automatic. Saving again replaces the rule.",
            "Subnet|Direction|Service|Action",new[]{188,134,148,150},v=>{
                foreach(var r in cloud.Of("rule"))v.Row(r,cloud.Label(r.Parent),r.Public?"Inbound":"Outbound",r.Name,r.Value=="allow"?"Allow":"Block");
            });
        rules.Button("+ Rule",()=>{
            using(var d=new Editor(this,"Firewall rule")){
                var sub=d.SelectOne("Subnet",Options("subnet"));var incoming=d.SelectOne("Direction",Choices("Outbound","Inbound"));
                var protocol=d.SelectOne("Protocol",Choices("ICMP","TCP","UDP"));var port=d.Number("Destination port (ignored for ICMP)",22,65535);
                var decision=d.SelectOne("Action",Choices("Allow","Block"));
                d.Run(this,()=>Change(()=>cloud.Rule(cloud.Get(sub()),incoming()=="Inbound",protocol(),(int)port.Value,decision()=="Allow")));
            }
        },true);
        rules.Button("Delete",()=>DeleteResource(rules));rules.Button("Test route / SSH",Probe);
        Note(rules.Page,"SSH between instances requires TCP/22 and an SSH server running on the destination. Run the command in the source console.");
    }
    void ConnectDialog(){
        using(var d=new Editor(this,"Network interface")){
            d.Hint("This replaces the current VM connection. The first host address is reserved for the gateway.");
            var vm=d.SelectOne("Stopped instance",MachinesFor(true));
            var sub=d.SelectOne("Subnet",Options("subnet"));
            var address=d.Input("IPv4 (leave blank for automatic assignment)");
            d.Run(this,()=>{Stopped(FindVm(vm()));Change(()=>cloud.Connect(vm(),cloud.Get(sub()),address.Text.Trim()));});
        }
    }
    void Probe(){
        using(var d=new Editor(this,"Connection diagnostics")){
            d.Hint("This test checks the configuration. The topology map shows actual traffic and instance status.");
            var endpoints=cloud.Of("nic").Select(n=>Pick(n.Id,VmName(n.Target)+"    /    "+n.Value+"    /    "+cloud.Label(n.Parent))).ToArray();
            var a=d.SelectOne("Source",endpoints);
            var b=d.SelectOne("Destination",endpoints.Concat(new[]{Pick("internet","Internet • simulation")}),endpoints.Length>1?endpoints[1].Id:"internet");
            var proto=d.SelectOne("Protocol",Choices("ICMP","TCP","UDP"));var port=d.Number("Port (SSH = 22, ignored for ICMP)",22,65535);
            d.Run(this,()=>{
                var src=cloud.Get(a());var service=proto()=="ICMP"?"ICMP":proto()+"/"+port.Value;
                if(a()==b())throw new Exception("Select two different instances.");
                if(b()=="internet"){MessageBox.Show(d,cloud.Internet(src,service),"Simulation");return;}
                var dest=cloud.Get(b());string reason=cloud.Block(src,dest,service);
                var command=service=="TCP/22"?"ssh "+(FindVm(dest.Target).Profile=="debian"?"debian":FindVm(dest.Target).Profile=="cirros"?"cirros":"user")+"@"+dest.Value:
                    service=="ICMP"?"ping "+dest.Value:"";
                MessageBox.Show(d,src.Value+" → "+dest.Value+"   /   "+service+"\r\n"+(reason??"The configuration allows this traffic.")+
                    (reason==null&&command!=""?"\r\nIn the source console: "+command:""),"Test route");
            },"Check");
        }
    }
}
