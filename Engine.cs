using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml.Linq;
using Map = System.Collections.Generic.Dictionary<string,object>;

internal static class Fields {
    public static string Str(this Map m,string k) => m!=null && m.ContainsKey(k) ? Convert.ToString(m[k]) : "";
    public static Map Obj(this Map m,string k) => m!=null && m.ContainsKey(k) ? m[k] as Map : null;
    public static IEnumerable<Map> Rows(this Map m,string k) =>
        m.ContainsKey(k) && m[k] is System.Collections.IList ? ((System.Collections.IList)m[k]).Cast<Map>() : Enumerable.Empty<Map>();
    public static bool Yes(this Map m,string k) => m.Str(k)=="True";
    public static long Num(this Map m,string k) => long.TryParse(m.Str(k), out long n) ? n : 0;
}
internal sealed class Engine {
    readonly string home, exe;
    readonly int testPort;
    string url, key;
    Process process;
    public string Id { get; private set; }
    public bool Lan {get;private set;}
    public Engine(string folder,string binary,int isolatedPort=0) {
        home=Path.GetFullPath(folder); exe=Path.GetFullPath(binary); testPort=isolatedPort;
    }
    Process Run(string args,bool generate) {
        var start=new ProcessStartInfo(exe,args+" --home=\""+home+"\"") {
            WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=generate
        };
        foreach(string k in new[]{"STGUIADDRESS","STGUIAPIKEY","STHOMEDIR","STCONFDIR","STDATADIR","STMONITORED","STRESTART","STGUIASSETS"})
            start.EnvironmentVariables.Remove(k);
        var p=Process.Start(start);
        if(generate) {
            p.StandardInput.WriteLine(Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N"));
            p.StandardInput.Close();
        }
        return p;
    }
    static int FreePort() {
        var l=new TcpListener(IPAddress.Loopback,0); l.Start();
        try{return ((IPEndPoint)l.LocalEndpoint).Port;}finally{l.Stop();}
    }
    public void Start() {
        Directory.CreateDirectory(home);
        var file=Path.Combine(home,"config.xml");
        if(!File.Exists(file)) {
            using(var gen=Run("generate --gui-user=yuyunqiao --gui-password=-",true)) {
                if(!gen.WaitForExit(20000)||gen.ExitCode!=0)throw new Exception("创建本机身份失败，请检查目录权限。");
            }
        }
        var x=XElement.Load(file);
        var gui=x.Element("gui");
        key=gui.Element("apikey").Value;
        if(key.Length<16 || string.IsNullOrEmpty((string)gui.Element("password"))) throw new Exception("本机身份配置不完整，请检查配置。");
        var opt=x.Element("options");
        Lan=testPort>0 || File.Exists(Path.Combine(home,"lan.only"));
        var bind=gui.Element("address").Value;
        if(!Regex.IsMatch(bind,@"^127\.0\.0\.1:\d+$")) throw new Exception("管理端口必须使用本地回环地址。");
        url="http://"+bind+"/rest/";
        if((process!=null&&!process.HasExited)||File.Exists(Path.Combine(home,"engine.pid"))){
            string record=Path.Combine(home,"engine.pid");
            if(File.Exists(record)&&int.TryParse(File.ReadAllText(record),out int pid)){
                try{
                    using(var live=Process.GetProcessById(pid)){
                        if(string.Equals(live.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)){
                            if(Alive())return;
                            throw new IOException("同步引擎正在启动或暂时没有响应。");
                        }
                    }
                }catch(ArgumentException){}
            }
        }
        if(process!=null&&!process.HasExited)throw new Exception("引擎暂时没有响应，请稍后刷新。");
        gui.SetElementValue("address","127.0.0.1:"+FreePort());
        url="http://"+gui.Element("address").Value+"/rest/";
        opt.SetElementValue("startBrowser",false);
        opt.SetElementValue("crashReportingEnabled",false);
        opt.SetElementValue("urAccepted",-1);
        opt.SetElementValue("autoUpgradeIntervalH",0);
        opt.SetElementValue("globalAnnounceEnabled",!Lan);
        opt.SetElementValue("natEnabled",!Lan);
        opt.SetElementValue("relaysEnabled",!Lan);
        if(!Lan&&(string)opt.Element("stunKeepaliveStartS")=="0"){
            opt.Elements("listenAddress").Remove();
            opt.Add(new XElement("listenAddress","default"));
            opt.SetElementValue("stunKeepaliveStartS",180);
        }
        if(Lan){
            var listen=opt.Elements("listenAddress").Select(v=>v.Value).FirstOrDefault(v=>v.StartsWith("tcp://"));
            opt.Elements("listenAddress").Remove();
            opt.Add(new XElement("listenAddress", testPort>0 ? "tcp://127.0.0.1:"+testPort : (listen??"tcp://0.0.0.0:22000")));
            opt.SetElementValue("stunKeepaliveStartS",0);
            if(testPort>0)opt.SetElementValue("localAnnounceEnabled",false);
        }
        x.Save(file+".new");
        File.Replace(file+".new",file,null);
        process=Run("serve --no-browser --no-upgrade --no-restart --no-console --log-file=default --log-max-size=2097152 --log-max-old-files=2",false);
        File.WriteAllText(Path.Combine(home,"engine.pid"),process.Id.ToString());
        for(int i=0;i<90&&!process.HasExited;i++) {
            Thread.Sleep(220);
            if(Alive())return;
        }
        throw new Exception("同步引擎启动失败，请查看 data 下的 syncthing.log。");
    }
    bool Alive(){
        try{Id=Get("system/status").Str("myID");return Id.Length==63;} catch{return false;}
    }
    public void Shutdown() {
        if(url==null||Id==null)return;
        try{Call("system/shutdown","POST");}catch{}
        if(process!=null)process.WaitForExit(6000);
        Id=null;
    }
    public string Call(string endpoint,string method="GET",object value=null) {
        var r=(HttpWebRequest)WebRequest.Create(url+endpoint);
        r.Method=method; r.Proxy=null;r.AllowAutoRedirect=false;r.Timeout=4500;r.ReadWriteTimeout=5000;
        r.Headers.Add("X-API-Key",key);r.ServicePoint.Expect100Continue=false;
        if(value!=null){
            var bytes=Encoding.UTF8.GetBytes(Json().Serialize(value));
            r.ContentType="application/json";r.ContentLength=bytes.Length;
            using(var stream=r.GetRequestStream())stream.Write(bytes,0,bytes.Length);
        }else if(method!="GET")r.ContentLength=0;
        try{
            using(var res=r.GetResponse())
            using(var sr=new StreamReader(res.GetResponseStream()))return sr.ReadToEnd();
        }catch(WebException e)when(e.Response!=null){
            using(var res=e.Response)
            using(var sr=new StreamReader(res.GetResponseStream()))throw new Exception("同步引擎返回错误 · "+sr.ReadToEnd().Trim());
        }
    }
    static JavaScriptSerializer Json()=>new JavaScriptSerializer{MaxJsonLength=16777216};
    public Map Get(string endpoint)=>Json().Deserialize<Map>(Call(endpoint))??new Map();
    public Map Config()=>Get("config");
    public string Peer(Map config)=>config.Rows("devices").Select(d=>d.Str("deviceID")).SingleOrDefault(s=>s!=Id);
    public string ValidateId(string s){
        var id=Regex.Replace(s.ToUpperInvariant(),@"[\s\-]","");
        if(!Regex.IsMatch(id,@"^[A-Z2-7]{56}$"))throw new Exception("设备码格式不正确，请用对方的「复制设备码」。");
        var valid=Get("svc/deviceid?id="+id).Str("id");
        if(valid.Length!=63||valid==Id)throw new Exception("请粘贴另一台电脑的有效设备码。");
        return valid;
    }
    public void Pair(string id,int directPort=0) {
        id=ValidateId(id);
        var c=Config();
        if(Peer(c)!=null)throw new Exception("已经配对，请先解除原配对。");
        if(!c.Rows("devices").Any(item=>item.Str("deviceID")==Id))throw new Exception("设备配置读取失败。");
        var d=Get("config/defaults/device");
        d["deviceID"]=id; d["name"]="研究伙伴 "+id.Substring(0,7);
        d["addresses"]=new[]{directPort>0 ? "tcp://127.0.0.1:"+directPort : "dynamic"};
        d["autoAcceptFolders"]=false;
        var folders=c.Rows("folders").ToArray();
        foreach(var f in folders)f["devices"]=Members(id);
        c["devices"]=c.Rows("devices").Concat(new[]{d}).ToArray(); c["folders"]=folders; Call("config","PUT",c);
    }
    object[] Members(string peer)=>string.IsNullOrEmpty(peer)? new object[]{new{deviceID=Id}} : new object[]{new{deviceID=Id},new{deviceID=peer}};
    public void Forget() {
        var c=Config();
        c["devices"]=c.Rows("devices").Where(v=>v.Str("deviceID")==Id).ToArray();c["folders"]=new object[0];Call("config","PUT",c);
    }
    static bool Within(string a,string b)=>(a+"\\").StartsWith(b+"\\",StringComparison.OrdinalIgnoreCase);
    public string CheckPath(string raw,IEnumerable<string> existing,bool receiving) {
        if(!Regex.IsMatch(raw,@"^[A-Za-z]:[\\/]"))throw new Exception("请选择带盘符的本地绝对路径。");
        var path=Path.GetFullPath(raw).TrimEnd('\\');
        if(path.Length<=3||path.Length>220 || new DriveInfo(path.Substring(0,1)).DriveType==DriveType.Network)
            throw new Exception("请选择本地磁盘上的子目录，路径不超过 220 个字符。");
        if(!Directory.Exists(path))throw new Exception("目录不存在。请先新建文件夹，再选择它。");
        for(var info=new DirectoryInfo(path);info!=null;info=info.Parent)
            if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new Exception("请选择实际目录，避免使用链接、联接点或云盘占位目录。");
        foreach(var p in existing.Concat(new[]{Path.GetDirectoryName(home),Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}))
            if(!string.IsNullOrEmpty(p)&&(Within(path,p)||Within(p,path)))throw new Exception("不能选择系统、程序目录或彼此嵌套的共享目录。\n"+path);
        if(receiving&&Directory.EnumerateFileSystemEntries(path).Any())throw new Exception("接收位置必须为空。请在目标磁盘新建一个空文件夹，以免混入原有数据。");
        return path;
    }
    public void Add(string[] paths,string offer=null,string title=null) {
        var c=Config();var peer=Peer(c);
        var all=c.Rows("folders").ToList();
        if(offer!=null && (paths.Length!=1||peer==null||!Offers(peer).ContainsKey(offer)))throw new Exception("该邀请已失效，请刷新。");
        foreach(var raw in paths){
            var path=CheckPath(raw,all.Select(f=>f.Str("path")),offer!=null);
            var f=Json().Deserialize<Map>(Json().Serialize(c.Obj("defaults").Obj("folder")));
            f["id"]=offer??("ys-"+Guid.NewGuid().ToString("N"));
            f["path"]=path; f["label"]=title??Path.GetFileName(path);
            f["devices"]=Members(peer); f["type"]="sendreceive";
            f["fsWatcherEnabled"]=true; f["fsWatcherDelayS"]=2; f["rescanIntervalS"]=900;
            f["versioning"]=new{type="simple", @params=new{keep="10",cleanoutDays="0"},cleanupIntervalS=3600,fsPath="",fsType="basic"};
            all.Add(f);
        }
        Call("config/folders","PUT",all.ToArray());
    }
    public Dictionary<string,string> Offers(string peer) {
        var result=new Dictionary<string,string>();
        if(peer==null)return result;
        foreach(var pair in Get("cluster/pending/folders")){
            var response=pair.Value as Map;
            var from=response.Obj("offeredBy").Obj(peer);
            if(from!=null&&Regex.IsMatch(pair.Key,@"^[\w.-]{1,100}$")&&pair.Key!="."&&pair.Key!="..")
                result[pair.Key]=string.IsNullOrWhiteSpace(from.Str("label"))?pair.Key:from.Str("label");
        }
        return result;
    }
    public void Pause(string id,bool paused)=>Call("config/folders/"+Uri.EscapeDataString(id),"PATCH",new{paused});
    public void Remove(string id)=>Call("config/folders/"+Uri.EscapeDataString(id),"DELETE");
}
