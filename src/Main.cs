using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

[assembly:AssemblyTitle("gpt账号管理")]
[assembly:AssemblyProduct("gpt账号管理")]
[assembly:AssemblyVersion("1.2.0.0")]

namespace Desk {
internal partial class PanelWindow : Window {
    const string Ink="#162D27",Muted="#586F67",Accent="#08745E",Canvas="#F3F6F4",Line="#DCE6DF";
    readonly StackPanel list=new StackPanel();
    readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    readonly TextBlock status=LabelText("",12,Muted);
    readonly TextBlock heading=LabelText("",14,Ink,true);
    readonly SemaphoreSlim gate=new SemaphoreSlim(2);
    readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};
    Button next,refresh,archive,add;
    bool archived,refreshing,opening,ready;
    DateTime openedAt=DateTime.MinValue;
    static Brush Paint(string s){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(s);b.Freeze();return b;}
    static TextBlock LabelText(string s,double size=14,string color=Ink,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static Button ActionButton(string text,Action onClick,bool primary=false){
        var b=new Button{Content=text,Margin=new Thickness(6,0,0,0)};
        if(primary){b.Background=Paint(Accent);b.Foreground=Brushes.White;}
        b.Click+=delegate{onClick();};return b;
    }
    static void DockIn(DockPanel parent,UIElement child,Dock side=Dock.Left){
        DockPanel.SetDock(child,side);parent.Children.Add(child);
    }
    static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
    static TextBlock Para(string text,double size=13){
        var t=LabelText(text,size,Muted);t.TextTrimming=TextTrimming.None;t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+8;return t;
    }
    static Border Pill(string text,string bg,string fg) {
        return new Border{CornerRadius=new CornerRadius(6),Background=Paint(bg),Padding=new Thickness(8,3,8,3),Child=LabelText(text,11,fg,true),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0)};
    }
    static void Notify(Exception ex) {
        MessageBox.Show(ex.Message,"gpt账号管理",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    public PanelWindow() {
        Title="gpt账号管理";Width=800;Height=Math.Min(690,SystemParameters.WorkArea.Height-20);
        MinWidth=660;MinHeight=430;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Microsoft YaHei UI");Background=Paint(Canvas);
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        var root=new DockPanel();Content=root;
        var top=new DockPanel{Margin=new Thickness(26,23,26,19)};
        DockIn(root,top,Dock.Top);
        var logo=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 2,11 L 13,5 L 24,11 L 13,17 Z M 2,16 L 13,22 L 24,16"),Stroke=Brushes.White,StrokeThickness=2.2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-3,0,0)};
        DockIn(top,new Border{Child=logo,Background=Paint(Accent),Width=46,Height=46,CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,14,0)});
        var commands=Row();DockIn(top,commands,Dock.Right);
        refresh=ActionButton("刷新额度",async delegate {await RefreshAll();});
        refresh.ToolTip="只查询用量，不发起模型对话  ·  F5";
        add=ActionButton("＋ 添加账号",delegate{Edit(null);},true);
        commands.Children.Add(refresh);commands.Children.Add(add);
        var names=new StackPanel();names.Children.Add(LabelText(Title,22,Ink,true));names.Children.Add(modeText);top.Children.Add(names);
        var foot=new DockPanel{Margin=new Thickness(25,13,25,16)};DockIn(root,foot,Dock.Bottom);
        var tips=ActionButton("使用说明",Help);tips.Height=30;DockIn(foot,tips,Dock.Right);
        cancelLogin=ActionButton("取消登录",delegate{if(login!=null)login.Cancel();});cancelLogin.Height=30;DockIn(foot,cancelLogin,Dock.Right);
        status.TextWrapping=TextWrapping.Wrap;status.TextTrimming=TextTrimming.None;foot.Children.Add(status);
        var banner=new DockPanel();
        next=ActionButton("下一个账号  →",Next);
        next.Background=Paint("#ACF4CE");next.Foreground=Paint("#123D30");next.Height=40;next.ToolTip="按列表顺序打开下一个已登录账号  ·  Ctrl + →";
        DockIn(banner,next,Dock.Right);
        var intro=new StackPanel();
        intro.Children.Add(LabelText("账号与额度切换",17,"#FFFFFF",true));
        var sub=introText;
        sub.Foreground=Paint("#CCDFD7");sub.Margin=new Thickness(0,5,14,0);intro.Children.Add(sub);
        banner.Children.Add(intro);
        DockIn(root,new Border{Background=Paint("#153D33"),Child=banner,CornerRadius=new CornerRadius(15),Padding=new Thickness(21,16,21,16),Margin=new Thickness(25,0,25,0)},Dock.Top);
        var line=new DockPanel{Margin=new Thickness(27,12,25,10)};
        archive=ActionButton("已收起",delegate{archived=!archived;Render();scroll.ScrollToTop();});
        archive.Height=30;archive.FontSize=12;archive.Background=Brushes.Transparent;
        DockIn(line,archive,Dock.Right);
        alerts=new CheckBox{Content="10% / 5% / 耗尽提醒",IsChecked=true,FontSize=12,VerticalAlignment=VerticalAlignment.Center,Foreground=Paint(Muted),Margin=new Thickness(0,0,10,0),ToolTip="每 5 分钟检查常规额度，剩余 10%、5% 和耗尽时分别通知。关闭管理器后停止。"};
        alerts.Unchecked+=delegate{reported.Clear();if(indicator!=null)indicator.Visible=false;};
        alerts.Checked+=delegate{if(indicator!=null)indicator.Visible=true;};
        DockIn(line,alerts,Dock.Right);
        DockIn(line,independent,Dock.Right);
        independent.Click+=async delegate{await RefreshAll();};
        Closing+=delegate{if(login!=null)login.Cancel();};
        Closed+=delegate{clock.Stop();if(indicator!=null)indicator.Dispose();};
        line.Children.Add(heading);DockIn(root,line,Dock.Top);
        list.Margin=new Thickness(25,0,25,0);scroll.Content=list;root.Children.Add(scroll);
        Loaded+=async delegate{await RefreshAll();clock.Start();};
        clock.Tick+=async delegate{if(WindowState!=WindowState.Minimized||alerts.IsChecked==true)await RefreshAll();};
        Activated+=async delegate{if(ready&&!refreshing&&!opening&&DateTime.Now-openedAt>TimeSpan.FromSeconds(10)&&Store.Slots.Any(p=>!p.Archived&&p.Info!=null&&p.Info.Kind==""&&File.Exists(Path.Combine(p.Home,"auth.json"))))await RefreshAll();};
        PreviewKeyDown+=async delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.F5){e.Handled=true;await RefreshAll();}
            if(e.Key==Key.Right&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(next.IsEnabled)Next();}
        };
        Render();
    }
    void Help(){
        MessageBox.Show(this,"1. 默认入口沿用本机的 Codex 登录。独立模式通过浏览器登录，每个新增入口单独保存登录。取消勾选可连接已安装的桌面端。\n\n2. 点“切换额度”，选择个人额度或有权限的工作空间并确认。任务运行中请暂缓切换。先核对卡片和桌面端个人资料中的工作空间，再发送任务。\n\n3. F5 刷新，Ctrl + → 在独立模式下查看下一张账号卡片，在桌面模式下打开对应窗口。不迁移会话、不自动购买或调整点数。工作空间的超额计费取决于该空间设置。\n\n4. 额度由本机 Codex 组件读取。日期是本地时间。若接口没有返回数据，会显示不可用。管理器每 5 分钟刷新。勾选提醒后，最小化也会检查。剩余 10%、5% 和耗尽时分别通知。跨过多档时只通知最低一档。关闭程序后停止。\n\n5. 收起后停止查询并退出轮换，随时可恢复。独立模式点“退出”可注销该入口。新增账号的本地数据位于 "+Store.Root+"，请勿分享此目录。","使用说明",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    Slot[] Eligible(){
        return Store.Slots.Where(p=>!p.Archived&&p.Info!=null&&p.Info.Kind=="chatgpt"&&!p.Info.WrongWorkspace).ToArray();
    }
    Slot Upcoming(){
        var a=Eligible();if(a.Length<2)return null;
        return a[(Array.FindIndex(a,p=>p.Id==(String.IsNullOrEmpty(Store.Last)?"main":Store.Last))+1)%a.Length];
    }
    void Next(){var p=Upcoming();if(p!=null)OpenSlot(p);}
    async void OpenSlot(Slot p) {
        if(opening||selecting||!ready)return;
        if(Codex.Independent){
            if(p.Info!=null&&p.Info.Kind=="")await AccountAction(p,false);
            else FocusAccount(p);
            return;
        }
        opening=true;Render();status.Text="正在打开 "+p.Name+" …";
        try {
            await Task.Run(()=>Codex.Open(p));
            openedAt=DateTime.Now;Store.Last=p.Id;Store.Save();
            status.Text="已请求打开「"+p.Name+"」。登录或切换工作空间后，按 F5 更新额度。";
        }catch(Exception ex){status.Text="启动未完成";Notify(ex);}
        finally{opening=false;Render();}
    }
    async Task RefreshAll(){
        if(refreshing||selecting||opening)return;
        bool standalone=independent.IsChecked==true;ready=false;refreshing=true;status.Text="正在向本机 Codex 查询账号和额度…";Render();
        try{
            await Task.Run(()=>Codex.Locate(standalone));
            ready=true;
            var jobs=Store.Slots.Where(p=>!p.Archived).ToArray().Select(RefreshOne).ToArray();
            await Task.WhenAll(jobs);
            if(!opening)status.Text=DateTime.Now.ToString("HH:mm:ss")+"  已完成查询    ·    自动刷新间隔 5 分钟    ·    重置时间为本地时间";
        }catch(Exception ex){status.Text="刷新失败 · "+ex.Message;}
        finally{refreshing=false;Render();}
    }
    async Task RefreshOne(Slot p){
        if(p.Busy)return;
        p.Busy=true;await gate.WaitAsync();
        try{
            p.Info=await Task.Run(()=>Usage.Read(p));p.Error=null;if(!p.Archived)CheckNotice(p);
        }catch(TimeoutException){p.Error="连接超时，请稍后刷新。";p.Info=null;}
         catch(Exception){p.Error="未能读取该账号，请检查网络并按 F5 重试。";p.Info=null;}
        finally{gate.Release();p.Busy=false;Render();}
    }

    readonly System.Collections.Generic.Dictionary<string,int> reported=new System.Collections.Generic.Dictionary<string,int>();
    System.Windows.Forms.NotifyIcon indicator;
    CheckBox alerts;
    internal static int NoticeLevel(int min,bool stopped){
        return stopped||min==0?3:min<=5?2:min<=10?1:0;
    }
    void CheckNotice(Slot p){
        var info=p.Info;
        if(info==null||info.Kind!="chatgpt"||info.WrongWorkspace||alerts.IsChecked!=true)return;
        int min=info.Limits.Take(info.MainCount).Select(q=>q.Left).DefaultIfEmpty(101).Min();
        int level=NoticeLevel(min,info.Stopped);
        string key=p.Id+"|"+(info.Spaces!=null?info.Spaces.Selected:info.Workspace); int last; reported.TryGetValue(key,out last);
        if(min==101&&!info.Stopped)return;
        reported[key]=level;
        if(level==0||last>=level)return;
        try{
            if(indicator==null){
                indicator=new System.Windows.Forms.NotifyIcon{
                    Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                    Text="gpt账号管理 · 额度提醒",Visible=true};
                indicator.DoubleClick+=delegate{WindowState=WindowState.Normal;Show();Activate();};
                indicator.BalloonTipClicked+=delegate{WindowState=WindowState.Normal;Show();Activate();};
            }
            string tier=level==3?"用量受限":level==2?"5% 提醒":"10% 提醒";
            var lowest=info.Limits.Take(info.MainCount).FirstOrDefault(q=>q.Left==min);
            string msg=info.Stopped?"服务端已报告用量或消费限制。":lowest.Label+"额度剩余 "+min+"%。"+lowest.Reset;
            if(info.Spaces!=null&&info.Spaces.Current!=null)msg=info.Spaces.Current.Title+" · "+msg;indicator.ShowBalloonTip(9000,"gpt账号管理 · "+tier+" · "+p.Name,msg,level>=2?System.Windows.Forms.ToolTipIcon.Warning:System.Windows.Forms.ToolTipIcon.Info);
        }catch{status.Text="请在窗口内查看额度，系统通知暂不可用。";}
    }
    void Render(){UpdateMode();
        var visible=Store.Slots.Where(p=>p.Archived==archived).ToList();
        if(archived&&visible.Count==0){archived=false;visible=Store.Slots.Where(p=>!p.Archived).ToList();}
        heading.Text=(archived?"已收起":"账号列表")+"   "+visible.Count;
        int hidden=Store.Slots.Count(p=>p.Archived);
        archive.Content=archived?"返回账号列表":"已收起  "+hidden;
        archive.Visibility=hidden>0?Visibility.Visible:Visibility.Collapsed;
        var upcoming=Upcoming();
        next.IsEnabled=ready&&upcoming!=null&&!opening&&!selecting;
        next.ToolTip=upcoming==null?"登录两个账号后即可轮换":"下一个："+upcoming.Name+"   ·   Ctrl + →";
        archive.IsEnabled=!selecting&&!opening;refresh.IsEnabled=!refreshing&&!selecting&&!opening;refresh.Content=refreshing?"读取中…":"刷新额度";add.IsEnabled=ready&&!refreshing&&!opening&&!selecting;
        list.Children.Clear();
        foreach(var p in visible)list.Children.Add(Card(p));
        if(!archived&&visible.Count==1){
            var more=ActionButton("＋  添加另一个登录",delegate{Edit(null);});
            more.IsEnabled=add.IsEnabled;more.Background=Brushes.Transparent;more.Height=54;more.BorderBrush=Paint("#BCCFC5");
            more.Margin=new Thickness(0,2,0,10);more.Foreground=Paint(Accent);
            list.Children.Add(more);
        }
    }
    Border Card(Slot p) {
        var body=new StackPanel();
        bool active=p.Id==Store.Last;
        var card=new Border{Background=Brushes.White,BorderBrush=Paint(active?"#69AE98":Line),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(14),Child=body,Padding=new Thickness(19,15,19,14),Margin=new Thickness(0,0,0,12)};
        var head=new DockPanel();body.Children.Add(head);
        int index=Store.Slots.IndexOf(p);
        string[] bg={"#D9F3E8","#E5E9FE","#FDEACF","#F1E4F7"};
        string[] fg={"#06634F","#4252A0","#89531D","#784C90"};
        var number=LabelText((index+1).ToString("00"),15,fg[index%4],true);number.HorizontalAlignment=HorizontalAlignment.Center;
        DockIn(head,new Border{Background=Paint(bg[index%4]),Child=number,CornerRadius=new CornerRadius(12),Width=44,Height=44,Margin=new Thickness(0,0,13,0)});
        var tools=Row();DockIn(head,tools,Dock.Right);
        var info=p.Info;
        var rename=ActionButton("改名",delegate{Edit(p);});
        rename.FontSize=12;rename.Padding=new Thickness(9,0,9,0);rename.Background=Brushes.Transparent;
        tools.Children.Add(rename);
        if(!p.Default){
            var toggle=ActionButton(p.Archived?"恢复":"收起",async delegate{
                p.Archived=!p.Archived;
                try{Store.Save();}catch(Exception ex){p.Archived=!p.Archived;Notify(ex);return;}
                foreach(var key in reported.Keys.Where(k=>k.StartsWith(p.Id+"|")).ToArray())reported.Remove(key);archived=false;Render();if(!p.Archived)await RefreshAll();
            });
            toggle.Padding=new Thickness(9,0,9,0);toggle.FontSize=12;
            toggle.ToolTip="保留本机登录和文件，可从已收起列表恢复";
            tools.Children.Add(toggle);
        }
        if(!p.Archived){
            bool logged=info!=null&&info.Kind=="chatgpt";
            var open=Codex.Independent&&logged
                ?ActionButton("退出",async delegate{await AccountAction(p,true);})
                :ActionButton(Codex.Independent?"浏览器登录":info!=null&&info.Kind==""?"打开登录":"打开窗口",delegate{OpenSlot(p);},true);
            open.IsEnabled=ready&&!opening&&!refreshing&&(!Codex.Independent||logged||(info!=null&&info.Kind==""));tools.Children.Add(open);
        }
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=new DockPanel();
        if(active)DockIn(title,Pill(Codex.Independent?"已选中":"上次打开","#E1F3EA",Accent),Dock.Right);
        if(p.Pin!="")DockIn(title,Pill("指定空间","#E9EDFC","#455996"),Dock.Right);
        var name=LabelText(p.Name,16,Ink,true);name.ToolTip=p.Name;title.Children.Add(name);
        text.Children.Add(title);
        string desc=p.Archived?"已暂停查询，登录资料保留在本机":info!=null?info.Identity:
            p.Error??(p.Busy||refreshing?"正在读取…":"等待刷新");
        var subtitle=LabelText(desc,12,Muted);subtitle.Margin=new Thickness(0,4,0,0);subtitle.ToolTip=desc;text.Children.Add(subtitle);
        head.Children.Add(text);
        if(p.Archived||info==null||info.Kind!="chatgpt")return card;
        body.Children.Add(SpaceRow(p));
        var units=new System.Windows.Controls.Primitives.UniformGrid{Columns=info.Limits.Count==1?1:2,Margin=new Thickness(-9,0,-9,0)};
        foreach(var q in info.Limits) {
            var metric=new StackPanel{Margin=new Thickness(10,16,10,0)};
            string color=q.Left<=5?"#B22829":q.Left<=10?"#BC491B":q.Left<=25?"#996001":Accent;
            var caption=new DockPanel();
            DockIn(caption,LabelText("剩余 "+q.Left+"%",14,color,true),Dock.Right);
            var titleText=LabelText(q.Label,13,Ink,true);titleText.ToolTip=q.Label;caption.Children.Add(titleText);
            metric.Children.Add(caption);
            var bar=new Grid{Height=7,Margin=new Thickness(0,8,0,6)};
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(q.Left,GridUnitType.Star)});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-q.Left,GridUnitType.Star)});
            var track=new Border{Background=Paint("#E8EEEB"),CornerRadius=new CornerRadius(4)};
            Grid.SetColumnSpan(track,2);bar.Children.Add(track);
            bar.Children.Add(new Border{Background=Paint(color),CornerRadius=new CornerRadius(4)});
            metric.Children.Add(bar);metric.Children.Add(LabelText(q.Reset,12,Muted));units.Children.Add(metric);
        }
        body.Children.Add(units);
        if(!String.IsNullOrEmpty(info.Note))body.Children.Add(new TextBlock{Text=info.Note,Foreground=Paint("#9B4825"),TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,10,0,0)});
        if(!String.IsNullOrEmpty(info.LimitInfo)){var cap=Para(info.LimitInfo,12);cap.Margin=new Thickness(0,8,0,0);body.Children.Add(cap);}
        var bottom=new DockPanel{Margin=new Thickness(0,11,0,0)};
        DockIn(bottom,LabelText(info.ReadAt.ToString("HH:mm")+" 更新",11,Muted),Dock.Right);
        bottom.Children.Add(Para(info.Detail??"",12));body.Children.Add(bottom);
        return card;
    }
    void Edit(Slot existing){
        bool create=existing==null;
        var dlg=new Window{Title=create?"添加账号或工作空间":"修改账号名称",Owner=this,Width=470,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=Brushes.White,
            FontFamily=FontFamily,ShowInTaskbar=false};
        var content=new StackPanel{Margin=new Thickness(26)};
        dlg.Content=content;
        content.Children.Add(LabelText(dlg.Title,20,Ink,true));
        var note=Para(create?"使用一个便于识别的本地名称。添加后，在官方登录页选择账号和空间。":"只修改列表名称，登录账号与工作空间不变。");
        note.Margin=new Thickness(0,9,0,17);content.Children.Add(note);
        content.Children.Add(LabelText("账号备注",13,Ink,true));
        var nick=new TextBox{Text=create?"账号 "+(Store.Slots.Count+1).ToString("00"):existing.Name,MaxLength=32,Margin=new Thickness(0,6,0,12)};
        content.Children.Add(nick);
        var pin=new TextBox{MaxLength=36,Margin=new Thickness(0,6,0,5)};
        if(create){
            content.Children.Add(LabelText("限定工作空间 ID（可选）",13,Ink,true));
            content.Children.Add(pin);content.Children.Add(Para("通常留空即可。只有明确知道工作空间 UUID 时才填写，填入后此入口会限制登录的空间。",12));
        }
        var error=Para("",12);error.Foreground=Paint("#B6402E");error.Margin=new Thickness(0,6,0,5);content.Children.Add(error);
        var buttons=Row();buttons.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=ActionButton("取消",delegate{dlg.DialogResult=false;});cancel.IsCancel=true;buttons.Children.Add(cancel);
        var save=ActionButton(create?"添加并登录":"保存",delegate{
            Guid id;
            if(String.IsNullOrWhiteSpace(nick.Text)||Store.Slots.Any(x=>x!=existing&&String.Equals(x.Name,nick.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
                error.Text="请填写一个未使用的账号备注。";return;
            }
            if(pin.Text.Trim()!=""&&(!Guid.TryParseExact(pin.Text.Trim(),"D",out id)||id==Guid.Empty)){
                error.Text="工作空间 ID 需要是完整 UUID，也可以留空。";return;
            }
            dlg.DialogResult=true;
        },true);
        save.IsDefault=true;buttons.Children.Add(save);content.Children.Add(buttons);
        dlg.Loaded+=delegate{nick.Focus();nick.SelectAll();};
        if(dlg.ShowDialog()!=true)return;
        try{
            if(create){
                var p=Store.Create(nick.Text.Trim(),pin.Text.Trim());
                p.Info=new Snapshot{Kind=""};archived=false;Render();scroll.ScrollToBottom();OpenSlot(p);
            } else {
                string old=existing.Name;existing.Name=nick.Text.Trim();
                try{Store.Save();}catch{existing.Name=old;throw;}
                Render();
            }
        }catch(Exception ex){Notify(ex);}
    }
    [STAThread]
    public static void Main(string[] args) {
        try {
            if(args.Length==2&&args[0]=="--desktop"){Codex.LaunchPackaged(args[1]);return;}
            bool first;
            using(var singleton=new Mutex(true,@"Local\GptAccountDesk_3813b8f7",out first)){
                if(!first){Native.BringForward();return;}
                Store.Load();
                var app=new Application();
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Style.xaml"))
                    app.Resources=(ResourceDictionary)XamlReader.Load(stream);
                app.Run(new PanelWindow());
                singleton.ReleaseMutex();
            }
        }catch(Exception ex){Notify(ex);}
    }
}
internal static class Native{
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int state);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    public static void BringForward(){
        var current=Process.GetCurrentProcess();
        foreach(var p in Process.GetProcessesByName(current.ProcessName)){
            if(p.Id==current.Id||p.MainWindowHandle==IntPtr.Zero||p.SessionId!=current.SessionId)continue;
            if(IsIconic(p.MainWindowHandle))ShowWindowAsync(p.MainWindowHandle,9);
            SetForegroundWindow(p.MainWindowHandle);break;
        }
    }
}
}
