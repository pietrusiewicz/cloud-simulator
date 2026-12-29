using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Manager {
    readonly TextBox checkpointName=new TextBox{Width=174,AccessibleName="Checkpoint name"};
    readonly ComboBox checkpoints=SimChoice(240);
    readonly TextBox trial=new TextBox{Width=610,Height=88,Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=256000,AccessibleName="What-if commands"};
    readonly TextBox differences=new TextBox{Width=610,Height=173,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false};
    readonly Label trialInfo=Lesson(),checkpointInfo=Lesson();
    Button commitTrial;
    string baseline,trialSource;
    readonly ComboBox experimentKind=SimChoice(176),experimentRegion=SimChoice(142);
    string CheckpointFolder {get{return Path.Combine(simRoot,"Checkpoints",Path.GetFileNameWithoutExtension(SimFile(simName)));}}
    string CheckpointFile(string name){return Path.Combine(CheckpointFolder,Path.GetFileName(SimFile(name)));}
    void MakeCheckpoint(string name){
        if(dirty)throw new Exception("Save your project plan first.");
        var file=CheckpointFile(name);
        Directory.CreateDirectory(CheckpointFolder);
        if(File.Exists(file))throw new Exception("Choose a new name. The existing checkpoint was kept.");
        using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream))writer.Write(sim.Source);
    }
    void RefreshCheckpoints(){
        var names=Directory.Exists(CheckpointFolder)?Directory.GetFiles(CheckpointFolder,"project-*.lab")
            .OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).Select(f=>Path.GetFileNameWithoutExtension(f).Substring(8)):Enumerable.Empty<string>();
        FillNames(checkpoints,names,0);
        FillNames(experimentRegion,sim.Nodes.Values.Select(n=>n.Region).Distinct().OrderBy(r=>r),0);
        checkpointInfo.Text=simName+"    /    Hour "+sim.Hour+"    /    "+checkpoints.Items.Count+(checkpoints.Items.Count==1?" named checkpoint":" named checkpoints");
        InvalidateTrial();
    }
    void InvalidateTrial(){
        trialSource=baseline=null;commitTrial.Enabled=false;
        trialInfo.Text="Preview a checkpoint or test commands without changing the saved project.";
        differences.Clear();
    }
    void PreviewExperiment(string source,string caption){
        InvalidateTrial();
        if(dirty)throw new Exception("Apply or discard the draft in Project plan first.");
        var next=SimProject.Parse(source);
        var changes=sim.Changes(next).ToArray();
        var rows=changes.Select(c=>c.Item+"   /   "+c.Result+"    "+c.Explanation);
        var events=next.Events.Skip(sim.Events.TakeWhile((s,i)=>i<next.Events.Count&&next.Events[i]==s).Count()).Take(100);
        differences.Lines=new[]{sim.Compare(next),""}.Concat(rows.Take(1000)).Concat(new[]{"","Events in proposed history (first 100)"}).Concat(events).ToArray();
        trialInfo.Text=caption+"    /    "+changes.Length+" resource and issue changes    /    "+(next.Total-sim.Total).ToString("+0.0000;-0.0000;0")+" credits";
        baseline=sim.Source;trialSource=next.Source;commitTrial.Enabled=baseline!=trialSource;
    }
    void CommitExperiment(){
        if(dirty||trialSource==null||baseline!=sim.Source)throw new Exception("The project changed. Preview again.");
        SaveSim(trialSource);trial.Clear();RefreshCheckpoints();
        trialInfo.Text="Applied. Open Project plan → Previous save to review the previous state.";
    }
    void BuildCheckpoints(){
        var page=Page("simhistory","Checkpoints and experiments");
        page.Controls.Add(checkpointInfo);
        var make=SimLine(page);
        make.Controls.Add(new Label{Text="Name",AutoSize=true,Margin=new Padding(5,8,2,0)});
        make.Controls.Add(checkpointName);
        Add(make,"Save checkpoint",()=>{
            string id=checkpointName.Text.Trim();MakeCheckpoint(id);RefreshCheckpoints();checkpoints.SelectedItem=id;checkpointName.Clear();
        });
        Add(make,"Save as new project",()=>{
            var id=checkpointName.Text.Trim();
            if(File.Exists(SimFile(id)))throw new Exception("Project exists. Choose a new name.");
            OpenSim(id,sim.Source);RefreshCheckpoints();
        });
        var review=SimLine(page);review.Controls.Add(checkpoints);
        Add(review,"Compare",()=>{
            if(checkpoints.SelectedIndex<0)throw new Exception("Save a checkpoint first.");
            PreviewExperiment(ReadSim(CheckpointFile(checkpoints.Text)),"Restore "+checkpoints.Text);
        });
        Add(review,"Delete checkpoint",()=>{
            if(checkpoints.SelectedIndex>=0&&Confirm("Delete checkpoint "+checkpoints.Text+" from "+simName+"?")){
                File.Delete(CheckpointFile(checkpoints.Text));RefreshCheckpoints();
            }
        });
        Note(page,"What if? Enter commands or load a scenario below. The simulation runs on a temporary copy.");
        hints.SetToolTip(checkpointName,"Enter a new checkpoint or project name. Use letters, numbers, - or _.");
        var choose=SimLine(page);
        experimentKind.Items.AddRange(new[]{"Region outage","Recover region","Next 24 hours","Next 730 hours"});
        experimentKind.SelectedIndex=0;
        experimentKind.AccessibleName="Scenario";experimentRegion.AccessibleName="Scenario region";
        choose.Controls.AddRange(new Control[]{experimentKind,experimentRegion});
        Add(choose,"Load scenario",()=>{
            if(experimentKind.SelectedIndex<2&&experimentRegion.Text=="")throw new Exception("Create resources before choosing a region.");
            trial.Text=new[]{"fail "+experimentRegion.Text+"\r\ntick 3","recover "+experimentRegion.Text,"tick 24","tick 730"}[experimentKind.SelectedIndex];
        });
        page.Controls.Add(trial);
        var line=SimLine(page);
        Add(line,"Run preview",()=>PreviewExperiment(sim.Source+"\r\n"+trial.Text,"Experiment"));
        commitTrial=Add(line,"Apply preview",()=>{
            if(Confirm("Replace the active simulation in "+simName+" with this preview?\r\n\r\n"+trialInfo.Text))CommitExperiment();
        },true);
        Add(line,"Diagnostics",()=>Navigate("simhealth"));
        page.Controls.Add(trialInfo);page.Controls.Add(differences);
        checkpoints.SelectedIndexChanged+=(s,e)=>InvalidateTrial();
        trial.TextChanged+=(s,e)=>InvalidateTrial();
        experimentKind.SelectedIndexChanged+=(s,e)=>{experimentRegion.Enabled=experimentKind.SelectedIndex<2;InvalidateTrial();};
        experimentRegion.SelectedIndexChanged+=(s,e)=>InvalidateTrial();
        Action fit=()=>trial.Width=differences.Width=Math.Max(595,page.ClientSize.Width-75);
        page.Resize+=(s,e)=>fit();page.VisibleChanged+=(s,e)=>fit();
    }
}
