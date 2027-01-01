using System;
using System.IO;

namespace Starbell {
public static partial class Tests {
    static void CheckStorage(){
        string previous=Data.Root;
        string test=Path.Combine(previous,"storage-"+Guid.NewGuid().ToString("N"));
        string program=Path.Combine(test,"copy");
        string local=Path.Combine(program,"data");
        string other=Path.Combine(test,"available"),remote=Path.Combine(other,"data");
        string unavailable=Path.Combine(test,"unavailable");
        string marker=Path.Combine(program,"starbell-"+Storage.CopyKey(program)+".drive-d");
        string originalTemp=Environment.GetEnvironmentVariable("TEMP");
        try{
            Directory.CreateDirectory(program);
            Data.Root=program;
            Expect(Storage.Folder==local&&Storage.Report()==Path.Combine(program,"checks")&&
                Data.FileName==Path.Combine(local,"journal.json"),"test root isolates data, journal and reports");
            Expect(Storage.CopyKey(program)!=Storage.CopyKey(other)&&Storage.CopyKey(program+"\\")==Storage.CopyKey(program),
                "distinct per-installation workspace, insensitive to trailing separator");
            Expect(Storage.SelectFolder(program,program)==local,"D installation keeps adjacent portable data");
            File.WriteAllText(unavailable,"offline drive fixture");
            Expect(Storage.SelectFolder(program,unavailable)==local&&!File.Exists(marker),"first launch without writable D uses portable data");
            Expect(Storage.SelectFolder(program,other)==remote&&File.Exists(marker)&&Directory.Exists(remote),
                "fresh off-drive installation uses writable preferred storage");
            Directory.CreateDirectory(local);
            Expect(Storage.SelectFolder(program,other)==remote,"empty data folder cannot hide existing D records");
            Directory.Delete(local);
            Directory.Delete(remote);
            bool failed=false;
            try{Storage.SelectFolder(program,other);}catch(IOException){failed=true;}
            Expect(failed&&!Directory.Exists(local),"missing bound drive cannot silently create an empty journal");
            string exports=Storage.Exports();
            File.WriteAllText(Data.FileName,"local sentinel");
            Expect(exports==Path.Combine(local,"exports")&&Directory.Exists(exports)&&
                Storage.SelectFolder(program,other)==local&&File.ReadAllText(Data.FileName)=="local sentinel"&&
                !Directory.Exists(remote),"migrated data takes precedence and exports stay inside isolated test data");
            Expect(Environment.GetEnvironmentVariable("TEMP")==originalTemp,"path checks leave temporary settings unchanged");
        }finally{
            Data.Root=previous;
            foreach(string file in new[]{Path.Combine(local,"journal.json"),marker,unavailable})
                if(File.Exists(file))File.Delete(file);
            foreach(string dir in new[]{Path.Combine(local,"exports"),local,program,remote,other,test})
                if(Directory.Exists(dir))Directory.Delete(dir);
        }
    }
}
}
