using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

sealed partial class SimProject {
    internal class Finding {
        internal readonly string Item,Result,Explanation,Change;
        internal Finding(string item,string result,string explanation,string change=""){
            Item=item;Result=result;Explanation=explanation;Change=change;
        }
    }
    internal bool Attention(Node n){
        return (n.On&&(!AvailableService(n)||n.Ready<n.Replicas||n.Load>=(limits.ContainsKey(n.Name)?limits[n.Name]:80)))||
            (desired.ContainsKey(n.Name)&&Drift(n.Name)!="In sync");
    }
    Finding Endpoint(Node n){
        switch(State(n)){
            case "Outage":return new Finding(n.Name,"Outage",n.Region+" is unavailable.","recover "+n.Region);
            case "Stopped":return new Finding(n.Name,"Stopped","The resource is powered off.","start "+n.Name);
            case "Fenced":return new Finding(n.Name,"Fenced","Former primary. Use the promoted database.");
            case "Stale key":return new Finding(n.Name,"Stale key","The bound secret has a newer version.","bind "+n.Name+" "+bindings[n.Name]);
            case "Blocked":return new Finding(n.Name,"Blocked","Traffic is disabled on this resource.","allow "+n.Name);
            case "Pending":return new Finding(n.Name,"Pending","Check CPU, RAM and region of pool "+n.Cluster+".");
            default:return new Finding(n.Name,"OK",n.Region+"   /   "+n.Ip+"   /   "+n.Ready+" ready");
        }
    }
    internal IEnumerable<Finding> Findings(){
        foreach(string area in down.OrderBy(x=>x))yield return new Finding(area,"Outage",Nodes.Values.Count(n=>n.Region==area)+" resources in this region.","recover "+area);
        foreach(var m in mirrors){
            var src=Get(m.Value);var dst=Get(m.Key);
            if(!Healthy(src)||!Healthy(dst)||!PathOpen(src,dst)||src.Generation!=dst.Generation)
                yield return new Finding(m.Key,"Replication","Check "+m.Value+" → "+m.Key+". Versions "+src.Generation+" / "+dst.Generation+".");
        }
        foreach(var k in tunnels.Where(t=>t.Value=="down"))
            yield return new Finding(k.Key,"VPN down","Tunnel between subnets is offline.","vpn "+k.Key.Replace('/',' ')+" up");
        foreach(var e in dns)if(!CanServe(e.Value))
            yield return new Finding(e.Key,"Origin",standby.ContainsKey(e.Key)&&CanServe(standby[e.Key])?"Using fallback "+standby[e.Key]:"No healthy origin behind "+e.Value+".");
        foreach(var e in dead.Where(k=>k.Value.Count>0))yield return new Finding(e.Key,"Dead letters",e.Value.Count+" failed. Return one message to the queue.","redrive "+e.Key);
        foreach(var n in Nodes.Values){
            if(Healthy(n)&&!AvailableService(n))yield return new Finding(n.Name,"Dependency",DependencyError(n));
            if(n.On&&Active(n)&&!Healthy(n))yield return Endpoint(n);
            if(Active(n)&&n.Ready>0&&n.Ready<n.Replicas)yield return new Finding(n.Name,"Capacity",n.Ready+" of "+n.Replicas+" replicas fit. Check worker capacity.");
            if(Active(n)&&n.Load>=(limits.ContainsKey(n.Name)?limits[n.Name]:80))
                yield return new Finding(n.Name,"High CPU","Latest load sample is "+n.Load+"%. Check scaling bounds.");
            if(desired.ContainsKey(n.Name)&&Drift(n.Name)!="In sync")
                yield return new Finding(n.Name,"Drift","CPU, RAM, copies, power   "+Drift(n.Name),"reconcile "+n.Name);
        }
        if(Budget>0&&Total>=Budget)yield return new Finding("Project","Budget","Spent "+Total.ToString("F2")+" of "+Budget+" credits.");
    }
    internal IEnumerable<Finding> Trace(string from,string to){
        var a=Get(from);var b=Get(to);
        if(!Permitted("ping",from)){yield return new Finding(Actor,"Denied","This identity cannot test "+from+".");yield break;}
        yield return Endpoint(a);
        if(a.Subnet==b.Subnet)yield return new Finding("Local subnet","OK","Both endpoints use 10.0."+a.Subnet+".0/24.");
        else{
            string pair=Pair(a.Subnet,b.Subnet),status;
            if(tunnels.TryGetValue(pair,out status))yield return status=="up"?new Finding("VPN","OK","Tunnel "+pair+" is up."):
                new Finding("VPN","Down","Tunnel "+pair+" is down.","vpn "+a.Subnet+" "+b.Subnet+" up");
            foreach(var x in new[]{a,b}){
                var y=x==a?b:a;
                string step=x==a?"Outbound":"Return";
                bool linked=routes.Contains(x.Subnet+">"+y.Subnet);
                yield return new Finding(step,linked?"OK":"Missing","10.0."+x.Subnet+".0/24 → 10.0."+y.Subnet+".0/24",
                    linked?"":"route "+x.Subnet+" "+y.Subnet);
            }
        }
        yield return Endpoint(b);
    }
    internal IEnumerable<Finding> Changes(SimProject next){
        foreach(var id in Nodes.Keys.Union(next.Nodes.Keys).OrderBy(n=>n,StringComparer.Ordinal)){
            Node a,b;
            if(!Nodes.TryGetValue(id,out a)){yield return new Finding(id,"Added",next.State(next.Get(id)));continue;}
            if(!next.Nodes.TryGetValue(id,out b)){yield return new Finding(id,"Removed","Removed from project");continue;}
            string before=Describe(a),after=next.Describe(b);
            if(before!=after)yield return new Finding(id,"Changed",before+" → "+after);
            if(a.Load!=b.Load)yield return new Finding(id,"CPU",a.Load+"% → "+b.Load+"%");
            if(a.Ip!=b.Ip||a.PublicIp!=b.PublicIp)yield return new Finding(id,"Addresses",a.Ip+" "+a.PublicIp+" → "+b.Ip+" "+b.PublicIp);
            if(a.Disk+a.Extra!=b.Disk+b.Extra)yield return new Finding(id,"Disk",(a.Disk+a.Extra)+" → "+(b.Disk+b.Extra)+" GiB");
        }
        foreach(var r in routes.Except(next.routes))yield return new Finding("Route","Removed",r);
        foreach(var r in next.routes.Except(routes))yield return new Finding("Route","Added",r);
        foreach(var host in dns.Keys.Union(next.dns.Keys)){
            string first,second;dns.TryGetValue(host,out first);next.dns.TryGetValue(host,out second);
            if(first!=second)yield return new Finding(host,"DNS",(first??"None")+" → "+(second??"None"));
        }
        var previous=Findings().Select(f=>f.Item+"    "+f.Result).ToArray();
        var later=next.Findings().Select(f=>f.Item+"    "+f.Result).ToArray();
        foreach(var issue in later.Except(previous))yield return new Finding("New issue","Review",issue);
        foreach(var issue in previous.Except(later))yield return new Finding("Resolved","OK",issue);
    }
    string Describe(Node n){
        return State(n)+" / "+n.Region+" / "+n.Cpu+" CPU / "+n.Ram+" GiB / "+n.Ready+" of "+n.Replicas+" / "+n.Image+" / v"+n.Generation;
    }
}

