using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

sealed partial class SimProject {
    // Public IPv4 Linux general purpose bundles. Offline reference only.
    static readonly int[,] bundles={
        {2,1,40,7},{2,2,60,12},{2,4,80,24},{2,8,160,44},
        {4,16,320,84},{8,32,640,164},{16,64,1280,384}
    };
    internal int Bundle(Node n){
        if(n.Kind!="vm")return 0;
        for(int i=0;i<bundles.GetLength(0);i++)
            if(n.Cpu<=bundles[i,0]&&n.Ram<=bundles[i,1]&&n.Disk+n.Extra<=bundles[i,2])return bundles[i,3];
        return 0;
    }
    internal int ReferenceUsd {get{return Nodes.Values.Sum(n=>Bundle(n)*n.Replicas);}}
    internal int Unpriced {get{return Nodes.Values.Count(n=>Bundle(n)==0);}}
    internal string Summary(){
        return Nodes.Count+" resources | h"+Hour+" | "+Total.ToString("F4",CultureInfo.InvariantCulture)+" credits used | "+
            Rate.ToString("F4",CultureInfo.InvariantCulture)+" credits/h | "+Findings().Count()+" issues";
    }
    internal IEnumerable<string> InventoryLines(){
        yield return "NAME\tTYPE\tREGION\tIP\tSTATE\tREADY\tCREDITS/H";
        foreach(var n in Nodes.Values.OrderBy(n=>n.Name,StringComparer.Ordinal))
            yield return string.Join("\t",n.Name,n.Kind,n.Region,n.Ip,State(n),ReadyCount(n).ToString(),(n.Storage+(Active(n)?n.Compute:0)).ToString("F4",CultureInfo.InvariantCulture));
    }
}

