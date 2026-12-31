using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A training appendix, not a Zabbix client or a real terminal.
// All hosts, timestamps, logs, metrics and actions are deterministic examples.
sealed class MonitoringLab {
    internal sealed class Check {
        internal readonly string Name,Before,After;
        internal readonly bool Required;
        internal Check(string name,string before,string after,bool required=true){Name=name;Before=before;After=after;Required=required;}
    }
    internal sealed class Scenario {
        internal readonly string Title,Alert,Host,Metric,Unit,Remedy,WrongRemedy,Notes;
        internal readonly int Limit;
        internal readonly int[] Values;
        internal readonly Check[] Checks;
        internal Scenario(string title,string alert,string host,string metric,string unit,int limit,int[] values,
            string remedy,string wrong,string notes,params Check[] checks){
            Title=title;Alert=alert;Host=host;Metric=metric;Unit=unit;Limit=limit;Values=values;
            Remedy=remedy;WrongRemedy=wrong;Notes=notes;Checks=checks;
        }
    }
    internal static readonly Scenario[] Scenarios={
        new Scenario("Web backend / full filesystem","HTTP 502 • backend unavailable","web-01","Disk usage","%",95,
            new[]{62,65,68,71,79,86,96,100},
            "Stop log flood, rotate safely and restart backend",
            "Restart nginx without checking backend",
            "DNS and nginx were working. The application service stopped because repetitive errors filled the filesystem. Preserve evidence, stop the source, rotate logs safely; verify HTTP 200 and available space. This is a simulated case, not a real server.",
            new Check("dig app.lab","app.lab. 60 IN A 10.0.10.11","app.lab. 60 IN A 10.0.10.11",false),
            new Check("curl -I https://app.lab","HTTP/1.1 502 Bad Gateway","HTTP/1.1 200 OK"),
            new Check("systemctl status gunicorn","gunicorn.service: failed (exit-code)","gunicorn.service: active (running)"),
            new Check("df -h","Filesystem     Size Used Avail Use% Mounted on\r\n/dev/vda1       20G  20G    0G 100% /","/dev/vda1       20G  8.0G  12G 40% /"),
            new Check("du /var/log; tail application.log","18G /var/log/app.log\r\nRepeated failed upstream writes; No space left on device","Log flood stopped; file rotated and retained")),
        new Scenario("MongoDB / high latency","MongoDB response time above threshold","mongo-01","Query latency","ms",200,
            new[]{32,35,48,65,122,208,355,460},
            "Stop runaway test workload and fix missing index",
            "Restart Zabbix agent without addressing query load",
            "The database was reachable but a test workload used collection scans. Inspect query execution and resource pressure, stop the workload, apply an appropriate index in the lab, then verify latency and application response. This is not a real database.",
            new Check("ping mongo-01","4 packets received; 0% packet loss","4 packets received; 0% packet loss",false),
            new Check("mongostat","query/s 340  conn 68   dirty 12%  used 75%","query/s 40   conn 12   dirty 2%   used 28%"),
            new Check("show slow query sample","COLLSCAN on incidents.createdAt; docsExamined=50000; nReturned=25","IXSCAN on incidents.createdAt; docsExamined=25; nReturned=25"),
            new Check("curl -I https://desk.lab","HTTP/1.1 200 OK; simulated response 460 ms","HTTP/1.1 200 OK; simulated response 35 ms"))
    };
    internal int Index {get;private set;}
    internal Scenario Current {get{return Scenarios[Index];}}
    internal readonly HashSet<int> Observed=new HashSet<int>();
    internal readonly List<string> History=new List<string>();
    internal bool Acknowledged {get;private set;}
    internal bool Mitigated {get;private set;}
    internal bool Verified {get;private set;}
    internal bool SolutionViewed {get;private set;}
    internal string Status {get{return Verified?"RESOLVED":Mitigated?"RECOVERY UNVERIFIED":Acknowledged?"ACKNOWLEDGED":"PROBLEM";}}
    internal int Value {get{return Mitigated?(Index==0?40:35):Current.Values.Last();}}
    internal int[] Trend {get{return Mitigated?Current.Values.Concat(new[]{Value,Value}).ToArray():Current.Values;}}
    internal int EvidenceCount {get{return Current.Checks.Select((c,i)=>new{c,i}).Count(x=>x.c.Required&&Observed.Contains(x.i));}}
    internal int RequiredCount {get{return Current.Checks.Count(x=>x.Required);}}
    internal bool ReadyToRemediate {get{return Acknowledged&&EvidenceCount==RequiredCount&&!Mitigated;}}
    internal MonitoringLab(){Reset(0);}
    internal void Record(string s){History.Add(s);}
    internal void Reset(int i){
        if(i<0||i>=Scenarios.Length)throw new ArgumentOutOfRangeException("i");
        Index=i;Observed.Clear();History.Clear();Acknowledged=Mitigated=Verified=SolutionViewed=false;
        Record("ALERT: "+Current.Alert+" | "+Current.Host);
    }
    internal void Acknowledge(){
        if(Acknowledged||Verified)return;Acknowledged=true;Record("Acknowledged by operator.");
    }
    internal string Inspect(int i){
        if(i<0||i>=Current.Checks.Length)throw new ArgumentOutOfRangeException("i");
        var c=Current.Checks[i];Observed.Add(i);string output=Mitigated?c.After:c.Before;
        Record("> "+c.Name+"\r\n"+output);return output;
    }
    internal bool Act(string action){
        if(Verified||Mitigated)return false;
        if(action!=Current.Remedy){Record("Action did not resolve the cause. "+Current.Alert);return false;}
        if(!ReadyToRemediate){Record("Collect the required evidence and acknowledge the alert first.");return false;}
        Mitigated=true;Record("Mitigation applied in simulation. Verify recovery before resolving.");return true;
    }
    internal bool Verify(){
        if(Verified)return true;
        if(!Mitigated||Value>=Current.Limit){Record("Recovery check failed; problem remains active.");return false;}
        Verified=true;Record("Recovery verified: "+Current.Metric+" "+Value+" "+Current.Unit+"; HTTP 200. Incident resolved.");return true;
    }
    internal string ShowSolution(){SolutionViewed=true;return Current.Notes;}
    internal static void SelfTest(){
        var x=new MonitoringLab();
        for(int s=0;s<Scenarios.Length;s++){
            x.Reset(s);var c=x.Current;
            if(x.Status!="PROBLEM"||x.Value<c.Limit||x.Verify())throw new Exception("Initial alert");
            if(x.Act(c.Remedy)||x.Act(c.WrongRemedy))throw new Exception("Premature/wrong action");
            x.Acknowledge();if(x.Status!="ACKNOWLEDGED")throw new Exception("Ack");
            if(x.ShowSolution().Length==0||x.ReadyToRemediate||x.Verified)throw new Exception("Solution cannot solve incident");
            for(int i=0;i<c.Checks.Length;i++)x.Inspect(i);
            if(!x.ReadyToRemediate||!x.Act(c.Remedy)||x.Verified||x.Value>=c.Limit)throw new Exception("Mitigation");
            if(!x.Verify()||x.Status!="RESOLVED"||!x.Inspect(1).Equals(c.Checks[1].After))throw new Exception("Verify recovery");
            x.Reset(s);if(x.History.Count!=1||x.Observed.Count!=0||x.SolutionViewed||x.Acknowledged||x.Mitigated||x.Verified)throw new Exception("Reset");
        }
        Console.WriteLine("OK two monitoring incidents: alert, evidence, wrong action, mitigation, recovery, reset");
    }
}

