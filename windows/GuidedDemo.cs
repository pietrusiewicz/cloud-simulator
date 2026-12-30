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
    internal static readonly Step[] Steps={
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
        new Step("Verify recovery","A successful HTTP request confirms the demo service recovered.","http demo.test index","demo.test")
    };
    internal int Index {get;private set;}
    internal SimProject Model {get;private set;}
    internal GuidedDemo(){Seek(0);}
    internal static void SelfTest(){
        var demo=new GuidedDemo();
        Action<bool,string> expect=(ok,what)=>{if(!ok)throw new Exception("Guided demo: "+what);};
        expect(demo.Model.Nodes.Count==0,"empty start");
        for(int i=1;i<Steps.Length;i++)demo.Seek(i);
        expect(demo.Model.Events.Last().Contains("HTTP 200"),"recovered HTTP");
        demo.Seek(9);expect(demo.Model.Events.Last().Contains("HTTP 503"),"failed HTTP");
        demo.Seek(7);expect(demo.Model.Events.Last().Contains("HTTP 200"),"healthy HTTP");
        demo.Seek(0);expect(demo.Model.Nodes.Count==0&&demo.Model.Events.Count==0,"rewind");
        Console.WriteLine("OK guided model playback and recovery");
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
    readonly TrackBar guidedSeek=new TrackBar{Minimum=0,Maximum=GuidedDemo.Steps.Length-1,TickStyle=TickStyle.None,
        AccessibleName="Demo timeline",Width=285,Height=35,AutoSize=false};
    readonly Label guidedTitle=Lesson(),guidedDetail=Lesson(),guidedCount=Lesson();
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
            var step=GuidedDemo.Steps[index];
            guidedSeek.Value=index;
            guidedTitle.Text=(index==0?"Ready":step.Action)+"  •  "+(index+1)+" / "+GuidedDemo.Steps.Length;
            guidedDetail.Text=step.Description;
            guidedCount.Text=guided.Model.Nodes.Count+" resources   /   "+GuidedDemo.Steps.Take(index+1).Count(s=>s.Command.StartsWith("http "))+" HTTP checks";
            guidedResult.Text=step.Command==""?"Press Play to watch the simulation.":
                "> "+step.Command.Replace("\n","\r\n> ")+"\r\n"+string.Join("\r\n",guided.Model.Events.AsEnumerable().Reverse().Take(2).Reverse());
            guidedChapters.SelectedItems.Clear();guidedChapters.Items[index].Selected=true;guidedChapters.Items[index].EnsureVisible();
            guidedGraph=new DesignGraph(guided.Model,"Guided demo");
            guidedGraph.Selected=step.Target;
            if(step.Command.StartsWith("http ")){
                foreach(var f in guided.Model.TraceWeb("demo.test","index"))guidedGraph.Flow.Add(f.Item);
                guidedGraph.Flow.Add("frontend");
                if(guided.Model.Events.Last().Contains("HTTP 200")){guidedGraph.Flow.Add("web");guidedGraph.Flow.Add("db");}
                guidedGraph.Flow.Add("demo.test");
            }
            guidedPrev.Enabled=index>0;guidedNext.Enabled=index<GuidedDemo.Steps.Length-1;
            if(index==GuidedDemo.Steps.Length-1)GuidedPause();
            guidedCanvas.Invalidate();
        }finally{guidedRendering=false;}
    }
    void GuidedTick(){
        if(currentView!="simguided"||!pages.Controls["simguided"].Visible){GuidedPause();return;}
        if(guided.Index<GuidedDemo.Steps.Length-1)GuidedGoto(guided.Index+1);
        else GuidedPause();
    }
    void BuildGuidedDemo(){
        var page=Page("simguided","Guided demo");
        Note(page,"Watch a complete infrastructure walkthrough. Play, pause, skip or jump between chapters. All actions run in an isolated offline simulation; your existing projects are unchanged.");
        var toolbar=SimLine(page);
        guidedPlay=Add(toolbar,"Play",()=>{
            if(guidedClock.Enabled){GuidedPause();return;}
            if(guided.Index==GuidedDemo.Steps.Length-1)GuidedGoto(0);
            guidedClock.Start();guidedPlay.Text="Pause";
        },true);
        guidedPrev=Add(toolbar,"Previous",()=>{GuidedPause();GuidedGoto(Math.Max(0,guided.Index-1));});
        guidedNext=Add(toolbar,"Next",()=>{GuidedPause();GuidedGoto(Math.Min(GuidedDemo.Steps.Length-1,guided.Index+1));});
        Add(toolbar,"Restart",()=>{GuidedPause();GuidedGoto(0);});
        var speed=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=85,AccessibleName="Playback speed"};
        speed.Items.AddRange(new[]{ "0.5x","1x","2x" });speed.SelectedIndex=1;toolbar.Controls.Add(speed);
        speed.SelectedIndexChanged+=(s,e)=>guidedClock.Interval=new[]{4400,2200,1100}[speed.SelectedIndex];
        page.Controls.Add(guidedTitle);page.Controls.Add(guidedDetail);
        var timeline=SimLine(page);timeline.Controls.Add(guidedSeek);timeline.Controls.Add(guidedCount);
        page.Controls.Add(guidedCanvas);page.Controls.Add(guidedResult);
        guidedResult.Font=new Font(FontFamily.GenericMonospace,9);
        guidedChapters.Columns.Add("Chapter",65);guidedChapters.Columns.Add("Action",220);
        for(int i=0;i<GuidedDemo.Steps.Length;i++)guidedChapters.Items.Add(new ListViewItem(new[]{(i+1).ToString("00"),GuidedDemo.Steps[i].Action}));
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
        GuidedGoto(0);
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
        guidedPlay.PerformClick();Visit("simulation");Expect(!guidedClock.Enabled,"pause outside page");
        Expect(sim.Source==old&&simName==project&&machineRows.Count==oldVms,"existing labs and VMs unchanged");
        Console.WriteLine("OK guided playback, seeking, recovery and isolated state");
    }
}
