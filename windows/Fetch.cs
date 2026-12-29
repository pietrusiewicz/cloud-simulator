using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Net;
class Fetch {
    static string work;
    static void Check(string path,string expected){
        using(HashAlgorithm a=expected.Length==128?(HashAlgorithm)SHA512.Create():SHA256.Create())
        using(var f=File.OpenRead(path)){
            if(BitConverter.ToString(a.ComputeHash(f)).Replace("-","").ToLowerInvariant()!=expected)
                throw new InvalidDataException("Invalid checksum: "+Path.GetFileName(path));
        }
    }
    static void VerifyRuntime(string dir){
        using(var stream=typeof(Fetch).Assembly.GetManifestResourceStream("runtime.sha256"))
        using(var reader=new StreamReader(stream)){
            int count=0;
            string line;
            while((line=reader.ReadLine())!=null){
                string file=line.Substring(66);
                Check(Path.Combine(dir,file),line.Substring(0,64));
                count++;
            }
            if(count==0)throw new InvalidDataException("Empty runtime manifest");
            Console.WriteLine("Verified QEMU files: "+count);
        }
    }
    static void Get(string url,string file,string hash) {
        Console.WriteLine("HTTPS: "+url);
        using(var web=new WebClient()){
            web.Headers[HttpRequestHeader.UserAgent]="CloudSimulator-Setup/2.2.0";
            int previous=-1;
            web.DownloadProgressChanged+=(s,e)=>{int step=e.ProgressPercentage/10;if(step>previous){Console.WriteLine(file+" "+step*10+"%");previous=step;}};
            web.DownloadFileTaskAsync(new Uri(url),file).GetAwaiter().GetResult();
        }
        Check(file,hash);
    }
    static void Extract(string tool,string args) {
        var info=new ProcessStartInfo(tool,args){UseShellExecute=false,CreateNoWindow=true};
        using(var p=Process.Start(info)){
            if(!p.WaitForExit(300000)){p.Kill();throw new TimeoutException(tool);}
            if(p.ExitCode!=0) throw new Exception(tool+" exit "+p.ExitCode);
        }
    }
    static int Main(string[] args){
        work=AppDomain.CurrentDomain.BaseDirectory; Environment.CurrentDirectory=work;
        try{
            if(args.Length==2&&args[0]=="--verify"){
                VerifyRuntime(args[1]);
                return 0;
            }
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            const string base7="https://github.com/ip7z/7zip/releases/download/26.06/";
            const string q="ce9e978ccf715a9cb987c7097ce7e99eb60567af771672eb215895943e89e3e0fa86dafa21394cd4dcfcb9b3f796515c43daa3dd1bef8983917bcc0466a6d2c8";
            bool test=Environment.OSVersion.Platform==PlatformID.Unix && args.Length==1 && args[0]=="--test";
            if(!test){
                Get(base7+"7zr.exe","7zr.exe","e80db2dad715a6c5adabe292d31ed54e11f4e9b99ca349827b50573b175891bc");
                Get(base7+"7z2606-x64.exe","7z2606-x64.exe","9b697f65ecc2d9b0152f5ee96d72dde522a7827690349d9307935dacf40f42ec");
                Get("https://qemu.weilnetz.de/w64/2026/qemu-w64-setup-20261218.exe","qemu.exe",q);
            } else Check("qemu.exe",q);
            using(var src=File.OpenRead("7z2606-x64.exe"))
            using(var dst=File.Create("tools.7z")){src.Position=45568;src.CopyTo(dst);}
            Extract(test?"/usr/bin/7zz":Path.Combine(work,"7zr.exe"),"x -y tools.7z 7z.exe 7z.dll");
            Check("7z.exe","dc0493429fe28136fcb177a0e77c9875cbb3b0bff5f2f8eeba4df302e98cef76");
            Check("7z.dll","500db9eb17f3c21b729ba41dd02ecfe1823da05028c7e4ba129084cc74cc364e");
            Extract(test?"/usr/bin/7zz":Path.Combine(work,"7z.exe"),"e -y -oruntime qemu.exe qemu-system-aarch64.exe qemu-system-x86_64.exe qemu-img.exe share/bios-256k.bin share/bios.bin share/vgabios-stdvga.bin share/kvmvapic.bin share/linuxboot_dma.bin share/pvh.bin *.dll COPYING COPYING.LIB");
            Check("runtime/qemu-system-aarch64.exe","abdf15e01074df2509a12b96e57f09e40c649f21bba9a8cb77b89b1412c0ebc6");
            Check("runtime/qemu-img.exe","d248c5850385c93e74eeb6d33b86052733d03f4c73c89513757998de0ca00f9a");
            Check("runtime/qemu-system-x86_64.exe","c685be563d0e139596a8aa9ddb6be7236e205ab104b89a69a7798d1b319d11bc");
            VerifyRuntime("runtime");
            if(!test) Extract(Path.GetFullPath("runtime/qemu-system-x86_64.exe"),"--version");
            if(!test) Extract(Path.GetFullPath("runtime/qemu-img.exe"),"--version");
            if(!test)Extract(Path.GetFullPath("runtime/qemu-system-aarch64.exe"),"--version");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
