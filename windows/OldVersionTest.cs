using System;
using System.Reflection;
class OldVersionTest {
 static int Main(string[] args){
  var binary=Assembly.LoadFrom("check-vm/CloudSimulator.exe");
  var newer=binary.GetType("Manager").GetMethod("Newer");
  bool result=(bool)newer.Invoke(null,new object[]{args[0]});
  Console.WriteLine(binary.GetName().Version+" -> "+args[0]+" notification="+result);
  return result?0:1;
 }
}
