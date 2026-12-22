using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
class Test {
    static int Port(){var s=new TcpListener(IPAddress.Loopback,0);s.Start();int n=((IPEndPoint)s.LocalEndpoint).Port;s.Stop();return n;}
    static void Wait(string description,Func<bool> f){
        var t=Stopwatch.StartNew();
        while(t.Elapsed.TotalSeconds<95){
            if(f()){Console.WriteLine("PASS "+description+" "+t.Elapsed.TotalSeconds.ToString("0.0")+" s");return;}
            Thread.Sleep(400);
        }
        throw new Exception("Timeout: "+description);
    }
    static void Reject(Action a){
        try{a();}catch(Exception ex){Console.WriteLine("PASS rejected: "+ex.Message);return;}
        throw new Exception("unsafe input accepted");
    }
    static int Main(string[] args){
        string root=Path.GetFullPath(args[0]);
        int pa=Port(),pb=Port();
        var a=new Engine(root+@"\A\data",args[1],pa);
        var b=new Engine(root+@"\B\data",args[1],pb);
        string p=root+@"\实验 数据",q=root+@"\paper",r=root+@"\PC2\a",s=root+@"\PC2\b";
        foreach(var path in new[]{p,q,r,s,p+@"\day1"})Directory.CreateDirectory(path);
        string input=p+@"\day1\读数.csv",copy=r+@"\day1\读数.csv";
        File.WriteAllText(input,"data1");File.WriteAllBytes(q+@"\a.bin",new byte[2300017]);
        try{
            a.Start();b.Start(); Console.WriteLine("engines ready");
            Reject(()=>a.ValidateId(a.Id));
            Reject(()=>a.Add(new[]{p,p+@"\day1"}));
            Reject(()=>b.CheckPath(p,new string[0],true));
            a.Add(new[]{p,q});
            Console.WriteLine("added");
            b.Pair(a.Id,pa);
            Wait("pair request",()=>a.Get("cluster/pending/devices").ContainsKey(b.Id));
            a.Pair(b.Id,pb);
            Wait("two offers",()=>b.Offers(a.Id).Count==2);
            var offers=b.Offers(a.Id);
            Wait("remote not sharing",()=>a.Get("db/completion?folder="+offers.First().Key+"&device="+b.Id).Str("remoteState")=="notSharing");
            foreach(var item in offers)b.Add(new[]{item.Value=="paper"?s:r},item.Key,item.Value);
            Wait("initial data",()=>File.Exists(copy)&&File.ReadAllText(copy)=="data1"&&File.Exists(s+@"\a.bin")&&File.ReadAllBytes(q+@"\a.bin").SequenceEqual(File.ReadAllBytes(s+@"\a.bin")));
            Wait("remote ready",()=>a.Get("db/completion?folder="+offers.First().Key+"&device="+b.Id).Str("remoteState")=="valid");
            File.WriteAllText(copy,"changed from B");
            Wait("reverse edit",()=>File.ReadAllText(input)=="changed from B");
            Wait("history",()=>Directory.Exists(p+@"\.stversions")&&Directory.GetFiles(p+@"\.stversions","*",SearchOption.AllDirectories).Any(x=>File.ReadAllText(x)=="data1"));
            b.Shutdown();File.WriteAllText(input,"changed while offline");Thread.Sleep(4100);b.Start();
            Wait("catchup",()=>File.ReadAllText(copy)=="changed while offline");
            File.Delete(input);
            Wait("delete",()=>!File.Exists(copy));
            string extra=root+@"\extra",outDir=root+@"\out-other";
            Directory.CreateDirectory(extra);Directory.CreateDirectory(outDir);
            File.WriteAllText(extra+@"\new.txt","third");
            b.Add(new[]{extra});
            Wait("invitation from B after pairing",()=>a.Offers(b.Id).Count==1);
            var next=a.Offers(b.Id).First();
            a.Add(new[]{outDir},next.Key,next.Value);
            Wait("third folder",()=>File.Exists(outDir+@"\new.txt"));
            var id=offers.First().Key;
            b.Pause(id,true);Wait("pause",()=>b.Get("config/folders/"+id).Yes("paused"));
            b.Pause(id,false);
            b.Remove(id);Wait("remove",()=>b.Config().Rows("folders").Count()==2);
            a.Forget();Wait("unpair",()=>!a.Config().Rows("folders").Any()&&a.Peer(a.Config())==null&&File.Exists(q+@"\a.bin"));
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}finally{a.Shutdown();b.Shutdown();}
    }
}
