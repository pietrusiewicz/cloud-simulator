using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class ApplyUpdate {
    [STAThread] static int Main(string[] args){
        bool unix=Environment.OSVersion.Platform==PlatformID.Unix;
        try{
            if(args.Length!=3)return 2;
            var version=Version.Parse(args[1]);
            try{
                using(var parent=Process.GetProcessById(Int32.Parse(args[0]))){
                    if(!parent.WaitForExit(30000))throw new TimeoutException();
                }
            }catch(ArgumentException){}
            using(var mutex=new Mutex(false,"CloudSimulatorManager")){
                try{if(!mutex.WaitOne(10000))throw new IOException("Close the application and try again.");}
                catch(AbandonedMutexException){}
                try{
                    Release.Install(version);
                    if(!unix){
                        try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\CloudSimulator",true)){
                            if(key!=null)key.SetValue("DisplayVersion",version.ToString());
                        }}catch(UnauthorizedAccessException){}
                    }
                }finally{mutex.ReleaseMutex();}
            }
            if(args[2]=="restart"&&!unix)Process.Start(Release.App);
            return 0;
        }catch(Exception e){
            if(unix)Console.Error.WriteLine(e.Message);
            else MessageBox.Show("Could not finish the update. "+e.Message,"Cloud Simulator");
            return 1;
        }
    }
}
