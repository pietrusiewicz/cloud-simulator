using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// A deterministic playback of an isolated simulation plan. Nothing is written
// to the active project, and the player never starts real local/cloud VMs.
sealed class GuidedDemo {
    internal sealed class Step {
        internal readonly string Action, Description, Command, Target;
        internal Step(string action,string description,string command,string target=""){
            Action=action;Description=description;Command=command;Target=target;
        }
    }
    internal sealed class Scenario {
        internal readonly string Name,Goal;
        internal readonly Step[] Steps;
        internal Scenario(string name,string goal,params Step[] steps){Name=name;Goal=goal;Steps=steps;}
    }
    internal static readonly Scenario[] Scenarios={
        new Scenario("01  Web application & outage", "Build an application path, see a dependency fail and verify recovery.",
        new Step("Start with an empty project","A fresh example, independent of your saved Lab projects.",""),
        new Step("Create web server","A Linux server in Warsaw, subnet 10.0.1.0/24.","create vm web 1 2 4 20 Warsaw 1 10 0 Linux","web"),
        new Step("Create database","PostgreSQL in Paris, in a separate subnet.","create database db 1 2 8 40 Paris 2 10 0 PostgreSQL","db"),
        new Step("Connect the networks","Permit traffic between the two simulated subnets in both directions.","route 1 2\nroute 2 1","db"),
        new Step("Link the application","The web server depends on the database.","depends web db","web"),
        new Step("Add load balancer","Put the web server behind a frontend.","lb frontend web","frontend"),
        new Step("Configure DNS","The example hostname points to the frontend.","dns demo.test frontend","demo.test"),
        new Step("Check HTTP","The complete path should now serve an HTTP request.","http demo.test index","demo.test"),
        new Step("Simulate an outage","Stop the database. The application cannot serve requests even though the frontend exists.","stop db","db"),
        new Step("Check HTTP again","The simulated request now fails with HTTP 503.","http demo.test index","demo.test"),
        new Step("Recover the database","Start the database again and verify its dependency is restored.","start db","db"),
        new Step("Verify recovery","A successful HTTP request confirms the demo service recovered.","http demo.test index","demo.test")),
        new Scenario("02  Subnets & routing", "Find a missing return route between two simulated /24 subnets and restore connectivity.",
        new Step("Start with an empty project","We will connect a web VM to a database on a different subnet; this is a simplified network model.",""),
        new Step("Create web VM","Create the simulated web server on subnet 10.0.10.0/24.","create vm app 1 2 4 20 Warsaw 10 10 0 Linux","app"),
        new Step("Create database","Place the database in the separate private subnet 10.0.20.0/24.","create database data 1 2 4 30 Warsaw 20 10 0 PostgreSQL","data"),
        new Step("Configure dependency","Web needs its database; give the web endpoint a DNS name.","depends app data\ndns route.test app","app"),
        new Step("Check before routing","The DNS record exists, but the application dependency has no round trip.","http route.test index","route.test"),
        new Step("Add forward route","The forward route alone is not enough for this simulator's round-trip requirement.","route 10 20","data"),
        new Step("Test one-way route","The round trip is still missing, so HTTP remains unavailable.","http route.test index","route.test"),
        new Step("Add return route","Complete simulated connectivity in both directions.","route 20 10","app"),
        new Step("Verify connectivity","Confirm that web can now reach its database.","ping app data","data"),
        new Step("Verify service","HTTP responds successfully now that the dependency is reachable.","http route.test index","route.test")),
        new Scenario("03  Load balancer & availability", "Observe a two-backend pool survive one failure, lose all capacity and recover.",
        new Step("Start with an empty project","We will create a pool of two simulated backends in one region.",""),
        new Step("Create two web backends","Both instances use one logical pool; this example demonstrates instance, not region, availability.","create vm pool 2 2 4 20 Warsaw 1 10 0 Linux","pool-1"),
        new Step("Add frontend","Attach the load balancer to the pool, then publish the DNS name.","lb edge pool\ndns ha.test edge","edge"),
        new Step("Send a healthy request","At least one available backend serves the request.","http ha.test index","ha.test"),
        new Step("Stop one backend","The remaining backend can still answer.","stop pool-1","pool-1"),
        new Step("Check availability","Observe HTTP 200 via the remaining instance.","http ha.test index","ha.test"),
        new Step("Stop the remaining backend","No healthy backend remains.","stop pool-2","pool-2"),
        new Step("Verify the outage","HTTP fails with 503 because the pool has no healthy backend.","http ha.test index","ha.test"),
        new Step("Restore a backend","Bring the second instance back online.","start pool-2","pool-2"),
        new Step("Verify service recovery","The request succeeds again via the restored backend.","http ha.test index","ha.test"))
    };
    internal int ScenarioIndex {get;private set;}
    internal Scenario Current {get{return Scenarios[ScenarioIndex];}}
    internal Step[] Steps {get{return Current.Steps;}}
    internal void Select(int scenario){
        if(scenario<0||scenario>=Scenarios.Length)throw new ArgumentOutOfRangeException("scenario");
        ScenarioIndex=scenario;Seek(0);
    }
    internal int Index {get;private set;}
    internal SimProject Model {get;private set;}
    internal GuidedDemo(){Seek(0);}
    internal static void SelfTest(){
        var demo=new GuidedDemo();
        Action<bool,string> expect=(ok,what)=>{if(!ok)throw new Exception("Guided demo: "+what);};
        expect(demo.Model.Nodes.Count==0,"empty start");
        for(int i=1;i<demo.Steps.Length;i++)demo.Seek(i);
        expect(demo.Model.Events.Last().Contains("HTTP 200"),"recovered HTTP");
        demo.Seek(9);expect(demo.Model.Events.Last().Contains("HTTP 503"),"failed HTTP");
        demo.Seek(7);expect(demo.Model.Events.Last().Contains("HTTP 200"),"healthy HTTP");
        demo.Seek(0);expect(demo.Model.Nodes.Count==0&&demo.Model.Events.Count==0,"rewind");
        demo.Select(1);demo.Seek(4);expect(demo.Model.Events.Last().Contains("HTTP 503"),"missing route");
        demo.Seek(6);expect(demo.Model.Events.Last().Contains("HTTP 503"),"one-way route");
        demo.Seek(9);expect(demo.Model.Events.Last().Contains("HTTP 200"),"two-way repaired");
        demo.Select(2);demo.Seek(5);expect(demo.Model.Events.Last().Contains("HTTP 200")&&demo.Model.Events.Last().Contains("pool-2"),"one backend remains");
        demo.Seek(7);expect(demo.Model.Events.Last().Contains("HTTP 503"),"all backends down");
        demo.Seek(9);expect(demo.Model.Events.Last().Contains("HTTP 200"),"backend recovery");
        demo.Select(0);expect(demo.Index==0&&demo.Model.Nodes.Count==0,"switch scenario clears state");
        Console.WriteLine("OK three guided scenarios, routing, availability, playback and recovery");
    }
    internal void Seek(int index){
        if(index<0||index>=Steps.Length)throw new ArgumentOutOfRangeException("index");
        var next=SimProject.Parse(string.Join("\n",Steps.Take(index+1).Select(s=>s.Command)));
        Index=index;Model=next;
    }
}

