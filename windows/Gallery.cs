using System.Diagnostics;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Cryptography;

internal sealed class GuestImage {
    internal static readonly string Folder=Path.Combine(Path.GetDirectoryName(Machine.Root),"Images");
    internal readonly string Name,Kind,Description,Hash;
    internal readonly Uri Source;
    internal readonly long Size;
    internal readonly int Ram,Disk;
    internal string Key { get{return Source.Host=="cloud.debian.org"?"debian":"cirros";} }
    internal string FileName {get{return Path.Combine(Folder,Path.GetFileName(Source.AbsolutePath));}}
    internal bool Cached {get{return File.Exists(FileName)&&new FileInfo(FileName).Length==Size;}}
    internal string SizeLabel {get{return Size>1073741824?(Size/1073741824d).ToString("0.00")+" GiB":(Size/1048576d).ToString("0.#")+" MiB";}}
    GuestImage(string name,string kind,string description,int ram,int disk,long size,string url,string hash){
        Name=name;Kind=kind;Description=description;Ram=ram;Disk=disk;Size=size;Source=new Uri(url);Hash=hash;
    }
    public override string ToString(){return Name+" • QCOW2";}
    internal static readonly GuestImage[] All={
        new GuestImage("Debian 12","Terminal","Ready-to-use server. The first boot may take a few minutes. Wait for automatic login as debian. No internet access.",1536,12,348520960,
         "https://cloud.debian.org/images/cloud/bookworm/20261217-2695/debian-12-genericcloud-amd64-20261217-2695.qcow2","bb108e06add4bcab69b0a4d2129d5cdb9024c51a996d9b8c0ff83993e07db3cb"),
        new GuestImage("CirrOS 0.6.3","Terminal","Lightweight Linux for practice. In the console tab, log in as cirros with password gocubsgo. No internet access.",512,2,21692416,
         "https://github.com/cirros-dev/cirros/releases/download/0.6.3/cirros-0.6.3-x86_64-disk.img","7d6355852aeb6dbcd191bcda7cd74f1536cfe5cbf8a10495a7283a8396e4b75b")
    };
    internal bool Matches(string path){
        if(!File.Exists(path)||new FileInfo(path).Length!=Size)return false;
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant()==Hash;
    }
    internal void Fetch(Action<long> progress,CancellationToken cancel){
        Directory.CreateDirectory(Folder);
        if(Matches(FileName)){progress(Size);return;}
        cancel.ThrowIfCancellationRequested();
        if(new DriveInfo(Path.GetPathRoot(Folder)).AvailableFreeSpace<Size)throw new IOException("Not enough disk space.");
        var temp=FileName+".part";
        var req=(HttpWebRequest)WebRequest.Create(Source);
        req.UserAgent="CloudSimulator/2.2.0";req.Timeout=120000;req.ReadWriteTimeout=60000;
        using(cancel.Register(req.Abort)){
            try{
                using(var response=(HttpWebResponse)req.GetResponse()){
                    if(response.ResponseUri.Scheme!="https"||response.StatusCode!=HttpStatusCode.OK||
                       response.ContentLength>=0&&response.ContentLength!=Size)throw new InvalidDataException("Unexpected image size.");
                    using(var input=response.GetResponseStream())
                    using(var output=File.Create(temp))
                    using(var sha=SHA256.Create()){
                        var buf=new byte[131072];long total=0,last=-1;int n;
                        while((n=input.Read(buf,0,buf.Length))!=0){
                            cancel.ThrowIfCancellationRequested();
                            total+=n;if(total>Size)throw new InvalidDataException();
                            output.Write(buf,0,n);sha.TransformBlock(buf,0,n,buf,0);
                            if(total*1000/Size!=last){last=total*1000/Size;progress(total);}
                        }
                        sha.TransformFinalBlock(new byte[0],0,0);
                        if(total!=Size||BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant()!=Hash)
                            throw new InvalidDataException("SHA-256 mismatch. Image rejected.");
                    }
                }
                cancel.ThrowIfCancellationRequested();
                if(File.Exists(FileName))File.Replace(temp,FileName,null);else File.Move(temp,FileName);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}

partial class Manager {
    readonly ListView catalog=new ListView{Width=650,Height=181,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false};
    readonly Label imageInfo=new Label{Width=645,Height=77,Margin=new Padding(5,12,0,0)};
    readonly Label transferInfo=new Label{Width=640,Height=36,ForeColor=Redwood.Muted};
    readonly ProgressBar transfer=new ProgressBar{Width=642,Height=12};
    Button fetchImage,cancelImage;
    CancellationTokenSource downloading;
    GuestImage SelectedImage {get{return catalog.SelectedItems.Count==0?null:(GuestImage)catalog.SelectedItems[0].Tag;}}
    void RefreshGallery(){
        var img=SelectedImage;
        foreach(ListViewItem row in catalog.Items)row.SubItems[4].Text=((GuestImage)row.Tag).Cached?"Local":"Not downloaded";
        fetchImage.Enabled=downloading==null&&img!=null&&img!=busyImage;
        fetchImage.Text=img!=null&&img.Cached?"Verify file":"Download";
        cancelImage.Enabled=downloading!=null;
        imageInfo.Text=img==null?"Select an image.":"Source  •  "+img.Source.Host+"\r\nMinimum resources"+"   •   "+img.Ram+" MiB RAM   •   "+img.Disk+" GiB disk";
    }
    async Task FetchImage(GuestImage img,CancellationTokenSource source,ProgressBar bar,Label info){
        bar.Value=0;info.Text="Verifying file…";
        bool active=true;
        IProgress<long> progress=new Progress<long>(n=>{
            if(IsDisposed||!active)return;
            bar.Value=(int)(n*100/img.Size);
            info.Text=img.Name+"   •   "+bar.Value+"% of "+img.SizeLabel;
        });
        try{
            await Task.Run(()=>img.Fetch(progress.Report,source.Token));
            source.Token.ThrowIfCancellationRequested();
            if(IsDisposed)return;
            bar.Value=100;info.Text="SHA-256 verified. Image ready.";
        }finally{active=false;}
    }
    GuestImage galleryDownload;
    async void DownloadImage(){
        var img=SelectedImage;
        if(img==null||downloading!=null||busyImage==img)return;
        galleryDownload=img;
        var source=downloading=new CancellationTokenSource();
        try{
            catalog.Enabled=false;RefreshGallery();
            await FetchImage(img,source,transfer,transferInfo);
        }catch(Exception e){
            if(!IsDisposed){transfer.Value=0;transferInfo.Text=source.IsCancellationRequested?"Canceled.":"Image error. "+e.Message;}
        }finally{
            downloading=null;galleryDownload=null;source.Dispose();
            if(!IsDisposed){catalog.Enabled=true;RefreshGallery();}
        }
    }
    void BuildGallery(){
        var page=Page("gallery","Image gallery");
        Note(page,"Download an x86-64 Linux image or verify its SHA-256 checksum. You can reuse the downloaded file.");
        catalog.Columns.Add("System",222);catalog.Columns.Add("Format",81);catalog.Columns.Add("Interface",99);
        catalog.Columns.Add("Size",94);catalog.Columns.Add("File",131);
        foreach(var img in GuestImage.All)catalog.Items.Add(new ListViewItem(new[]{img.Name,"QCOW2",img.Kind,img.SizeLabel,""}){Tag=img});
        page.Controls.Add(catalog);FitTable(page,catalog);page.Controls.Add(imageInfo);
        var buttons=new FlowLayoutPanel{AutoSize=true,WrapContents=false};page.Controls.Add(buttons);
        fetchImage=Add(buttons,"Download",DownloadImage,true);
        cancelImage=Add(buttons,"Cancel",()=>{if(downloading!=null)downloading.Cancel();});
        Add(buttons,"Image folder",()=>{Directory.CreateDirectory(GuestImage.Folder);Process.Start(new ProcessStartInfo(GuestImage.Folder){UseShellExecute=true});});
        page.Controls.Add(transfer);page.Controls.Add(transferInfo);
        catalog.SelectedIndexChanged+=(s,e)=>{if(downloading==null){transfer.Value=0;transferInfo.Text="";}RefreshGallery();};
        catalog.Items[0].Selected=true;RefreshGallery();
        FormClosing+=(s,e)=>{
            if(e.CloseReason==CloseReason.UserClosing&&(downloading!=null||provisioning!=null)){
                e.Cancel=true;MessageBox.Show("Wait for instance creation to finish or cancel the download.");
            }
        };
    }
}
