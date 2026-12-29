using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
class Migration {
    [STAThread] static void Main(string[] args){
        bool old=args[0]=="old";
        var assembly=Assembly.LoadFrom(old?"/tmp/CloudSimulator.exe":"/src/CloudSimulator.exe");
        var type=assembly.GetType("Manager");
        var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        using(var form=(Form)Activator.CreateInstance(type,new object[]{true})){
            Func<string,FieldInfo> field=n=>type.GetField(n,flags);
            string profile=(string)field("profile").GetValue(form);
            if(old){
                var machine=assembly.GetType("Machine");
                var vm=Activator.CreateInstance(machine);
                machine.GetField("Name").SetValue(vm,"Legacy");
                machine.GetField("Iso").SetValue(vm,"/tmp/test.iso");
                machine.GetField("Disk").SetValue(vm,1);
                machine.GetMethod("Create").Invoke(vm,new object[]{null});
                field("target").SetValue(form,Path.GetFileName((string)machine.GetField("Dir").GetValue(vm)));
                field("stage").SetValue(form,7);
                field("jobs").SetValue(form,3);
                field("accepted").SetValue(form,true);
                field("sandbox").SetValue(form,true);
                type.GetMethod("SaveCareer",flags).Invoke(form,null);
                if(Environment.GetEnvironmentVariable("BASE")=="0.6.1"){
                    var cloud=field("cloud").GetValue(form);
                    var t=cloud.GetType();
                    t.GetField("Region").SetValue(cloud,"Paryż");
                    t.GetMethod("Locate").Invoke(cloud,new object[]{field("target").GetValue(form)});
                    t.GetMethod("Network").Invoke(cloud,new object[]{"Sieć klienta","10.80.0.0/16",null,false});
                    t.GetMethod("Commit").Invoke(cloud,null);
                }
                Console.WriteLine(File.ReadAllText(profile));
                return;
            }
            form.Show(); Application.DoEvents();
            var vmTarget=type.GetMethod("Target",flags).Invoke(form,null);
            if(vmTarget==null||(int)field("stage").GetValue(form)!=7||(int)field("jobs").GetValue(form)!=3||
               !(bool)field("accepted").GetValue(form)||!(bool)field("sandbox").GetValue(form))throw new Exception("Profile");
            if(Environment.GetEnvironmentVariable("BASE")=="0.6.1"){
                var cloud=field("cloud").GetValue(form);
                var t=cloud.GetType();
                var place=t.GetMethod("Place").Invoke(cloud,new object[]{field("target").GetValue(form)});
                var items=(System.Collections.IList)t.GetField("Items").GetValue(cloud);
                var res=place.GetType();
                if((string)t.GetField("Region").GetValue(cloud)!="Paris"||(string)res.GetField("Value").GetValue(place)!="Paris"||
                    (string)res.GetField("Zone").GetValue(items[2])!="Paris"||(string)res.GetField("Name").GetValue(items[2])!="Sieć klienta")
                    throw new Exception("Legacy region or custom name");
            }
            if(((Button)field("enterLab").GetValue(form)).Text!="Open Lab")throw new Exception("English picker");
            var toggle=(Button)field("pickerTheme").GetValue(form);
            if(toggle.Text!=(args[0]=="dark"?"KP Dark":"KP Light"))throw new Exception("Theme");
            toggle.PerformClick();
            if(((Label)field("careerLine").GetValue(form)).ForeColor.GetBrightness()<0.8f)throw new Exception("Header contrast");
            foreach(string button in new[]{"enterLab","careerMode","showTask"})
                ((Button)field(button).GetValue(form)).PerformClick();
            if(!((Control)field("currentTask").GetValue(form)).Visible)throw new Exception("Header");
            form.Close();
        }
    }
}
