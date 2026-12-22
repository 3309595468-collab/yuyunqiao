using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using static Ui;

class Maintenance {
    public static bool Running(){
        if(!EventWaitHandle.TryOpenExisting(Instance,out var live))return false;
        live.Close();return true;
    }
    public static void Remove(bool cleanup){
        if(Running())throw new Exception("请从系统托盘右键退出羽·云桥，再卸载。");
        if(!cleanup){
            if(MessageBox.Show("卸载羽·云桥并取消登录启动？\n\n保留全部共享文件、本机身份和任务配置。重装后会继续同步。","卸载羽·云桥",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            var copy=Path.Combine(Path.GetTempPath(),"YuYunQiao-remove-"+Guid.NewGuid().ToString("N")+".exe");
            File.Copy(FileName,copy);
            Process.Start(new ProcessStartInfo(copy,"--cleanup"){UseShellExecute=false,CreateNoWindow=true});return;
        }
        Thread.Sleep(1200);
        if(!File.Exists(Path.Combine(Root,ProductKey+".install")))throw new Exception("未找到羽·云桥安装记录。");
        using(var run=Registry.CurrentUser.OpenSubKey(Run,true))run?.DeleteValue(ProductKey,false);
        foreach(var target in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.Programs})
            File.Delete(Shortcut(target));
        foreach(var f in new[]{"syncthing.exe",Path.GetFileName(AppFile),"Guide.txt","LICENSE.txt","AUTHORS.txt","README.txt",ProductKey+".install"})
            File.Delete(Path.Combine(Root,f));
        Registry.CurrentUser.DeleteSubKey(Uninstall,false);
        MessageBox.Show("已卸载。共享目录和本机配置均已保留。\n"+Home,"羽·云桥");
    }
}
