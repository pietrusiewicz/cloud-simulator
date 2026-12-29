using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Linq;
class ScenarioCheck {
    static object Field(object obj,string name){
        return obj.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).GetValue(obj);
    }
    static void Main(string[] args){
        var type=Assembly.LoadFrom(args[0]).GetType("SimProject");
        var parse=type.GetMethod("Parse",BindingFlags.NonPublic|BindingFlags.Static);
        foreach(string name in args.Skip(1)){
            string source=File.ReadAllText(name);
            var project=parse.Invoke(null,new object[]{source});
            var nodes=(IDictionary)Field(project,"Nodes");
            string id=Path.GetFileNameWithoutExtension(name);
            if(id=="production"||id=="recovery"){
                var value=(string)Field(nodes["ledger"],"Data");
                if(id=="production"?nodes.Count!=106||value!="checkpoint1":nodes.Count!=2||value!="version1")throw new Exception(id);
            }else if(id=="failover"){
                var events=((IEnumerable)Field(project,"Events")).Cast<string>().ToList();
                if(!events.Any(e=>e.Contains("lost writes 1"))||!events.Last().Contains("west OK")||(int)Field(project,"Denied")!=1)throw new Exception(id);
            }
            if(File.ReadAllText(name)!=source)throw new Exception("Input changed");
            Console.WriteLine("OK "+id+" • "+nodes.Count+" resources at h"+Field(project,"Hour"));
        }
    }
}
