using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Win32;
using static Ui;

class Setup {
    static void ShortcutFor(Environment.SpecialFolder target){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(Shortcut(target));
        link.TargetPath=AppFile;link.WorkingDirectory=Root;link.IconLocation=AppFile+",0";link.Save();
        if(ProductKey=="YanSync"){
            string old=Path.Combine(Environment.GetFolderPath(target),"研同步 YanSync.lnk");
            if(File.Exists(old)&&string.Equals((string)shell.CreateShortcut(old).TargetPath,AppFile,StringComparison.OrdinalIgnoreCase))
                File.Delete(old);
        }
    }
    static void Extract(Stream data,string name){
        using(data)
        using(var output=new FileStream(Path.Combine(Root,name),FileMode.Create,FileAccess.Write,FileShare.None))data.CopyTo(output);
    }
    static void Install(bool login,bool lan,bool test){
        if(!test&&Maintenance.Running())throw new Exception("请先从系统托盘右键退出羽·云桥，再运行安装包。");
        if(Directory.Exists(Root)&&Directory.EnumerateFileSystemEntries(Root).Any()&&!File.Exists(Path.Combine(Root,ProductKey+".install"))&&!Directory.Exists(Home))
            throw new Exception("安装目录已被其他文件占用。\n"+Root);
        Directory.CreateDirectory(Home);
        File.WriteAllText(Path.Combine(Root,ProductKey+".install"),"1.0.0");
        using(var arch=new ZipArchive(Resource("engine.zip"),ZipArchiveMode.Read)){
            foreach(var name in new[]{"syncthing.exe","LICENSE.txt","AUTHORS.txt","README.txt"})
                Extract(arch.Entries.Single(e=>e.Name==name).Open(),name);
        }
        Extract(Resource("YuYunQiao.exe"),Path.GetFileName(AppFile));
        Extract(Resource("Guide.txt"),"Guide.txt");
        var flag=Path.Combine(Home,"lan.only");
        if(lan)File.WriteAllText(flag,"LAN");else if(File.Exists(flag))File.Delete(flag);
        if(test)return;
        using(var k=Registry.CurrentUser.CreateSubKey(Uninstall)){
            k.SetValue("DisplayName","羽·云桥");k.SetValue("DisplayVersion","1.0.0");k.SetValue("DisplayIcon",AppFile);
            k.SetValue("InstallLocation",Root);k.SetValue("UninstallString","\""+AppFile+"\" --uninstall");
            k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
        }
        using(var k=Registry.CurrentUser.CreateSubKey(Run)){
            if(login)k.SetValue(ProductKey,"\""+AppFile+"\" --tray");else k.DeleteValue(ProductKey,false);
        }
        ShortcutFor(Environment.SpecialFolder.Programs);
        ShortcutFor(Environment.SpecialFolder.DesktopDirectory);
        Process.Start(new ProcessStartInfo(AppFile){UseShellExecute=false,WorkingDirectory=Root});
    }
    [STAThread] static int Main(string[] args){
        try{
            var app=Init();
            var window=WindowFrom("Setup.xaml");
            ((Image)window.FindName("Brand")).Source=Icon;
            ((TextBlock)window.FindName("Location")).Text="安装到当前用户目录   "+Root;
            var button=(Button)window.FindName("Install");
            var lan=(CheckBox)window.FindName("Lan");var login=(CheckBox)window.FindName("Login");
            lan.IsChecked=File.Exists(Path.Combine(Home,"lan.only"));
#if PREVIEW
            Preview(window,args[0]);Root=Path.GetFullPath(args[1]);Install(false,true,true);return 0;
#else
            button.Click+=(s,e)=>{
                try{button.IsEnabled=false;Install(login.IsChecked==true,lan.IsChecked==true,false);window.Close();}
                catch(Exception ex){button.IsEnabled=true;MessageBox.Show(window,ex.Message,"安装失败");}
            };
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            return app.Run(window);
#endif
        }catch(Exception ex){
#if PREVIEW
            File.WriteAllText("preview-error.log",ex.ToString());return 1;
#else
            MessageBox.Show(ex.Message,"羽·云桥");return 1;
#endif
        }
    }
}
