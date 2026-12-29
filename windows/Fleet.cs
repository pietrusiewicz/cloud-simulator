using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Manager {
    readonly TextBox fleetSearch=new TextBox{Width=175,AccessibleName="Search inventory"};
    readonly ComboBox fleetScope=SimChoice(141),fleetRegion=SimChoice(130);
    readonly Label[] kpiValues=new Label[4],kpiNotes=new Label[4];
    readonly Panel[] kpiCards=new Panel[4];
    readonly Label selectionInfo=Lesson();
    readonly List<Button> fleetActions=new List<Button>();
    bool fleetLoading,descending;
    int fleetSort=-1;
    void FleetSummary(){
        var nodes=sim.Nodes.Values.ToArray();
        int running=nodes.Count(sim.Active),issues=sim.Findings().Count();
        var projected=sim.Total+730*sim.Rate;
        var values=new[]{running+" / "+nodes.Length,issues.ToString(),sim.Rate.ToString("0.####"),sim.Total.ToString("0.##")};
        var notes=new[]{nodes.Select(n=>n.Region).Distinct().Count()+" regions",issues>0?"Review issues →":"Checks clear","per simulated hour",sim.Budget>0?"Budget "+sim.Budget.ToString("0.##"):"In 730 h   "+projected.ToString("0.##")};
        for(int i=0;i<4;i++){
            kpiValues[i].Text=values[i];kpiNotes[i].Text=notes[i];
            kpiValues[i].ForeColor=i==1?(issues==0?Redwood.Green:Redwood.Red):i==3&&sim.Budget>0&&sim.Total>=sim.Budget?Redwood.Red:Redwood.Ink;
        }
        fleetLoading=true;
        FillNames(fleetRegion,new[]{"All regions"}.Concat(nodes.Select(n=>n.Region).Distinct().OrderBy(r=>r)),0);
        fleetLoading=false;
        FilterFleet();
    }
    void ClearFleetFilters(){
        fleetLoading=true;
        fleetSearch.Clear();fleetScope.SelectedIndex=0;
        if(fleetRegion.Items.Count>0)fleetRegion.SelectedIndex=0;
        fleetLoading=false;FilterFleet();
    }
    static decimal Hourly(SimProject project,SimProject.Node n){return (project.Active(n)?n.Compute:0)+n.Storage;}
    void FilterFleet(){
        if(fleetLoading)return;
        var chosen=new HashSet<string>(fleet.SelectedItems.Cast<ListViewItem>().Select(row=>row.Text));
        string query=fleetSearch.Text.Trim();
        var filtered=sim.Nodes.Values.Where(n=>
            (fleetRegion.SelectedIndex<=0||fleetRegion.Text==n.Region)&&
            (query==""||string.Join(" ",new[]{n.Name,n.Kind,n.Ip,n.PublicIp,n.Image,n.Pool,n.Region}).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)&&
            (fleetScope.SelectedIndex<=0||fleetScope.SelectedIndex==1&&sim.Attention(n)||fleetScope.SelectedIndex==2&&sim.State(n)=="Running"||
                fleetScope.SelectedIndex==3&&!n.On||fleetScope.SelectedIndex==4&&sim.State(n)=="Outage"||fleetScope.SelectedIndex==5&&n.Load>=80));
        if(fleetSort>=0){
            Func<SimProject.Node,object> key=n=>{
                switch(fleetSort){
                    case 0:return n.Name; case 1:return n.Kind; case 2:return sim.State(n);
                    case 3:return Version.Parse(n.Ip);case 4:return n.Region;case 5:return sim.ReadyCount(n);
                    case 6:return n.Load;case 7:return Hourly(sim,n);case 8:return n.Image;
                    case 9:return n.PublicIp==""?new Version(0,0):Version.Parse(n.PublicIp);
                    case 10:return n.Data;case 11:return n.Cpu;case 12:return n.Ram;default:return n.Disk+n.Extra;
                }
            };
            filtered=descending?filtered.OrderByDescending(key):filtered.OrderBy(key);
        }
        fleetLoading=true;fleet.BeginUpdate();
        try{
            fleet.Items.Clear();
            foreach(var n in filtered){
                var row=new ListViewItem(new[]{n.Name,n.Kind,sim.State(n),n.Ip,n.Region,sim.ReadyCount(n)+"/"+n.Replicas,n.Load+"%",Hourly(sim,n).ToString("F4"),n.Image,n.PublicIp,n.Data,n.Cpu.ToString(),n.Ram.ToString(),(n.Disk+n.Extra).ToString()});
                row.Tag=n;fleet.Items.Add(row);
                if(chosen.Contains(n.Name))row.Selected=true;
            }
        }finally{fleet.EndUpdate();fleetLoading=false;}
        FleetSelection();
    }
    void FleetSelection(){
        if(fleetLoading)return;
        int n=fleet.SelectedItems.Count;
        foreach(var b in fleetActions)b.Visible=n>0;
        if(sim.Nodes.Count==0)selectionInfo.Text="No resources yet. Create a pool or open Project plan to load an example.";
        else if(n==0)selectionInfo.Text=fleet.Items.Count+" of "+sim.Nodes.Count+" resources     •     Select rows for actions. Double-click a row to inspect.";
        else{
            decimal total=fleet.SelectedItems.Cast<ListViewItem>().Sum(row=>Hourly(sim,(SimProject.Node)row.Tag));
            selectionInfo.Text=n+" selected     •     "+total.ToString("F4")+" credits/h     •     "+(total*730).ToString("F2")+" credits over 730 h";
        }
    }
    void InspectResource(){
        if(fleet.SelectedItems.Count==0)return;
        var n=(SimProject.Node)fleet.SelectedItems[0].Tag;
        string details=n.Kind+"     /     "+sim.State(n)+"     /     "+n.Region+
            "\r\n\r\nPool   "+n.Pool+"     •     Image   "+n.Image+
            "\r\nPrivate IP   "+n.Ip+"     •     Public IP   "+(n.PublicIp==""?"None":n.PublicIp)+
            "\r\n"+n.Cpu+" vCPU     •     "+n.Ram+" GiB RAM     •     "+(n.Disk+n.Extra)+" GiB disk"+
            "\r\nReady   "+sim.ReadyCount(n)+" / "+n.Replicas+"     •     CPU sample   "+n.Load+"%"+
            "\r\nLast snapshot   "+(n.HasBackup?"Hour "+n.Saved:"None")+
            "\r\nCost   "+Hourly(sim,n).ToString("F4")+" credits per hour"+
            (n.Placement==""?"":"\r\nPlacement   "+n.Placement);
        foreach(var f in sim.Findings().Where(f=>f.Item==n.Name||f.Item==n.Region))details+="\r\n\r\n"+f.Result+"   •   "+f.Explanation;
        MessageBox.Show(this,details,n.Name);
    }
    void BuildFleet(FlowLayoutPanel page){
        page.Controls.Add(simTotals);
        var cards=SimLine(page);
        string[] labels={"Powered on","Open issues","Credits / h","Spent"};
        string[] destinations={"simulation","simhealth","simbill","simbill"};
        for(int i=0;i<4;i++){
            int index=i;
            var card=new Panel{BackColor=Redwood.Surface,Width=147,Height=94,Cursor=Cursors.Hand};
            kpiCards[i]=card;card.Paint+=CardEdge;cards.Controls.Add(card);
            var title=new Label{Text=labels[i],Location=new Point(12,9),AutoSize=true,ForeColor=Redwood.Muted};
            kpiValues[i]=new Label{Left=10,Top=30,Height=32,Width=125,AutoEllipsis=true,Font=new Font("Segoe UI",15,FontStyle.Bold)};
            kpiNotes[i]=new Label{Left=12,Top=66,Height=21,Width=128,Font=menuFont,ForeColor=Redwood.Link,AutoEllipsis=true};
            card.Controls.AddRange(new Control[]{title,kpiValues[i],kpiNotes[i]});
            EventHandler open=(s,e)=>{if(index==0)ClearFleetFilters();else Navigate(destinations[index]);};
            card.Click+=open;foreach(Control c in card.Controls)c.Click+=open;
        }
        var filter=SimLine(page);filter.Margin=new Padding(0,8,0,3);
        filter.Controls.Add(new Label{Text="Find",AutoSize=true,Margin=new Padding(4,7,5,0)});
        fleetScope.Items.AddRange(new[]{"All states","Needs attention","Running","Powered off","Region outage","CPU ≥ 80%"});
        fleetScope.SelectedIndex=0;fleetScope.AccessibleName="State";fleetRegion.AccessibleName="Region";
        filter.Controls.AddRange(new Control[]{fleetSearch,fleetScope,fleetRegion});
        var reset=MenuButton(filter,"Clear",65,ClearFleetFilters);reset.ForeColor=Redwood.Link;
        fleetSearch.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){ClearFleetFilters();e.SuppressKeyPress=true;}};
        fleetSearch.TextChanged+=(s,e)=>FilterFleet();fleetScope.SelectedIndexChanged+=(s,e)=>FilterFleet();fleetRegion.SelectedIndexChanged+=(s,e)=>FilterFleet();
        page.Controls.Add(fleet);
        string[] titles={"Name","Kind","State","Address","Region","Ready","CPU","Credits/h","Image","Public IP","DB value","vCPU","GiB RAM","GiB disk"};
        int[] widths={123,102,92,116,95,67,62,96,112,112,126,65,87,87};
        for(int i=0;i<titles.Length;i++)fleet.Columns.Add(titles[i],widths[i]);
        TableStyle(fleet);fleet.Height=225;
        fleet.VisibleChanged+=(s,e)=>{if(fleet.Visible&&fleet.IsHandleCreated)BeginInvoke(new Action(()=>{if(!fleet.IsDisposed)fleet.Refresh();}));};
        fleet.ColumnClick+=(s,e)=>{
            descending=fleetSort==e.Column?!descending:e.Column==6||e.Column==7;fleetSort=e.Column;
            for(int i=0;i<titles.Length;i++)fleet.Columns[i].Text=titles[i]+(i==fleetSort?(descending?" ↓":" ↑"):"");
            FilterFleet();
        };
        fleet.SelectedIndexChanged+=(s,e)=>FleetSelection();
        fleet.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;InspectResource();}};
        fleet.DoubleClick+=(s,e)=>InspectResource();
        page.Controls.Add(selectionInfo);
        var actions=SimLine(page);
        foreach(var verb in new[]{"Start","Stop","Probe","Snapshot","Remove"})fleetActions.Add(Add(actions,verb,()=>SelectedSim(verb.ToLowerInvariant())));
        Add(actions,"Services",()=>Navigate("simtools"),true);
        var check=Add(actions,"Trace path",()=>{
            string[] endpoints=fleet.SelectedItems.Cast<ListViewItem>().Select(row=>row.Text).Take(2).ToArray();
            Navigate("simhealth");inspectMode.SelectedIndex=1;
            if(endpoints.Length>0)inspectFrom.SelectedItem=endpoints[0];
            if(endpoints.Length>1)inspectTo.SelectedItem=endpoints[1];
        });
        hints.SetToolTip(check,"Select two rows to trace a connection. Change the direction in Diagnostics.");
        Action fit=()=>{
            int width=Math.Max(601,page.ClientSize.Width-75);
            fleet.Height=Math.Max(146,Math.Min(385,page.ClientSize.Height-453));
            simTotals.MaximumSize=new Size(width,0);fleet.Width=width;cards.MaximumSize=new Size(width+8,0);
            for(int i=0;i<4;i++){
                kpiCards[i].Width=width/4-5;
                kpiValues[i].Width=kpiNotes[i].Width=kpiCards[i].Width-20;
            }
        };
        page.Resize+=(s,e)=>fit();page.VisibleChanged+=(s,e)=>fit();fit();
    }
}
