using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

sealed partial class SimProject {
    internal string Compare(SimProject next){
        int added=next.Nodes.Keys.Except(Nodes.Keys).Count();
        int removed=Nodes.Keys.Except(next.Nodes.Keys).Count();
        return "Resources   +"+added+"   /   removed "+removed+"   /   retained "+(Nodes.Count-removed)+
            "\r\nClock   "+Hour+" → "+next.Hour+" hours"+
            "\r\nCredits used   "+Total.ToString("F4")+" → "+next.Total.ToString("F4")+
            "\r\nHourly rate   "+Rate.ToString("F4")+" → "+next.Rate.ToString("F4")+
            "\r\nUnhealthy resources   "+Nodes.Values.Count(n=>!AvailableService(n))+" → "+next.Nodes.Values.Count(n=>!next.AvailableService(n))+
            "\r\nDesired state differences   "+next.desired.Keys.Count(k=>next.Drift(k)!="In sync");
    }
    internal IEnumerable<string> Options(string field){
        switch(field){
            case "Resource":return Nodes.Keys;
            case "Actor":return new[]{"owner"}.Concat(members.Keys);
            case "Group":return roles.Keys;
            case "Secret":return secrets.Keys;
            case "Host":return dns.Keys;
            case "Pool":return Nodes.Values.Select(n=>n.Pool).Distinct();
            case "VM pool":return Nodes.Values.Where(n=>n.Kind=="vm").Select(n=>n.Pool).Distinct();
            case "Origin":return Nodes.Keys.Concat(balances.Keys);
            case "Bucket":return buckets.Keys;
            case "Queue":return queues.Keys;
            case "Region":return Infrastructure.Regions.Concat(Nodes.Values.Select(n=>n.Region)).Distinct();
            case "Subnet":case "Peer":return Nodes.Values.Select(n=>n.Subnet).Distinct();
            case "Database":case "Replica":return Nodes.Values.Where(n=>n.Kind=="database").Select(n=>n.Name);
            case "Workload":return Nodes.Values.Where(n=>n.Kind=="container"||n.Kind=="deployment").Select(n=>n.Name);
            case "Function":return Nodes.Values.Where(n=>n.Kind=="function").Select(n=>n.Name);
            case "Scope":return new[]{"all"}.Concat(Nodes.Keys).Concat(dns.Keys).Concat(queues.Keys);
            case "Role":return new[]{"viewer","operator","admin"};
            case "Effect":return new[]{"allow","deny","inherit"};
            case "Action":return new[]{"start","stop","load","transfer","invoke","consume","write","ping","probe","http","snapshot","remove"};
            case "Link":return new[]{"up","down"};
            case "Power":return new[]{"on","off"};
            case "Desired":return new[]{"all"}.Concat(desired.Keys);
            default:return new string[0];
        }
    }
    internal IEnumerable<string[]> Rows(string section){
        switch(section){
            case "Access":
                foreach(var e in roles)yield return new[]{"Group",e.Key,e.Value};
                foreach(var e in members)yield return new[]{"User",e.Key,e.Value};
                foreach(var e in policies)yield return new[]{"Policy",e.Key,e.Value};
                foreach(var e in secrets)yield return new[]{"Secret ID",e.Key,"Version "+e.Value};
                foreach(var e in bindings)yield return new[]{"Binding",e.Key,e.Value+" v"+versions[e.Key]+"  •  "+State(Get(e.Key))};
                break;
            case "Network":
                yield return new[]{"Requests","All hosts",Hits+" hits   /   "+Misses+" misses   /   "+Denied+" blocked"};
                foreach(var e in tunnels)yield return new[]{"VPN",e.Key,e.Value};
                foreach(var e in routes)yield return new[]{"Route",e,"Enabled"};
                foreach(var e in balances)yield return new[]{"Balancer",e.Key,"Pool "+e.Value+"  •  "+Nodes.Values.Count(n=>n.Pool==e.Value&&AvailableService(n))+" healthy"};
                foreach(var e in dns)yield return new[]{"DNS",e.Key,e.Value+(standby.ContainsKey(e.Key)?" / fallback "+standby[e.Key]:"")};
                foreach(var e in denyPath)yield return new[]{"WAF",e.Key,"Deny /"+e.Value};
                foreach(var e in ttl)yield return new[]{"CDN",e.Key,"TTL "+e.Value+" h"};
                foreach(var n in Nodes.Values)yield return new[]{n.Name,n.Ip,State(n)+"  "+n.PublicIp};
                break;
            case "Data":
                foreach(var n in Nodes.Values.Where(n=>n.Kind=="database"))yield return new[]{"Database",n.Name,(mirrors.ContainsKey(n.Name)?"From "+mirrors[n.Name]:"Primary")+"   v"+n.Generation+"   "+n.Data+"   "+State(n)};
                foreach(var n in Nodes.Values.Where(n=>n.Kind=="database"&&Healthy(n)))
                    foreach(var kv in n.Records)yield return new[]{"Record",n.Name+" / "+kv.Key,kv.Value};
                foreach(var n in Nodes.Values.Where(n=>n.HasBackup))yield return new[]{"Snapshot",n.Name,"h"+n.Saved+"  •  "+n.Snap+" GiB"};
                foreach(var e in buckets)yield return new[]{"Bucket",e.Key,e.Value+(down.Contains(e.Value)?" offline":" online")};
                foreach(var e in objects)yield return new[]{"Object",e.Key,"v"+e.Value.Count+"  "+e.Value.Last()};
                break;
            case "Workloads":
                foreach(var n in Nodes.Values.Where(n=>n.Kind!="database"&&n.Kind!="vm"))yield return new[]{n.Kind,n.Name,ReadyCount(n)+"/"+n.Replicas+" ready   "+n.Image+"   "+n.Placement};
                foreach(var e in queues)yield return new[]{"Queue",e.Key,e.Value.Count+" waiting   "+delivered[e.Key]+" delivered   "+dead[e.Key].Count+" dead  → "+workers[e.Key]};
                break;
            case "Automation":
                foreach(var e in desired)yield return new[]{"Desired state",e.Key,Drift(e.Key)};
                foreach(var e in snapshots)yield return new[]{"Backup",e.Key,"Every "+e.Value+" h"};
                foreach(var e in rules)yield return new[]{"CPU target",e.Key,e.Value+"%"};
                break;
            case "Observability":
                foreach(var e in Events.Where(e=>e.Contains("ALERT")).Reverse().Take(50))yield return new[]{"Alert","Project",e};
                foreach(var n in Nodes.Values)yield return new[]{n.Name,State(n),"CPU "+n.Load+"%  •  "+ReadyCount(n)+"/"+n.Replicas+" ready   •   threshold "+(limits.ContainsKey(n.Name)?limits[n.Name]:80)+"%"};
                foreach(var e in Samples.AsEnumerable().Reverse().Take(48))yield return new[]{"Metric","Project",e};
                break;
            case "Costs":
                yield return new[]{"Budget","Project",Budget==0?"Off":Total.ToString("F4")+" / "+Budget+" credits"+(Total>=Budget?"   ALERT":"")};
                yield return new[]{"Forecast","730 hours",(Rate*730).ToString("F4")+" credits before new transfers and calls"};
                yield return new[]{"Accrued","Project",Total.ToString("F4")+" credits"};
                yield return new[]{"Shared","Network & storage",Extras.ToString("F4")+" credits"};
                foreach(var e in ledger.OrderByDescending(e=>e.Value))yield return new[]{"Resource",e.Key,e.Value.ToString("F4")+" credits"};
                break;
            case "Recovery":
                foreach(var region in Nodes.Values.Select(n=>n.Region).Concat(down).Distinct())yield return new[]{"Region",region,down.Contains(region)?"Unavailable":"Online"};
                foreach(var m in mirrors)yield return new[]{"Replication",m.Value+" → "+m.Key,"Synced h"+Get(m.Key).Synced};
                foreach(var r in recovery)yield return new[]{"Failover",r.Primary+" → "+r.Secondary,r.Completed>=0?"Took "+(r.Completed-r.Started)+" h   •   lost "+r.Lost+" writes":r.Started>=0?"Pending since h"+r.Started:"Armed   •   RTO "+r.Target+" h   •   RPO "+r.MaxAge+" h"};
                break;
        }
    }
}

