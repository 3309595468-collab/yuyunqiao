using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyProduct("羽·云桥")]
[assembly:AssemblyTitle("羽·云桥")]
internal static class Ui {
    // Preserve the existing identity, task list and Windows registration on upgrades.
    static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Legacy=Path.Combine(Local,"YanSync");
    public static string Root=(!Directory.Exists(Path.Combine(Local,"YuYunQiao","data")) &&
        (File.Exists(Path.Combine(Legacy,"YanSync.install")) || File.Exists(Path.Combine(Legacy,"data","config.xml")))) ? Legacy : Path.Combine(Local,"YuYunQiao");
    public static string ProductKey=>Root==Legacy?"YanSync":"YuYunQiao";
    public static string Home=>Path.Combine(Root,"data");
    public static string AppFile=>Path.Combine(Root,ProductKey+".exe");
    public static string FileName=>Assembly.GetExecutingAssembly().Location;
    public static string Uninstall=>@"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+ProductKey;
    public const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static string Instance=>@"Local\"+ProductKey+"_1_"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
    public static string Shortcut(Environment.SpecialFolder target)=>Path.Combine(Environment.GetFolderPath(target),"羽·云桥.lnk");
    public static Stream Resource(string name)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    public static ImageSource Icon;
    public static Application Init(){
        var app=new Application(){ShutdownMode=ShutdownMode.OnExplicitShutdown};
        using(var stream=Resource("Theme.xaml"))app.Resources=(ResourceDictionary)XamlReader.Load(stream);
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(FileName))
            Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;MessageBox.Show(e.Exception.Message,"羽·云桥");};
        return app;
    }
    public static Window WindowFrom(string name){
        using(var stream=Resource(name)){
            var w=(Window)XamlReader.Load(stream);w.Icon=Icon;return w;
        }
    }
    public static Brush Color(string hex)=> (Brush)new BrushConverter().ConvertFromString(hex);
    public static TextBlock Text(string value,double size=14,string color="#19364C",bool bold=false){
        return new TextBlock{Text=value,FontSize=size,Foreground=Color(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    public static Button Button(string label,Action run,bool primary=false){
        var b=new Button{Content=label,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0),Padding=new Thickness(12,8,12,8)};
        if(primary)b.SetResourceReference(FrameworkElement.StyleProperty,"Primary");
        b.Click+=(s,e)=>run();return b;
    }
    public static void Open(string path){
        if(!Directory.Exists(path)&&!File.Exists(path))throw new IOException("位置不存在，请检查磁盘连接。\n"+path);
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
#if PREVIEW
    public static void Preview(Window w,string file){
        w.ShowInTaskbar=false;w.ShowActivated=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-8000;w.Top=-8000;w.Show();
        w.UpdateLayout();
        var el=(FrameworkElement)w.Content;
        var img=new RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);
        img.Render(el);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
        using(var stream=File.Create(file))enc.Save(stream);
        w.Close();
    }
#endif
}