partial class Manager {
    readonly ComboBox inspectMode=SimChoice(162),inspectFrom=SimChoice(182),inspectTo=SimChoice(182);
    readonly ListView findings=new ListView{View=View.Details,FullRowSelect=true,Height=212,Width=610,MultiSelect=false};
    readonly Label inspectSummary=Lesson(),inspectDetail=Lesson();
    readonly TextBox proposed=new TextBox{Width=600,ReadOnly=true};
    Button previewRepair,applyRepair;
    bool fillingDiagnosis;
    string reviewedSource,reviewedAction;
    static void FillNames(ComboBox box,IEnumerable<string> options,int fallback){
        string last=box.Text;box.BeginUpdate();box.Items.Clear();box.Items.AddRange(options.ToArray());
        if(box.Items.Count>0)box.SelectedIndex=box.Items.Contains(last)?box.Items.IndexOf(last):Math.Min(fallback,box.Items.Count-1);
        box.EndUpdate();
    }
    void RefreshDiagnosis(){
        fillingDiagnosis=true;
        bool trace=inspectMode.SelectedIndex==1,web=inspectMode.SelectedIndex==2;
        inspectHost.Visible=inspectPath.Visible=web;
        if(web)FillNames(inspectHost,sim.Options("Host"),0);
        inspectFrom.Visible=inspectTo.Visible=trace;
        if(trace){
            FillNames(inspectFrom,sim.Nodes.Keys,0);FillNames(inspectTo,sim.Nodes.Keys,1);
        }
        var entries=shownChecks=ChecksFor(sim);
        traceStrip.Visible=(web||trace)&&entries.Length>0;traceStrip.Invalidate();
        findings.BeginUpdate();findings.Items.Clear();
        foreach(var e in entries)findings.Items.Add(new ListViewItem(new[]{e.Item,e.Result,e.Explanation}){Tag=e});
        findings.EndUpdate();
        int issues=entries.Count(e=>e.Result!="OK");
        inspectSummary.ForeColor=issues>0?Redwood.Red:Redwood.Green;
        inspectSummary.Text=simName+"     /     Hour "+sim.Hour+"     /     "+(web&&entries.Length==0?"Choose a DNS record and enter a path.":sim.Nodes.Count==0?"No resources yet":(trace||web)?
            (issues==0?"Reachable":"Connection interrupted at "+issues+" checks"):issues+" current issues");
        fillingDiagnosis=false;
        var preferred=findings.Items.Cast<ListViewItem>().FirstOrDefault(i=>((SimProject.Finding)i.Tag).Change!="");
        if(preferred!=null)preferred.Selected=true;else if(entries.Length>0)findings.Items[0].Selected=true;
        SelectFinding();
    }
    void SelectFinding(){
        if(fillingDiagnosis)return;
        var f=findings.SelectedItems.Count==0?null:(SimProject.Finding)findings.SelectedItems[0].Tag;
        reviewedAction=reviewedSource=null;
        proposed.Text=f==null?"":f.Change;
        proposed.Visible=previewRepair.Visible=applyRepair.Visible=proposed.Text!="";
        previewRepair.Enabled=proposed.Text!="";applyRepair.Enabled=false;
        inspectDetail.ForeColor=Redwood.Muted;
        inspectDetail.Text=f==null?"Select a check to see its details.":f.Explanation+(f.Change==""?"":"  Review the proposed command before applying.");
    }
    void ReviewRepair(){
        if(dirty)throw new Exception("Apply or discard your plan draft first.");
        if(proposed.Text=="")return;
        var next=SimProject.Parse(sim.Source+"\r\n"+proposed.Text);
        var delta=sim.Changes(next).ToArray();
        string trace="";
        if(inspectMode.SelectedIndex>0)trace="   •   "+ChecksFor(next).Count(e=>e.Result!="OK")+" path issues remaining";
        inspectDetail.Text="Preview    /    "+delta.Count(c=>c.Item!="Resolved"&&c.Item!="New issue")+" inventory changes"+trace+
            "\r\nCost per hour    "+sim.Rate.ToString("F4")+" → "+next.Rate.ToString("F4")+"    •    Project issues    "+sim.Findings().Count()+" → "+next.Findings().Count();
        reviewedSource=sim.Source;reviewedAction=proposed.Text;applyRepair.Enabled=true;
    }
    void ApplyRepair(){
        if(reviewedSource!=sim.Source||proposed.Text!=reviewedAction||string.IsNullOrEmpty(reviewedAction))throw new Exception("Preview this change first.");
        RunSim(reviewedAction);RefreshDiagnosis();
    }
    void BuildDiagnosis(){
        var page=Page("simhealth","Diagnostics");
        var tools=SimLine(page);
        inspectMode.Items.AddRange(new[]{"Current issues","Trace connection","Trace HTTP"});inspectMode.SelectedIndex=0;
        inspectMode.AccessibleName="Diagnostic";inspectFrom.AccessibleName="Source";inspectTo.AccessibleName="Destination";
        tools.Controls.AddRange(new Control[]{inspectMode,inspectFrom,inspectTo});
        foreach(var c in new[]{inspectMode,inspectFrom,inspectTo}){
            c.DropDownWidth=275;c.MaxDropDownItems=15;
            c.SelectedIndexChanged+=(s,e)=>{if(!fillingDiagnosis)RefreshDiagnosis();};
        }
        page.Controls.Add(inspectSummary);SetupPath(page,tools);
        findings.Columns.Add("Resource / step",156);findings.Columns.Add("Result",116);findings.Columns.Add("Details",440);
        TableStyle(findings);page.Controls.Add(findings);
        findings.SelectedIndexChanged+=(s,e)=>SelectFinding();
        page.Controls.Add(proposed);
        proposed.AccessibleName="Proposed command";
        var line=SimLine(page);
        previewRepair=Add(line,"Preview change",ReviewRepair);
        applyRepair=Add(line,"Apply change",()=>{
            if(Confirm("Run this command in "+simName+"?\r\n\r\n"+reviewedAction))ApplyRepair();
        },true);
        Add(line,"Services",()=>Navigate("simtools"));Add(line,"Checkpoints",()=>Navigate("simhistory"));
        page.Controls.Add(inspectDetail);
        Action adjust=()=>{traceStrip.Width=findings.Width=proposed.Width=Math.Max(605,page.ClientSize.Width-75);findings.Columns[2].Width=Math.Max(380,findings.Width-300);};
        page.Resize+=(s,e)=>adjust();page.VisibleChanged+=(s,e)=>adjust();
    }
}
