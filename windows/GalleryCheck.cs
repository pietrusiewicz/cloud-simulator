using System;
using System.IO;
using System.Net;
using System.Threading;
class GalleryCheck {
    static void Main(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        foreach(var img in GuestImage.All){
            if(Environment.GetEnvironmentVariable("CIRROS_ONLY")=="1"&&img.Key!="cirros")continue;
            img.Fetch(n=>{},CancellationToken.None);
            if(!img.Matches(img.FileName))throw new Exception("Digest mismatch");
            var date=File.GetLastWriteTimeUtc(img.FileName);
            img.Fetch(n=>{},CancellationToken.None);
            if(date!=File.GetLastWriteTimeUtc(img.FileName))throw new Exception("Cache miss");
                var vm=new Machine{Name="Clone",Disk=img.Disk};
                vm.Create(img.FileName);
                if(!File.Exists(Path.Combine(vm.Dir,"seed.iso"))||Machine.Load(vm.Dir).Profile!=img.Key||!vm.Arguments().Contains("restrict=on"))throw new Exception("Invalid launch configuration");
                File.AppendAllText(Path.Combine(vm.Dir,"disk.qcow2"),"independent");
                if(!img.Matches(img.FileName))throw new Exception("Original modified");
            Console.WriteLine("OK fetch, cache and SHA256 "+img.Name);
        }
    }
}
