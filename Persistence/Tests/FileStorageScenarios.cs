using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using GGFramework.Core.Persistence;
namespace GGFramework.Core.Persistence.Tests
{
    public static class FileStorageScenarios
    {
        static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static void ThrowsIO(Action run){try{run();}catch(IOException){return;}throw new InvalidOperationException("Expected IOException");}
        static string PathFor(string root,string name){string dir=Path.Combine(root,name);if(Directory.Exists(dir))throw new IOException("Fixture already exists");Directory.CreateDirectory(dir);return Path.Combine(dir,"save.json");}
        public static Dictionary<string,Action> Cases(string root)
        {
            return new Dictionary<string,Action>
            {
                ["first write preserves UTF8 bytes without a BOM"] = ()=>{
                    string p=PathFor(root,"utf8"),text="贴纸\r\n\"café\"\n\ud83c\udf1f";var f=new CompareExchangeTextFile(p);
                    Need(f.Read()==null&&!File.Exists(p),"Missing read created a file");Need(f.CompareExchange(null,text),"Create failed");
                    Need(File.ReadAllBytes(p).SequenceEqual(new UTF8Encoding(false).GetBytes(text))&&f.Read()==text,"Raw bytes changed");
                },
                ["replacement retains the previous bytes as backup"] = ()=>{
                    string p=PathFor(root,"backup");var f=new CompareExchangeTextFile(p);Need(f.CompareExchange(null,"old\r\n"),"Create");Need(f.CompareExchange("old\r\n","new"),"Replace");
                    Need(f.Read()=="new"&&File.ReadAllText(p+".backup")=="old\r\n"&&!File.Exists(p+".tmp"),"Backup or stage wrong");
                },
                ["replacement preserves legacy BOM and line endings in backup"] = () =>
                {
                    string path = PathFor(root, "legacy");
                    const string previous = "贴纸\r\n";
                    File.WriteAllText(path, previous, new UnicodeEncoding(false, true));
                    byte[] original = File.ReadAllBytes(path);
                    var file = new CompareExchangeTextFile(path);
                    Need(file.Read() == previous && file.CompareExchange(previous, "updated"), "Legacy text could not be replaced");
                    Need(File.ReadAllBytes(path + ".backup").SequenceEqual(original), "Legacy backup bytes changed");
                    Need(file.Read() == "updated", "Replacement text was not published");
                },
                ["a bare filename works relative to the current directory"] = () =>
                {
                    string name = "GGFrameworkRelativeSave-" + Guid.NewGuid().ToString("N") + ".txt";
                    string target = Path.GetFullPath(name);
                    try
                    {
                        var file = new CompareExchangeTextFile(name);
                        Need(file.CompareExchange(null, "created") && File.ReadAllText(target) == "created",
                            "Bare filename did not resolve to the current directory");
                    }
                    finally
                    {
                        File.Delete(target + ".tmp");
                        File.Delete(target + ".writer");
                        File.Delete(target);
                    }
                },
                ["stale CAS changes neither data backup nor staging"] = ()=>{
                    string p=PathFor(root,"stale");var f=new CompareExchangeTextFile(p);f.CompareExchange(null,"A");f.CompareExchange("A","B");File.WriteAllText(p+".tmp","stale stage");
                    Need(!f.CompareExchange("A","C")&&f.Read()=="B"&&File.ReadAllText(p+".backup")=="A"&&File.ReadAllText(p+".tmp")=="stale stage","Conflict wrote data");
                },
                ["independent instances observe persisted changes"] = ()=>{
                    string p=PathFor(root,"instances");var a=new CompareExchangeTextFile(p);var b=new CompareExchangeTextFile(p);a.CompareExchange(null,"A");string before=b.Read();a.CompareExchange("A","B");
                    Need(!b.CompareExchange(before,"lost")&&b.Read()=="B","Stale instance overwrote progress");
                },
                ["exclusive writer gate blocks then releases"] = ()=>{
                    string p=PathFor(root,"gate");var f=new CompareExchangeTextFile(p);f.CompareExchange(null,"A");
                    using(var gate=new FileStream(p+".writer",FileMode.Open,FileAccess.ReadWrite,FileShare.None)){ThrowsIO(()=>f.CompareExchange("A","B"));Need(f.Read()=="A","Gate bypassed");}
                    Need(f.CompareExchange("A","B"),"Released gate stayed locked");
                },
                ["staging I/O failure keeps the save and supports retry"] = ()=>{
                    string p=PathFor(root,"retry");var f=new CompareExchangeTextFile(p);f.CompareExchange(null,"A");File.WriteAllText(p+".tmp","blocked");
                    using(var gate=new FileStream(p+".tmp",FileMode.Open,FileAccess.ReadWrite,FileShare.None)){ThrowsIO(()=>f.CompareExchange("A","B"));Need(f.Read()=="A"&&!File.Exists(p+".backup"),"Failed write changed save");}
                    Need(f.CompareExchange("A","B")&&File.ReadAllText(p+".backup")=="A","Retry or gate release failed");
                },
                ["missing and empty raw values remain distinct"] = ()=>{
                    string p=PathFor(root,"empty");var f=new CompareExchangeTextFile(p);Need(!f.CompareExchange("","bad"),"Missing treated as empty");Need(f.CompareExchange(null,"")&&f.Read()=="","Empty create");
                    Need(!f.CompareExchange(null,"bad")&&f.CompareExchange("","next"),"Empty treated as missing");
                },
                ["raw comparison is ordinal and performs no normalization"] = ()=>{
                    string p=PathFor(root,"ordinal");var f=new CompareExchangeTextFile(p);f.CompareExchange(null,"é");Need(!f.CompareExchange("e\u0301","bad")&&f.CompareExchange("é","next"),"Unicode normalized");
                },
                ["only the immediate previous version remains in backup"] = ()=>{
                    string p=PathFor(root,"versions");var f=new CompareExchangeTextFile(p);f.CompareExchange(null,"A");f.CompareExchange("A","B");f.CompareExchange("B","C");Need(f.Read()=="C"&&File.ReadAllText(p+".backup")=="B","Wrong backup generation");
                },
                ["reads do not create the supplied parent directories"] = ()=>{
                    string p=Path.Combine(Path.GetDirectoryName(PathFor(root,"parents")),"nested","child","save.json");var f=new CompareExchangeTextFile(p);
                    Need(f.Read()==null&&!Directory.Exists(Path.GetDirectoryName(p)),"Read created a directory");Need(f.CompareExchange(null,"created")&&File.ReadAllText(p)=="created","Write did not create parents");
                },
                ["a destination directory is never overwritten by fallback"] = ()=>{
                    string p=PathFor(root,"directory");Directory.CreateDirectory(p);File.WriteAllText(Path.Combine(p,"sentinel"),"keep");var f=new CompareExchangeTextFile(p);ThrowsIO(()=>f.CompareExchange(null,"new"));
                    Need(Directory.Exists(p)&&File.ReadAllText(Path.Combine(p,"sentinel"))=="keep"&&File.ReadAllText(p+".tmp")=="new","Failed publication discarded original or stage");
                    using(var gate=new FileStream(p+".writer",FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
                },
                ["null next text retains File.WriteAllText empty semantics"] = ()=>{
                    string p=PathFor(root,"null");var f=new CompareExchangeTextFile(p);Need(f.CompareExchange(null,null)&&f.Read()==""&&File.ReadAllBytes(p).Length==0,"Null next value semantics changed");
                },
                ["initial creation uses the original sidecar names"] = ()=>{
                    string p=PathFor(root,"names");var f=new CompareExchangeTextFile(p);f.CompareExchange(null,"A");Need(File.Exists(p+".writer")&&!File.Exists(p+".backup")&&!File.Exists(p+".tmp")&&Directory.GetFiles(Path.GetDirectoryName(p)).Length==2,"Unexpected sidecar policy");
                },
                ["two simultaneous writers never both commit the same expected state"] = ()=>{
                    string p=PathFor(root,"threads");
                    for(int round=0;round<12;round++){
                        string target=p+round;File.WriteAllText(target,"base");int winners=0;Exception unexpected=null;
                        using(var go=new ManualResetEventSlim(false)){
                            ThreadStart write=()=>{go.Wait();try{if(new CompareExchangeTextFile(target).CompareExchange("base",Thread.CurrentThread.Name))Interlocked.Increment(ref winners);}catch(IOException){}catch(Exception e){unexpected=e;}};
                            var a=new Thread(write){Name="left"};var b=new Thread(write){Name="right"};a.Start();b.Start();go.Set();a.Join();b.Join();
                        }
                        string text=File.ReadAllText(target);Need(unexpected==null&&winners==1&&(text=="left"||text=="right")&&File.ReadAllText(target+".backup")=="base","Concurrent update lost or duplicated");
                    }
                }
            };
        }
    }
}
