using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Manager {
    static readonly Color Bar=Color.FromArgb(20,40,58);
    readonly Panel mast=new Panel{Dock=DockStyle.Top,Height=56,BackColor=Bar,ForeColor=Color.White};
    readonly Panel trail=new Panel{Dock=DockStyle.Top,Height=38,BackColor=Redwood.Surface,Visible=false};
    readonly TextBox finder=new TextBox{BorderStyle=BorderStyle.None,AccessibleName="Search services and resources"};
    readonly ListBox matches=new ListBox{Visible=false,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
    readonly Label crumbs=new Label{AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Redwood.Muted};
    readonly ToolTip hints=new ToolTip();
    readonly Dictionary<string,Inventory> inventories=new Dictionary<string,Inventory>();
    readonly Dictionary<string,string> groups=new Dictionary<string,string>();
    Button region,compartment,hamburger;
    string currentView;
    class Match {
        internal string Text,View,Id;
        public override string ToString(){return Text;}
    }
    Button BarAction(string label,int width,Action action,string icon=""){
        var b=Add(mast,icon==""?label:"",action);
        b.AutoSize=false;b.Size=new Size(width,38);b.Padding=Padding.Empty;b.Top=9;
        b.AccessibleName=label;b.Cursor=Cursors.Hand;b.ForeColor=Color.White;b.BackColor=Bar;
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(39,77,93);
        b.FlatAppearance.MouseDownBackColor=b.FlatAppearance.MouseOverBackColor;
        hints.SetToolTip(b,label);
        if(icon!="")b.Paint+=(s,e)=>Symbol(e.Graphics,icon,(b.Width-20)/2,9,Color.White);
        return b;
    }
    static void Symbol(Graphics g,string icon,int x,int y,Color color){
        var state=g.Save();g.TranslateTransform(x,y);g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=new Pen(color,1.65f)){
            switch(icon){
                case "menu":for(int i=4;i<=16;i+=6)g.DrawLine(p,1,i,19,i);break;
                case "find":g.DrawEllipse(p,2,2,12,12);g.DrawLine(p,12,12,18,18);break;
                case "bell":
                    g.DrawArc(p,4,3,12,12,180,180);g.DrawLines(p,new[]{new Point(4,9),new Point(4,12),new Point(2,15),new Point(18,15),new Point(16,12),new Point(16,9)});
                    g.DrawLine(p,10,1,10,3);g.DrawArc(p,8,15,4,4,0,180);break;
                case "help":
                    g.DrawEllipse(p,1,1,18,18);g.DrawArc(p,7,5,6,6,180,265);g.DrawLine(p,10,11,10,12);g.DrawLine(p,10,14,10,16);break;
                case "pin":g.DrawArc(p,4,1,12,12,145,250);g.DrawLines(p,new[]{new Point(5,10),new Point(10,18),new Point(15,10)});g.DrawEllipse(p,8,5,4,4);break;
                case "compute":g.DrawRectangle(p,1,3,18,12);g.DrawLine(p,10,15,10,18);g.DrawLine(p,5,18,15,18);break;
                case "net":g.DrawEllipse(p,7,1,6,6);g.DrawRectangle(p,1,14,6,5);g.DrawRectangle(p,13,14,6,5);g.DrawLine(p,10,7,10,10);g.DrawLines(p,new[]{new Point(4,14),new Point(4,10),new Point(16,10),new Point(16,14)});break;
                case "disk":g.DrawEllipse(p,2,2,16,6);g.DrawLine(p,2,5,2,15);g.DrawLine(p,18,5,18,15);g.DrawArc(p,2,7,16,6,0,180);g.DrawArc(p,2,12,16,6,0,180);break;
                default:for(int i=0;i<4;i++)g.DrawRectangle(p,2+9*(i%2),2+9*(i/2),6,6);break;
            }
        }
        g.Restore(state);
    }
    void BuildConsoleBar(Bitmap logo){
        Controls.Add(trail);Controls.SetChildIndex(trail,1);
        Controls.Add(mast);
        hamburger=BarAction("Navigation menu",44,ToggleDrawer,"menu");
        hamburger.Left=5;
        var home=BarAction("Cloud Simulator",197,()=>Navigate("home"));
        home.Left=52;home.Padding=new Padding(35,0,0,0);
        home.Font=new Font("Segoe UI",12,FontStyle.Bold);home.TextAlign=ContentAlignment.MiddleRight;
        home.Paint+=(s,e)=>e.Graphics.DrawImage(logo,1,3,32,32);
        var search=new Panel{Height=36,Left=270,Top=10,BackColor=Color.FromArgb(36,62,81)};
        mast.Controls.Add(search);
        search.Paint+=(s,e)=>{
            using(var pen=new Pen(Color.FromArgb(120,159,176)))e.Graphics.DrawRectangle(pen,0,0,search.Width-1,35);
            Symbol(e.Graphics,"find",10,8,Color.White);
        };
        finder.BackColor=search.BackColor;finder.ForeColor=Color.White;finder.Location=new Point(39,9);
        var prompt=new Label{Text="Search services and resources",Left=38,Top=1,Height=34,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.Gainsboro,Cursor=Cursors.IBeam};
        var shortcut=new Label{Text="Ctrl+K",Top=1,Width=55,Height=34,Font=new Font("Segoe UI",9),TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.Gainsboro};
        search.Controls.AddRange(new Control[]{finder,prompt,shortcut});prompt.BringToFront();
        prompt.Click+=(s,e)=>finder.Focus();search.Click+=(s,e)=>finder.Focus();shortcut.Click+=(s,e)=>finder.Focus();
        finder.GotFocus+=(s,e)=>{prompt.Visible=false;FindMatches();};
        finder.TextChanged+=(s,e)=>{if(finder.Focused)FindMatches();};
        finder.LostFocus+=(s,e)=>{
            if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)(()=>{
                if(!finder.Focused&&!matches.Focused){matches.Visible=false;prompt.Visible=finder.Text=="";}
            }));
        };
        matches.LostFocus+=(s,e)=>{if(!finder.Focused)matches.Visible=false;};
        finder.KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){
                if(matches.Items.Count>0)matches.SelectedIndex=Math.Max(0,Math.Min(matches.Items.Count-1,matches.SelectedIndex+(e.KeyCode==Keys.Down?1:-1)));
            }else if(e.KeyCode==Keys.Enter)OpenMatch();
            else if(e.KeyCode==Keys.Escape){finder.Clear();matches.Visible=false;hamburger.Focus();}
            else return;
            e.SuppressKeyPress=true;
        };
        matches.MouseClick+=(s,e)=>{if(matches.IndexFromPoint(e.Location)>=0)OpenMatch();};
        matches.DrawMode=DrawMode.OwnerDrawFixed;matches.ItemHeight=34;
        matches.DrawItem+=(s,e)=>{
            if(e.Index<0||e.Index>=matches.Items.Count)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var brush=new SolidBrush(selected?Redwood.Active:Redwood.Surface))e.Graphics.FillRectangle(brush,e.Bounds);
            if(selected)using(var brush=new SolidBrush(Redwood.Accent))e.Graphics.FillRectangle(brush,e.Bounds.Left,e.Bounds.Top,3,e.Bounds.Height);
            var row=e.Bounds;row.Inflate(-12,0);
            TextRenderer.DrawText(e.Graphics,matches.Items[e.Index].ToString(),Font,row,Redwood.Ink,
                TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        };
        Controls.Add(matches);matches.BringToFront();
        region=BarAction("Region",148,Scope);region.Padding=new Padding(23,0,0,0);
        region.Paint+=(s,e)=>Symbol(e.Graphics,"pin",4,9,Color.White);
        var help=BarAction("Getting started",42,()=>Navigate("guide"),"help");
        var notifications=BarAction("Notifications",42,()=>Navigate("alerts"),"bell");
        notifications.Paint+=(s,e)=>{if(badge.Visible)e.Graphics.FillEllipse(Brushes.Coral,27,5,9,9);};
        notifications.Controls.Add(badge);badge.Size=new Size(9,9);badge.Location=new Point(28,5);badge.Text="";
        badge.Click+=(s,e)=>Navigate("alerts");
        badge.VisibleChanged+=(s,e)=>notifications.Invalidate();
        sidebarTheme=ThemeButton(mast);sidebarTheme.AutoSize=false;sidebarTheme.Size=new Size(93,32);
        sidebarTheme.Padding=Padding.Empty;sidebarTheme.Top=12;sidebarTheme.Cursor=Cursors.Hand;
        hints.SetToolTip(sidebarTheme,"Switch theme");
        var root=Add(trail,"Console",()=>Navigate("home"));
        root.AutoSize=false;root.SetBounds(14,3,78,32);root.Padding=Padding.Empty;root.ForeColor=Redwood.Link;root.FlatAppearance.BorderSize=0;
        trail.Controls.Add(crumbs);
        compartment=Add(trail,"",Scope);compartment.AutoSize=false;compartment.AutoEllipsis=true;
        compartment.FlatAppearance.BorderSize=0;compartment.Padding=Padding.Empty;compartment.ForeColor=Redwood.Link;
        hints.SetToolTip(compartment,"Change the location for new resources");
        trail.Paint+=(s,e)=>{using(var p=new Pen(Redwood.Line))e.Graphics.DrawLine(p,0,37,trail.Width,37);};
        Action layout=()=>{
            int right=mast.ClientSize.Width-14;
            sidebarTheme.Left=right-sidebarTheme.Width;notifications.Left=sidebarTheme.Left-52;help.Left=notifications.Left-43;
            region.Left=help.Left-region.Width-6;
            search.Width=Math.Max(210,region.Left-search.Left-14);
            prompt.Text=search.Width<314?"Search":"Search services and resources";
            finder.Width=prompt.Width=Math.Max(84,search.Width-101);shortcut.Left=search.Width-58;
            matches.SetBounds(search.Left,47,search.Width,Math.Max(30,matches.Height));
            compartment.SetBounds(Math.Max(0,trail.Width-264),3,246,31);
            crumbs.SetBounds(94,2,Math.Max(0,compartment.Left-100),33);
        };
        mast.Resize+=(s,e)=>layout();trail.Resize+=(s,e)=>layout();layout();
        Disposed+=(s,e)=>hints.Dispose();
        UpdateScope();
        foreach(var b in new Control[]{hamburger,home,region,help,notifications,search})b.Visible=false;
        trail.VisibleChanged+=(s,e)=>{
            foreach(var b in new Control[]{hamburger,home,help,notifications,search})b.Visible=modeChosen;
            region.Visible=modeChosen&&cloud!=null;sidebarTheme.Visible=modeChosen;
        };
        sidebarTheme.Visible=false;
        var intro=new Label{Text="KP    /    CLOUD SIMULATOR     •     "+Current,AutoSize=true,Location=new Point(23,18),Font=new Font("Segoe UI",11,FontStyle.Bold)};
        mast.Controls.Add(intro);trail.VisibleChanged+=(s,e)=>intro.Visible=!modeChosen;
    }
    void UpdateScope(){
        if(region==null)return;
        compartment.Visible=cloud!=null;
        if(cloud==null)return;
        region.Text=cloud.Region+"   ▾";
        compartment.Text="Compartment    /    "+cloud.Label(cloud.Project)+"   ▾";
        hints.SetToolTip(region,"New resources   /   "+cloud.Region+"   /   "+cloud.Domain);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape&&drawer.Visible){CloseDrawer();hamburger.Focus();return true;}
        if(key==(Keys.Control|Keys.K)&&modeChosen&&!(tabs.ContainsFocus&&tabs.SelectedIndex>0)){
            CloseDrawer();finder.Focus();finder.SelectAll();FindMatches();return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    bool Available(string id){
        if(id.StartsWith("sim",StringComparison.Ordinal))return sandbox;
        if(id=="career"||id=="practice")return !sandbox;
        if(id=="jobs")return !sandbox&&stage==7;
        return id!="storage"||sandbox||stage>=4;
    }
    void FindMatches(){
        if(!modeChosen)return;
        CloseDrawer();var text=finder.Text.Trim();
        matches.BeginUpdate();matches.Items.Clear();
        Action<string,string,string> include=(key,caption,id)=>{
            if(Available(key)&&caption.IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0)
                matches.Items.Add(new Match{Text=caption,View=key,Id=id});
        };
        foreach(var n in nav)include(n.Key,n.Value.Text+"   /   "+groups[n.Key],null);
        foreach(var sub in shortcuts)if(Offered(sub.Key))include(sub.Key,sub.Value+"   /   Connect machines",null);
        if(text.Length>0){
            foreach(var vm in Vms)include("vms",vm.Name+"   /   Instance",Infrastructure.Key(vm));
            if(cloud!=null)foreach(var r in cloud.Items){
                string key;
                switch(r.Kind){
                    case "project":key="places";break;
                    case "vcn":case "subnet":case "nic":key="networks";break;
                    case "volume":key="volumes";break;
                    case "gateway":key="routes";break;
                    case "bucket":key="buckets";break;
                    case "snapshot":key="snapshots";break;
                    default:continue;
                }
                include(key,r.Name+"   /   "+nav[key].Text,r.Id);
            }
        }
        if(matches.Items.Count>0)matches.SelectedIndex=0;
        else matches.Items.Add("No results");
        matches.Height=Math.Min(matches.Items.Count,10)*matches.ItemHeight+5;
        matches.EndUpdate();matches.Visible=true;matches.BringToFront();
    }
    void OpenMatch(){
        var hit=matches.SelectedItem as Match;if(hit==null||!Available(hit.View))return;
        finder.Clear();matches.Visible=false;hamburger.Focus();
        try{
            Navigate(hit.View);
            if(hit.Id==null)return;
            if(hit.View!="vms")inventories[hit.View].Filter.Clear();
            var table=hit.View=="vms"?list:inventories[hit.View].Table;
            table.SelectedItems.Clear();
            foreach(ListViewItem row in table.Items){
                var vm=row.Tag as Machine;
                if((vm!=null?Infrastructure.Key(vm):((Resource)row.Tag).Id)!=hit.Id)continue;
                row.Selected=true;row.Focused=true;row.EnsureVisible();table.Focus();break;
            }
        }catch(Exception e){MessageBox.Show(this,e.Message,"Cloud Simulator");}
    }
    void SetTrail(string id){
        currentView=id;trail.Visible=modeChosen;
        if(!modeChosen)return;
        var key=id=="wizard"?"vms":id=="objects"?"buckets":id;
        if(nav.ContainsKey(key))crumbs.Text="›    "+groups[key]+"    ›    "+nav[key].Text+(id=="wizard"?"    ›    Create":id=="objects"?"    ›    Objects":"");
        UpdateScope();matches.Visible=false;
    }
}
