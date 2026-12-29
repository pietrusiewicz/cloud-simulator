using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Manager {
    void BuildStorage(){
        var disksPage=InventoryPage("volumes","Block volumes","Additional QCOW2 disks use VirtIO. Stop the VM before attaching a disk. Initialize new disks inside the guest OS.",
            "Volume|Size|Instance|Region / AD|Compartment",new[]{140,89,129,150,129},v=>{
                foreach(var n in cloud.Of("volume"))v.Row(n,n.Name,n.Size+" GiB",File.Exists(Infrastructure.Data(n))?VmName(n.Target):"Missing file",n.Zone+" / "+n.Value,cloud.Label(n.Parent));
                v.Status.Text="New volumes    /    "+cloud.Region+"    •    "+cloud.Domain+"    •    "+cloud.Label(cloud.Project);
            });
        disksPage.Button("+ Volume",()=>{
            using(var d=new Editor(this,"New volume")){
                var name=d.Input("Name");var size=d.Number("Capacity in GiB",8,2048);
                d.Run(this,()=>Change(()=>cloud.Disk(name.Text,(int)size.Value)));
            }
        },true);
        disksPage.Button("Attach",()=>{
            var disk=disksPage.Selected();
            if(disk.Target!="")throw new Exception("Detach the volume first.");
            using(var d=new Editor(this,"Attach "+disk.Name)){
                var vm=d.SelectOne("Stopped instance",MachinesFor(true));
                d.Run(this,()=>Change(()=>cloud.Attach(disk,vm())));
            }
        });
        disksPage.Button("Detach",()=>{
            var disk=disksPage.Selected();
            if(disk.Target=="")return;
            Stopped(FindVm(disk.Target));Change(()=>cloud.Attach(disk,""));
        });
        disksPage.Button("Snapshots",()=>Navigate("snapshots"));
        disksPage.Button("Delete",()=>RemoveFile(disksPage.Selected()));
        var snaps=InventoryPage("snapshots","Snapshots and clones","A snapshot is a full copy of an offline disk. Clone it as an independent volume or restore it to the original disk.",
            "Snapshot|Source|Capacity|File|Created",new[]{130,143,101,103,156},v=>{
                foreach(var s in cloud.Of("snapshot")){
                    var file=new FileInfo(Infrastructure.Data(s));
                    v.Row(s,s.Name,FindVm(s.Target)!=null?VmName(s.Target):cloud.Label(s.Target),s.Size+" GiB",
                        file.Exists?(file.Length/1048576d).ToString("0.#")+" MiB":"Missing",file.Exists?file.LastWriteTime.ToString("g"):"—");
                }
            });
        snaps.Button("+ Snapshot",()=>{
            using(var d=new Editor(this,"New snapshot")){
                var source=d.SelectOne("Source disk",MachinesFor(true).Select(p=>Pick(p.Id,"VM • "+p.Title)).Concat(Options("volume")));
                var name=d.Input("Name","snapshot-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                d.Run(this,()=>{
                    int size;string path=DiskPath(source(),out size);
                    Change(()=>cloud.Snapshot(name.Text,path,source(),size));
                },"Copy");
            }
        },true);
        snaps.Button("Clone volume",()=>{
            var snap=snaps.Selected();
            using(var d=new Editor(this,"Clone from snapshot")){
                var name=d.Input("New volume name");
                d.Run(this,()=>Change(()=>cloud.Disk(name.Text,snap.Size,snap)));
            }
        });
        snaps.Button("Restore",()=>{
            var snap=snaps.Selected();int size;
            var path=DiskPath(snap.Target,out size);
            if(size!=snap.Size)throw new Exception("The source disk size has changed.");
            if(Confirm("Replace the current disk with snapshot “"+snap.Name+"”? The current disk will be saved as .bak, replacing any previous .bak file."))
                Infrastructure.Copy(Infrastructure.Data(snap),path,true);
        });
        snaps.Button("Delete",()=>RemoveFile(snaps.Selected()));
        BuildBuckets();
    }
    string DiskPath(string id,out int size){
        var vm=FindVm(id);
        if(vm!=null){Stopped(vm);size=vm.Disk;return Path.Combine(vm.Dir,"disk.qcow2");}
        var disk=cloud.Of("volume").FirstOrDefault(n=>n.Id==id);
        if(disk==null)throw new Exception("The original disk is unavailable. You can still create a clone.");
        if(disk.Target!="")Stopped(FindVm(disk.Target));
        size=disk.Size;return Infrastructure.Data(disk);
    }
    void RemoveFile(Resource r){
        if(!Confirm("Permanently delete “"+r.Name+"” and its file?"))return;
        var path=Infrastructure.Data(r);
        Change(()=>cloud.Remove(r));
        File.Delete(path);
    }
    string currentBucket;
    void BuildBuckets(){
        var buckets=InventoryPage("buckets","Object Storage","Buckets store local copies of files. Select a bucket and click Objects to see its contents.",
            "Bucket|Region|Compartment|Objects|Size",new[]{152,115,147,83,128},v=>{
                foreach(var b in cloud.Of("bucket")){
                    var folder=new DirectoryInfo(Infrastructure.Data(b));
                    var files=folder.Exists?folder.GetFiles():new FileInfo[0];
                    v.Row(b,b.Name,b.Zone,cloud.Label(b.Parent),folder.Exists?files.Length.ToString():"Missing",(files.Sum(f=>f.Length)/1048576d).ToString("0.##")+" MiB");
                }
            });
        buckets.Button("+ Bucket",()=>{
            using(var d=new Editor(this,"New bucket")){
                d.Hint(cloud.Region+"   /   "+cloud.Label(cloud.Project));var name=d.Input("Name");
                d.Run(this,()=>Change(()=>Directory.CreateDirectory(Infrastructure.Data(cloud.Create("bucket",name.Text,cloud.Project)))));
            }
        },true);
        Action show=()=>{currentBucket=buckets.Selected().Id;Navigate("objects");};
        buckets.Button("Objects",show);
        buckets.Button("Delete empty bucket",()=>{
            var b=buckets.Selected();var path=Infrastructure.Data(b);
            if(Directory.Exists(path)&&Directory.EnumerateFileSystemEntries(path).Any())throw new Exception("Delete the objects first.");
            if(!Confirm("Delete bucket “"+b.Name+"”?"))return;
            Change(()=>cloud.Remove(b));if(Directory.Exists(path))Directory.Delete(path);
        });
        var objects=InventoryPage("objects","Objects","Select a local file. Each object in a bucket must have a unique name.",
            "Name|Bytes|Last modified",new[]{297,141,179},v=>{
                var b=cloud.Get(currentBucket);v.Status.Text="Bucket   /   "+b.Name;
                var dir=new DirectoryInfo(Infrastructure.Data(b));
                if(!dir.Exists)throw new IOException("Bucket folder not found.");
                foreach(var file in dir.GetFiles())v.Row(new Resource{Id=file.Name,Name=file.Name},file.Name,file.Length.ToString("N0"),file.LastWriteTime.ToString("g"));
                if(v.Table.Items.Count==0)v.Status.Text+="    •    Empty";
            });
        Func<string,string> pathFor=file=>Path.Combine(Infrastructure.Data(cloud.Get(currentBucket)),file);
        objects.Button("+ Upload",()=>{
            using(var f=new OpenFileDialog()){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                Infrastructure.Copy(f.FileName,pathFor(Path.GetFileName(f.FileName)));
            }
        },true);
        objects.Button("Download",()=>{
            var name=objects.Selected().Name;
            using(var f=new SaveFileDialog{FileName=name}){
                if(f.ShowDialog(this)==DialogResult.OK){
                    var source=pathFor(name);
                    if(String.Equals(source,f.FileName,StringComparison.OrdinalIgnoreCase))return;
                    File.Copy(source,f.FileName,true);
                }
            }
        });
        objects.Button("Delete",()=>{
            var name=objects.Selected().Name;
            if(Confirm("Delete object “"+name+"” from this bucket?"))File.Delete(pathFor(name));
        });
        Add(objects.Actions,"Back to buckets",()=>Navigate("buckets"));
    }
}
