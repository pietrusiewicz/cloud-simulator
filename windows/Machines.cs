using System;
using System.IO;
using System.Diagnostics;
using System.Xml.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

public class Machine {
    public string Profile;
    public string Name, Iso, Mode="Auto";
    public int Cpu=2, Ram=2048, Disk=24;
    [XmlIgnore] public string Dir;
    [XmlIgnore] public Process P;
    [XmlIgnore] public volatile bool Ready;
    [XmlIgnore] public volatile string Error="";
    volatile string status="Stopped";
    [XmlIgnore] public string Previous="";
    [XmlIgnore] public string Status {
        get{return status;}
        private set{if(value!=status){Previous=status;status=value;}}
    }
    [XmlIgnore] public string Transition {get{
        string current=State;
        string prior=current==Status?Previous:Status;
        return prior==""?current:prior+" → "+current;
    }}
    [XmlIgnore] public string State {get{
        if(Running)return Status;
        return Status=="Failed"||(P!=null&&P.ExitCode!=0)?"Failed":"Stopped";
    }}
    public bool Running {get{return P!=null && !P.HasExited;}}
    public static readonly bool Unix=Environment.OSVersion.Platform==PlatformID.Unix;
    public static readonly string Runtime=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");
    public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CloudSimulator","Machines");
    static readonly XmlSerializer Xml=new XmlSerializer(typeof(Machine));
    internal static string Tool(string name){return Unix?"/usr/bin/"+name:Path.Combine(Runtime,name+".exe");}
    public void Validate(){
        if(!Regex.IsMatch(Name??"","^[a-zA-Z0-9][a-zA-Z0-9_. -]{0,39}$"))throw new Exception("Use 1–40 letters (A–Z), digits, spaces, periods, underscores or hyphens.");
        if(Cpu<1||Cpu>64||Ram<128||Ram>131072||Disk<1||Disk>2048||
           (Mode!="Auto"&&Mode!="TCG"&&Mode!="WHPX"))throw new Exception("Invalid VM settings.");
        if(!String.IsNullOrEmpty(Iso)&&(!Iso.EndsWith(".iso",StringComparison.OrdinalIgnoreCase)||Iso.Contains("\"")||!Path.IsPathRooted(Iso)))
            throw new Exception("Select an ISO file.");
    }
    public void Save(){
        Validate();
        string path=Path.Combine(Dir,"machine.xml"),tmp=path+".new";
        using(var file=File.Create(tmp)) Xml.Serialize(file,this);
        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }
    public static Machine Load(string dir){
        using(var file=File.OpenRead(Path.Combine(dir,"machine.xml"))){
            var vm=(Machine)Xml.Deserialize(file); vm.Dir=dir; vm.Validate(); return vm;
        }
    }
    ProcessStartInfo Info(string tool,string args){
        return new ProcessStartInfo(Tool(tool),args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Dir,
          RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true};
    }
    public void Create(string sourceDisk=null){
        Validate();
        Dir=Path.Combine(Root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Dir);
        if(sourceDisk!=null){
            string target=Path.Combine(Dir,"disk.qcow2");
            File.Copy(sourceDisk,target);
            var image=Array.Find(GuestImage.All,i=>i.FileName==sourceDisk);
            if(image==null||!image.Matches(target)){
                File.Delete(target);
                throw new InvalidDataException("Corrupt disk. Verify the file in the gallery.");
            }
            Profile=image.Key;
            using(var src=typeof(Machine).Assembly.GetManifestResourceStream(Profile+".iso.gz"))
            using(var zip=new System.IO.Compression.GZipStream(src,System.IO.Compression.CompressionMode.Decompress))
            using(var seed=File.Create(Path.Combine(Dir,"seed.iso")))zip.CopyTo(seed);
        }
        var operation=sourceDisk==null?"create":"resize";
        using(var p=Process.Start(Info("qemu-img",operation+" -f qcow2 disk.qcow2 "+Disk+"G"))){
            var err=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(30000)){p.Kill();throw new TimeoutException("Disk creation timed out.");}
            if(p.ExitCode!=0)throw new Exception(err.Result);
        }
        Save();
    }
    internal VirtualLan Lan;
    internal string ExtraDrives="";
    internal void StartIn(Infrastructure data){
        if(Running)throw new Exception("The instance is already running.");
        string id=Infrastructure.Key(this);
        ExtraDrives=data.Drives(id);
        var nic=data.Nic(id);
        if(Lan!=null)Lan.Dispose();
        Lan=nic==null?null:new VirtualLan(data,nic);
        try{Start();}catch{if(Lan!=null)Lan.Dispose();throw;}
    }
    public string Arguments(){
        Validate();
        string accel=Mode=="TCG"?"-accel tcg":Mode=="WHPX"?"-accel whpx":"-accel whpx -accel tcg";
        string boot=String.IsNullOrEmpty(Iso)?"":" -drive \"media=cdrom,format=raw,readonly=on,file="+Iso.Replace(",",",,")+"\" -boot once=d";
        bool cloud=Profile=="debian"||Profile=="cirros";
        string net=cloud?" -netdev user,id=lab,restrict=on -device virtio-net-pci,netdev=lab,romfile=":" -nic none";
        if(Lan!=null)net=Lan.Arguments;
        if(cloud)boot+=" -drive media=cdrom,format=raw,readonly=on,file=seed.iso";
        if(Profile=="debian")net+=" -object rng-builtin,id=rng0 -device virtio-rng-pci,rng=rng0";
        return "-name \""+Name+"\" -machine pc "+accel+" -m "+Ram+" -smp "+Cpu+
            net+" -vga std -display none -qmp stdio -drive file=disk.qcow2,format=qcow2,if="+(Profile=="debian"?"virtio":"ide")+boot+ExtraDrives+
            (Unix?" -debugcon file:boot.log":" -L \""+Runtime+"\"");
    }
    [XmlIgnore] public volatile int Frame;
    public void ConsoleCommand(string json){
        if(!Ready||!Running)return;
        try{P.StandardInput.WriteLine(json);P.StandardInput.Flush();}
        catch(IOException ex){Error=ex.Message;Frame=-1;}
    }
    public void Start(){
        if(Running)throw new Exception("The instance is already running.");
        try{
        if(!String.IsNullOrEmpty(Iso)&&!File.Exists(Iso))throw new Exception("ISO missing. Select a different file or detach it in settings.");
        if(!File.Exists(Path.Combine(Dir,"disk.qcow2")))throw new Exception("QCOW2 disk missing.");
        if(P!=null){P.WaitForExit();P.Dispose();P=null;}
        Frame=0;Ready=false;Status="Starting";Error="";
        var proc=new Process{StartInfo=Info("qemu-system-x86_64",Arguments())};
        proc.OutputDataReceived+=(s,e)=>{
            if(e.Data==null||P!=proc)return;
            if(e.Data.Contains("\"frame\"")){if(e.Data.Contains("\"error\""))Error=e.Data;Frame=e.Data.Contains("\"return\"")?2:-1;return;}
            if(e.Data.Contains("\"QMP\"")) {
                try{Send("qmp_capabilities");}catch(Exception ex){Error=ex.Message;}
            }else if(e.Data.Contains("\"return\"")&&!Ready){Status="Running";Ready=true;}
            else if(e.Data.Contains("\"RESET\"")&&Ready)Status="Running";
            else if(e.Data.Contains("\"SHUTDOWN\""))Status="Stopping";
            else if(e.Data.Contains("\"error\"")){
                Error=e.Data;
                if(e.Data.Contains("\"power\""))Status="Running";
            }
        };
        proc.ErrorDataReceived+=(s,e)=>{if(P==proc&&e.Data!=null&&Error.Length<2000)Error+=e.Data+Environment.NewLine;};
        proc.EnableRaisingEvents=true;
        var activeLan=Lan;
        proc.Exited+=(s,e)=>{if(activeLan!=null)activeLan.Dispose();};
        proc.Exited+=(s,e)=>{if(P==proc)try{File.Delete(Path.Combine(Dir,"preview.png"));}catch(IOException){}catch(UnauthorizedAccessException){}};
        proc.Start();P=proc;proc.BeginOutputReadLine();proc.BeginErrorReadLine();
        }catch(Exception ex){Status="Failed";Error=ex.Message;throw;}
    }
    public void Send(string command){
        if(!Running||(!Ready&&command!="qmp_capabilities"))throw new Exception("Wait for QEMU to start.");
        bool power=command=="system_powerdown"||command=="system_reset"||command=="quit";
        if(power)Status=command=="system_reset"?"Restarting":"Stopping";
        try{
            P.StandardInput.WriteLine("{\"execute\":\""+command+"\""+(power?",\"id\":\"power\"":"")+"}");
            P.StandardInput.Flush();
        }catch{if(power)Status="Running";throw;}
    }
    internal static string ArchiveRoot {get{return Path.Combine(Root,"Archiwum");}}
    public void Archive(){
        if(Running)throw new Exception("Shut down the instance first.");
        string archive=ArchiveRoot;
        Directory.CreateDirectory(archive);
        Directory.Move(Dir,Path.Combine(archive,Path.GetFileName(Dir)));
    }
}
