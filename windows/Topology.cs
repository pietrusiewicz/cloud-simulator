using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    sealed class Diagram:Panel {
        internal Diagram(){DoubleBuffered=true;Width=644;}
    }
    readonly Diagram map=new Diagram();
    readonly Dictionary<Rectangle,Resource> nodes=new Dictionary<Rectangle,Resource>();
    readonly Label inspector=new Label{AutoSize=true,MaximumSize=new Size(633,0),Margin=new Padding(5,8,0,9)};
    Resource focusNode;
    bool mapVisible;
    string mapFingerprint;
    void BuildTopology(){
        var page=Page("map","Infrastructure topology");
        Note(page,"Select a map item to inspect its status. Lines show resource assignments. Select a subnet to view its routes.");
        var actions=new FlowLayoutPanel{AutoSize=true,MaximumSize=new Size(644,0)};page.Controls.Add(actions);
        Add(actions,"Test route",Probe,true);
        Add(actions,"Connect VM",()=>{ConnectDialog();RebuildMap();});
        Add(actions,"Edit routes",()=>Navigate("routes"));
        Add(actions,"Firewall",()=>Navigate("firewall"));
        page.Controls.Add(inspector);page.Controls.Add(map);
        map.Paint+=(s,e)=>PaintMap(e.Graphics);
        map.MouseClick+=(s,e)=>{
            var hit=nodes.FirstOrDefault(x=>x.Key.Contains(e.Location));
            focusNode=hit.Value;DescribeNode();map.Invalidate();
        };
        map.Cursor=Cursors.Hand;
        refreshCloud["map"]=RebuildMap;
        var monitor=InventoryPage("monitor","Monitoring","IPv4 packets forwarded or dropped by the local switch since the last VM startup.",
            "VM|State|Address|Sent|Dropped",new[]{157,111,145,101,107},v=>{
                foreach(var m in Vms){
                    var id=Infrastructure.Key(m);var nic=cloud.Nic(id);var lan=m.Lan;
                    v.Row(new Resource{Id=id},m.Name,m.State,nic==null?"—":nic.Value,lan==null?"—":lan.Passed.ToString(),lan==null?"—":lan.Dropped.ToString());
                }
            });
        monitor.Button("Refresh",()=>{});
        monitor.Button("Test route",Probe);
        monitor.Table.SelectedIndexChanged+=(s,e)=>{
            if(monitor.Table.SelectedItems.Count==0)return;
            var m=FindVm(monitor.Selected().Id);
            if(m!=null)monitor.Status.Text=LocationOf(Infrastructure.Key(m))+"\r\n"+(m.Lan==null?"No active VCN interface":m.Lan.Last);
        };
        Add(monitor.Actions,"Topology",()=>Navigate("map"));
    }
    string MapState(){return String.Join("|",Vms.Select(m=>Infrastructure.Key(m)+m.State));}
    void RebuildMap(){
        mapFingerprint=MapState();nodes.Clear();int y=8;
        Action<int,Resource> node=(x,n)=>nodes.Add(new Rectangle(x,y,150,55),n);
        Action<Machine> machine=m=>{
            string id=Infrastructure.Key(m);
            node(326,new Resource{Id=id,Kind="vm",Name=m.Name,Value=m.State});
            node(485,new Resource{Kind="boot",Name="Boot disk",Value=m.Disk+" GiB",Target=id});
            y+=65;
            foreach(var vol in cloud.Of("volume").Where(n=>n.Target==id)){node(485,vol);y+=65;}
        };
        foreach(var net in cloud.Of("vcn")){
            node(8,net);int top=y;
            foreach(var sub in cloud.Of("subnet").Where(n=>n.Parent==net.Id)){
                int row=y;node(167,sub);
                foreach(var m in Vms.Where(m=>{var n=cloud.Nic(Infrastructure.Key(m));return n!=null&&n.Parent==sub.Id;}))machine(m);
                if(row==y)y+=65;
            }
            foreach(var g in cloud.Of("gateway").Where(g=>g.Parent==net.Id)){node(167,g);y+=65;}
            if(y==top)y+=65;
            y+=8;
        }
        foreach(var m in Vms.Where(m=>cloud.Nic(Infrastructure.Key(m))==null)){
            node(167,new Resource{Kind="offline",Name="No VCN",Value=LocationOf(Infrastructure.Key(m))});machine(m);
        }
        foreach(var n in cloud.Of("volume").Where(n=>n.Target=="").Concat(cloud.Of("bucket")).Concat(cloud.Of("snapshot"))){
            node(8,n);y+=65;
        }
        map.Height=Math.Max(65,y);focusNode=null;DescribeNode();map.Invalidate();
    }
    void DescribeNode(){
        var n=focusNode;
        if(n==null){inspector.Text=nodes.Count==0?"Create a VCN or instance to get started.":"VCN   →   Subnet   →   Instance   →   Disks";return;}
        string detail=Subtitle(n);
        if(n.Kind=="vm"){
            var vm=FindVm(n.Id);var nic=cloud.Nic(n.Id);
            detail=LocationOf(n.Id)+"   •   "+vm.State+"   •   "+(nic==null?"No VCN":nic.Value);
            if(vm.Lan!=null)detail+="\r\n"+vm.Lan.Last+"   •   Sent "+vm.Lan.Passed+"   •   Dropped "+vm.Lan.Dropped;
        }else if(n.Kind=="subnet"){
            var targets=cloud.Of("route").Where(r=>r.Parent==n.Id).Select(r=>cloud.Label(r.Target)).ToArray();
            detail=n.Value+"   •   "+(n.Public?"Public":"Private")+"   •   Routes → "+(targets.Length==0?"none":String.Join(", ",targets));
        }
        inspector.Text=n.Name+"   /   "+detail;
    }
    string Subtitle(Resource n){
        switch(n.Kind){
            case "vcn":return "VCN • "+n.Value;
            case "subnet":return n.Value;
            case "vm":var nic=cloud.Nic(n.Id);return n.Value+(nic==null?"":" • "+nic.Value);
            case "volume":return n.Size+" GiB • "+(n.Target==""?"Available":"VirtIO");
            case "snapshot":return "Snapshot • "+n.Size+" GiB";
            case "bucket":return "Bucket • "+n.Zone;
            case "gateway":return n.Public?"Internet GW":"NAT";
            default:return n.Value;
        }
    }
    void PaintMap(Graphics g){
        using(var line=new Pen(Redwood.Muted,1))
        using(var bold=new Font(Font,FontStyle.Bold))
        using(var small=new Font(Font.FontFamily,8)){
            var previous=new Rectangle[4];
            foreach(var pair in nodes.OrderBy(p=>p.Key.Top).ThenBy(p=>p.Key.Left)){
                var rect=pair.Key;var n=pair.Value;int col=(rect.Left-8)/159;
                previous[col]=rect;
                if(col>0&&n.Kind!="offline"){
                    var parent=previous[col-1];
                    int x=rect.Left-5,y=parent.Top+27;
                    g.DrawLines(line,new[]{new Point(parent.Right,y),new Point(x,y),new Point(x,rect.Top+27),new Point(rect.Left,rect.Top+27)});
                }
                using(var brush=new SolidBrush(n==focusNode?Redwood.Active:Redwood.Surface))g.FillRectangle(brush,rect);
                using(var edge=new Pen(n==focusNode?Redwood.Accent:Redwood.Line))g.DrawRectangle(edge,rect);
                var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(g,n.Name,bold,new Rectangle(rect.X+5,rect.Y+7,140,21),Redwood.Ink,flags);
                TextRenderer.DrawText(g,Subtitle(n),small,new Rectangle(rect.X+5,rect.Y+30,140,20),n.Value=="Running"?Redwood.Green:Redwood.Muted,flags);
            }
        }
    }
}