partial class Manager {
    readonly GuidedDemo guided=new GuidedDemo();
    readonly Timer guidedClock=new Timer{Interval=2200};
    readonly TrackBar guidedSeek=new TrackBar{Minimum=0,Maximum=GuidedDemo.Scenarios[0].Steps.Length-1,TickStyle=TickStyle.None,
        AccessibleName="Demo timeline",Width=285,Height=35,AutoSize=false};
    readonly Label guidedTitle=Lesson(),guidedDetail=Lesson(),guidedCount=Lesson(),guidedGoal=Lesson();
    readonly Label guidedTime=Lesson();
    readonly Button[] guidedEpisodes=new Button[GuidedDemo.Scenarios.Length];
    FlowLayoutPanel guidedLibrary,guidedPlayer;
    Button guidedLibraryBack;
    static string DemoTime(int chapter){
        int seconds=(int)Math.Round(chapter*2.2);
        return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
    }
    void GuidedStart(){
        if(guided.Index==guided.Steps.Length-1)GuidedGoto(0);
        guidedClock.Start();guidedPlay.Text="Pause";
    }
    void GuidedShowLibrary(){
        GuidedPause();
        guidedPlayer.Visible=false;guidedLibrary.Visible=true;
        var page=(ScrollableControl)guidedLibrary.Parent;page.AutoScrollPosition=Point.Empty;
    }
    void GuidedOpenEpisode(int index){
        GuidedSelect(index);
        guidedLibrary.Visible=false;guidedPlayer.Visible=true;
        ((ScrollableControl)guidedPlayer.Parent).AutoScrollPosition=Point.Empty;
        GuidedStart();
    }
    static string EpisodeTopic(int index){return new[]{"Application dependencies","Network routing","Instance availability"}[index];}
    static void PaintEpisode(Panel area,PaintEventArgs e,DesignGraph preview){
        e.Graphics.Clear(Redwood.Page);
        float scale=Math.Min((area.Width-16f)/preview.Width,(area.Height-24f)/preview.Height);
        if(scale>0){
            var state=e.Graphics.Save();
            e.Graphics.TranslateTransform((area.Width-preview.Width*scale)/2f,4f);
            e.Graphics.ScaleTransform(scale,scale);preview.Paint(e.Graphics);
            e.Graphics.Restore(state);
        }
        var play=new Rectangle(area.Width-45,area.Height-43,34,32);
        using(var fill=new SolidBrush(Redwood.Accent))e.Graphics.FillRectangle(fill,play);
        using(var arrow=new SolidBrush(Color.White))e.Graphics.FillPolygon(arrow,new[]{
            new Point(play.X+13,play.Y+8),new Point(play.X+13,play.Y+24),new Point(play.X+24,play.Y+16)});
    }
    readonly TextBox guidedResult=new TextBox{ReadOnly=true,Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,Width=620,Height=76};
    readonly Panel guidedCanvas=new Panel{Width=620,Height=280,BackColor=Redwood.Page};
    readonly ListView guidedChapters=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,Width=620,Height=133,HeaderStyle=ColumnHeaderStyle.Nonclickable};
    Button guidedPlay,guidedPrev,guidedNext;
    DesignGraph guidedGraph;
    bool guidedRendering;

    void GuidedPause(){guidedClock.Stop();if(guidedPlay!=null)guidedPlay.Text="Play";}
    void GuidedGoto(int index){
        guided.Seek(index);guidedRendering=true;
        try{
            var step=guided.Steps[index];
            guidedSeek.Value=index;
            guidedTime.Text=DemoTime(index)+" / "+DemoTime(guided.Steps.Length-1);
            guidedTitle.Text=guided.Current.Name.Substring(4)+"  |  "+(index==0?"Ready":step.Action)+"  •  "+(index+1)+" / "+guided.Steps.Length;
            guidedDetail.Text=step.Description;
            guidedCount.Text=guided.Model.Nodes.Count+" resources   /   "+guided.Steps.Take(index+1).Count(s=>s.Command.StartsWith("http "))+" HTTP checks";
            guidedResult.Text=step.Command==""?"The episode starts with an empty project.":
                "> "+step.Command.Replace("\n","\r\n> ")+"\r\n"+string.Join("\r\n",guided.Model.Events.AsEnumerable().Reverse().Take(2).Reverse());
            guidedChapters.SelectedItems.Clear();guidedChapters.Items[index].Selected=true;guidedChapters.Items[index].EnsureVisible();
            guidedGraph=new DesignGraph(guided.Model,guided.Current.Name);
            guidedGraph.Selected=step.Target;
            if(step.Command.StartsWith("http ")){
                var cmd=step.Command.Split(' ');
                guidedGraph.Flow.Add(cmd[1]);
                foreach(var f in guided.Model.TraceWeb(cmd[1],cmd[2]))guidedGraph.Flow.Add(f.Item);
                // Highlight successful topology paths from the host, without hard-coding
                // a particular scenario's node names or claiming a failed link is healthy.
                bool changed=true;
                while(changed){
                    changed=false;
                    foreach(var link in guided.Model.Links())
                        if(link.Up&&guidedGraph.Flow.Contains(link.A)&&guidedGraph.Flow.Add(link.B))changed=true;
                }
            }
            guidedPrev.Enabled=index>0;guidedNext.Enabled=index<guided.Steps.Length-1;
            if(index==guided.Steps.Length-1)GuidedPause();
            guidedCanvas.Invalidate();
        }finally{guidedRendering=false;}
    }
    void GuidedSelect(int scenario){
        GuidedPause();guidedRendering=true;
        try{
            guided.Select(scenario);
            guidedGoal.Text=guided.Current.Name.Substring(4)+"  •  "+guided.Current.Goal;
            guidedSeek.Value=0;guidedSeek.Maximum=guided.Steps.Length-1;
            guidedChapters.Items.Clear();
            for(int i=0;i<guided.Steps.Length;i++)
                guidedChapters.Items.Add(new ListViewItem(new[]{DemoTime(i),guided.Steps[i].Action}));
        }finally{guidedRendering=false;}
        GuidedGoto(0);
    }
    void GuidedTick(){
        if(currentView!="simguided"||!pages.Controls["simguided"].Visible||!guidedPlayer.Visible){GuidedPause();return;}
        if(guided.Index<guided.Steps.Length-1)GuidedGoto(guided.Index+1);
        else GuidedPause();
    }
    void BuildGuidedDemo(){
        var page=Page("simguided","Watch");
        guidedLibrary=new FlowLayoutPanel{Name="episode-library",FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=false,Margin=Padding.Empty};
        page.Controls.Add(guidedLibrary);
        Note(guidedLibrary,"Choose an episode. Cloud Simulator builds the infrastructure, demonstrates an incident and verifies recovery while you watch.");
        var catalog=new FlowLayoutPanel{FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoSize=false,Margin=Padding.Empty};
        guidedLibrary.Controls.Add(catalog);
        var cards=new FlowLayoutPanel[GuidedDemo.Scenarios.Length];
        
        for(int i=0;i<cards.Length;i++){
            int index=i;
            var scenario=GuidedDemo.Scenarios[i];
            var previewDemo=new GuidedDemo();previewDemo.Select(i);previewDemo.Seek(scenario.Steps.Length-1);
            var preview=new DesignGraph(previewDemo.Model,scenario.Name);
            var card=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=false,
                Height=264,Padding=new Padding(9),Margin=new Padding(5,0,7,10),BackColor=Redwood.Surface};
            cards[i]=card;catalog.Controls.Add(card);
            var thumb=new Panel{Height=125,BackColor=Redwood.Page,Cursor=Cursors.Hand,
                AccessibleName=scenario.Name+" topology preview"};
            card.Controls.Add(thumb);
            thumb.Paint+=(sender,args)=>PaintEpisode(thumb,args,preview);
            thumb.Click+=(sender,args)=>GuidedOpenEpisode(index);
            var title=new Label{Text=scenario.Name.Substring(4),Font=new Font("Segoe UI",11,FontStyle.Bold),
                Height=42,UseMnemonic=false,Margin=new Padding(3,5,3,0)};
            card.Controls.Add(title);
            card.Controls.Add(new Label{Text=EpisodeTopic(i)+"  •  "+DemoTime(scenario.Steps.Length-1)+" at 1x",
                Height=23,ForeColor=Redwood.Muted,Margin=new Padding(3,0,3,0)});
            guidedEpisodes[i]=Add(card,"Watch episode",()=>GuidedOpenEpisode(index),true);
            guidedEpisodes[i].AccessibleName="Watch "+scenario.Name.Substring(4);
        }
        Note(guidedLibrary,"All episodes are offline simulations. Nothing is written to your saved projects or local virtual machines.");
        guidedPlayer=new FlowLayoutPanel{Name="episode-player",FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=false,
            Margin=Padding.Empty,Visible=false};
        page.Controls.Add(guidedPlayer);
        guidedLibraryBack=Add(guidedPlayer,"Back to episodes",GuidedShowLibrary);
        guidedPlayer.Controls.Add(guidedTitle);
        guidedPlayer.Controls.Add(guidedCanvas);
        var timeline=SimLine(guidedPlayer);timeline.Controls.Add(guidedSeek);guidedTime.Margin=new Padding(3,8,3,3);timeline.Controls.Add(guidedTime);
        var toolbar=SimLine(guidedPlayer);
        guidedPlay=Add(toolbar,"Play",()=>{
            if(guidedClock.Enabled){GuidedPause();return;}GuidedStart();
        },true);
        guidedPrev=Add(toolbar,"Previous",()=>{GuidedPause();GuidedGoto(Math.Max(0,guided.Index-1));});
        guidedNext=Add(toolbar,"Next",()=>{GuidedPause();GuidedGoto(Math.Min(guided.Steps.Length-1,guided.Index+1));});
        Add(toolbar,"Restart",()=>{GuidedPause();GuidedGoto(0);});
        var speed=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=85,AccessibleName="Playback speed"};
        speed.Items.AddRange(new[]{ "0.5x","1x","2x" });speed.SelectedIndex=1;toolbar.Controls.Add(speed);
        speed.SelectedIndexChanged+=(sender,args)=>guidedClock.Interval=new[]{4400,2200,1100}[speed.SelectedIndex];
        guidedPlayer.Controls.Add(guidedGoal);guidedPlayer.Controls.Add(guidedDetail);guidedPlayer.Controls.Add(guidedCount);
        guidedPlayer.Controls.Add(guidedResult);
        guidedResult.Font=new Font(FontFamily.GenericMonospace,9);
        guidedChapters.Columns.Add("Time",75);guidedChapters.Columns.Add("Chapter",350);
        guidedChapters.AccessibleName="Episode chapters";
        guidedPlayer.Controls.Add(guidedChapters);TableStyle(guidedChapters);
        guidedChapters.SelectedIndexChanged+=(sender,args)=>{if(!guidedRendering&&guidedChapters.SelectedIndices.Count==1){GuidedPause();GuidedGoto(guidedChapters.SelectedIndices[0]);}};
        guidedSeek.ValueChanged+=(sender,args)=>{if(!guidedRendering){GuidedPause();GuidedGoto(guidedSeek.Value);}};
        guidedCanvas.Paint+=(sender,args)=>{
            if(guidedGraph==null)return;
            args.Graphics.Clear(Redwood.Page);
            float scale=Math.Min((guidedCanvas.Width-8f)/guidedGraph.Width,(guidedCanvas.Height-8f)/guidedGraph.Height);
            if(scale<=0)return;
            args.Graphics.TranslateTransform((guidedCanvas.Width-guidedGraph.Width*scale)/2f,4f);
            args.Graphics.ScaleTransform(scale,scale);guidedGraph.Paint(args.Graphics);
        };
        Action fit=()=>{
            int width=Math.Max(280,page.ClientSize.Width-page.Padding.Horizontal-32);
            int columns=width>=900?3:width>=610?2:1,cardWidth=width/columns-12;
            guidedLibrary.Width=guidedPlayer.Width=catalog.Width=width;
            catalog.Height=((cards.Length+columns-1)/columns)*274;
            guidedLibrary.Height=catalog.Height+120;
            foreach(var card in cards){
                card.Width=cardWidth;
                int inner=Math.Max(120,cardWidth-card.Padding.Horizontal-7);
                foreach(Control item in card.Controls)if(item is Panel||item is Label)item.Width=inner;
            }
            guidedCanvas.Width=guidedResult.Width=guidedChapters.Width=width-10;
            guidedCanvas.Height=Math.Max(190,Math.Min(280,width/3));
            timeline.MaximumSize=new Size(width,0);toolbar.MaximumSize=new Size(width,0);
            guidedSeek.Width=Math.Max(125,width-150);
            guidedChapters.Columns[1].Width=Math.Max(170,width-105);
            foreach(var label in new[]{guidedGoal,guidedDetail,guidedTitle})label.MaximumSize=new Size(width-15,0);
            guidedPlayer.Height=guidedCanvas.Height+520;
        };
        page.Resize+=(sender,args)=>fit();page.VisibleChanged+=(sender,args)=>{if(!page.Visible)GuidedShowLibrary();else {fit();guidedCanvas.Invalidate();}};
        fit();
        guidedClock.Tick+=(sender,args)=>GuidedTick();
        Disposed+=(sender,args)=>guidedClock.Dispose();
        GuidedSelect(0);
    }
    void CheckGuidedDemo(){
        var old=sim.Source;int oldVms=machineRows.Count;string project=simName;
        Visit("simguided");
        Expect(guidedLibrary.Visible&&!guidedPlayer.Visible&&guidedEpisodes.All(b=>b.Visible),"watch opens episode library");
        CaptureCloud("watch-library");
        guidedEpisodes[0].PerformClick();
        Expect(guided.Index==0&&guidedPlayer.Visible&&!guidedLibrary.Visible&&guidedClock.Enabled,"episode starts playing automatically");
        GuidedTick();Expect(guided.Index==1&&guided.Model.Nodes.Count==1,"auto advances and creates resource");
        guidedPlay.PerformClick();Expect(!guidedClock.Enabled,"pause");
        guidedSeek.Value=7;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"healthy response");
        guidedSeek.Value=9;Expect(guided.Model.Events.Last().Contains("HTTP 503"),"outage response");
        guidedSeek.Value=11;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"recovery");
        CaptureCloud("guided-demo");
        guidedPrev.PerformClick();Expect(guided.Index==10,"back");
        guidedSeek.Value=0;Expect(guided.Model.Nodes.Count==0,"rewind isolated model");
        guidedLibraryBack.PerformClick();Expect(guidedLibrary.Visible&&!guidedClock.Enabled,"return to library pauses");
        guidedEpisodes[1].PerformClick();Expect(guided.Index==0&&guided.Model.Nodes.Count==0&&guidedClock.Enabled,"scenario switch resets plan and autoplays");
        Expect(guidedSeek.Maximum==9&&guidedChapters.Items.Count==10,"scenario timeline and chapter list");
        guidedSeek.Value=6;Expect(guided.Model.Events.Last().Contains("HTTP 503")&&!guidedClock.Enabled,"network outage and seek pauses");
        guidedSeek.Value=9;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"network recovered");CaptureCloud("guided-routing");
        guidedLibraryBack.PerformClick();guidedEpisodes[2].PerformClick();
        guidedChapters.SelectedItems.Clear();guidedChapters.Items[5].Selected=true;
        Expect(guided.Index==5&&!guidedClock.Enabled,"chapter selection pauses and seeks");Expect(guided.Model.Events.Last().Contains("HTTP 200"),"redundant pool");
        guidedSeek.Value=7;Expect(guided.Model.Events.Last().Contains("HTTP 503"),"pool outage");CaptureCloud("guided-balancer");
        guidedSeek.Value=9;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"pool recovered");
        guidedLibraryBack.PerformClick();guidedEpisodes[0].PerformClick();
        Visit("simulation");Expect(!guidedClock.Enabled,"pause outside page");
        Visit("simguided");Expect(guidedLibrary.Visible&&!guidedPlayer.Visible,"reopening Watch shows library");Visit("simulation");
        Expect(sim.Source==old&&simName==project&&machineRows.Count==oldVms,"existing labs and VMs unchanged");
        Console.WriteLine("OK guided playback, seeking, recovery and isolated state");
    }
}
