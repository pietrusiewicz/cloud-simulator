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
    readonly ComboBox guidedSelector=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=340,AccessibleName="Guided scenario"};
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
            guidedTitle.Text=(index==0?"Ready":step.Action)+"  •  "+(index+1)+" / "+guided.Steps.Length;
            guidedDetail.Text=step.Description;
            guidedCount.Text=guided.Model.Nodes.Count+" resources   /   "+guided.Steps.Take(index+1).Count(s=>s.Command.StartsWith("http "))+" HTTP checks";
            guidedResult.Text=step.Command==""?"Press Play to watch the simulation.":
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
            guidedGoal.Text=guided.Current.Goal;
            guidedSeek.Value=0;guidedSeek.Maximum=guided.Steps.Length-1;
            guidedChapters.Items.Clear();
            for(int i=0;i<guided.Steps.Length;i++)
                guidedChapters.Items.Add(new ListViewItem(new[]{(i+1).ToString("00"),guided.Steps[i].Action}));
        }finally{guidedRendering=false;}
        GuidedGoto(0);
    }
    void GuidedTick(){
        if(currentView!="simguided"||!pages.Controls["simguided"].Visible){GuidedPause();return;}
        if(guided.Index<guided.Steps.Length-1)GuidedGoto(guided.Index+1);
        else GuidedPause();
    }
    void BuildGuidedDemo(){
        var page=Page("simguided","Guided demo");
        Note(page,"Choose a guided scenario. Each plays through infrastructure configuration, a check, an incident and recovery. All actions run in an isolated offline simulation; your existing projects are unchanged.");
        var catalog=SimLine(page);
        catalog.Controls.Add(new Label{Text="Scenario",AutoSize=true,Margin=new Padding(0,8,7,0)});
        catalog.Controls.Add(guidedSelector);
        guidedSelector.Items.AddRange(GuidedDemo.Scenarios.Select(x=>x.Name).ToArray());
        guidedSelector.SelectedIndex=0;
        page.Controls.Add(guidedGoal);
        var toolbar=SimLine(page);
        guidedPlay=Add(toolbar,"Play",()=>{
            if(guidedClock.Enabled){GuidedPause();return;}
            if(guided.Index==guided.Steps.Length-1)GuidedGoto(0);
            guidedClock.Start();guidedPlay.Text="Pause";
        },true);
        guidedPrev=Add(toolbar,"Previous",()=>{GuidedPause();GuidedGoto(Math.Max(0,guided.Index-1));});
        guidedNext=Add(toolbar,"Next",()=>{GuidedPause();GuidedGoto(Math.Min(guided.Steps.Length-1,guided.Index+1));});
        Add(toolbar,"Restart",()=>{GuidedPause();GuidedGoto(0);});
        var speed=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=85,AccessibleName="Playback speed"};
        speed.Items.AddRange(new[]{ "0.5x","1x","2x" });speed.SelectedIndex=1;toolbar.Controls.Add(speed);
        speed.SelectedIndexChanged+=(s,e)=>guidedClock.Interval=new[]{4400,2200,1100}[speed.SelectedIndex];
        page.Controls.Add(guidedTitle);page.Controls.Add(guidedDetail);
        var timeline=SimLine(page);timeline.Controls.Add(guidedSeek);timeline.Controls.Add(guidedCount);
        page.Controls.Add(guidedCanvas);page.Controls.Add(guidedResult);
        guidedResult.Font=new Font(FontFamily.GenericMonospace,9);
        guidedChapters.Columns.Add("Chapter",65);guidedChapters.Columns.Add("Action",220);
        page.Controls.Add(guidedChapters);FitTable(page,guidedChapters);
        guidedChapters.SelectedIndexChanged+=(s,e)=>{if(!guidedRendering&&guidedChapters.SelectedIndices.Count==1){GuidedPause();GuidedGoto(guidedChapters.SelectedIndices[0]);}};
        guidedSeek.ValueChanged+=(s,e)=>{if(!guidedRendering){GuidedPause();GuidedGoto(guidedSeek.Value);}};
        guidedCanvas.Paint+=(s,e)=>{
            if(guidedGraph==null)return;
            e.Graphics.Clear(Redwood.Page);
            float scale=Math.Min((guidedCanvas.Width-8f)/guidedGraph.Width,(guidedCanvas.Height-8f)/guidedGraph.Height);
            if(scale<=0)return;
            e.Graphics.TranslateTransform((guidedCanvas.Width-guidedGraph.Width*scale)/2f,4f);
            e.Graphics.ScaleTransform(scale,scale);guidedGraph.Paint(e.Graphics);
        };
        Action fit=()=>guidedResult.Width=guidedCanvas.Width=Math.Max(610,page.ClientSize.Width-75);
        page.Resize+=(s,e)=>fit();fit();
        guidedClock.Tick+=(s,e)=>GuidedTick();
        page.VisibleChanged+=(s,e)=>{if(!page.Visible)GuidedPause();else guidedCanvas.Invalidate();};
        Disposed+=(s,e)=>guidedClock.Dispose();
        guidedSelector.SelectedIndexChanged+=(s,e)=>{if(guidedSelector.SelectedIndex>=0)GuidedSelect(guidedSelector.SelectedIndex);};
        GuidedSelect(0);
    }
    void CheckGuidedDemo(){
        var old=sim.Source;int oldVms=machineRows.Count;string project=simName;
        Visit("simguided");
        Expect(guided.Index==0,"guided begins empty");
        guidedPlay.PerformClick();Expect(guidedClock.Enabled,"play");
        GuidedTick();Expect(guided.Index==1&&guided.Model.Nodes.Count==1,"auto advances and creates resource");
        guidedPlay.PerformClick();Expect(!guidedClock.Enabled,"pause");
        guidedSeek.Value=7;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"healthy response");
        guidedSeek.Value=9;Expect(guided.Model.Events.Last().Contains("HTTP 503"),"outage response");
        guidedSeek.Value=11;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"recovery");
        CaptureCloud("guided-demo");
        guidedPrev.PerformClick();Expect(guided.Index==10,"back");
        guidedSeek.Value=0;Expect(guided.Model.Nodes.Count==0,"rewind isolated model");
        guidedSelector.SelectedIndex=1;Expect(guided.Index==0&&guided.Model.Nodes.Count==0,"scenario switch resets plan");
        Expect(guidedSeek.Maximum==9&&guidedChapters.Items.Count==10,"scenario timeline and chapter list");
        guidedSeek.Value=6;Expect(guided.Model.Events.Last().Contains("HTTP 503"),"network outage");
        guidedSeek.Value=9;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"network recovered");CaptureCloud("guided-routing");
        guidedSelector.SelectedIndex=2;guidedSeek.Value=5;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"redundant pool");
        guidedSeek.Value=7;Expect(guided.Model.Events.Last().Contains("HTTP 503"),"pool outage");CaptureCloud("guided-balancer");
        guidedSeek.Value=9;Expect(guided.Model.Events.Last().Contains("HTTP 200"),"pool recovered");
        guidedSelector.SelectedIndex=0;
        guidedPlay.PerformClick();Visit("simulation");Expect(!guidedClock.Enabled,"pause outside page");
        Expect(sim.Source==old&&simName==project&&machineRows.Count==oldVms,"existing labs and VMs unchanged");
        Console.WriteLine("OK guided playback, seeking, recovery and isolated state");
    }
}
