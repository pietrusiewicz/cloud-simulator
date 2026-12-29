using System;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Threading.Tasks;
class QuickTest {
    static void Pump(int ms){var t=System.Diagnostics.Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){Application.DoEvents();System.Threading.Thread.Sleep(10);}}
    static object Field(Form f,string name){return f.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);}
    [STAThread] static int Main(){
        var type=Assembly.LoadFrom("/src/CloudSimulator.exe").GetType("Manager");
        var form=(Form)Activator.CreateInstance(type,new object[]{true});
        bool ok=false;
        form.Shown+=(s,e)=>{
            Action<string> snap=file=>{
                Pump(350);using(var bmp=new System.Drawing.Bitmap(form.Width,form.Height)){
                    using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(form.Location,System.Drawing.Point.Empty,bmp.Size);
                    bmp.Save("/out/"+file+".png");
                }
            };
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Action<string> visit=id=>type.GetMethod("OpenService",flags).Invoke(form,new object[]{id});
            Func<string,bool> offered=id=>(bool)type.GetMethod("Offered",flags).Invoke(form,new object[]{id});
            Action<string> click=key=>((Button)Field(form,key)).PerformClick();
            Action<int> expect=n=>{
                for(int i=0;i<100&&(int)Field(form,"stage")!=n;i++)Pump(100);
                Console.WriteLine("stage "+Field(form,"stage")+" expected "+n);
                if((int)Field(form,"stage")!=n)Environment.Exit(10+n);
            };
            snap("modes");click("pickerTheme");snap("dark");click("enterLab");
            if(!offered("storage")||offered("career")||offered("jobs")||((Control)Field(form,"careerHeader")).Visible)Environment.Exit(50);
            visit("archive");
            if(((ListView)Field(form,"archived")).Items.Count!=0)Environment.Exit(55);
            visit("storage");
            type.GetMethod("OpenWizard",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,null);
            click("forward");((NumericUpDown)Field(form,"memory")).Value=16384;click("forward");
            if((int)Field(form,"step")!=2||((Label)Field(form,"objective")).Visible)Environment.Exit(51);
            click("previous");click("previous");
            ((ComboBox)Field(form,"systemChoice")).SelectedIndex=1;
            click("forward");click("forward");click("forward");
            var labList=(ListView)Field(form,"list");
            for(int i=0;i<150&&(labList.Items.Count==0||labList.Items[0].SubItems[1].Text!="Running");i++)Pump(100);
            Pump(1800);
            var labGuest=labList.Items[0].Tag;
            var labTab=((TabControl)Field(form,"tabs")).SelectedTab;
            if(labTab.Tag!=labGuest||labList.Items[0].SubItems[1].Text!="Running")Environment.Exit(52);
            expect(0);snap("laboratory");
            click("sidebarTheme");snap("lab-light");click("sidebarTheme");
            labGuest.GetType().GetMethod("Send").Invoke(labGuest,new object[]{"quit"});
            Pump(1600);expect(0);
            click("careerMode");expect(0);
            if(labList.Items.Count!=1||File.Exists((string)Field(form,"profile")))Environment.Exit(53);
            labGuest.GetType().GetMethod("Archive").Invoke(labGuest,null);
            type.GetMethod("ForgetRow",flags).Invoke(form,new object[]{labList.Items[0]});
            Console.WriteLine("OK lab VM, console, shutdown, no career write");
            snap("career");
            visit("archive");
            var archive=(ListView)Field(form,"archived");
            if(archive.Items.Count!=1||!archive.Visible)Environment.Exit(54);
            archive.Items[0].Selected=true;snap("archive");
            visit("career");
            if(offered("storage")||offered("jobs"))Environment.Exit(30);
            click("labMode");if(!offered("storage"))Environment.Exit(31);
            click("careerMode");click("go");
            Func<Label> tip=()=>((Label)Field(form,"wizardLesson"));
            if(!tip().Visible||!tip().Text.Contains("image"))Environment.Exit(56);
            var view=(ComboBox)Field(form,"systemChoice");
            if(view.SelectedIndex!=0)Environment.Exit(32);view.SelectedIndex=1;
            var button=(Button)Field(form,"forward");
            var name=(TextBox)Field(form,"instanceName");
            name.Text="";button.PerformClick();
            if(((Label)Field(form,"warning")).Text=="")Environment.Exit(5);
            name.Text="lab-01";button.PerformClick();
            if(!tip().Text.Contains("RAM"))Environment.Exit(57);
            snap("resources");
            ((NumericUpDown)Field(form,"memory")).Value=16384;button.PerformClick();
            if((int)Field(form,"step")!=1)Environment.Exit(37);
            ((NumericUpDown)Field(form,"memory")).Value=768;
            ((NumericUpDown)Field(form,"volume")).Value=3;
            button.PerformClick();((Button)Field(form,"previous")).PerformClick();button.PerformClick();
            if(!tip().Text.Contains("Start after creation"))Environment.Exit(58);
            Pump(550);
            using(var bmp=new System.Drawing.Bitmap(form.Width,form.Height)){using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(form.Location,System.Drawing.Point.Empty,bmp.Size);bmp.Save("/out/wizard.png");}
            button.PerformClick();
            if(!((Control)Field(form,"pages")).Controls["wizard"].Visible||((Control)Field(form,"catalog")).Visible)Environment.Exit(6);
            var list=(ListView)Field(form,"list");
            for(int i=0;i<200;i++){
                Pump(150);
                if(list.Items.Count==1&&list.Items[0].SubItems[1].Text=="Running")break;
            }
            if(((Label)Field(form,"transferInfo")).Text!=""||((ProgressBar)Field(form,"transfer")).Value!=0)Environment.Exit(7);
            if(list.Items.Count==0)Environment.Exit(1);
            var vm=list.Items[0].Tag;
            ok=(int)vm.GetType().GetField("Ram").GetValue(vm)==768&&(string)vm.GetType().GetField("Profile").GetValue(vm)=="cirros"&&list.Items[0].Text=="lab-01"&&list.Items[0].SubItems[1].Text=="Running";
            Console.WriteLine(list.Items[0].Text+" "+list.Items[0].SubItems[1].Text);
            var tabs=(TabControl)Field(form,"tabs");
            var tab=tabs.SelectedTab;var screen=tab.Controls["screen"];
            Pump(4500);
            Console.WriteLine("Frame "+vm.GetType().GetField("Frame").GetValue(vm));
            if(screen==null||screen.GetType().GetField("image",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(screen)==null)Environment.Exit(2);
            using(var bmp=new System.Drawing.Bitmap(form.Width,form.Height)){using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(form.Location,System.Drawing.Point.Empty,bmp.Size);bmp.Save("/out/console016.png");}
            type.GetMethod("CloseConsole",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{tab});
            Pump(650);using(var shot=new System.Drawing.Bitmap(form.Width,form.Height)){using(var g=System.Drawing.Graphics.FromImage(shot))g.CopyFromScreen(form.Location,System.Drawing.Point.Empty,shot.Size);shot.Save("/out/instances.png");}
            expect(3);if(tabs.TabCount!=1||!(bool)vm.GetType().GetProperty("Running").GetValue(vm,null))Environment.Exit(3);
            type.GetMethod("OpenConsole",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{vm});
            Pump(800);if(tabs.SelectedTab.Tag!=vm)Environment.Exit(4);
            vm.GetType().GetMethod("Send").Invoke(vm,new object[]{"quit"});
            expect(4);
            if(!offered("storage"))Environment.Exit(33);
            visit("career");snap("chapter2");click("go");
            view.SelectedIndex=1;button.PerformClick();
            ((NumericUpDown)Field(form,"cores")).Value=2;
            ((NumericUpDown)Field(form,"memory")).Value=2048;
            ((NumericUpDown)Field(form,"volume")).Value=12;
            button.PerformClick();((CheckBox)Field(form,"launch")).Checked=false;button.PerformClick();
            expect(5);visit("storage");expect(6);
            visit("career");click("go");Pump(700);click("startInstance");expect(7);
            var second=list.Items[1].Tag;
            click("showTask");Pump(200);
            if(!((Label)Field(form,"currentTask")).Visible||!list.Visible)Environment.Exit(43);
            snap("header");click("showTask");Pump(200);
            if(((Label)Field(form,"currentTask")).Visible)Environment.Exit(44);
            if(tabs.SelectedIndex!=0||!list.Visible||list.SelectedItems.Count!=1||list.SelectedItems[0].Tag!=second)Environment.Exit(41);
            click("consoleInstance");Pump(450);
            if(tabs.SelectedTab.Tag!=second)Environment.Exit(42);
            Console.WriteLine("OK Start preserves list and selection, Konsola opens selected VM");
            second.GetType().GetMethod("Send").Invoke(second,new object[]{"quit"});Pump(1200);
            visit("jobs");snap("jobs");click("take");
            view.SelectedIndex=1;button.PerformClick();
            ((NumericUpDown)Field(form,"memory")).Value=1536;
            ((NumericUpDown)Field(form,"volume")).Value=12;
            button.PerformClick();button.PerformClick();
            for(int i=0;i<150&&(int)Field(form,"jobs")==0;i++)Pump(100);
            Pump(1200);if((int)Field(form,"jobs")!=1)Environment.Exit(34);
            var third=list.Items[2].Tag;
            third.GetType().GetMethod("Send").Invoke(third,new object[]{"quit"});
            visit("map");snap("topology");visit("home");snap("overview");
            click("hamburger");
            ((Button)((Control)Field(form,"categories")).Controls["Connect machines"]).PerformClick();
            ((Button)((Control)Field(form,"services")).Controls.Find("star-networks",true)[0]).PerformClick();
            click("hamburger");
            Pump(1400);form.Close();
        };
        Application.Run(form);
        using(var restored=(Form)Activator.CreateInstance(type,new object[]{true})){
            if(!((System.Collections.Generic.List<string>)Field(restored,"favorites")).Contains("networks")||
                ((System.Collections.Generic.List<string>)Field(restored,"historyIds"))[0]!="home")Environment.Exit(55);
            if(((ListView)Field(restored,"list")).Items.Count!=3)Environment.Exit(54);
            if((int)Field(restored,"stage")!=7||(int)Field(restored,"jobs")!=1)Environment.Exit(35);
        }
        Console.WriteLine("OK chapters, jobs, persistence");return ok?0:1;
    }
}
