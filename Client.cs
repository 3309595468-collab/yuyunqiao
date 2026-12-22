using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;
using static Ui;

class Client {
    readonly Window w=WindowFrom("Main.xaml");
    readonly Engine engine=new Engine(Home,Path.Combine(Root,"syncthing.exe"));
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
    readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    bool busy,quitting,ready,background;
    string peer,lastView,notified;
    int folderCount;
    T Find<T>(string name)where T:FrameworkElement=>(T)w.FindName(name);
    void Click(string name,Action act)=>Find<Button>(name).Click+=(s,e)=>act();
    void Note(string msg,bool error=false){
        var note=Find<TextBlock>("Note");note.Text=msg;note.ToolTip=msg;
        note.Foreground=Color(error?"#AC421A":"#476379");
    }
    void Error(string msg)=>MessageBox.Show(w,msg,"羽·云桥",MessageBoxButton.OK,MessageBoxImage.Warning);
    bool Confirm(string msg)=>MessageBox.Show(w,msg,"羽·云桥",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
    void Show(){w.Show();if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;w.Activate();if(!busy)Refresh();}
    public Client(){
        Find<Image>("Brand").Source=Icon;
        Find<TextBlock>("Machine").Text=Environment.MachineName+"   ·   本机";
        Click("Quit",Quit); Click("Refresh",()=>Refresh()); Click("Help",()=>Open(Path.Combine(Root,"Guide.txt")));
        Click("Copy",()=>{
            if(!ready)return;
            Clipboard.SetText(engine.Id);
            Note("设备码已复制。请在另一台电脑上选择「输入对方设备码」。");
        });
        Click("Pair",()=>{
            if(peer==null) {
                var id=Input("连接另一台电脑","请粘贴对方完整的设备码，核对后再确认。",false);
                if(id!=null)PairWith(id);
            }else if(Confirm("解除配对并移除本机所有同步任务？\n\n两端的文件都保留。重新连接后需要重新选择共享目录。"))Change(engine.Forget);
        });
        Click("Add",()=>{var p=Input("添加共享文件夹","选择已有资料的文件夹。批量添加时，也可以直接拖入主窗口。",true);if(p!=null)Share(new[]{p});});
        w.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        w.Drop+=(s,e)=>{if(ready&&!busy&&e.Data.GetData(DataFormats.FileDrop) is string[] paths)Share(paths);};
        w.Closing+=(s,e)=>{
            if(!quitting){
                e.Cancel=true;w.Hide();
                if(!background){tray.ShowBalloonTip(2400,"羽·云桥仍在运行","双击托盘图标打开，右键可退出同步。",Forms.ToolTipIcon.Info);background=true;}
            }
        };
        timer.Tick+=(s,e)=>Refresh();
    }
    void Run(bool hidden,EventWaitHandle wake) {
        background=hidden;
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(FileName);tray.Text="羽·云桥 · 后台同步";tray.Visible=true;
        tray.DoubleClick+=(s,e)=>Show();tray.BalloonTipClicked+=(s,e)=>Show();
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开羽·云桥",null,(s,e)=>Show());menu.Items.Add("退出同步",null,(s,e)=>Quit());tray.ContextMenuStrip=menu;
        var registration=ThreadPool.RegisterWaitForSingleObject(wake,(o,t)=>w.Dispatcher.BeginInvoke((Action)Show),null,-1,false);
        if(!hidden)w.Show();
        timer.Start();Refresh();Application.Current.Run();
        registration.Unregister(null);tray.Dispose();
    }
    async void Quit(){
        if(quitting)return;
        quitting=true;timer.Stop();w.IsEnabled=false;Note("正在安全停止同步…");
        await gate.WaitAsync();
        try{await Task.Run(()=>engine.Shutdown());}finally{tray.Visible=false;Application.Current.Shutdown();}
    }
    string Input(string title,string hint,bool folder){
        var d=new Window{Title=title,Width=650,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Owner=w,Icon=Icon,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=w.FontFamily,FontSize=14,Background=Brushes.White};
        var body=new StackPanel{Margin=new Thickness(24)};d.Content=body;
        body.Children.Add(Text(title,20,"#18334B",true));
        var instruction=Text(hint,14,"#506A7C");instruction.Margin=new Thickness(0,10,0,16);body.Children.Add(instruction);
        var panel=new DockPanel();body.Children.Add(panel);
        var entry=new TextBox{FontFamily=folder?w.FontFamily:new FontFamily("Consolas"),FontSize=14,MaxLength=512};
        if(folder){
            var pick=Button("浏览…",()=>{
                using(var browser=new Forms.FolderBrowserDialog{Description=hint,ShowNewFolderButton=true}){
                    if(Directory.Exists(entry.Text))browser.SelectedPath=entry.Text;
                    if(browser.ShowDialog()==Forms.DialogResult.OK)entry.Text=browser.SelectedPath;
                }
            });
            DockPanel.SetDock(pick,Dock.Right);panel.Children.Add(pick);
        }
        panel.Children.Add(entry);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
        var cancel=Button("取消",()=>d.DialogResult=false);cancel.IsCancel=true;
        var ok=Button(folder?"确定":"核对设备码",()=>{if(!string.IsNullOrWhiteSpace(entry.Text))d.DialogResult=true;},true);ok.IsDefault=true;
        actions.Children.Add(cancel);actions.Children.Add(ok);body.Children.Add(actions);
        d.ContentRendered+=(s,e)=>entry.Focus();
        return d.ShowDialog()==true?entry.Text.Trim().Trim('"'):null;
    }
    void PairWith(string id) {
        string clean=System.Text.RegularExpressions.Regex.Replace(id.ToUpperInvariant(),@"[\s\-]","");
        if(clean.Length!=56){Error("请完整复制另一台电脑的设备码。");return;}
        string display=string.Join("-",Enumerable.Range(0,8).Select(i=>clean.Substring(i*7,7)));
        if(Confirm("请在另一台电脑上逐段核对设备码，确认是你自己的电脑。\n\n"+display+"\n\n配对后，对方可以接收并修改本机已添加的 "+folderCount+" 个文件夹，删除也会同步。确认配对？"))
            Change(()=>engine.Pair(display));
    }
    void Share(string[] paths) {
        if(paths.Length==0)return;
        if(paths.Any(p=>!Directory.Exists(p))){Error("只能添加文件夹。请将文件放入文件夹后再拖入。");return;}
        var who=peer==null?"配对后会向对方发送邀请。":"将向设备 "+peer.Substring(0,7)+" 发送邀请。";
        if(Confirm("添加以下 "+paths.Length+" 个目录？"+who+"\n\n"+string.Join("\n",paths.Take(10))+(paths.Length>10?"\n…":"")+
            "\n\n接收后双方均可修改或删除其中的文件。请先备份重要原始数据。"))Change(()=>engine.Add(paths));
    }
    async void Change(Action op){
        if(busy||quitting)return;
        busy=true;Find<StackPanel>("Board").IsEnabled=false;Note("正在保存设置…");
        await gate.WaitAsync();
        try{await Task.Run(op);lastView=null;}catch(Exception ex){if(!quitting)Error(ex.Message);}
        finally{gate.Release();busy=false;Find<StackPanel>("Board").IsEnabled=ready;}
        Refresh();
    }
    class Row {
        public string Id,Name,Path,Status,Detail;
        public bool Paused,Issue;
    }
    class Snapshot {
        public string Peer;public bool Online;
        public List<Row> Rows=new List<Row>();
        public Dictionary<string,string> Offers;
        public string[] Requests;
    }
    Snapshot Read(){
        if(!ready)engine.Start();
        var c=engine.Config();
        var x=new Snapshot{Peer=engine.Peer(c)};
        x.Online=x.Peer!=null&&engine.Get("system/connections").Obj("connections").Obj(x.Peer).Yes("connected");
        x.Requests=x.Peer==null?engine.Get("cluster/pending/devices").Keys.Take(5).ToArray():new string[0];
        x.Offers=engine.Offers(x.Peer);
        foreach(var folder in c.Rows("folders")){
            var row=new Row{Id=folder.Str("id"),Name=folder.Str("label"),Path=folder.Str("path"),Paused=folder.Yes("paused")};
            x.Rows.Add(row);
            if(row.Paused){row.Status="已暂停";continue;}
            string param="folder="+Uri.EscapeDataString(row.Id);
            try{
                var m=engine.Get("db/status?"+param);
                string state=m.Str("state");
                if(m.Num("errors")>0||m.Num("pullErrors")>0||state=="error"||m.Str("error")!=""){
                    row.Issue=true;row.Status="需要检查";row.Detail=m.Str("error");
                    if(string.IsNullOrEmpty(row.Detail)){
                        var err=engine.Get("folder/errors?"+param).Rows("errors").FirstOrDefault();
                        row.Detail=err.Str("path")+" "+err.Str("error");
                    }
                }else if(state.Contains("scan"))row.Status="扫描中";
                else if(state.Contains("sync")||m.Num("needTotalItems")>0)row.Status="同步中 · 待收 "+m.Num("needTotalItems")+" 项";
                else if(x.Peer==null)row.Status="等待配对";
                else if(!x.Online)row.Status="等待连接";
                else {
                    var remote=engine.Get("db/completion?"+param+"&device="+x.Peer);
                    string rs=remote.Str("remoteState");
                    if(rs=="notSharing"||rs=="unknown"||rs=="disconnected"||rs=="")row.Status="等待对方接收";
                    else if(rs=="paused")row.Status="对方已暂停";
                    else if(rs!="valid")row.Status="等待对方就绪";
                    else if(remote.Num("needItems")+remote.Num("needDeletes")>0)row.Status="对方接收中";
                    else row.Status="已同步";
                }
            }catch(Exception ex){row.Status="状态待更新";row.Detail=ex.Message;row.Issue=true;}
        }
        return x;
    }
    async void Refresh(){
        if(quitting||busy||!gate.Wait(0))return;
        try{
            var x=await Task.Run((Func<Snapshot>)Read);
            if(quitting||busy)return;
            ready=true;Find<StackPanel>("Board").IsEnabled=true;
            Display(x);
            Note((engine.Lan?"局域网模式":"允许跨网络")+"    ·    "+DateTime.Now.ToString("HH:mm:ss")+" 更新    ·    关闭窗口后在托盘继续同步");
        }catch(Exception e){
            ready=false;Find<StackPanel>("Board").IsEnabled=false;
            Find<TextBlock>("Network").Text="正在重试";
            Note(e.Message,true);
        }finally{gate.Release();}
    }
    void Display(Snapshot x) {
        peer=x.Peer;folderCount=x.Rows.Count;
        var code=Find<TextBox>("Code");if(code.Text!=engine.Id)code.Text=engine.Id;
        Find<TextBlock>("Network").Text=peer==null?"尚未配对":x.Online?"●   已连接":"等待连接";
        Find<TextBlock>("Peer").Text=peer==null?"连接另一台电脑":"配对设备   ·   "+peer.Substring(0,7);
        Find<TextBlock>("Peer").ToolTip=peer;
        Find<TextBlock>("Tip").Text=peer==null?"在另一台电脑上输入本机设备码，然后回到这里核对请求。":
          x.Online?"已建立连接。收到文件夹邀请后，请指定本机保存位置。":"请在对方电脑确认配对，并保持两端运行。恢复连接后会自动补传。";
        var pair=Find<Button>("Pair");pair.Content=peer==null?"输入对方设备码":"解除配对";
        pair.Style=(Style)Application.Current.FindResource(peer==null?(object)"Primary":typeof(Button));
        var stamp=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(x);
        if(stamp==lastView)return;
        lastView=stamp;
        var requests=Find<StackPanel>("Requests");requests.Children.Clear();
        foreach(string id in x.Requests){
            requests.Children.Add(Line("收到设备请求",id,"核对并配对",()=>PairWith(id)));
        }
        var list=Find<StackPanel>("Folders");list.Children.Clear();
        Find<TextBlock>("Count").Text="共享文件夹   "+folderCount;
        Find<Border>("Empty").Visibility=folderCount+x.Offers.Count==0?Visibility.Visible:Visibility.Collapsed;
        foreach(var offer in x.Offers) {
            list.Children.Add(Line("待接收   ·   "+offer.Value,"选择本机空文件夹，文件将直接同步到这个位置。","选择保存位置",()=>{
                var p=Input("接收「"+offer.Value+"」","选择或新建一个空文件夹。接收后双向同步，删除也会同步。",true);
                if(p!=null)Change(()=>engine.Add(new[]{p},offer.Key,offer.Value));
            }));
        }
        foreach(var row in x.Rows)list.Children.Add(FolderCard(row));
        string key=string.Join(",",x.Requests.Concat(x.Offers.Keys));
        if(!w.IsVisible&&key.Length>0&&key!=notified)tray.ShowBalloonTip(5000,"羽·云桥","有新的配对请求或文件夹邀请，点击查看。",Forms.ToolTipIcon.Info);
        notified=key;
    }
    Border Line(string title,string hint,string action,Action run){
        var dock=new DockPanel();
        var button=Button(action,run,true);DockPanel.SetDock(button,Dock.Right);dock.Children.Add(button);
        var body=new StackPanel();body.Children.Add(Text(title,15,"#006D64",true));var sub=Text(hint,13,"#335A61");sub.Margin=new Thickness(0,5,0,0);body.Children.Add(sub);dock.Children.Add(body);
        return new Border{Child=dock,CornerRadius=new CornerRadius(9),Background=Color("#DCF4EF"),Padding=new Thickness(16,12,16,12),Margin=new Thickness(0,9,0,9)};
    }
    Border FolderCard(Row r){
        var dock=new DockPanel();
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(actions,Dock.Right);dock.Children.Add(actions);
        actions.Children.Add(Button("打开",()=>Open(r.Path)));
        actions.Children.Add(Button("旧版本",()=>{
            var dir=Path.Combine(r.Path,".stversions");
            if(Directory.Exists(dir))Open(dir);else MessageBox.Show(w,"本机暂无旧版本。对方修改或删除文件后，可在这里找到旧副本。","羽·云桥");
        }));
        actions.Children.Add(Button(r.Paused?"继续":"暂停",()=>Change(()=>engine.Pause(r.Id,!r.Paused))));
        actions.Children.Add(Button("移除",()=>{if(Confirm("停止同步「"+r.Name+"」？\n\n两端现有文件都保留。如需彻底停止共享，请在另一端也移除任务。"))Change(()=>engine.Remove(r.Id));}));
        var body=new StackPanel{Margin=new Thickness(0,0,8,0)};
        body.Children.Add(Text(r.Name,16,"#162F48",true));
        var path=Text(r.Path,13,"#516D7B");path.Margin=new Thickness(0,4,0,5);path.ToolTip=r.Path;body.Children.Add(path);
        var status=Text(r.Status+(r.Issue?"   "+r.Detail:""),13,r.Issue?"#A84C1B":r.Status=="已同步"?"#007C70":"#54677A");body.Children.Add(status);
        dock.Children.Add(body);
        var card=new Border{Child=dock,Margin=new Thickness(0,0,0,9),Padding=new Thickness(18,14,18,14)};
        card.SetResourceReference(FrameworkElement.StyleProperty,"Card");return card;
    }
    [STAThread] static void Main(string[] args){
        try{
            if(args.Contains("--uninstall")||args.Contains("--cleanup")){Maintenance.Remove(args.Contains("--cleanup"));return;}
            Init();
#if PREVIEW
            var c=new Client();c.quitting=true;
            var x=new Snapshot{Peer="MZRYGK4",Online=true,Requests=new string[0],Offers=new Dictionary<string,string>()};
            x.Rows.Add(new Row{Name="实验记录",Path=@"D:\Research\实验记录",Status="已同步"});
            x.Rows.Add(new Row{Name="论文与图表",Path=@"E:\论文与图表",Status="已同步"});
            c.Display(x);
            c.Find<TextBlock>("Machine").Text="研究工作站   ·   本机";
            c.w.Height=740;
            c.Find<StackPanel>("Board").IsEnabled=true;
            c.Find<TextBox>("Code").Text="ABCDEF2-GHIJKL3-MNOPQR4-STUVWX5-YZABCD6-EFGHIJ7-KLMNOP2-QRSTUV3";
            c.Note("允许跨网络    ·    12:00:00 更新    ·    关闭窗口后在托盘继续同步");
            Preview(c.w,args[0]);return;
#else
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,Instance,out bool created)){
                if(!created){wake.Set();return;}
                new Client().Run(args.Contains("--tray"),wake);
            }
#endif
         }catch(Exception ex){
#if PREVIEW
            File.WriteAllText("client-error.log",ex.ToString());Environment.Exit(1);
#else
            MessageBox.Show(ex.Message,"羽·云桥");
#endif
        }
    }
}
