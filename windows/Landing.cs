using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    void TableStyle(ListView table){
        var spacing=new ImageList{ImageSize=new Size(1,32)};
        table.SmallImageList=spacing;table.Disposed+=(s,e)=>spacing.Dispose();
        table.BorderStyle=BorderStyle.FixedSingle;
        table.OwnerDraw=true;
        table.DrawColumnHeader+=(s,e)=>{
            using(var fill=new SolidBrush(Redwood.Active))e.Graphics.FillRectangle(fill,e.Bounds);
            var bounds=e.Bounds;bounds.Inflate(-5,0);
            TextRenderer.DrawText(e.Graphics,e.Header.Text,table.Font,bounds,Redwood.Ink,
                TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        };
        table.DrawItem+=(s,e)=>e.DrawDefault=true;
        table.DrawSubItem+=(s,e)=>e.DrawDefault=true;
    }
    void FitTable(FlowLayoutPanel parent,ListView table){
        TableStyle(table);
        var widths=table.Columns.Cast<ColumnHeader>().Select(c=>c.Width).ToArray();
        int total=widths.Sum();
        Action fit=()=>{
            int width=Math.Max(618,parent.ClientSize.Width-70);
            if(width==table.Width&&table.Tag!=null)return;
            table.Width=width;table.Tag=width;
            int extra=Math.Max(0,width-24-total);
            for(int i=0;i<widths.Length;i++)table.Columns[i].Width=widths[i]+extra/widths.Length;
        };
        parent.Resize+=(s,e)=>fit();parent.VisibleChanged+=(s,e)=>fit();fit();
    }
    // A small original contour pattern shared by the picker and the overview.
    static void Contours(object sender,PaintEventArgs e){
        var area=(Control)sender;
        float width=area.Width,height=area.Height;
        var g=e.Graphics;var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.SetClip(new RectangleF(Math.Max(0,width-370),0,370,height));
        using(var disc=new SolidBrush(Color.FromArgb(230,150,108)))
            g.FillEllipse(disc,width-138,16,70,70);
        for(int i=0;i<24;i++){
            float y=height*0.52f+i*4;
            using(var path=new GraphicsPath()){
                path.AddBezier(width-370,height+16+i*2,width-245,y-74,width-186,y+43,width-104,y-10);
                path.AddBezier(width-104,y-10,width-70,y-32,width-31,y-56,width+10,y-49);
                if(i==0){
                    using(var region=(GraphicsPath)path.Clone()){
                        region.AddLine(width+10,height+10,width-370,height+10);region.CloseFigure();
                        using(var fill=new SolidBrush(Color.FromArgb(41,82,79)))g.FillPath(fill,region);
                    }
                }
                using(var pen=new Pen(i%4==0?Color.FromArgb(184,198,168):Color.FromArgb(90,139,125),1))g.DrawPath(pen,path);
            }
        }
        g.Restore(state);
    }
    void BuildLanding(FlowLayoutPanel page){
        var banner=new Panel{Height=106,Width=650,BackColor=Bar,ForeColor=Color.White,Margin=new Padding(5,3,5,16)};
        banner.Paint+=Contours;banner.Resize+=(s,e)=>banner.Invalidate();
        var title=page.Controls[0];banner.Controls.Add(title);
        title.Location=new Point(16,14);title.ForeColor=Color.White;
        banner.Controls.Add(new Label{Text="Local environment    /    Windows x64    /    "+Current,AutoSize=true,Location=new Point(21,62),ForeColor=Color.Gainsboro});
        page.Controls.Add(banner);
        var resource=new Panel{Height=181,BackColor=Redwood.Surface,Margin=new Padding(5,0,5,13)};
        page.Controls.Add(resource);
        resource.Controls.Add(new Label{Text="Resources across all regions",Font=new Font("Segoe UI",12,FontStyle.Bold),Location=new Point(14,12),AutoSize=true});
        summary.AutoSize=false;summary.SetBounds(16,45,604,24);summary.ForeColor=Redwood.Muted;
        resource.Controls.Add(summary);
        var metrics=new FlowLayoutPanel{Location=new Point(10,73),Height=102,WrapContents=false};
        resource.Controls.Add(metrics);
        if(cloud!=null)BuildDashboard(metrics);
        else resource.Height=81;
        var actions=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12,10,6,6),Height=190,BackColor=Redwood.Surface,Margin=new Padding(5,0,5,12)};
        page.Controls.Add(actions);
        actions.Controls.Add(new Label{Text="Quick actions",AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold),Margin=new Padding(4,3,0,9)});
        if(cloud!=null)actions.Controls.Add(scopeLabel);
        var line=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
        actions.Controls.Add(line);
        Add(line,"+ Create instance",OpenWizard,true);
        Add(line,"Instances",()=>Navigate("vms"));
        if(cloud!=null){
            Add(line,"Virtual networks",()=>Navigate("networks"));
            Add(line,"Topology",()=>Navigate("map"));
            var more=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
            actions.Controls.Add(more);
            Add(more,"Change location",Scope);
            Add(more,"Volumes",()=>Navigate("volumes"));
            Add(more,"Object Storage",()=>Navigate("buckets"));
        }
        var host=new Panel{BackColor=Redwood.Surface,Height=78,Margin=new Padding(5,0,5,8)};
        page.Controls.Add(host);
        host.Controls.Add(new Label{Text="Local computer",Font=new Font("Segoe UI",10,FontStyle.Bold),AutoSize=true,Location=new Point(15,13)});
        host.Controls.Add(new Label{Text=Host(),ForeColor=Redwood.Muted,AutoSize=true,Location=new Point(15,41)});
        var test=Add(host,"ARM64 test",()=>{using(var f=new CloudSimulator(false))f.ShowDialog(this);});
        hints.SetToolTip(test,"Start a Linux test guest that shuts down automatically.");
        foreach(var card in new Control[]{resource,actions,host})card.Paint+=CardEdge;
        Action fit=()=>{
            int w=Math.Max(617,page.ClientSize.Width-70);
            foreach(var card in new Control[]{banner,resource,actions,host})card.Width=w;
            test.Location=new Point(w-test.Width-15,17);
            metrics.Width=w-20;
            foreach(Control tile in metrics.Controls)tile.Width=(w-24)/4-9;
        };
        page.Resize+=(s,e)=>fit();page.VisibleChanged+=(s,e)=>fit();fit();
    }

    Button labPractice,labWatch,labTemplates,labMonitoring,labInstances;
    void BuildLabEntry(){
        var page=Page("simlab","Lab");
        Note(page,"Choose how you want to use the Lab. Practice and Watch do not earn Career XP. Your existing projects stay available in Practice.");
        var options=new FlowLayoutPanel{
            Name="lab-options",AutoSize=false,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,
            Margin=new Padding(5,2,0,5)
        };
        page.Controls.Add(options);
        Func<string,string,FlowLayoutPanel> card=(title,body)=>{
            var panel=new FlowLayoutPanel{
                Name="lab-"+title.ToLowerInvariant()+"-card",FlowDirection=FlowDirection.TopDown,WrapContents=false,
                Padding=new Padding(15,13,15,12),Height=266,BackColor=Redwood.Surface,Margin=new Padding(5,0,7,10)
            };
            panel.Paint+=CardEdge;options.Controls.Add(panel);
            panel.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI",15,FontStyle.Bold),AutoSize=true,Margin=new Padding(3,3,3,4)});
            panel.Controls.Add(new Label{Text=body,Height=70,Margin=new Padding(3,3,3,3),ForeColor=Redwood.Muted});
            return panel;
        };
        var practice=card("Practice","Build infrastructure, run simulated failures and investigate them yourself. Work on existing projects or start fresh.");
        labPractice=Add(practice,"Open practice",()=>Navigate("simulation"),true);
        labPractice.AccessibleName="Open interactive practice";
        var quick=new FlowLayoutPanel{Height=78,AutoSize=false,WrapContents=true,Margin=Padding.Empty};
        practice.Controls.Add(quick);
        labTemplates=Add(quick,"Templates",()=>Navigate("simtemplates"));
        labMonitoring=Add(quick,"NOC incidents",()=>Navigate("simmonitor"));
        labInstances=Add(quick,"Instances",()=>Navigate("vms"));
        var watch=card("Watch","Browse short episodes and watch the infrastructure change automatically. Pause, seek or repeat at any time.");
        labWatch=Add(watch,"Browse episodes",()=>Navigate("simguided"),true);
        labWatch.AccessibleName="Open guided episode library";
        var noWrites=new Label{Text="Watching is isolated: your projects and local virtual machines stay unchanged.",
            Height=65,Margin=new Padding(3,7,3,3),ForeColor=Redwood.Muted};
        watch.Controls.Add(noWrites);
        Note(page,"Use Lab start in the sidebar to return here from either mode. Your original simulation tools and local VM controls remain available.");
        Action fit=()=>{
            int width=Math.Max(280,Math.Min(920,page.ClientSize.Width-page.Padding.Horizontal-32));
            int columns=width>=620?2:1;
            int cardWidth=width/columns-12;
            foreach(var panel in new[]{practice,watch}){
                panel.Width=cardWidth;
                ((Label)panel.Controls[1]).Width=Math.Max(200,cardWidth-panel.Padding.Horizontal-8);
            }
            quick.Width=Math.Max(200,practice.Width-practice.Padding.Horizontal-7);
            noWrites.Width=Math.Max(200,watch.Width-watch.Padding.Horizontal-8);
            options.Size=new Size(width,columns==2?280:556);
        };
        page.Resize+=(s,e)=>fit();page.VisibleChanged+=(s,e)=>fit();fit();
    }

    static void CardEdge(object sender,PaintEventArgs e){
        var card=(Control)sender;
        using(var pen=new Pen(Redwood.Line))e.Graphics.DrawRectangle(pen,0,0,card.Width-1,card.Height-1);
    }
}
