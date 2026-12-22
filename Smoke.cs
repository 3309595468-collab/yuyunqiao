using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
using System.Security.Cryptography;
class Smoke {
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static Type Bind(Assembly asm,string root) {
        var ui=asm.GetType("Ui");
        ui.GetField("Root",All).SetValue(null,root);
        return ui;
    }
    static object Invoke(Type t,string method,object target,params object[] args)=>t.GetMethod(method,All).Invoke(target,args);
    static string Hash(string file) {
        using(var sha=SHA256.Create())using(var stream=File.OpenRead(file))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    [STAThread] static int Main(string[] args) {
        try{
            var root=Path.Combine(Path.GetFullPath(args[0]),"install-"+Guid.NewGuid());
            var setup=Assembly.LoadFrom(Path.Combine(args[0],"YuYunQiao-Setup.exe"));
            Bind(setup,root);
            Invoke(setup.GetType("Setup"),"Install",null,false,true,true);
            var exe=Path.Combine(root,"YuYunQiao.exe");
            var binary=Path.Combine(root,"syncthing.exe");
            if(Hash(exe)!=Hash(Path.Combine(args[0],"YuYunQiao.exe"))||Hash(binary)!="E844A794EB7698DD2B9E315117CB3BDF90F79BDD8126BADB77D6DD0E1A047CE8")throw new Exception("Bad payload");
            Console.WriteLine("PASS installer payload");
            var asm=Assembly.LoadFrom(exe);var ui=Bind(asm,root);
            Invoke(ui,"Init",null);
            var type=asm.GetType("Client");
            var client=Activator.CreateInstance(type);
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            var engine=Activator.CreateInstance(asm.GetType("Engine"),new object[]{Path.Combine(root,"data"),binary,port});
            type.GetField("engine",All).SetValue(client,engine);
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
            bool pass=false;
            int count=0;
            timer.Tick+=(s,e)=>{
                var w=(System.Windows.Window)type.GetField("w",All).GetValue(client);
                var code=((TextBox)w.FindName("Code")).Text;
                Console.WriteLine(((TextBlock)w.FindName("Note")).Text);
                if(code.Length==63||++count>25) {
                    pass=code.Length==63;
                    timer.Stop();Invoke(type,"Quit",client);
                }
            };
            timer.Start();
            using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))Invoke(type,"Run",client,true,ev);
            if(!pass)throw new Exception("Client did not start");
            Console.WriteLine("PASS tray startup, status polling and shutdown");return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
