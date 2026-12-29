using System;
using System.IO;
using System.Net;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Reflection;

[assembly: AssemblyVersion("2.2.0.0")]
[assembly: AssemblyTitle("Cloud Simulator")]
class CloudSimulator : Form {
    const string KernelUrl = "https://dl-cdn.alpinelinux.org/alpine/v3.22/releases/aarch64/netboot/vmlinuz-virt";
    const string Digest = "ebf299aa6829b15166008db24b076ac0a8b3e778c72ed66be488742aaf05d741";
    const string Args = "-machine virt -cpu cortex-a57 -accel tcg -m 256 -smp 1 -display none -serial stdio -monitor none -nic none -no-reboot -kernel Image -initrd guest.cpio -append \"console=ttyAMA0 quiet panic=-1\"";
    readonly string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CloudSimulator","ARM64");
    string engine = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"qemu","qemu-system-aarch64.exe");
    Button run, choose, download;
    TextBox log;
    bool testing;

    static bool Valid(string path) {
        if (!File.Exists(path)) return false;
        using (var sha=SHA256.Create())
        using (var file=File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant()==Digest;
    }
    static string Boot(string exe,string dir) {
        using (var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("guest"))
        using (var output=File.Create(Path.Combine(dir,"guest.cpio"))) input.CopyTo(output);
        // Decode the verified EFI zboot payload for older QEMU releases.
        using (var kernel=File.OpenRead(Path.Combine(dir,"vmlinuz-virt"))) {
            using(var reader=new BinaryReader(kernel)) {
                kernel.Position=8;
                int offset=reader.ReadInt32();
                kernel.Position=offset;
                using(var gzip=new System.IO.Compression.GZipStream(kernel,System.IO.Compression.CompressionMode.Decompress))
                using(var dest=File.Create(Path.Combine(dir,"Image"))) gzip.CopyTo(dest);
            }
        }
        var info=new ProcessStartInfo(exe,Args) {
            WorkingDirectory=dir, UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardOutput=true, RedirectStandardError=true
        };
        using (var proc=Process.Start(info)) {
            var output=proc.StandardOutput.ReadToEndAsync();
            var errors=proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(90000)) {
                proc.Kill();
                throw new Exception("Test timed out after 90 seconds. QEMU stopped.");
            }
            string text=output.Result+"\r\n"+errors.Result;
            if (proc.ExitCode!=0 || !text.Contains("CLOUD_READY Linux"))
                throw new Exception("Boot not confirmed. "+text);
            return text;
        }
    }
    async Task Run() {
        run.Enabled=choose.Enabled=download.Enabled=false;
        try {
            if(!File.Exists(engine)) throw new Exception("Install QEMU or select qemu-system-aarch64.exe.");
            Directory.CreateDirectory(data);
            string kernel=Path.Combine(data,"vmlinuz-virt");
            if(!Valid(kernel)){
                foreach(string version in new[]{"0.1.2","0.1.1","0.1.0","0.0.1"}){
                    var cached=Path.Combine(Path.GetDirectoryName(data),version,"vmlinuz-virt");
                    if(!Valid(cached))continue;
                    File.Copy(cached,kernel,true);
                    break;
                }
            }
            if(!Valid(kernel)){
                log.Text="Downloading the Alpine Linux kernel (9.2 MiB)…";
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                using(var web=new WebClient()) await web.DownloadFileTaskAsync(new Uri(KernelUrl),kernel);
                if(!Valid(kernel)) throw new Exception("Kernel SHA-256 mismatch. Startup blocked.");
            }
            log.Text="Starting the ARM64 Linux VM…";
            string result=await Task.Run(()=>Boot(engine,data));
            log.Text="Test complete. VM powered off.\r\n"+result;
            if(testing) { Console.WriteLine(result); Environment.ExitCode=0; }
        } catch(Exception e) {
            log.Text="Error: "+e.Message;
            if(testing) Console.Error.WriteLine(log.Text);
        } finally {
            run.Enabled=choose.Enabled=download.Enabled=true;
            if(testing) Close();
        }
    }
    Button ActionButton(string caption,int x,int w) {
        var b=new Button{Text=caption,Left=x,Top=192,Width=w,Height=46,BackColor=Color.FromArgb(43,72,86),FlatStyle=FlatStyle.Flat};
        Redwood.Style(b,false);
        Controls.Add(b);
        return b;
    }
    void Caption(string text,int top,int size,Color color) {
        Controls.Add(new Label{Text=text,Left=24,Top=top,AutoSize=true,Font=new Font("Segoe UI",size),ForeColor=color});
    }
    internal CloudSimulator(bool test) {
        testing=test;
        string local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime","qemu-system-aarch64.exe");
        if(File.Exists(local)) engine=local;
        Text="Cloud Simulator 2.2.0";
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(694,445);
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Redwood.Page;
        ForeColor=Redwood.Ink;
        Color mint=Redwood.Red;
        Caption("CLOUD SIMULATOR    /    2.2.0    /    WINDOWS x64",22,10,mint);
        Caption("Virtual machine test",52,23,Redwood.Ink);
        Caption("Linux ARM64   ·   1 vCPU   ·   256 MiB RAM   ·   QEMU TCG",104,12,Redwood.Ink);
        Caption("Downloads the Alpine Linux kernel if needed. The guest shuts down after the test.",144,10,Redwood.Muted);
        run=ActionButton("Start VM",26,206);
        Redwood.Style(run,true);
        choose=ActionButton("Select QEMU file",242,206);
        download=ActionButton("Download QEMU",458,210);
        if(File.Exists(local)) {download.Visible=false;choose.Visible=false;}
        log=new TextBox{Left=26,Top=264,Width=642,Height=151,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Redwood.Surface,ForeColor=Redwood.Ink,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Consolas",10)};
        Controls.Add(log);
        log.Text=File.Exists(engine)?"Ready. "+engine:"Install QEMU for Windows x64 with ARM64 support.\r\nSelect qemu-system-aarch64.exe or run the test.";
        choose.Click+=(s,e)=>{
            using(var dlg=new OpenFileDialog{Filter="QEMU ARM64|qemu-system-aarch64.exe"})
                if(dlg.ShowDialog()==DialogResult.OK){engine=dlg.FileName;log.Text=engine;}
        };
        download.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo("https://qemu.weilnetz.de/w64/"){UseShellExecute=true});}catch(Exception err){log.Text=err.Message;}};
        run.Click+=async(s,e)=>await Run();
        FormClosing+=(s,e)=>{if(!run.Enabled && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        if(testing) Shown+=(s,e)=>{engine="/usr/bin/qemu-system-aarch64";run.PerformClick();};
    }
    [STAThread] static int Main(string[] args) {
        bool test=Environment.OSVersion.Platform==PlatformID.Unix && args.Length==1 && args[0]=="--smoke";
        if(test) Environment.ExitCode=1;
        Application.EnableVisualStyles();
        Application.Run(new CloudSimulator(test));
        return Environment.ExitCode;
    }
}
