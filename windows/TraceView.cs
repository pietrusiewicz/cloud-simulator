using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

sealed partial class SimProject {
    internal IEnumerable<Finding> TraceWeb(string host,string path){
        if(!Permitted("http",host)){yield return new Finding(Actor,"Denied","This role cannot send the request.");yield break;}
        string origin;
        if(!dns.TryGetValue(host,out origin)){yield return new Finding("DNS","Missing","Create a record for "+host);yield break;}
        yield return new Finding("DNS","OK",host+" → "+origin);
        string denied;
        if(denyPath.TryGetValue(host,out denied)&&denied==path){
            yield return new Finding("WAF","403","The configured rule rejects /"+path+".");yield break;
        }
        yield return new Finding("WAF","OK","The path /"+path+" is allowed.");
        string key=host+"/"+path;
        int end;
        if(expires.TryGetValue(key,out end)&&Hour<end){
            yield return new Finding("Cache","OK","Hit from "+cache[key]+" until hour "+end+". No origin call.");
            yield break;
        }
        yield return new Finding("Cache","OK",ttl.ContainsKey(host)&&ttl[host]>0?"Miss. The next request will contact the origin.":"Caching is disabled.");
        if(!CanServe(origin)&&standby.ContainsKey(host)){
            origin=standby[host];yield return new Finding("Fallback","OK","Primary unavailable. Fallback target "+origin+".");
        }
        string pool;
        if(balances.TryGetValue(origin,out pool)){
            var ready=ReadyPool(pool);
            if(ready.Length==0){yield return new Finding("Balancer","503","No healthy backend in "+pool+".");yield break;}
            int cursor;cursors.TryGetValue(origin,out cursor);
            origin=ready[cursor%ready.Length].Name;
            yield return new Finding("Balancer","OK",ready.Length+" healthy. Next backend "+origin+".");
        }
        Node n;
        if(!Nodes.TryGetValue(origin,out n)){yield return new Finding("Origin","Missing","The target "+origin+" no longer exists.");yield break;}
        if(n.Kind=="function"&&Healthy(n)&&!Permitted("invoke",n.Name)){
            yield return new Finding(n.Name,"Denied","This identity cannot invoke the function.");yield break;
        }
        yield return Endpoint(n);
        if(Healthy(n)&&!AvailableService(n))yield return new Finding("Dependency","503",DependencyError(n));
    }
    Node[] ReadyPool(string name){
        return Nodes.Values.Where(n=>n.Pool==name&&AvailableService(n)).OrderBy(n=>n.Name,StringComparer.Ordinal).ToArray();
    }
}

partial class Manager {
    readonly Panel traceStrip=new Panel{Width=610,Height=88,BackColor=Redwood.Surface};
    readonly TextBox inspectPath=new TextBox{Width=152,Text="index",AccessibleName="HTTP path token"};
    readonly ComboBox inspectHost=SimChoice(170);
    SimProject.Finding[] shownChecks=new SimProject.Finding[0];
    SimProject.Finding[] ChecksFor(SimProject model){
        if(inspectMode.SelectedIndex==2){
            if(inspectHost.SelectedIndex<0||inspectPath.Text.Trim()=="")return new SimProject.Finding[0];
            return model.TraceWeb(inspectHost.Text,inspectPath.Text.Trim()).ToArray();
        }
        if(inspectMode.SelectedIndex==1)return model.Nodes.Count==0?new SimProject.Finding[0]:model.Trace(inspectFrom.Text,inspectTo.Text).ToArray();
        return model.Findings().ToArray();
    }
    void DrawPath(object sender,PaintEventArgs e){
        if(shownChecks.Length==0||inspectMode.SelectedIndex==0)return;
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int width=traceStrip.ClientSize.Width/shownChecks.Length;
        using(var path=new Pen(Redwood.Line,2))
            g.DrawLine(path,width/2,24,width/2+width*(shownChecks.Length-1),24);
        for(int i=0;i<shownChecks.Length;i++){
            int cx=width*i+width/2;
            var step=shownChecks[i];
            var color=step.Result=="OK"?Redwood.Green:Redwood.Red;
            using(var dot=new SolidBrush(color))g.FillEllipse(dot,cx-11,13,22,22);
            var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g,(i+1).ToString(),menuFont,new Rectangle(cx-12,11,24,25),Redwood.Name=="KP Dark"?Color.Black:Color.White,flags);
            TextRenderer.DrawText(g,step.Item,menuBold,new Rectangle(i*width,39,width,21),Redwood.Ink,flags);
            TextRenderer.DrawText(g,step.Result,menuFont,new Rectangle(i*width,60,width,21),color,flags);
        }
    }
    void SetupPath(FlowLayoutPanel page,FlowLayoutPanel tools){
        tools.Controls.Add(inspectHost);tools.Controls.Add(inspectPath);
        inspectHost.SelectedIndexChanged+=(s,e)=>{if(!fillingDiagnosis)RefreshDiagnosis();};
        inspectPath.TextChanged+=(s,e)=>{if(!fillingDiagnosis)RefreshDiagnosis();};
        traceStrip.Paint+=DrawPath;traceStrip.Resize+=(s,e)=>traceStrip.Invalidate();
        traceStrip.Cursor=Cursors.Hand;
        traceStrip.Click+=(s,e)=>{
            if(shownChecks.Length==0)return;
            int x=traceStrip.PointToClient(Cursor.Position).X;
            int i=Math.Max(0,Math.Min(shownChecks.Length-1,x*shownChecks.Length/Math.Max(1,traceStrip.Width)));
            findings.SelectedItems.Clear();findings.Items[i].Selected=true;findings.Items[i].EnsureVisible();
            findings.Focus();
        };
        page.Controls.Add(traceStrip);
    }
}
