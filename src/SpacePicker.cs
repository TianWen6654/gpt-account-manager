using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Desk {
internal partial class PanelWindow {
    bool selecting;
    FrameworkElement SpaceRow(Slot p){
        var s=p.Info.Spaces;
        var row=new DockPanel();
        var choose=ActionButton("切换额度",delegate{ChooseSpace(p);},true);
        choose.Height=32;
        choose.IsEnabled=ready&&!refreshing&&!opening&&!selecting&&p.Pin==""&&!p.Info.WrongWorkspace&&
            s!=null&&s.Current!=null&&s.Choices.Any(x=>x.Id!=s.Selected&&!x.Disabled&&!x.NeedsLogin);
        DockIn(row,choose,Dock.Right);
        string title=s!=null&&s.Current!=null?s.Current.Title:p.Info.Workspace;
        string help=p.Pin!=""?"已限定工作空间，请使用未限定的入口。":
            p.Info.WrongWorkspace?"请刷新并核对登录。":
            s==null||s.Current==null?"未能读取空间列表，请按 F5 重试。":
            s.Choices.Count<2?"仅返回一个空间，可按 F5 重试。":
            !s.Choices.Any(x=>x.Id!=s.Selected&&!x.Disabled&&!x.NeedsLogin)?"其他空间不可用或需要在桌面端验证。":"";
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        var name=LabelText("当前额度    "+(p.Info.WrongWorkspace||String.IsNullOrEmpty(title)?"待确认":title),13,Accent,true);
        name.ToolTip=name.Text;stack.Children.Add(name);
        if(help!="")stack.Children.Add(Para(help,12));
        row.Children.Add(stack);
        return new Border{Background=Paint("#EFF7F3"),CornerRadius=new CornerRadius(9),Padding=new Thickness(12,7,8,7),Margin=new Thickness(0,14,0,0),Child=row};
    }
    Space Pick(Slot p,Spaces spaces){
        var popup=new Window{Title="切换额度",Owner=this,Width=465,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            Background=Brushes.White,FontFamily=FontFamily,ShowInTaskbar=false};
        var root=new StackPanel{Margin=new Thickness(24)};
        popup.Content=root;
        root.Children.Add(LabelText("选择额度来源",20,Ink,true));
        var identity=LabelText(p.Name+"   ·   "+p.Info.Identity,12,Muted);
        identity.Margin=new Thickness(0,6,0,15);root.Children.Add(identity);
        var choices=new StackPanel();
        root.Children.Add(new ScrollViewer{Content=choices,MaxHeight=Math.Min(270,SystemParameters.WorkArea.Height*0.38),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        Space picked=null;
        var ok=ActionButton("确认切换",delegate{popup.DialogResult=true;},true);
        ok.IsDefault=true;ok.IsEnabled=false;
        foreach(var space in spaces.Choices.OrderBy(x=>x.Kind!="personal")){
            bool current=space.Id==spaces.Selected;
            string label=space.Title;
            if(spaces.Choices.Count(x=>x.Title==label)>1)label+="  ·  …"+space.Id.Substring(Math.Max(0,space.Id.Length-6));
            label+=current?"    （当前）":space.Disabled?"    （已停用）":space.NeedsLogin?"    （需在桌面端验证）":"";
            var option=new RadioButton{Content=Para(label,14),GroupName="quota",IsChecked=current,
                VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7,10,8,10),
                IsEnabled=current||(!space.Disabled&&!space.NeedsLogin),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            option.Checked+=delegate{picked=space;ok.IsEnabled=!current;};
            choices.Children.Add(new Border{Background=Paint(current?"#E7F6EF":Canvas),CornerRadius=new CornerRadius(8),
                Child=option,Margin=new Thickness(0,0,0,6),Padding=new Thickness(12,0,6,0)});
        }
        var note=Para("切换会改变这个登录所选的空间。请先等正在运行的任务完成，再切换并核对桌面端的空间。聊天记录和点数不会转移。",12);
        note.Margin=new Thickness(0,8,0,17);root.Children.Add(note);
        var actions=Row();actions.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=ActionButton("取消",delegate{popup.DialogResult=false;});cancel.IsCancel=true;
        actions.Children.Add(cancel);actions.Children.Add(ok);root.Children.Add(actions);
        return popup.ShowDialog()==true?picked:null;
    }
    async void ChooseSpace(Slot p){
        if(refreshing||opening||selecting||p.Info==null||p.Info.Spaces==null)return;
        var shown=p.Info.Spaces;
        selecting=true;
        try{
            var target=Pick(p,shown);
            if(target==null||target.Id==shown.Selected)return;
            list.IsEnabled=false;Render();status.Text="正在切换至「"+target.Title+"」并核对额度…";
            string failure="";
            try{await Task.Run(()=>Usage.Switch(p,shown,target.Id));}
            catch(TimeoutException){failure="切换请求超时。";}
            catch(System.IO.InvalidDataException ex){failure=ex.Message;}
            catch(InvalidOperationException ex){failure=ex.Message;}
            catch(Exception){failure="无法完成切换，请检查桌面端登录。";}
            p.Info=null;Render();
            await RefreshOne(p);
            var current=p.Info;
            if(current!=null&&!current.WrongWorkspace&&current.Spaces!=null&&current.Spaces.Matches(shown,target.Id)){
                status.Text="已核对「"+target.Title+"」。如果同时使用桌面端，请在发送任务前核对空间。";
            }else{
                status.Text=(failure==""?"尚未确认目标空间。":failure)+" 请核对桌面端后按 F5 刷新。";
            }
        }catch(Exception ex){Notify(ex);}
        finally{selecting=false;list.IsEnabled=true;Render();}
    }
}
}
