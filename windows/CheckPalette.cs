using System;
using System.IO;
using System.Reflection;
class CheckPalette {
    static int Main(string[] args){
        var m=Assembly.LoadFrom(args[0]).GetType("Redwood").GetMethod("Palette",BindingFlags.NonPublic|BindingFlags.Static);
        var code=m.GetMethodBody().GetILAsByteArray();
        for(int i=0;i<code.Length-4;i++){
            if(code[i]!=0x28&&code[i]!=0x6f)continue;
            var target=m.Module.ResolveMethod(BitConverter.ToInt32(code,i+1));
            if(target.Name=="Split"){
                Console.WriteLine(args[0]+" "+target);
                var p=target.GetParameters();
                return p.Length==1&&p[0].ParameterType==typeof(char[])?0:1;
            }
        }
        throw new InvalidDataException("Missing String.Split");
    }
}
