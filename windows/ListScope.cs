using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Manager {
    readonly List<ListViewItem> machineRows=new List<ListViewItem>();
    readonly Label listScope=new Label{Text="List scope"},filterTitle=new Label{Text="Filters"};
    readonly ComboBox projectFilter=new ComboBox(),typeFilter=new ComboBox(),zoneFilter=new ComboBox();
    Button resetFilters;
    bool fillingScope,rebuildingList;
    void BuildScope(){
        foreach(var label in new[]{listScope,filterTitle}){
            label.Font=menuBold;label.AutoSize=true;label.Margin=new Padding(9,16,0,6);
        }
        context.Controls.Add(listScope);
        Action<ComboBox,string> add=(combo,caption)=>{
            var label=new Label{Text=caption,AutoSize=true,Font=menuFont,ForeColor=Redwood.Muted,Margin=new Padding(9,5,0,3)};
            context.Controls.Add(label);
            combo.Tag=label;combo.Font=menuFont;combo.Width=180;combo.Margin=new Padding(9,1,1,6);
            combo.DropDownStyle=ComboBoxStyle.DropDownList;combo.DropDownWidth=260;
            combo.SelectedIndexChanged+=(s,e)=>{if(!fillingScope)ApplyScope();};
            context.Controls.Add(combo);
        };
        add(projectFilter,"Compartment");context.Controls.Add(filterTitle);
        add(typeFilter,"State");add(zoneFilter,"Availability domain");
        resetFilters=MenuButton(context,"Clear filters",188,ClearScope);
        resetFilters.ForeColor=Redwood.Link;
    }
    void SetChoices(ComboBox combo,string title,IEnumerable<ChoiceItem> values,string selected=""){
        var label=(Label)combo.Tag;
        label.Visible=combo.Visible=values!=null;
        combo.Items.Clear();if(values==null)return;
        label.Text=combo.AccessibleName=title;
        combo.Items.Add(Pick("","All "+(title=="Availability domain"?"domains":title.ToLowerInvariant()+"s")));
        int index=0;
        foreach(var item in values){
            int i=combo.Items.Add(item);
            if(item.Id==selected)index=i;
        }
        combo.SelectedIndex=index;
    }
    static string ValueOf(ComboBox c){return c.SelectedItem==null?"":((ChoiceItem)c.SelectedItem).Id;}
    void SetScope(string id){
        fillingScope=true;
        try{
            string view=BaseView(id);
            bool vm=id=="vms"||id=="monitor",location=vm||view=="volumes";
            bool project=cloud!=null&&(location||view=="buckets"||view=="networks"||view=="routes"||view=="firewall");
            string label="State",preset="";
            ChoiceItem[] choices=null;
            if(vm)choices=Choices("Running","Stopped","Starting","Stopping","Restarting","Failed");
            if(view=="networks"){
                label="Type";choices=Choices("VCN","Subnets","Public","Private","VM");
                if(id=="subnets")preset="Subnets";
            }
            if(view=="routes"){
                label="Type";choices=Choices("Internet GW","NAT","Route");
                preset=id=="nat"?"NAT":id=="internet"?"Internet GW":id=="tables"?"Route":"";
            }
            if(view=="firewall"){label="Direction";choices=Choices("Inbound","Outbound");}
            if(view=="volumes"){label="Attachment";choices=Choices("Attached","Available");}
            listScope.Visible=project;filterTitle.Visible=choices!=null;
            SetChoices(projectFilter,"Compartment",project?Options("project"):null);
            SetChoices(typeFilter,label,choices,preset);
            SetChoices(zoneFilter,"Availability domain",location&&cloud!=null?Choices(Infrastructure.Domains):null);
            resetFilters.Visible=choices!=null||project;
        }finally{fillingScope=false;}
        if(id=="vms")RefreshList();
    }
    void ClearScope(){
        fillingScope=true;
        try{foreach(var c in new[]{projectFilter,typeFilter,zoneFilter})if(c.Items.Count>0)c.SelectedIndex=0;}
        finally{fillingScope=false;}
        ApplyScope();
    }
    void ApplyScope(){
        if(currentView=="vms")RefreshList();
        else if(inventories.ContainsKey(currentView))inventories[currentView].Fill();
    }
    bool VmMatches(Machine vm){
        var state=ValueOf(typeFilter);
        if(state!=""&&state!=vm.State)return false;
        string project=ValueOf(projectFilter),zone=ValueOf(zoneFilter);
        if(cloud==null||project==""&&zone=="")return true;
        var place=cloud.Place(Infrastructure.Key(vm));
        return (project==""||place.Parent==project)&&(zone==""||place.Zone==zone);
    }
    bool MatchesScope(string view,Resource n,string[] cells){
        if(view!=currentView)return true;
        if(view=="monitor")return VmMatches(FindVm(n.Id));
        string type=ValueOf(typeFilter),project=ValueOf(projectFilter),zone=ValueOf(zoneFilter);
        if(view=="volumes"){
            if(zone!=""&&zone!=n.Value)return false;
            if(type!=""&&type!=(n.Target==""?"Available":"Attached"))return false;
        }else if(type!=""){
            if(type=="Subnets"){if(n.Kind!="subnet")return false;}
            else if(type!=cells[view=="firewall"?1:0].Trim())return false;
        }
        if(project=="")return true;
        switch(n.Kind){
            case "rule":case "route":case "nic":return cloud.Get(cloud.Get(n.Parent).Parent).Parent==project;
            case "gateway":case "subnet":return cloud.Get(n.Parent).Parent==project;
            default:return n.Parent==project;
        }
    }
    void SyncRows(){
        if(rebuildingList)return;
        var rows=machineRows.Where(r=>currentView!="vms"||VmMatches((Machine)r.Tag)).ToArray();
        if(list.Items.Cast<ListViewItem>().SequenceEqual(rows))return;
        var selected=list.SelectedItems.Count==0?null:list.SelectedItems[0];
        rebuildingList=true;list.BeginUpdate();
        try{
            list.Items.Clear();list.Items.AddRange(rows);
            if(selected!=null&&rows.Contains(selected)){selected.Selected=true;selected.Focused=true;}
        }finally{list.EndUpdate();rebuildingList=false;}
    }
    void ForgetRow(ListViewItem row){
        machineRows.Remove(row);
        list.Items.Remove(row);
    }
}
