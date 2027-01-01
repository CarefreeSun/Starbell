using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Starbell {
internal static class Storage {
    static string installed,selected,workspace;
    static bool OnD(string path){
        return String.Equals(Path.GetPathRoot(Path.GetFullPath(path)),@"D:\",StringComparison.OrdinalIgnoreCase);
    }
    // Separate copies and Windows profiles. No stored path is read from a file.
    internal static string CopyKey(string root){
        string identity=Environment.UserDomainName+"\\"+Environment.UserName+"\n"+
            Path.GetFullPath(root).TrimEnd('\\');
        using(var hash=SHA256.Create()){
            byte[] bytes=hash.ComputeHash(Encoding.UTF8.GetBytes(identity.ToUpperInvariant()));
            return BitConverter.ToString(bytes,0,12).Replace("-","");
        }
    }
    static string PreferredRoot(string root){
        return OnD(root)?root:Path.Combine(@"D:\Starbell",CopyKey(root));
    }
    static bool Writable(string path){
        try{
            Directory.CreateDirectory(path);
            using(var stream=new FileStream(Path.Combine(path,Guid.NewGuid().ToString("N")+".tmp"),
                    FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){
                stream.WriteByte(1);
            }
            return true;
        }catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    // Do not mistake an inaccessible directory for an empty installation.
    static bool HasRecords(string local){
        try{return Directory.EnumerateFileSystemEntries(local).Any();}
        catch(DirectoryNotFoundException){return false;}
    }
    // Existing portable data always travels with the executable.
    // A fresh installation off D may use a private D workspace. In that case a
    // zero-byte marker avoids starting a second, empty journal on a drive outage.
    internal static string SelectFolder(string root,string preferred){
        string local=Path.Combine(root,"data");
        if(preferred==root||HasRecords(local))return local;
        string alternate=Path.Combine(preferred,"data");
        string marker=Path.Combine(root,"starbell-"+CopyKey(root)+".drive-d");
        if(File.Exists(marker)){
            if(!Directory.Exists(alternate))throw new IOException("原数据目录暂不可用，请检查 "+alternate);
            return alternate;
        }
        if(!Writable(alternate))return local;
        using(File.Open(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
        return alternate;
    }
    internal static string Folder {
        get {
            return installed!=null&&Data.Root==installed?selected:Path.Combine(Data.Root,"data");
        }
    }
    static string Output(string name){
        string local=Path.Combine(Folder,name);
        if(installed!=null&&Data.Root==installed&&!OnD(Folder)){
            string external=Path.Combine(workspace,name);
            if(Writable(external))return external;
        }
        return Writable(local)?local:"";
    }
    internal static string Exports(){return Output("exports");}
    internal static void Initialize(){
        if(installed!=null)return;
        string root=Data.Root;
        workspace=PreferredRoot(root);
        selected=SelectFolder(root,workspace);
        installed=root;
        Exports();
        var temp=Output("temp");
        if(temp=="")return;
        Environment.SetEnvironmentVariable("TEMP",temp,EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("TMP",temp,EnvironmentVariableTarget.Process);
    }
    // Called only in verification mode. Keep the established working-directory
    // contract on D, including the separate checks directory in an unpacked ZIP.
    internal static string Report(){
        string cwd=Path.GetFullPath("checks");
        if(Data.Root!=AppDomain.CurrentDomain.BaseDirectory)return Path.Combine(Data.Root,"checks");
        if(OnD(cwd)&&Writable(cwd))return cwd;
        string target=Path.Combine(PreferredRoot(Data.Root),"checks");
        return Writable(target)?target:cwd;
    }
}
}