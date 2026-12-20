using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Desk {
internal class Snapshot {
    public Spaces Spaces;
    public string Email, Plan, Workspace, Kind, Detail, LimitInfo, Note;
    public bool WrongWorkspace;
    public bool Stopped;
    public int MainCount;
    public DateTime ReadAt=DateTime.Now;
    public List<Quota> Limits=new List<Quota>();
    public string Identity {
        get{
            if(Kind=="")return "尚未登录 · 点击右侧按钮登录";
            if(Kind!="chatgpt")return "当前登录方式不提供 ChatGPT 订阅额度";
            string mail=Email??"";
            int at=mail.IndexOf('@');
            if(at>0)mail=mail.Substring(0,Math.Min(2,at))+"•••"+mail.Substring(at);
            return String.Join("  ·  ",new[]{mail,Plan,Workspace}.Where(s=>!String.IsNullOrEmpty(s)));
        }
    }
}
internal class Quota {public string Label, Reset; public int Left;}
internal partial class Usage : IDisposable {
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=4194304};
    Process child;
    Stopwatch elapsed=Stopwatch.StartNew();
    int serial=0;
    static object Val(Map d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
    static Map Obj(Map d,string k){return Val(d,k) as Map;}
    static string Str(Map d,string k){return Convert.ToString(Val(d,k))??"";}
    static string Reset(Map m){
        long epoch;
        if(!Int64.TryParse(Str(m,"resetsAt"),out epoch)||epoch<=0||epoch>253402300799)return "";
        return DateTimeOffset.FromUnixTimeSeconds(epoch).LocalDateTime.ToString("MM/dd HH:mm")+" 重置";
    }
    Usage(Slot profile){
        var si=new ProcessStartInfo(Codex.Cli,Codex.Independent?"--listen stdio://":"app-server --listen stdio://"){
            WorkingDirectory=Path.GetTempPath(),CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=new UTF8Encoding(false)};
        Codex.SetHome(si,profile);
        child=Process.Start(si);
        child.ErrorDataReceived+=delegate{};
        child.BeginErrorReadLine();
    }
    void Send(object payload){
        var bytes=Encoding.UTF8.GetBytes(json.Serialize(payload)+"\n");
        child.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
        child.StandardInput.BaseStream.Flush();
    }
    Map Request(string method,object data) {
        elapsed.Restart();
        int id=++serial;
        var message=new Map{{"id",id},{"method",method}};
        if(data!=null)message["params"]=data;
        Send(message);
        for(;;){
            int timeout=27000-(int)elapsed.ElapsedMilliseconds;
            if(timeout<=0)throw new TimeoutException();
            var t=child.StandardOutput.ReadLineAsync();
            if(!t.Wait(timeout))throw new TimeoutException();
            if(t.Result==null)throw new IOException();
            if(!t.Result.StartsWith("{"))continue;
            var response=json.DeserializeObject(t.Result) as Map;
            if(response==null||response.ContainsKey("method")||Str(response,"id")!=id.ToString())continue;
            if(Obj(response,"error")!=null)throw new InvalidOperationException(
                method=="accountSession/switch"?"桌面组件没有完成切换，请在官方窗口检查空间权限或重新验证。":"无法读取最新的账号或空间信息。");
            return Obj(response,"result")??new Map();
        }
    }
    static void Add(Snapshot s,Map m,string fallback,string prefix) {
        if(m==null||Val(m,"usedPercent")==null)return;
        int duration,used;
        if(!Int32.TryParse(Str(m,"usedPercent"),out used))return;
        Int32.TryParse(Str(m,"windowDurationMins"),out duration);
        string name=duration==10080?"每周":duration<=0?fallback:
            duration%1440==0?(duration/1440)+" 天":duration%60==0?(duration/60)+" 小时":duration+" 分钟";
        s.Limits.Add(new Quota{Label=prefix+name,Reset=Reset(m),Left=Math.Max(0,Math.Min(100,100-used))});
    }
    static void Describe(Snapshot s,Map r) {
        var buckets=Obj(r,"rateLimitsByLimitId");
        var main=Obj(buckets,"codex")??Obj(r,"rateLimits");
        if(main==null){s.Note="服务端暂未返回用量。";return;}
        string mainId=Str(main,"limitId");
        Add(s,Obj(main,"primary"),"主要额度","");
        Add(s,Obj(main,"secondary"),"次要额度","");
        s.MainCount=s.Limits.Count;
        s.Stopped=(Val(main,"spendControlReached") as bool?)==true || (Val(r,"ordinaryUsageAllowed") as bool?)==false;
        if(buckets!=null)foreach(var b in buckets){
            var other=b.Value as Map;
            if(other==null||other==main||b.Key==mainId||b.Key=="codex")continue;
            string label=Str(other,"limitName");
            label=(label==""?b.Key:label)+" · ";
            Add(s,Obj(other,"primary"),"主要",label);
            Add(s,Obj(other,"secondary"),"次要",label);
        }
        var c=Obj(main,"credits");
        bool team=(s.Spaces!=null&&s.Spaces.Current!=null&&s.Spaces.Current.Kind=="workspace")||
            s.Plan=="TEAM"||s.Plan=="BUSINESS"||s.Plan=="ENTERPRISE"||s.Plan=="EDU";
        var pieces=new List<string>();
        if(c!=null){
            string balance=Str(c,"balance");
            if(Val(c,"unlimited") as bool?==true)pieces.Add("点数不限量");
            else if(balance!="")pieces.Add("可见点数 "+balance);
            else if(Val(c,"hasCredits") as bool?==true)pieces.Add("有可用点数，未提供余额");
        }
        if(team)pieces.Add("工作空间总余额请以管理后台为准");
        s.Detail=String.Join("   ·   ",pieces);
        var cap=Obj(main,"individualLimit");
        if(cap!=null&&Str(cap,"limit")!=""){
            string unit=Str(cap,"unit")=="usd"?"美元":"点";
            string limit=Str(cap,"limit");
            s.LimitInfo=limit=="unlimited"?"个人消费上限未设限":
                "个人消费已用 "+Str(cap,"used")+" / "+limit+" "+unit+"   "+Reset(cap);
        }
        if(Val(main,"spendControlReached") as bool?==true)s.Note="已达到消费上限";
        else if(Val(r,"ordinaryUsageAllowed") as bool?==false)s.Note="服务端提示常规用量当前不可用";
        else if(s.Limits.Count==0)s.Note="服务端未提供百分比额度";
    }
    public static Snapshot Read(Slot p){
        if(!Directory.Exists(p.Home)){
            if(p.Default)return new Snapshot{Kind=""};
            throw new IOException();
        }
        if(!p.Default&&!File.Exists(Path.Combine(p.Home,"auth.json")))return new Snapshot{Kind=""};
        using(var client=new Usage(p)){
            client.Initialize();
            Map r=null;
            try{r=client.Request("account/read",new{refreshToken=false});}catch(InvalidOperationException){}
            var a=Obj(r,"account");
            var s=new Snapshot{Kind=Str(a,"type"),Email=Str(a,"email"),Plan=Str(a,"planType").ToUpperInvariant(),Workspace=Str(a,"workspaceName")};
            if(s.Kind=="chatgpt"||r==null){
                try{s.Spaces=client.ListSpaces();}catch(InvalidOperationException){}
                if(r==null){
                    if(s.Spaces==null||s.Spaces.Current==null)throw new IOException();
                    s.Kind="chatgpt";s.Email=s.Spaces.Email;
                }
            }
            if(s.Kind!="chatgpt")return s;
            var actual=Str(Obj(r,"workspaceRouting"),"chatgptAccountId");
            if(s.Spaces!=null){
                if(actual!=""&&actual!=s.Spaces.Selected){
                    s.Spaces=null;s.WrongWorkspace=true;s.Note="登录信息发生变化，请按 F5 重新查询。";return s;
                }
                actual=s.Spaces.Selected;
                if(s.Spaces.Current!=null)s.Workspace=s.Spaces.Current.Title;
            }
            if(p.Pin!=""&&actual!=""&&!String.Equals(p.Pin,actual,StringComparison.OrdinalIgnoreCase)){
                s.WrongWorkspace=true;s.Note="工作空间与绑定 ID 不符，请在桌面端重新选择。";return s;
            }
            try{
                var result=client.Request("account/rateLimits/read",new{excludeResetCreditDetails=true});
                var usageAccount=Str(result,"accountId");
                if(actual!=""&&usageAccount!=""&&!String.Equals(actual,usageAccount,StringComparison.OrdinalIgnoreCase)){
                    s.WrongWorkspace=true;s.Note="账号发生切换，请重新刷新。";return s;
                }
                if(s.Plan=="")s.Plan=Str(Obj(result,"rateLimits"),"planType").ToUpperInvariant();
                Describe(s,result);
            } catch(TimeoutException){s.Note="用量请求超时，请刷新。";}
              catch(Exception){s.Note="额度暂不可用，请在桌面端确认登录后刷新。";}
            s.ReadAt=DateTime.Now;
            return s;
        }
    }
    public void Dispose(){
        if(child==null)return;
        try{child.StandardInput.Close();if(!child.WaitForExit(1800))child.Kill();}catch{}
        child.Dispose();
    }
}
}