partial class Manager {
    readonly MonitoringLab noc=new MonitoringLab();
    readonly ComboBox nocScenario=new ComboBox{Width=320,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Monitoring scenario"};
    readonly ComboBox nocCheck=new ComboBox{Width=290,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Diagnostic check"};
    readonly ComboBox nocAction=new ComboBox{Width=470,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Mitigation action"};
    readonly Label nocStatus=Lesson(),nocEvidence=Lesson(),nocCase=Lesson(),nocChartTitle=Lesson();
    readonly ListView nocHosts=new ListView{Width=620,Height=136,View=View.Details,FullRowSelect=true,MultiSelect=false,AccessibleName="Simulated hosts"};
    readonly ListView nocAlerts=new ListView{Width=620,Height=100,View=View.Details,FullRowSelect=true,MultiSelect=false,AccessibleName="Problems"};
    readonly Panel nocChart=new Panel{Width=620,Height=144,BackColor=Redwood.Surface,AccessibleName="Simulated metric trend"};
    readonly TextBox nocLog=new TextBox{ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,Width=620,Height=145,AccessibleName="Incident history"};
    Button nocAck,nocInspect,nocFix,nocVerify;
    void RenderMonitoring(){
        var c=noc.Current;
        nocStatus.Text=noc.Status+"   •   "+c.Host+"   •   "+c.Alert;
        nocStatus.ForeColor=noc.Verified?Redwood.Green:noc.Mitigated?Redwood.Link:Redwood.Red;
        nocEvidence.Text="Diagnostic evidence: "+noc.EvidenceCount+" / "+noc.RequiredCount+" required checks     |     "+(noc.Acknowledged?"Acknowledged":"Not acknowledged");
        nocChartTitle.Text=c.Metric+"    "+noc.Value+" "+c.Unit+"    •    Trigger threshold: "+c.Limit+" "+c.Unit;
        nocHosts.Items.Clear();nocAlerts.Items.Clear();
        foreach(string host in new[]{"zabbix-01","web-01","mongo-01"}){
            bool affected=host==c.Host&&!noc.Verified;
            var row=new ListViewItem(new[]{host,"Available",host==c.Host?noc.Value+" "+c.Unit:"Normal",affected?(noc.Mitigated?"Recovery":"Problem"):"OK"});
            row.ForeColor=affected?Redwood.Red:Redwood.Green;nocHosts.Items.Add(row);
        }
        var alert=new ListViewItem(new[]{noc.Verified?"Info":"High",c.Alert,noc.Status});
        alert.ForeColor=noc.Verified?Redwood.Green:Redwood.Red;nocAlerts.Items.Add(alert);
        nocLog.Text=string.Join("\r\n\r\n",noc.History);
        nocLog.SelectionStart=nocLog.TextLength;nocLog.ScrollToCaret();
        nocAck.Enabled=!noc.Acknowledged;nocInspect.Enabled=nocCheck.SelectedIndex>=0;
        nocFix.Enabled=!noc.Mitigated&&nocAction.SelectedIndex>=0;nocVerify.Enabled=!noc.Verified;
        nocChart.Invalidate();
    }
    void ResetMonitoring(int i){
        noc.Reset(i);nocCase.Text="Case notes are hidden. Reveal the explanation only when needed.";
        nocCheck.Items.Clear();nocCheck.Items.AddRange(noc.Current.Checks.Select(x=>x.Name).ToArray());nocCheck.SelectedIndex=0;
        nocAction.Items.Clear();
        string[] actions=i%2==0?new[]{noc.Current.WrongRemedy,noc.Current.Remedy}:new[]{noc.Current.Remedy,noc.Current.WrongRemedy};
        nocAction.Items.AddRange(actions);nocAction.SelectedIndex=0;RenderMonitoring();
    }
    void BuildMonitoringLab(){
        var page=Page("simmonitor","NOC / Monitoring Lab");
        Note(page,"Zabbix-inspired training appendix • Offline simulation only. No actual Zabbix server, real command execution or saved project changes. Select an incident, gather evidence, apply a simulated fix and verify recovery.");
        var catalog=SimLine(page);catalog.Controls.Add(nocScenario);Add(catalog,"Reset incident",()=>ResetMonitoring(nocScenario.SelectedIndex));
        page.Controls.Add(nocStatus);
        nocHosts.Columns.Add("Host",135);nocHosts.Columns.Add("Agent",100);nocHosts.Columns.Add("Metric",115);nocHosts.Columns.Add("Health",120);
        page.Controls.Add(nocHosts);FitTable(page,nocHosts);
        nocAlerts.Columns.Add("Severity",80);nocAlerts.Columns.Add("Problem",310);nocAlerts.Columns.Add("State",165);
        page.Controls.Add(nocAlerts);FitTable(page,nocAlerts);
        page.Controls.Add(nocChartTitle);page.Controls.Add(nocChart);
        nocChart.Paint+=(s,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;var trend=noc.Trend;
            var left=46f;var top=12f;var w=Math.Max(10f,nocChart.Width-left-26);var h=nocChart.Height-38f;
            float max=Math.Max(noc.Current.Limit,trend.Max())*1.14f;
            Func<int,float> yy=v=>top+h-(v/max)*h;
            using(var axis=new Pen(Redwood.Line,1))for(int i=0;i<5;i++){float y=top+h*i/4f;g.DrawLine(axis,left,y,left+w,y);}
            using(var threshold=new Pen(Redwood.Red,1.5f)){threshold.DashStyle=DashStyle.Dash;var y=yy(noc.Current.Limit);g.DrawLine(threshold,left,y,left+w,y);}
            var points=trend.Select((v,i)=>new PointF(left+i*w/(trend.Length-1),yy(v))).ToArray();
            using(var p=new Pen(Redwood.Accent,2.7f))g.DrawLines(p,points);
            using(var brush=new SolidBrush(Redwood.Accent))foreach(var v in points)g.FillEllipse(brush,v.X-3,v.Y-3,6,6);
            using(var ink=new SolidBrush(Redwood.Muted)){
                g.DrawString(((int)max).ToString(),Font,ink,3,top);g.DrawString("0",Font,ink,18,top+h-9);
                g.DrawString("Earlier samples",Font,ink,left,top+h+3);g.DrawString("Current",Font,ink,left+w-49,top+h+3);
            }
        };
        page.Controls.Add(nocEvidence);
        var actions=SimLine(page);nocAck=Add(actions,"Acknowledge",()=>{noc.Acknowledge();RenderMonitoring();});
        actions.Controls.Add(nocCheck);nocInspect=Add(actions,"Run check",()=>{noc.Inspect(nocCheck.SelectedIndex);RenderMonitoring();},true);
        var fix=SimLine(page);fix.Controls.Add(nocAction);nocFix=Add(fix,"Apply action",()=>{noc.Act((string)nocAction.SelectedItem);RenderMonitoring();});
        var end=SimLine(page);nocVerify=Add(end,"Verify recovery",()=>{noc.Verify();RenderMonitoring();},true);
        Add(end,"Read case explanation",()=>{nocCase.Text=noc.ShowSolution();});
        page.Controls.Add(nocCase);page.Controls.Add(nocLog);
        Note(page,"Handover: write your own note (alert, impact, tests/results, fix and verification) in your Wiki. Nothing is exported automatically.");
        Action fit=()=>{nocLog.Width=nocChart.Width=Math.Max(610,page.ClientSize.Width-75);};
        page.Resize+=(s,e)=>fit();page.VisibleChanged+=(s,e)=>{if(page.Visible){fit();RenderMonitoring();}};
        nocScenario.Items.AddRange(MonitoringLab.Scenarios.Select(x=>x.Title).ToArray());
        nocScenario.SelectedIndexChanged+=(s,e)=>{if(nocScenario.SelectedIndex>=0)ResetMonitoring(nocScenario.SelectedIndex);};
        nocScenario.SelectedIndex=0;fit();
    }
    void CheckMonitoringLab(){
        MonitoringLab.SelfTest();
        string old=sim.Source;int oldVms=machineRows.Count;
        Visit("simmonitor");
        nocScenario.SelectedIndex=0;ResetMonitoring(0);Expect(nocAlerts.Items.Count==1&&nocHosts.Items.Count==3,"monitoring dashboard");
        nocAck.PerformClick();for(int i=0;i<nocCheck.Items.Count;i++){nocCheck.SelectedIndex=i;nocInspect.PerformClick();}
        nocAction.SelectedItem=noc.Current.WrongRemedy;nocFix.PerformClick();Expect(!noc.Mitigated,"wrong action");
        nocAction.SelectedItem=noc.Current.Remedy;nocFix.PerformClick();Expect(noc.Mitigated&&!noc.Verified,"unverified recovery");
        nocVerify.PerformClick();Expect(noc.Verified&&nocAlerts.Items[0].SubItems[2].Text=="RESOLVED","incident recovery");
        CaptureCloud("monitoring-recovered");
        nocScenario.SelectedIndex=1;Expect(!noc.Verified&&noc.Value==460&&noc.History.Count==1,"scenario isolation");
        CaptureCloud("monitoring-mongodb");
        Expect(sim.Source==old&&machineRows.Count==oldVms,"existing labs unchanged");
        Visit("simulation");Console.WriteLine("OK monitoring UI, recovery, switching and isolated state");
    }
}
