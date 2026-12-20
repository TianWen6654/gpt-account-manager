using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Desk {
internal sealed class Space {
    public string Id,Kind,Name;
    public bool Disabled,NeedsLogin;
    public string Title {
        get {
            if(Kind=="personal")return "个人额度";
            var title=Kind=="workspace"?"工作空间":"空间";
            if(!String.IsNullOrWhiteSpace(Name))return title+" · "+Name;
            return title+" · …"+Id.Substring(Math.Max(0,Id.Length-6));
        }
    }
}
internal sealed class Spaces {
    public string Session,Selected,Email;
    public List<Space> Choices=new List<Space>();
    public Space Current {get{return Choices.FirstOrDefault(w=>w.Id==Selected);}}
    public bool Matches(Spaces previous,string id){
        return previous!=null&&Session==previous.Session&&Selected==id&&Current!=null;
    }
}
internal partial class Usage {
    void Initialize(){
        Request("initialize",new{clientInfo=new{name="gpt_account_desk",title="gpt账号管理",version="1.2.0"},capabilities=new{experimentalApi=true}});
        Send(new {method="initialized"});
    }
    static IEnumerable<Map> Entries(Map data,string key){
        return (Val(data,key) as object[]??new object[0]).OfType<Map>();
    }
    internal static Spaces ParseSpaces(Map response){
        var id=Str(response,"activeSessionId");
        var active=Entries(response,"sessions").Where(x=>(Val(x,"isActive") as bool?)==true).ToArray();
        if(active.Length!=1)return null;
        var login=active[0];
        var spaces=new Spaces{Session=Str(login,"sessionId"),Selected=Str(login,"selectedWorkspaceAccountId"),Email=Str(login,"email")};
        if(spaces.Session==""||spaces.Selected==""||(id!=""&&spaces.Session!=id))return null;
        foreach(var item in Entries(login,"workspaces")){
            string key=Str(item,"accountId");
            if(key==""||spaces.Choices.Any(w=>w.Id==key))continue;
            spaces.Choices.Add(new Space{Id=key,Kind=Str(item,"kind"),Name=Str(item,"name"),
                Disabled=(Val(item,"isDeactivated") as bool?)==true,NeedsLogin=(Val(item,"canAccessWithSession") as bool?)==false});
        }
        return spaces;
    }
    Spaces ListSpaces(){
        return ParseSpaces(Request("accountSession/list",new{refreshWorkspaceMetadata=true}));
    }
    internal static void Switch(Slot p,Spaces shown,string target){
        if(shown==null||target==shown.Selected||!String.IsNullOrEmpty(p.Pin)||p.Archived)
            throw new InvalidOperationException("此入口不能切换到所选空间。");
        using(var client=new Usage(p)){
            client.Initialize();
            var current=client.ListSpaces();
            if(current==null||!current.Matches(shown,shown.Selected))
                throw new InvalidOperationException("当前登录或空间已变化，请重新选择。");
            var option=current.Choices.FirstOrDefault(x=>x.Id==target);
            if(option==null||option.Disabled||option.NeedsLogin)
                throw new InvalidOperationException("该空间不可用或需要重新验证，请先在官方桌面端完成验证。");
            var result=client.Request("accountSession/switch",new{sessionId=current.Session,accountId=target,allowBrowserLogin=false});
            var after=ParseSpaces(result);
            if(after==null||!after.Matches(current,target))
                throw new InvalidDataException("未确认切换结果，请在官方桌面端检查空间和登录状态。");
        }
    }
}
}
