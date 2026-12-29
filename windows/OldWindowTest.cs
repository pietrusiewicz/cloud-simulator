using System;
using System.Net;
using System.Reflection;
using System.Windows.Forms;
class OldWindowTest {
 [STAThread] static int Main(){
  Application.EnableVisualStyles();
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var type=Assembly.LoadFrom("check-vm/CloudSimulator.exe").GetType("Manager");
  var window=(Form)Activator.CreateInstance(type,new object[]{false});
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var label=(Label)type.GetField("update",flags).GetValue(window);
  var button=(Button)type.GetField("link",flags).GetValue(window);
  bool ok=false;
  window.Shown+=async(s,e)=>{
    for(int i=0;i<60;i++){
      await System.Threading.Tasks.Task.Delay(500);
      if(button.Visible||label.Text.StartsWith("Nie udało"))break;
    }
    Console.WriteLine(label.Text+" button="+button.Visible);
    ok=label.Text.Contains("0.1.1")&&button.Visible;
    if(ok)using(var bmp=new System.Drawing.Bitmap(window.Width,window.Height)){
        using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(window.Location,System.Drawing.Point.Empty,bmp.Size);
        bmp.Save("/out/previous.png");
    }
    window.Close();
  };
  Application.Run(window);return ok?0:1;
 }
}
