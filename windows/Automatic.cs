using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Manager {
    readonly CheckBox automatic=new CheckBox{Text="Download updates and install them on exit",AutoSize=true,Margin=new Padding(6,16,6,12)};
    readonly string disabledPath=Path.Combine(Path.GetDirectoryName(Machine.Root),"disable-auto-update");
    Version staged;
    bool restart,appClosing;
    void State(string message){
        update.Text=bottomStatus.Text=checkState.Text=message;
    }
    static async Task<byte[]> FetchBundle(Version v){
        var request=(HttpWebRequest)WebRequest.Create(ReleaseSite+"updates/CloudSimulator-"+v+"-x64.bin");
        request.AllowAutoRedirect=false;
        using(var timeout=new System.Threading.CancellationTokenSource(60000))
        using(timeout.Token.Register(request.Abort))
        using(var response=(HttpWebResponse)await request.GetResponseAsync())
        using(var input=response.GetResponseStream())
        using(var output=new MemoryStream()){
            if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>Release.Limit)throw new InvalidDataException();
            byte[] buf=new byte[32768];
            int count;
            while((count=await input.ReadAsync(buf,0,buf.Length,timeout.Token))!=0){
                if(output.Length+count>Release.Limit)throw new InvalidDataException();
                output.Write(buf,0,count);
            }
            return output.ToArray();
        }
    }
    async Task Prepare(Version v){
        State("Downloading and verifying version "+v+"…");
        link.Enabled=download.Enabled=false;
        try{
            var data=await FetchBundle(v);
            if(IsDisposed||appClosing)return;
            Release.Stage(data);
            staged=v;
            State("Version "+v+" is ready to install on exit.");
            link.Text=download.Text="Install and restart";
        }catch(Exception){
            if(!IsDisposed)State("Could not download or verify version "+v+".");
        }finally{if(!IsDisposed)link.Enabled=download.Enabled=true;}
    }
    async void InstallNow(){
        if(checking||offered==null)return;
        if(staged==null){
            checking=true;
            try{await Prepare(Version.Parse(offered));}finally{checking=false;}
            if(staged==null||IsDisposed)return;
        }
        if(machineRows.Count>0){
            foreach(ListViewItem item in machineRows)if(((Machine)item.Tag).Running){
                MessageBox.Show("Shut down all running instances before updating.");return;
            }
        }
        restart=true;Close();
    }
    void ConfigureUpdates(Control page){
        automatic.Checked=!File.Exists(disabledPath);
        page.Controls.Add(automatic);
        automatic.Click+=(s,e)=>{
            try{
                if(automatic.Checked)File.Delete(disabledPath);
                else File.WriteAllText(disabledPath,"off");
                if(!automatic.Checked&&staged!=null){
                    staged=null;link.Text=download.Text="Update now";
                    State("Automatic installation is off.");
                }
                if(automatic.Checked&&!checking)Updates();
            }catch(Exception ex){automatic.Checked=!File.Exists(disabledPath);MessageBox.Show(ex.Message);}
        };
        Note(page,"Cloud Simulator verifies the update signature and installs the update when you exit. Shut down all instances first. You do not need to download QEMU again.");
        Add(page,"Download page",OpenRelease);
    }
    void OnExitUpdate(CloseReason reason){
        appClosing=true;
        if(reason!=CloseReason.UserClosing||staged==null||(!automatic.Checked&&!restart))return;
        try{
            var pid=Process.GetCurrentProcess().Id;
            Process.Start(new ProcessStartInfo(Release.Helper,pid+" "+staged+" "+(restart?"restart":"exit")){
                UseShellExecute=false,WorkingDirectory=Release.Folder});
        }catch(Exception e){MessageBox.Show("Could not start the updater. "+e.Message);}
    }
}
