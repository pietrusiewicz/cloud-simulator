using System;
using System.Net;
using System.Reflection;
using System.Windows.Forms;
class LiveUpgradeTest {
 [STAThread] static int Main(){
  Application.EnableVisualStyles();
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var type=Assembly.LoadFrom("CloudSimulator.exe").GetType("Manager");
  var window=(Form)Activator.CreateInstance(type,new object[]{false});
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var label=(Label)type.GetField("update",flags).GetValue(window);
  bool ok=false;
  window.Shown+=async(s,e)=>{
    for(int i=0;i<100;i++){
      await System.Threading.Tasks.Task.Delay(500);
      if(type.GetField("staged",flags).GetValue(window)!=null)break;
    }
    Console.WriteLine(label.Text);
    ok=label.Text.Contains("2.2.0")&&type.GetField("staged",flags).GetValue(window)!=null;
    window.Close();
  };
  Application.Run(window);return ok?0:1;
 }
}