public static class CloudCommands {
    static string Read(string path){
        if(new FileInfo(path).Length>256000)throw new IOException("Plan too large.");
        return File.ReadAllText(path);
    }
    internal static string Query(SimProject p,string command){
        switch(command){
            case "status":return p.Summary();
            case "list":return string.Join("\r\n",p.InventoryLines());
            case "issues":return string.Join("\r\n",p.Findings().Select(f=>f.Item+"    "+f.Result+"    "+f.Explanation).DefaultIfEmpty("Clear"));
            case "events":return string.Join("\r\n",p.Events.AsEnumerable().Reverse().Take(50));
            case "cost":return p.Summary()+"\r\nLinux VM reference, USD/month "+p.ReferenceUsd+" | excluded resources "+p.Unpriced;
            default:throw new ArgumentException("Expected status, list, issues, events or cost.");
        }
    }
    public static string Run(string[] args){
        if(args.Length==0||args[0]=="help")return @"cloudctl status|list|issues|events|cost FILE.lab
cloudctl compare FIRST.lab SECOND.lab
cloudctl preview FILE.lab COMMAND ...
cloudctl apply FILE.lab NEW.lab COMMAND ...
cloudctl export FILE.lab NEW.png|NEW.svg|NEW.pdf
cloudctl stress FILE.lab HOST REQUESTS_PER_SECOND SECONDS
All inputs are local. Apply creates a separate plan.";
        if(args.Length<2)throw new ArgumentException("Specify a .lab file.");
        var p=SimProject.Parse(Read(args[1]));
        if(args.Length==2)return Query(p,args[0]);
        if(args[0]=="compare"&&args.Length==3)return p.Compare(SimProject.Parse(Read(args[2])));
        if(args[0]=="stress"&&args.Length==5)return p.Benchmark(args[2],int.Parse(args[3]),int.Parse(args[4])).Report;
        if(args[0]=="export"&&args.Length==3){
            var temp=args[2]+"."+Guid.NewGuid().ToString("N")+Path.GetExtension(args[2]);
            try{new DesignGraph(p,Path.GetFileNameWithoutExtension(args[1])).Export(temp);File.Move(temp,args[2]);}
            finally{if(File.Exists(temp))File.Delete(temp);}
            return "Exported "+args[2];
        }
        bool save=args[0]=="apply";
        if(!save&&args[0]!="preview"||save&&args.Length<4)throw new ArgumentException("Run cloudctl help.");
        var next=SimProject.Parse(p.Source+"\n"+string.Join(" ",args.Skip(save?3:2)));
        if(save){
            if(!args[2].EndsWith(".lab",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Output must be a new .lab file.");
            using(var file=new FileStream(args[2],FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var text=new StreamWriter(file))text.Write(next.Source);
        }
        return p.Compare(next)+"\r\n"+string.Join("\r\n",next.Events.Skip(p.Events.Count));
    }
}

partial class Manager {
    readonly TextBox shellOutput=new TextBox{ReadOnly=true,Multiline=true,WordWrap=false,Width=620,Height=322,ScrollBars=ScrollBars.Both,MaxLength=500000};
    readonly TextBox shellInput=new TextBox{Width=487,AccessibleName="Local simulation command"};
    readonly List<string> shellHistory=new List<string>();
    int shellPos;
    string shellProject;
    void ShellRun(string line){
        string result;
        if(line=="help")result="status | list | issues | events | cost | clear\r\npreview COMMAND   /   run COMMAND\r\nExample: preview fail Warsaw\r\nUse Project plan for syntax. Up and Down recall earlier commands.";
        else if(line=="clear"){shellOutput.Clear();return;}
        else if(line.StartsWith("preview ")||line.StartsWith("run ")){
            bool preview=line.StartsWith("preview ");
            string cmd=line.Substring(preview?8:4).Trim();
            if(cmd.Length==0)throw new Exception("Enter a plan command.");
            var next=SimProject.Parse(sim.Source+"\n"+cmd);
            result=sim.Compare(next)+"\r\n"+string.Join("\r\n",next.Events.Skip(sim.Events.Count));
            if(!preview){
                if(dirty)throw new Exception("Save or discard the plan draft first.");
                if(cmd.StartsWith("remove ")&&!Confirm("Remove this simulated resource?"))return;
                StoreParsed(next);
            }
        }else result=CloudCommands.Query(sim,line);
        shellOutput.AppendText(simName+" / "+sim.Actor+" > "+line+"\r\n"+result+"\r\n\r\n");
    }
    void BuildTerminal(){
        var page=Page("simterminal","Simulation terminal");
        shellOutput.Font=new System.Drawing.Font(System.Drawing.FontFamily.GenericMonospace,9);
        Note(page,"Local project only. Preview calculates changes. Run saves them. Type help for commands.");
        page.Controls.Add(shellOutput);var row=SimLine(page);row.Controls.Add(shellInput);
        var enter=Add(row,"Enter",()=>{
            string line=shellInput.Text.Trim();if(line=="")return;
            shellHistory.Add(line);shellPos=shellHistory.Count;
            try{ShellRun(line);shellInput.Clear();}
            catch(Exception e){shellOutput.AppendText("Error    "+e.Message+"\r\n");}
            shellInput.Focus();
        },true);
        shellInput.KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;enter.PerformClick();}
            if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){
                e.SuppressKeyPress=true;shellPos=Math.Max(0,Math.Min(shellHistory.Count,shellPos+(e.KeyCode==Keys.Up?-1:1)));
                shellInput.Text=shellPos==shellHistory.Count?"":shellHistory[shellPos];shellInput.Select(shellInput.Text.Length,0);
            }
        };
        Action fit=()=>shellOutput.Width=Math.Max(610,page.ClientSize.Width-75);
        page.Resize+=(s,e)=>fit();page.VisibleChanged+=(s,e)=>fit();
    }
    void RefreshTerminal(){
        if(shellProject!=simName){shellProject=simName;shellOutput.Clear();shellHistory.Clear();shellPos=0;shellInput.Clear();}
        ShellRun("status");
    }
    readonly ComboBox priceOther=SimChoice(210);
    readonly Label priceInfo=Lesson();
    readonly ListView prices=new ListView{View=View.Details,Width=610,Height=230,FullRowSelect=true};
    void ShowPrices(){
        var current=sim;var compare=priceOther.SelectedIndex>0?SimProject.Parse(ReadSim(SimFile(priceOther.Text))):null;
        prices.BeginUpdate();prices.Items.Clear();
        try{
            foreach(var p in new[]{current,compare}.Where(m=>m!=null)){
                string label=p==sim?simName:priceOther.Text;
                foreach(var n in p.Nodes.Values){
                    int unit=p.Bundle(n);
                    prices.Items.Add(new ListViewItem(new[]{label,n.Name,n.Cpu+" / "+n.Ram+" / "+(n.Disk+n.Extra),n.Replicas.ToString(),unit==0?"Excluded":"$"+(unit*n.Replicas)}));
                }
            }
        }finally{prices.EndUpdate();}
        Func<SimProject,string> quote=p=>"$"+p.ReferenceUsd+" / month    •    "+p.Unpriced+" excluded    •    "+(p.Rate*730).ToString("F2")+" credits / 730 h";
        priceInfo.Text=simName+"    "+quote(sim);
        if(compare!=null)priceInfo.Text+="\r\n"+priceOther.Text+"    "+quote(compare)+"\r\nVM price difference    "+(compare.ReferenceUsd-current.ReferenceUsd).ToString("+0;-0;0")+" USD/month";
    }
    void BuildPrices(){
        var page=Page("simcompare","Compare projects");
        var line=SimLine(page);line.Controls.Add(priceOther);Add(line,"Compare",ShowPrices,true);
        page.Controls.Add(priceInfo);page.Controls.Add(prices);
        foreach(var title in new[]{"Project","Resource","CPU / RAM / SSD","Copies","USD / month"})prices.Columns.Add(title,120);
        prices.Columns[2].Width=155;TableStyle(prices);
        Note(page,"AWS Lightsail • Linux general purpose with IPv4 • US East reference • 29 Dec 2026. A full month per allocated VM, including stopped VMs. Nearest fitting bundle by CPU, RAM and combined disk. Simulated GiB counts are matched numerically to listed GB.");
        Note(page,"Excludes services, unmatched sizes, taxes, extra storage, overages and discounts. Fictional credits cover the whole simulation separately. Prices are an offline estimate.");
        Add(page,"View source",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://aws.amazon.com/lightsail/pricing/"){UseShellExecute=true}));
        page.Resize+=(s,e)=>prices.Width=Math.Max(610,page.ClientSize.Width-75);
    }
    void RefreshPrices(){
        FillNames(priceOther,new[]{"Current project"}.Concat(Directory.GetFiles(simRoot,"project-*.lab")
            .Select(f=>Path.GetFileNameWithoutExtension(f).Substring(8)).Where(n=>n!=simName)),0);
        priceOther.SelectedIndex=0;ShowPrices();
    }
}
