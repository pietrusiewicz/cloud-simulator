using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

internal static class Release {
    internal const int Limit=16*1024*1024;
    internal static readonly string Folder=AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly string Pending=Path.Combine(Folder,"pending.bin");
    internal static readonly string App=Path.Combine(Folder,"CloudSimulator.exe");
    internal static readonly string Helper=Path.Combine(Folder,"ApplyUpdate.exe");
    internal static Version VersionOf(string file){
        var name=AssemblyName.GetAssemblyName(file);
        if(name.Name!="CloudSimulator"||name.Version.Revision!=0)throw new InvalidDataException("Invalid application.");
        return new Version(name.Version.ToString(3));
    }
    internal static byte[] Verify(byte[] bundle){
        if(bundle.Length<=384||bundle.Length>Limit)throw new InvalidDataException("Invalid package size.");
        byte[] signature=new byte[384], data=new byte[bundle.Length-384];
        Buffer.BlockCopy(bundle,0,signature,0,384);
        Buffer.BlockCopy(bundle,384,data,0,data.Length);
        using(var rsa=RSA.Create())
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("release.public"))){
            rsa.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(reader.ReadToEnd().Trim()),Exponent=new byte[]{1,0,1}});
            if(!rsa.VerifyData(data,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                throw new InvalidDataException("Invalid update signature.");
        }
        return data;
    }
    internal static void Stage(byte[] bundle){
        Verify(bundle);
        string temp=Pending+".tmp";
        File.WriteAllBytes(temp,bundle);
        if(File.Exists(Pending))File.Replace(temp,Pending,null);
        else File.Move(temp,Pending);
    }
    internal static void Install(Version expected){
        if(expected<=VersionOf(App))throw new InvalidDataException("This version is not newer.");
        if(new FileInfo(Pending).Length>Limit)throw new InvalidDataException();
        var data=Verify(File.ReadAllBytes(Pending));
        string temp=App+".new";
        try{
            File.WriteAllBytes(temp,data);
            if(VersionOf(temp)!=expected)throw new InvalidDataException("Release version mismatch.");
            File.Replace(temp,App,App+".bak");
        }finally{if(File.Exists(temp))File.Delete(temp);}
        File.Delete(Pending);
    }
}
