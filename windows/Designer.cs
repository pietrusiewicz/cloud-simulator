using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Manager {
    sealed class DrawingSurface:Panel {
        internal DrawingSurface(){DoubleBuffered=true;ResizeRedraw=true;TabStop=true;AllowDrop=true;}
    }
    readonly DrawingSurface surface=new DrawingSurface{AccessibleName="Infrastructure canvas",Width=640,Height=380,BorderStyle=BorderStyle.FixedSingle};
    readonly Label designInfo=Lesson();
    readonly ComboBox designMode=SimChoice(112);
    DesignGraph diagram;
    float zoom=1;
    bool didDrag;
    Point pan,press,oldPan,oldTile;
    bool moving,panning;
    string picking="",designProject;
    Point World(Point p){return new Point((int)((p.X-pan.X)/zoom),(int)((p.Y-pan.Y)/zoom));}
    void ZoomAt(float value,Point p){
        var at=World(p);zoom=Math.Max(.04f,Math.Min(3,value));
        pan=new Point(p.X-(int)(at.X*zoom),p.Y-(int)(at.Y*zoom));surface.Invalidate();
    }
    void FitCanvas(){
        if(diagram==null)return;
        zoom=Math.Max(.001f,Math.Min(1.25f,Math.Min((surface.Width-6f)/diagram.Width,(surface.Height-6f)/diagram.Height)));
        pan=new Point((int)(surface.Width-diagram.Width*zoom)/2,3);surface.Invalidate();
    }
    void LoadCanvas(bool fit){
        moving=panning=false;
        var chosen=diagram==null?"":diagram.Selected;
        diagram=new DesignGraph(sim,simName);
        if(designProject==simName)diagram.Selected=chosen;else fit=true;
        designProject=simName;picking="";
        if(fit)FitCanvas();
        designInfo.Text=diagram.Tiles.Count==0?"Drag a tool into the diagram or select Templates.":"Move a tile, drag the background to pan, or use Connect and select two tiles.";
        surface.Invalidate();
    }
    void DesignRun(string command,bool fit=false){
        RunSim(command);LoadCanvas(fit);
        designInfo.Text=sim.Events.LastOrDefault()??"Saved";
    }
    static string Place(string id,Point p){
        return "position "+id+" "+Math.Max(20,Math.Min(60000,p.X))+" "+Math.Max(88,Math.Min(150000,p.Y));
    }
    void DesignAdd(string kind,Point? drop){
        using(var d=new Editor(this,"Add "+kind)){
            int next=1;
            while(diagram.Tiles.Any(t=>t.Id==kind+next))next++;
            var name=d.Input("Name",kind+next);
            Func<string> target=null,regionPick=null;
            NumericUpDown cpus=null,ram=null,net=null;
            if(kind=="dns"||kind=="lb"){
                var list=sim.Options(kind=="dns"?"Origin":"Pool").ToArray();
                if(list.Length==0)throw new Exception("Create an instance pool first.");
                target=d.SelectOne(kind=="dns"?"Origin":"Backend pool",Choices(list));
            }else{
                regionPick=d.SelectOne("Region",Choices(Infrastructure.Regions));
                net=d.Number("Subnet 10.0.x.0/24",1,255);
                cpus=d.Number("vCPU",2,128);ram=d.Number("RAM (GiB)",4,512);
                d.Hint("The new resource gets the first available IP and a 20 GiB disk. Use Create pool for bulk or custom storage.");
            }
            d.Run(this,()=>{
                var id=name.Text.Trim();
                if(id==""||id.Any(char.IsWhiteSpace))throw new Exception("Use a single name.");
                string command=target!=null?kind+" "+id+" "+target():
                    "create "+kind+" "+id+" 1 "+cpus.Value+" "+ram.Value+" 20 "+regionPick()+" "+net.Value+" "+sim.NewAddress((int)net.Value)+" 0 "+(kind=="database"?"PostgreSQL":"Linux");
                if(drop.HasValue)command+="\n"+Place(id,drop.Value);
                DesignRun(command,true);
            },"Create");
        }
    }
    void DesignClick(string id){
        diagram.Selected=id;surface.Invalidate();
        if(designMode.SelectedIndex==1){
            if(picking==""){picking=id;designInfo.Text="Source   "+id+"     /     Choose a destination.";return;}
            string first=picking;picking="";
            string wire=sim.Wire(first,id);
            if(Confirm("Apply the following simulated connection?\r\n\r\n"+wire.Replace("\n","\r\n")))DesignRun(wire);
            return;
        }
        var tile=diagram.Tiles.First(t=>t.Id==id);
        designInfo.Text=id+"    /    "+tile.Group+"    /    "+tile.Detail;
        if(sim.Nodes.ContainsKey(id))designInfo.Text+="   "+sim.DependencyError(sim.Get(id));
    }
    void SendTraffic(){
        string host=sim.IsHost(diagram.Selected)?diagram.Selected:sim.Hosts.FirstOrDefault();
        if(host==null)throw new Exception("Add a DNS record first.");
        var trace=sim.TraceWeb(host,"index").ToArray();
        DesignRun("http "+host+" index");
        diagram.Flow.Add(host);
        foreach(var step in trace)diagram.Flow.Add(step.Item);
        string downstream=trace.Last().Item;
        while(sim.Needs.TryGetValue(downstream,out downstream))diagram.Flow.Add(downstream);
        foreach(var link in sim.Links().Where(l=>l.A==host&&trace.Any(t=>t.Item=="Balancer")))diagram.Flow.Add(link.B);
        surface.Invalidate();
    }
    void DesignGuard(Action action){
        try{action();}catch(Exception e){designInfo.Text=e.Message;surface.Invalidate();}
    }
    void BuildDesigner(){
        var page=Page("simdesign","Infrastructure designer");
        var canvasRow=new FlowLayoutPanel{Margin=Padding.Empty,WrapContents=false};
        var palette=new FlowLayoutPanel{Margin=Padding.Empty,WrapContents=false};
        foreach(string kind in new[]{"vm","database","container","function","lb","dns"}){
            var tool=Add(palette,kind=="vm"?"VM":kind=="lb"?"Balancer":kind=="dns"?"DNS":char.ToUpperInvariant(kind[0])+kind.Substring(1),()=>{
                if(!didDrag)DesignAdd(kind,null);didDrag=false;
            });
            hints.SetToolTip(tool,"Drag onto the canvas or click to create.");
            Point start=Point.Empty;
            tool.MouseDown+=(s,e)=>{start=e.Location;didDrag=false;};
            tool.MouseMove+=(s,e)=>{
                if(!didDrag&&e.Button==MouseButtons.Left&&Math.Abs(e.X-start.X)+Math.Abs(e.Y-start.Y)>10){
                    didDrag=true;tool.DoDragDrop("CloudSim:"+kind,DragDropEffects.Copy);
                }
            };
        }
        var tools=SimLine(page);designMode.Items.AddRange(new[]{"Move","Connect"});designMode.SelectedIndex=0;
        designMode.SelectedIndexChanged+=(s,e)=>{picking="";designInfo.Text=designMode.SelectedIndex==1?"Select source, then destination. Database pairs replicate. Other resources depend on their target.":"Drag tiles or pan the background.";};
        tools.Controls.Add(designMode);
        Add(tools,"Fit",FitCanvas);Add(tools,"Auto layout",()=>DesignRun("layout auto",true));
        Add(tools,"Power",()=>{
            string id=diagram.Selected;var n=sim.Get(id);DesignRun((n.On?"stop ":"start ")+id);
        });
        Add(tools,"Send HTTP",SendTraffic,true);
        Add(tools,"Export",()=>{
            using(var f=new SaveFileDialog{FileName=simName,Filter="PNG image|*.png|SVG diagram|*.svg|PDF document|*.pdf"})
                if(f.ShowDialog(this)==DialogResult.OK)diagram.Export(f.FileName);
        });
        page.Controls.Add(canvasRow);canvasRow.Controls.Add(palette);canvasRow.Controls.Add(surface);page.Controls.Add(designInfo);
        var links=SimLine(page);
        Add(links,"Zoom in",()=>ZoomAt(zoom*1.25f,new Point(surface.Width/2,surface.Height/2)));
        Add(links,"Zoom out",()=>ZoomAt(zoom*.8f,new Point(surface.Width/2,surface.Height/2)));
        Add(links,"Unlink dependency",()=>DesignRun("detach "+diagram.Selected));
        Add(links,"Templates",()=>Navigate("simtemplates"));
        surface.Paint+=(s,e)=>{
            if(diagram==null)return;
            e.Graphics.Clear(Redwood.Page);e.Graphics.TranslateTransform(pan.X,pan.Y);e.Graphics.ScaleTransform(zoom,zoom);diagram.Paint(e.Graphics);
        };
        surface.MouseWheel+=(s,e)=>ZoomAt(zoom*(e.Delta>0?1.2f:1/1.2f),e.Location);
        surface.MouseDown+=(s,e)=>{
            if(diagram==null||e.Button!=MouseButtons.Left)return;
            surface.Focus();press=e.Location;oldPan=pan;
            var tile=diagram.Hit(World(press));
            if(tile==null){panning=true;surface.Capture=true;return;}
            DesignGuard(()=>DesignClick(tile.Id));
            if(designMode.SelectedIndex==0){moving=true;oldTile=tile.Box.Location;surface.Capture=true;}
        };
        surface.MouseMove+=(s,e)=>{
            if(panning){pan=new Point(oldPan.X+e.X-press.X,oldPan.Y+e.Y-press.Y);surface.Invalidate();}
            if(moving){
                var tile=diagram.Tiles.First(t=>t.Id==diagram.Selected);
                tile.Box.Location=new Point(Math.Max(20,oldTile.X+(int)((e.X-press.X)/zoom)),Math.Max(88,oldTile.Y+(int)((e.Y-press.Y)/zoom)));
                surface.Invalidate();
            }
        };
        surface.MouseCaptureChanged+=(s,e)=>{
            if(surface.Capture||!moving||diagram==null)return;
            var old=diagram.Tiles.FirstOrDefault(n=>n.Id==diagram.Selected);
            if(old!=null)old.Box.Location=oldTile;
            moving=panning=false;surface.Invalidate();
        };
        surface.MouseUp+=(s,e)=>{
            bool save=moving;moving=panning=false;surface.Capture=false;
            if(!save)return;
            var t=diagram.Tiles.First(v=>v.Id==diagram.Selected);
            if(t.Box.Location!=oldTile)DesignGuard(()=>{
                try{DesignRun(Place(t.Id,t.Box.Location));}catch{t.Box.Location=oldTile;throw;}
            });
        };
        surface.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.Text))e.Effect=DragDropEffects.Copy;};
        surface.DragDrop+=(s,e)=>{
            string key=e.Data.GetData(DataFormats.Text) as string;
            if(key==null||!key.StartsWith("CloudSim:"))return;
            string kind=key.Substring(9);
            if(!new[]{"vm","database","container","function","lb","dns"}.Contains(kind))return;
            var at=World(surface.PointToClient(new Point(e.X,e.Y)));
            DesignGuard(()=>DesignAdd(kind,new Point(at.X-95,at.Y-37)));
        };
        Action adjust=()=>{
            int width=Math.Max(600,page.ClientSize.Width-65);
            bool wide=width>=775;
            int height=Math.Max(300,page.ClientSize.Height-208);
            canvasRow.Size=new Size(width,height);
            canvasRow.FlowDirection=wide?FlowDirection.LeftToRight:FlowDirection.TopDown;
            palette.FlowDirection=wide?FlowDirection.TopDown:FlowDirection.LeftToRight;
            palette.Size=wide?new Size(112,height):new Size(width,46);
            foreach(Button tool in palette.Controls){
                tool.AutoSize=!wide;if(wide)tool.Size=new Size(102,37);
            }
            surface.Size=new Size(width-(wide?120:8),height-(wide?8:54));
            FitCanvas();
        };
        page.Resize+=(s,e)=>adjust();page.VisibleChanged+=(s,e)=>adjust();
    }
}
