using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Manager {
    const string Favorites="Favorites",Recent="Recently visited";
    readonly string navFile=Path.Combine(Path.GetDirectoryName(Machine.Root),"navigation.txt");
    readonly List<string> favorites=new List<string>(),historyIds=new List<string>();
    readonly Panel drawer=new Panel{Visible=false,Width=655,Top=56,BackColor=Redwood.Surface};
    readonly FlowLayoutPanel categories=Stack(),services=Stack(),context=Stack();
    readonly TextBox serviceSearch=new TextBox{AccessibleName="Search services",Width=480};
    readonly Label serviceHeading=new Label{UseMnemonic=false,AutoEllipsis=true,Height=41,TextAlign=ContentAlignment.MiddleLeft};
    readonly Label contextTitle=new Label{Width=194,Height=37,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(8,3,0,4)};
    readonly Label navError=new Label{AutoSize=true,ForeColor=Redwood.Red,Visible=false,Text="Could not save navigation preferences."};
    readonly Label workspaceInfo=new Label{ForeColor=Redwood.Muted,TextAlign=ContentAlignment.MiddleLeft};
    const string Preview="On the roadmap";
    static readonly string[] workspaces={"Home","Career","Simulation","Run machines","Connect machines","Manage storage","Check health","Choose locations",Preview};
    static readonly string[] planned={
        "Dedicated VM hosts","Custom images","Network security groups","File systems",
        "Container registry","Vault","API gateways","Quotas"
    };
    string WorkspaceInfo(string name){
        if(name==Preview)return "Planned tools are unavailable in this build.";
        if(name=="Simulation")return "Virtual projects, costs and failure scenarios";
        if(name=="Career")return "Tasks completed   "+stage+" / 7     •     Contracts   "+jobs;
        if(name==Favorites)return "Use the stars to change your shortcuts.";
        if(name==Recent)return "Your last ten visits, most recent first.";
        if(cloud!=null){
            if(name=="Connect machines")return "Networks   "+cloud.Of("vcn").Count()+"     •     Subnets   "+cloud.Of("subnet").Count();
            if(name=="Manage storage")return "Volumes   "+cloud.Of("volume").Count()+"     •     Capacity   "+cloud.Of("volume").Sum(v=>v.Size)+" GiB";
            if(name=="Choose locations")return cloud.Region+"     •     "+cloud.Domain;
        }
        return "Running   "+Vms.Count(vm=>vm.Running)+" / "+Vms.Count()+"     •     "+(sandbox?"Lab":"Career");
    }
    readonly Dictionary<string,string> shortcuts=new Dictionary<string,string>{
        {"subnets","Subnets"},{"internet","Internet gateways"},{"nat","NAT gateways"},{"tables","Route tables"}
    };
    static FlowLayoutPanel Stack(){
        return new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,AutoScroll=true,WrapContents=false,Margin=Padding.Empty,BackColor=Redwood.Surface};
    }
    static string BaseView(string key){
        switch(key){
            case "wizard":return "vms";
            case "objects":return "buckets";
            case "subnets":return "networks";
            case "nat":case "internet":case "tables":return "routes";
            default:return key;
        }
    }
    string CaptionFor(string id){return shortcuts.ContainsKey(id)?shortcuts[id]:nav[id].Text;}
    bool Known(string id){return nav.ContainsKey(BaseView(id))&&(nav.ContainsKey(id)||shortcuts.ContainsKey(id));}
    bool Offered(string id){return Known(id)&&Available(BaseView(id));}
    IEnumerable<string> KeysFor(string category){
        if(category==Favorites)return favorites.Where(Offered);
        if(category==Recent)return historyIds.Where(Offered);
        var ids=nav.Keys.Concat(shortcuts.Keys).Where(k=>Offered(k)&&groups[BaseView(k)]==category);
        return category=="Connect machines"?ids.OrderBy(k=>Array.IndexOf(new[]{"networks","subnets","internet","nat","tables","routes","firewall","map"},k)):ids;
    }
    void ReadNavigation(){
        try{
            if(!File.Exists(navFile))return;
            foreach(var l in File.ReadAllLines(navFile)){
                if(l.Length<3||!Known(l.Substring(2)))continue;
                var dest=l.StartsWith("F ")?favorites:l.StartsWith("R ")?historyIds:null;
                if(dest!=null&&!dest.Contains(l.Substring(2)))dest.Add(l.Substring(2));
            }
        }catch(IOException){navError.Visible=true;}catch(UnauthorizedAccessException){navError.Visible=true;}
    }
    void SaveNavigation(){
        try{
            var tmp=navFile+".tmp";
            File.WriteAllLines(tmp,favorites.Select(k=>"F "+k).Concat(historyIds.Select(k=>"R "+k)).ToArray());
            if(File.Exists(navFile))File.Replace(tmp,navFile,null);else File.Move(tmp,navFile);
            navError.Visible=false;
        }catch(IOException){navError.Visible=true;}catch(UnauthorizedAccessException){navError.Visible=true;}
    }
    void Remember(string id){
        if(!Offered(id)||historyIds.FirstOrDefault()==id)return;
        historyIds.Remove(id);historyIds.Insert(0,id);
        if(historyIds.Count>10)historyIds.RemoveRange(10,historyIds.Count-10);
        SaveNavigation();
    }
    static void ClearStack(FlowLayoutPanel stack){
        stack.AutoScrollPosition=Point.Empty;
        while(stack.Controls.Count>0)stack.Controls[0].Dispose();
    }
    Button MenuButton(Control parent,string label,int width,Action run){
        var b=Add(parent,label,run);b.UseMnemonic=false;b.AutoSize=false;b.Size=new Size(width,33);b.TextAlign=ContentAlignment.MiddleLeft;
        b.Font=menuFont;b.Padding=new Padding(10,0,0,0);b.Margin=Padding.Empty;b.Cursor=Cursors.Hand;
        b.FlatAppearance.BorderSize=0;b.AutoEllipsis=true;
        return b;
    }
    readonly Font menuFont=new Font("Segoe UI",9.5f);
    readonly Font menuBold=new Font("Segoe UI",10,FontStyle.Bold);
    readonly Font menuTitle=new Font("Segoe UI",13,FontStyle.Bold);
    string activeCategory="Run machines",pendingCategory,activeService;
    readonly System.Windows.Forms.Timer hover=new System.Windows.Forms.Timer{Interval=180};
    void BuildServices(){
        context.Dock=DockStyle.Fill;context.Padding=new Padding(6,0,0,10);
        contextTitle.Font=menuTitle;context.Controls.Add(contextTitle);
        Action<string,string,string> add=(category,id,label)=>{
            var b=MenuButton(context,label,193,()=>Navigate(id));
            nav.Add(id,b);groups.Add(id,category);b.Name=id;
            b.Paint+=(s,e)=>{if(BaseView(activeService)==id)
                using(var brush=new SolidBrush(Redwood.Accent))e.Graphics.FillRectangle(brush,0,0,3,b.Height);};
        };
        add("Home","home","Overview");add("Home","guide","Getting started");
        add("Home","alerts","Notifications");add("Home","updates","Updates");
        add("Career","career","My career");if(cloud!=null)add("Career","practice","Exercises");add("Career","jobs","Contracts");
        add("Simulation","simlab","Lab start");add("Simulation","simulation","Simulation");add("Simulation","simguided","Guided demo");add("Simulation","simmonitor","NOC / Monitoring Lab");add("Simulation","simcreate","Create pool");
        add("Simulation","simdesign","Designer");
        add("Simulation","simtemplates","Templates");add("Simulation","simcompare","Compare costs");
        add("Simulation","simterminal","Terminal");add("Simulation","simhybrid","Local VM links");add("Simulation","simstress","Load tests");
        add("Simulation","simtools","Services");
        add("Simulation","simhealth","Diagnostics");add("Simulation","simhistory","Checkpoints");
        add("Simulation","simplan","Project plan");add("Simulation","simbill","Billing and events");
        add("Run machines","vms","Instances");add("Run machines","gallery","Image gallery");add("Run machines","archive","Archive");
        if(cloud!=null){
            add("Connect machines","networks","Virtual cloud networks");add("Connect machines","routes","Gateways and routes");
            add("Connect machines","firewall","Firewall");add("Connect machines","map","Network visualizer");
        }
        add("Manage storage","storage","Disks and ISOs");
        if(cloud!=null){
            add("Manage storage","volumes","Block volumes");add("Manage storage","snapshots","Snapshots");add("Manage storage","buckets","Object Storage");
            add("Check health","monitor","Monitoring");
            add("Choose locations","places","Locations");
        }
        BuildScope();ReadNavigation();
    }
    void BuildDrawer(){
        Controls.Add(drawer);drawer.BringToFront();
        drawer.Paint+=(s,e)=>{
            CardEdge(drawer,e);
            using(var line=new Pen(Redwood.Line)){
                e.Graphics.DrawLine(line,274,76,274,drawer.Height-1);
                e.Graphics.DrawLine(line,1,76,drawer.Width-1,76);
            }
        };
        var title=new Label{Text="Workspace",Font=menuTitle,Location=new Point(16,22),AutoSize=true};
        drawer.Controls.Add(title);
        var searchFrame=new Panel{Left=163,Top=17,Width=420,Height=39,BackColor=Redwood.Page};
        searchFrame.Paint+=(s,e)=>{CardEdge(searchFrame,e);Symbol(e.Graphics,"find",9,9,Redwood.Muted);};
        drawer.Controls.Add(searchFrame);
        serviceSearch.SetBounds(38,9,370,23);serviceSearch.BorderStyle=BorderStyle.None;
        searchFrame.Controls.Add(serviceSearch);
        var hint=new Label{Text="Search services",Left=37,Top=2,Height=34,Width=370,ForeColor=Redwood.Muted,TextAlign=ContentAlignment.MiddleLeft,Cursor=Cursors.IBeam};
        searchFrame.Controls.Add(hint);hint.BringToFront();hint.Click+=(s,e)=>serviceSearch.Focus();
        serviceSearch.Enter+=(s,e)=>hint.Visible=false;
        serviceSearch.Leave+=(s,e)=>hint.Visible=serviceSearch.Text=="";
        serviceSearch.TextChanged+=(s,e)=>{if(drawer.Visible)ShowCategory(activeCategory);};
        serviceSearch.KeyDown+=(s,e)=>{
            if(e.KeyCode!=Keys.Enter&&e.KeyCode!=Keys.Down)return;
            var first=services.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).FirstOrDefault();
            if(first!=null){if(e.KeyCode==Keys.Enter)first.PerformClick();else first.Focus();}
            e.SuppressKeyPress=true;
        };
        var close=MenuButton(drawer,"×",39,CloseDrawer);close.Location=new Point(597,19);close.Font=menuTitle;close.AccessibleName="Close navigation";
        drawer.Controls.Add(categories);drawer.Controls.Add(services);drawer.Controls.Add(serviceHeading);drawer.Controls.Add(navError);
        categories.Location=new Point(7,87);categories.Width=266;
        serviceHeading.SetBounds(294,85,340,41);serviceHeading.Font=menuTitle;
        drawer.Controls.Add(workspaceInfo);workspaceInfo.SetBounds(295,125,345,29);workspaceInfo.Font=menuFont;
        services.Location=new Point(285,161);services.Width=366;
        navError.Location=new Point(287,0);
        Action adjust=()=>{
            drawer.Height=Math.Max(300,ClientSize.Height-mast.Height);
            categories.Height=drawer.Height-96;services.Height=drawer.Height-199;
            navError.Top=drawer.Height-31;drawer.Invalidate();
        };
        Resize+=(s,e)=>adjust();adjust();
        hover.Tick+=(s,e)=>{hover.Stop();if(drawer.Visible&&pendingCategory!=null&&serviceSearch.Text=="")ShowCategory(pendingCategory);};
        Deactivate+=(s,e)=>CloseDrawer();
        Disposed+=(s,e)=>{hover.Dispose();menuTitle.Dispose();menuFont.Dispose();menuBold.Dispose();};
        Application.AddMessageFilter(new OutsideClick(this));
    }
    sealed class OutsideClick:IMessageFilter {
        readonly Manager owner;
        internal OutsideClick(Manager form){owner=form;form.Disposed+=(s,e)=>Application.RemoveMessageFilter(this);}
        public bool PreFilterMessage(ref Message msg){
            if(owner.drawer.Visible&&(msg.Msg==0x201||msg.Msg==0x204)){
                var c=Control.FromChildHandle(msg.HWnd);
                if(c!=owner.hamburger&&c!=owner.drawer&&!owner.drawer.Contains(c))owner.CloseDrawer();
            }
            return false;
        }
    }
    void CloseDrawer(){
        hover.Stop();pendingCategory=null;drawer.Visible=false;
    }
    void ToggleDrawer(){
        if(drawer.Visible){CloseDrawer();return;}
        matches.Visible=false;serviceSearch.Clear();
        categories.SuspendLayout();ClearStack(categories);
        foreach(var name in new[]{Favorites,Recent}.Concat(workspaces)){
            if(name==Favorites||name==Recent||name==Preview||KeysFor(name).Any()){
                var button=MenuButton(categories,name,245,()=>{serviceSearch.Clear();ShowCategory(name);});
                button.Name=name;
                button.MouseEnter+=(s,e)=>{hover.Stop();pendingCategory=name;hover.Start();};
                button.MouseLeave+=(s,e)=>{if(pendingCategory==name){hover.Stop();pendingCategory=null;}};
                button.Paint+=(s,e)=>{
                    using(var p=new Pen(Redwood.Muted,1.4f))e.Graphics.DrawLines(p,new[]{new Point(228,12),new Point(233,17),new Point(228,22)});
                };
                if(name==Recent||name=="Career"||sandbox&&name=="Home")button.Margin=new Padding(0,0,0,9);
            }
        }
        categories.ResumeLayout(true);
        var key=BaseView(currentView);
        drawer.Visible=true;drawer.BringToFront();ShowCategory(groups.ContainsKey(key)?groups[key]:"Home");
        hamburger.Focus();
    }
    void ShowCategory(string name){
        hover.Stop();activeCategory=name;
        string search=serviceSearch.Text.Trim();
        foreach(Button b in categories.Controls){
            bool active=search==""&&b.Name==name;
            b.BackColor=active?Redwood.Active:Redwood.Surface;b.Font=active?menuBold:menuFont;
        }
        serviceHeading.Text=search==""?name:"Search results";
        services.SuspendLayout();ClearStack(services);
        IEnumerable<string> keys=search==""?KeysFor(name):nav.Keys.Concat(shortcuts.Keys).Where(k=>Offered(k)&&
            (CaptionFor(k)+" "+groups[BaseView(k)]).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0);
        foreach(var id in keys)ServiceRow(id,CaptionFor(id));
        if(name==Preview&&search=="")foreach(var label in planned)ServiceRow(null,label);
        workspaceInfo.Text=search==""?WorkspaceInfo(name):"Matching tools   "+services.Controls.Count;
        if(services.Controls.Count==0){
            var empty=search!=""?"No matching services.":name==Favorites?"Select the star beside a service to add it here.":"No visits yet.";
            Note(services,empty);services.Controls[0].MaximumSize=new Size(316,0);
        }
        services.ResumeLayout(true);
    }
    void ServiceRow(string id,string label){
        var row=new Panel{Height=38,Width=338,Margin=Padding.Empty};
        services.Controls.Add(row);
        if(id==null){
            row.Controls.Add(new Label{Text=label,Left=12,Width=202,Height=36,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Redwood.Muted,Font=menuFont});
            row.Controls.Add(new Label{Text="Coming soon",Left=218,Top=6,Width=110,Height=24,TextAlign=ContentAlignment.MiddleCenter,BackColor=Redwood.Page,ForeColor=Redwood.Muted,Font=menuFont});
            return;
        }
        var link=MenuButton(row,label,291,()=>OpenService(id));link.Name=id;
        if(activeService==id){link.ForeColor=Redwood.Link;link.Font=menuBold;}
        var star=MenuButton(row,"",38,()=>{
            if(!favorites.Remove(id))favorites.Insert(0,id);
            SaveNavigation();ShowCategory(activeCategory);
        });
        star.Name="star-"+id;star.Left=295;
        star.AccessibleName=(favorites.Contains(id)?"Unpin ":"Pin ")+label;
        star.Paint+=(s,e)=>{
            var points=Enumerable.Range(0,10).Select(i=>{
                double angle=i*Math.PI/5-Math.PI/2,r=i%2==0?10:4.7;
                return new PointF(18+(float)(r*Math.Cos(angle)),16+(float)(r*Math.Sin(angle)));
            }).ToArray();
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(favorites.Contains(id))using(var brush=new SolidBrush(Redwood.Link))e.Graphics.FillPolygon(brush,points);
            using(var pen=new Pen(favorites.Contains(id)?Redwood.Link:Redwood.Muted,1.4f))e.Graphics.DrawPolygon(pen,points);
        };
    }
    void OpenService(string id){
        if(!Offered(id))return;
        Navigate(id);
    }
    void ShowContext(string id){
        CloseDrawer();
        activeService=id;
        var category=groups[BaseView(id)];
        contextTitle.Text=category;
        context.SuspendLayout();
        context.AutoScrollPosition=Point.Empty;
        foreach(var pair in nav)pair.Value.Visible=groups[pair.Key]==category&&Available(pair.Key);
        SetScope(id);
        context.ResumeLayout(true);
        Remember(id);
    }
}