partial class Manager {
    // Each entry defines a caption, a local operation and the form fields in command order.
    static readonly Dictionary<string,string[]> toolsByArea=new Dictionary<string,string[]>{
        {"Access",new[]{"Create or edit group|group|Name=ops|Role","Add user|user|Name=alex|Group","Resource policy|policy|Group|Action|Scope|Effect","Switch identity|as|Actor","Create or rotate secret ID|secret|Identifier=service-key","Bind current version|bind|Resource|Secret"}},
        {"Network",new[]{"Add route|route|Subnet|Peer","Remove route|unroute|Subnet|Peer","VPN tunnel|vpn|Subnet|Peer|Link","Reachability|ping|Resource|Resource","Public IP|public|Resource|Last octet=20","Load balancer|lb|Name=edge|Pool","DNS record|dns|Domain=app.test|Origin","Fallback origin|standby|Host|Origin","Cache policy|cdn|Host|TTL hours=4","WAF path rule|waf|Host|Path or off=private","HTTP request|http|Host|Path=index","Health check|probe|Origin","Block traffic|block|Resource","Allow traffic|allow|Resource"}},
        {"Data",new[]{"Write database|write|Database|Value=record1","Set record|record|Database|Record=key1|Value=sample","Replicate|replicate|Database|Replica","Snapshot|snapshot|Resource","Restore snapshot|restore|Resource|Region","New bucket|bucket|Name=files|Region","Put version|put|Bucket|Object=notes|Value=v1","Restore version|rollback|Bucket|Object=notes|Version=1"}},
        {"Workloads",new[]{"Schedule pods|schedule|Workload|VM pool","Deploy image|rollout|Workload|Image=release2","Roll back image|undo|Workload","Invoke function|probe|Function","Create queue|queue|Name=jobs|Function","Send message|send|Queue|Message=job1","Process next|consume|Queue","Retry dead letter|redrive|Queue"}},
        {"Automation",new[]{"Declare state|want|Resource|vCPU=1|RAM GiB=2|Copies=1|Power","Reconcile|reconcile|Desired","Backup schedule|backup|Resource|Interval h=24","Scaling bounds|scale|Resource|Minimum=1|Maximum=4","CPU target|autoscale|Resource|Percent=60","Apply CPU load|load|Resource|Percent=90"}},
        {"Observability",new[]{"Set CPU alarm|alarm|Resource|Percent=80","Set CPU load|load|Resource|Percent=90","Sample after|tick|Hours=1","Health check|probe|Origin"}},
        {"Costs",new[]{"Budget alert|budget|Credits=100","Record traffic|transfer|Resource|GiB=10","Advance clock|tick|Hours=24"}},
        {"Recovery",new[]{"Configure replication|replicate|Database|Replica","Automatic failover|failover|Database|Replica|Delay h=1|RTO h=2|RPO h=1","Region outage|fail|Region","Restore region|recover|Region","Advance clock|tick|Hours=1","Restore snapshot|restore|Resource|Region"}}
    };
    static ComboBox SimChoice(int width){return new ComboBox{Width=width,DropDownStyle=ComboBoxStyle.DropDownList};}
    readonly ComboBox areaChoice=SimChoice(185),toolChoice=SimChoice(255);
    readonly FlowLayoutPanel simFields=new FlowLayoutPanel{AutoSize=true,MaximumSize=new Size(625,0)};
    readonly List<Control> args=new List<Control>();
    readonly Label toolMessage=Lesson(),toolContext=Lesson();
    readonly ListView servicesTable=new ListView{View=View.Details,FullRowSelect=true,Height=205,Width=620};
    readonly TextBox activity=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Width=620,Height=95};
    string[] CurrentTool(){return toolsByArea[areaChoice.Text][toolChoice.SelectedIndex].Split('|');}
    void DrawFields(){
        if(toolChoice.SelectedIndex<0)return;
        simFields.SuspendLayout();args.Clear();
        while(simFields.Controls.Count>0)simFields.Controls[0].Dispose();
        var fields=CurrentTool().Skip(2).ToArray();
        foreach(var field in fields){
            var parts=field.Split('=');var name=parts[0];
            var slot=new Panel{Width=145,Height=56,Margin=new Padding(2)};
            slot.Controls.Add(new Label{Text=name,AutoSize=true,Left=1,Top=1,ForeColor=Redwood.Muted});
            Control input;
            if(parts.Length==2)input=new TextBox{Text=parts[1]};
            else{
                var select=SimChoice(140);select.DropDownWidth=230;
                var options=sim.Options(name).ToArray();select.Items.AddRange(options);
                if(options.Length>0)select.SelectedIndex=(name=="Replica"||name=="Peer"||args.Any(c=>c.AccessibleName==name))&&options.Length>1?1:0;
                input=select;
            }
            input.AccessibleName=name;input.SetBounds(1,24,139,27);
            slot.Controls.Add(input);simFields.Controls.Add(slot);args.Add(input);
        }
        Redwood.Inputs(simFields);simFields.ResumeLayout(true);
        toolMessage.Text=args.Any(c=>c.Text=="")?"Create the missing resources first or load the example in Project plan.":"Preview the effect before applying. Use only simulated values.";
        toolMessage.ForeColor=Redwood.Muted;
    }
    void RefreshPlatform(){
        if(areaChoice.SelectedIndex<0)return;
        toolContext.Text=simName+"     /     "+sim.Actor+" ("+sim.Role+")     /     h"+sim.Hour+"     /     "+sim.Total.ToString("F4")+" credits";
        servicesTable.BeginUpdate();servicesTable.Items.Clear();
        foreach(var row in sim.Rows(areaChoice.Text).Take(2000))servicesTable.Items.Add(new ListViewItem(row));
        servicesTable.EndUpdate();
        activity.Lines=sim.Events.AsEnumerable().Reverse().Take(100).ToArray();
        DrawFields();
    }
    void ServiceAction(bool apply){
        try{
            if(dirty)throw new Exception("Apply or discard the draft in Project plan first.");
            if(args.Any(c=>string.IsNullOrWhiteSpace(c.Text)||c.Text.Any(char.IsWhiteSpace)))throw new Exception("Fill all fields with single values.");
            string line=CurrentTool()[1]+" "+string.Join(" ",args.Select(c=>c.Text));
            var next=SimProject.Parse(sim.Source+"\r\n"+line);
            string outcome=string.Join("  •  ",next.Events.Skip(sim.Events.Count).Take(3));
            string delta="Rate "+sim.Rate.ToString("F4")+" → "+next.Rate.ToString("F4")+" per hour";
            if(apply){
                var values=args.Select(c=>c.Text).ToArray();
                StoreParsed(next);RefreshPlatform();
                for(int i=0;i<args.Count;i++)args[i].Text=values[i];
            }
            if(CurrentTool()[1]=="reconcile"||CurrentTool()[1]=="want"){
                int count=next.Rows("Automation").Count(r=>r[0]=="Desired state"&&r[2]!="In sync");
                delta+="   •   Drift   "+count;
            }
            toolMessage.Text=(apply?"Applied   ":"Preview   ")+outcome+"\r\n"+delta;
            toolMessage.ForeColor=outcome.Contains("ALERT")?Redwood.Red:Redwood.Link;
        }catch(Exception e){toolMessage.ForeColor=Redwood.Red;toolMessage.Text=e.Message;}
    }
    void BuildPlatform(){
        var page=Page("simtools","Services");
        page.Controls.Add(toolContext);
        var row=SimLine(page);
        areaChoice.AccessibleName="Service area";toolChoice.AccessibleName="Operation";
        row.Controls.Add(areaChoice);row.Controls.Add(toolChoice);
        areaChoice.Items.AddRange(toolsByArea.Keys.ToArray());
        areaChoice.SelectedIndexChanged+=(s,e)=>{
            toolChoice.Items.Clear();
            toolChoice.Items.AddRange(toolsByArea[areaChoice.Text].Select(t=>t.Split('|')[0]).ToArray());
            toolChoice.SelectedIndex=0;RefreshPlatform();
        };
        toolChoice.SelectedIndexChanged+=(s,e)=>DrawFields();
        Add(row,"Syntax",()=>{
            var t=CurrentTool();
            MessageBox.Show(this,t[1]+" "+string.Join(" ",t.Skip(2).Select(v=>"<"+v.Split('=')[0]+">"))+
                "\r\n\r\nCopy the command below into a project plan to replay this action.\r\n"+
                t[1]+" "+string.Join(" ",args.Select(c=>c.Text)),t[0]);
        });
        page.Controls.Add(simFields);
        var actions=SimLine(page);
        Add(actions,"Preview",()=>ServiceAction(false));Add(actions,"Apply",()=>ServiceAction(true),true);
        Add(actions,"Project plan",()=>Navigate("simplan"));
        page.Controls.Add(toolMessage);
        servicesTable.Columns.Add("Type",125);servicesTable.Columns.Add("Resource",185);servicesTable.Columns.Add("Status",450);
        TableStyle(servicesTable);page.Controls.Add(servicesTable);page.Controls.Add(activity);
        Action adjust=()=>{activity.Width=servicesTable.Width=Math.Max(610,page.ClientSize.Width-75);};
        page.Resize+=(s,e)=>adjust();page.VisibleChanged+=(s,e)=>adjust();
        areaChoice.SelectedIndex=0;
    }
}
