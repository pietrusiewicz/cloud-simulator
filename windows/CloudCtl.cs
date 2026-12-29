using System;
class CloudCtl {
    static int Main(string[] args){
        try{Console.WriteLine(CloudCommands.Run(args));return 0;}
        catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
