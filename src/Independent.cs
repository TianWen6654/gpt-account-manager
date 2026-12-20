using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Desk {
internal partial class Usage {
    internal static void SignIn(Slot p,CancellationToken stop){
        Directory.CreateDirectory(p.Home);
        using(var client=new Usage(p)){
            client.Initialize();
            var existing=client.Request("account/read",new{refreshToken=false});
            if(Obj(existing,"account")!=null)throw new InvalidOperationException("该入口已有登录，请先刷新。");
            var request=client.Request("account/login/start",new{type="chatgpt"});
            string id=Str(request,"loginId");
            Uri url;
            if(id==""||!Uri.TryCreate(Str(request,"authUrl"),UriKind.Absolute,out url)||
                url.Scheme!="https"||url.Host!="auth.openai.com"||!url.IsDefaultPort||url.UserInfo!="")
                throw new InvalidOperationException("未收到预期的 OpenAI 官方登录地址。");
            try{
                stop.ThrowIfCancellationRequested();
                Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true});
                var watch=Stopwatch.StartNew();
                while(watch.Elapsed<TimeSpan.FromMinutes(5)){
                    var next=client.child.StandardOutput.ReadLineAsync();
                    while(!next.Wait(250)){
                        stop.ThrowIfCancellationRequested();
                        if(watch.Elapsed>=TimeSpan.FromMinutes(5))throw new TimeoutException();
                    }
                    if(next.Result==null)throw new IOException();
                    if(!next.Result.StartsWith("{"))continue;
                    var message=client.json.DeserializeObject(next.Result) as Map;
                    var data=Obj(message,"params");
                    if(Str(message,"method")!="account/login/completed"||Str(data,"loginId")!=id)continue;
                    if((Val(data,"success") as bool?)!=true)throw new InvalidOperationException("登录未完成，请确认浏览器中选择的账号和工作空间。");
                    return;
                }
                throw new TimeoutException();
            }catch{
                try{client.Send(new{id=++client.serial,method="account/login/cancel",@params=new{loginId=id}});}catch{}
                throw;
            }
        }
    }
    internal static void SignOut(Slot p){
        using(var client=new Usage(p)){
            client.Initialize();
            var current=Obj(client.Request("account/read",new{refreshToken=false}),"account");
            if(Str(current,"type")!="chatgpt"||p.Info==null||Str(current,"email")!=p.Info.Email)
                throw new InvalidOperationException("登录已变化，请刷新后重试。");
            client.Request("account/logout",null);
        }
    }
}
internal partial class PanelWindow {
    readonly CheckBox independent=new CheckBox{Content="独立模式",IsChecked=Codex.HasServer,
        IsEnabled=Codex.HasServer,FontSize=12,Foreground=Paint(Muted),Margin=new Thickness(0,0,16,0),
        ToolTip="使用随包提供的组件，直接在浏览器登录。取消勾选可连接已安装的 Codex 桌面端。",
        VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock modeText=LabelText("",12,Muted);
    readonly TextBlock introText=Para("",12);
    CancellationTokenSource login;
    void UpdateMode(){
        bool standalone=independent.IsChecked==true;
        modeText.Text=standalone?"独立模式    /    账号与工作空间":"Codex 桌面端    /    账号与工作空间";
        introText.Text=standalone?"在浏览器登录，点「切换额度」选择空间。「下一个账号」定位到下一张卡片。":"点「切换额度」选择个人或工作空间。点「下一个账号」打开其他登录。";
        independent.IsEnabled=Codex.HasServer&&!opening&&!refreshing&&!selecting;
        cancelLogin.Visibility=login==null?Visibility.Collapsed:Visibility.Visible;
    }
    Button cancelLogin;
    async Task AccountAction(Slot p,bool signOut){
        if(opening||selecting||refreshing||!ready)return;
        if(signOut&&MessageBox.Show(this,"确定退出「"+p.Name+"」的 Codex 登录吗？\n使用同一配置的其他客户端也可能需要重新登录。","退出登录",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        opening=true;
        if(!signOut)login=new CancellationTokenSource();
        list.IsEnabled=false;Render();
        status.Text=signOut?"正在退出登录…":"请在浏览器完成 OpenAI 登录，管理器会自动更新。";
        try{
            if(signOut)await Task.Run(()=>Usage.SignOut(p));
            else {
                var stop=login.Token;
                await Task.Run(()=>Usage.SignIn(p,stop));
                Store.Last=p.Id;Store.Save();
            }
            status.Text=signOut?"已请求退出，正在核对…":"已完成浏览器登录，正在查询额度…";
            await RefreshOne(p);
            if(p.Info!=null&&p.Info.Kind=="chatgpt"&&!signOut)status.Text="已登录「"+p.Name+"」。可在卡片中切换额度来源。";
            else if(p.Info!=null&&p.Info.Kind==""&&signOut)status.Text="已退出登录。";
            else status.Text="请按 F5 核对登录状态。";
        }catch(OperationCanceledException){status.Text="已取消登录。";}
        catch(TimeoutException){status.Text="操作超时，请按 F5 核对后重试。";}
        catch(InvalidOperationException ex){status.Text=ex.Message;}
        catch(Exception){status.Text="操作未完成，请检查网络和默认浏览器，按 F5 核对后重试。";}
        finally{
            if(login!=null){login.Dispose();login=null;}
            opening=false;list.IsEnabled=true;Render();
        }
    }
    void FocusAccount(Slot p){
        Store.Last=p.Id;
        try{Store.Save();}catch(Exception ex){Notify(ex);}
        archived=false;Render();
        var card=list.Children[Store.Slots.FindAll(x=>!x.Archived).IndexOf(p)] as FrameworkElement;
        list.UpdateLayout();card.BringIntoView();
        status.Text="正在查看「"+p.Name+"」的额度。独立模式仅定位账号卡片。";
    }
}
}
