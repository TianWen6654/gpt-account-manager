using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Desk {
internal class Slot {
    public string Id, Name, Pin;
    public bool Archived;
    public bool Default {get{return Id=="main";}}
    public string Folder {get{return Path.Combine(Store.Root,Id);}}
    public string Home {get{return Default ? Store.MainHome : Path.Combine(Folder,"home");}}
    public string Browser {get{return Path.Combine(Folder,"desktop");}}
    public Snapshot Info;
    public bool Busy;
    public string Error;
}
internal static class Store {
    public static readonly string User = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static readonly string Root = Path.Combine(User,".gpt-account-desk");
    public static readonly string MainHome = Environment.GetEnvironmentVariable("CODEX_HOME",EnvironmentVariableTarget.User) ??
        Environment.GetEnvironmentVariable("CODEX_HOME",EnvironmentVariableTarget.Machine) ?? Path.Combine(User,".codex");
    static readonly string FileName = Path.Combine(Root,"profiles.xml");
    public static readonly List<Slot> Slots=new List<Slot>();
    public static string Last="";
    public static void Load() {
        Directory.CreateDirectory(Root);
        Slots.Add(new Slot{Id="main",Name="默认账号",Pin=""});
        if(!File.Exists(FileName))return;
        var data=XElement.Load(FileName);
        Last=(string)data.Attribute("last")??"";
        foreach(var x in data.Elements("profile")) {
            string id=(string)x.Attribute("id"), name=(string)x.Attribute("name");
            if(String.IsNullOrWhiteSpace(name))continue;
            if(id=="main"){Slots[0].Name=name;continue;}
            Guid key;
            if(!Guid.TryParseExact(id,"N",out key)||Slots.Any(p=>p.Id==id))continue;
            Slots.Add(new Slot{Id=id,Name=name,Pin=(string)x.Attribute("pin")??"",Archived=(bool?)x.Attribute("archived")??false});
        }
    }
    public static void Save() {
        var x=new XElement("profiles",new XAttribute("last",Last),Slots.Select(p=>new XElement("profile",
            new XAttribute("id",p.Id),new XAttribute("name",p.Name),new XAttribute("pin",p.Pin),
            new XAttribute("archived",p.Archived))));
        string tmp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        x.Save(tmp);
        if(File.Exists(FileName))File.Replace(tmp,FileName,null);
        else File.Move(tmp,FileName);
    }
    public static Slot Create(string name,string pin) {
        var p=new Slot{Id=Guid.NewGuid().ToString("N"),Name=name,Pin=pin};
        Directory.CreateDirectory(p.Home);
        Directory.CreateDirectory(p.Browser);
        string config="cli_auth_credentials_store = \"file\"\n";
        if(pin!="")config+="forced_chatgpt_workspace_id = \""+Guid.Parse(pin).ToString("D")+"\"\n";
        File.WriteAllText(Path.Combine(p.Home,"config.toml"),config,new UTF8Encoding(false));
        Slots.Add(p);
        try{Save();}catch{Slots.Remove(p);throw;}
        return p;
    }
}
internal static class Codex {
    const string Family="OpenAI.Codex_2p2nqsd0c76g0";
    public static string PackageRoot;
    static readonly string Server=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"runtime","codex-app-server.exe");
    public static bool Independent {get;private set;}
    public static bool HasServer {get{return File.Exists(Server);}}
    public static string Cli {get{return Independent?Server:Path.Combine(PackageRoot,"app","resources","codex.exe");}}
    const string ServerDigest="0B2FFF4F7251CD133B451C667FE49F8E60D3D3F5F5B0B7493F128FA4869F68A1";
    static DateTime verified;
    const string DiscoverScript="$p=Get-AppxPackage -Name OpenAI.Codex | Where-Object {$_.PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0'} | Select-Object -First 1; if(!$p){exit 2}; [Console]::OutputEncoding=[Text.Encoding]::UTF8; [Console]::Write($p.InstallLocation)";
    const string StartScript="$ErrorActionPreference='Stop'; Invoke-CommandInDesktopPackage -PackageFamilyName 'OpenAI.Codex_2p2nqsd0c76g0' -AppId App -Command $env:GAD_EXE -Args ('--desktop '+$env:GAD_ID) -PreventBreakaway";
    static string Shell(string script,string id) {
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -Command \""+script+"\"");
        start.CreateNoWindow=true;start.UseShellExecute=false;start.RedirectStandardOutput=true;
        start.StandardOutputEncoding=Encoding.UTF8;
        start.EnvironmentVariables["GAD_ID"]=id;
        start.EnvironmentVariables["GAD_EXE"]=Assembly.GetExecutingAssembly().Location;
        using(var ps=Process.Start(start)) {
            var read=ps.StandardOutput.ReadToEndAsync();
            if(!ps.WaitForExit(15000)){try{ps.Kill();}catch{}throw new Exception("桌面组件响应超时，请重试。");}
            if(ps.ExitCode!=0)throw new Exception(id==""?"未找到 Microsoft Store 版 Codex / ChatGPT。":"Windows 未能启动独立窗口。请检查应用是否正在更新。");
            return read.Wait(1300)?read.Result.Trim().TrimStart('\uFEFF'):"";
        }
    }
    public static void Locate(bool standalone) {
        if(standalone){
            if(!HasServer)throw new IOException("独立组件缺失，请完整解压下载包后重试。");
            var modified=File.GetLastWriteTimeUtc(Server);
            if(verified==default(DateTime)||modified!=verified){
                using(var file=File.OpenRead(Server))
                using(var sha=System.Security.Cryptography.SHA256.Create()){
                    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=ServerDigest)
                        throw new IOException("独立组件校验失败，请从发布页重新下载完整压缩包。");
                }
                verified=modified;
            }
            Independent=true;return;
        }
        string root=Shell(DiscoverScript,"");
        if(!Path.IsPathRooted(root)||!File.Exists(Path.Combine(root,"app","resources","codex.exe")))
            throw new Exception("未找到桌面端附带的 Codex 组件。请更新桌面应用。");
        PackageRoot=root;Independent=false;
    }
    public static void SetHome(ProcessStartInfo s,Slot p) {
        s.UseShellExecute=false;
        s.EnvironmentVariables["CODEX_HOME"]=p.Home;
        if(!p.Default) {
            s.EnvironmentVariables["CODEX_SQLITE_HOME"]=p.Home;
            s.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=p.Browser;
            foreach(string k in new[]{"CODEX_THREAD_ID","CODEX_SESSION_ID","CODEX_APP_TOOLS_PIPE_PATH","CODEX_GATEWAY_TOKEN","CODEX_INTERNAL_ORIGINATOR_OVERRIDE","CODEX_ACCESS_TOKEN","CODEX_API_KEY","OPENAI_API_KEY","CODEX_APP_RUNTIME_CLI_PATH","CODEX_MCP_PARENT_BINDING","CODEX_MCP_PARENT_PID","CODEX_CI"})
                s.EnvironmentVariables.Remove(k);
        }
    }
    public static void Open(Slot p){
        if(p.Default){
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                @"shell:AppsFolder\"+Family+"!App"){UseShellExecute=true});
            return;
        }
        if(!Directory.Exists(p.Home)||!Directory.Exists(p.Browser))
            throw new Exception("账号目录不完整。请检查目录是否被移动。");
        Shell(StartScript,p.Id);
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetCurrentPackagePath(ref int length,StringBuilder value);
    public static void LaunchPackaged(string id) {
        Guid key;
        if(!Guid.TryParseExact(id,"N",out key))throw new Exception("无效的账号标识。");
        var p=new Slot{Id=key.ToString("N")};
        if(!Directory.Exists(p.Home)||!Directory.Exists(p.Browser))throw new Exception("找不到账号目录。");
        var root=new StringBuilder(32768);
        int size=root.Capacity;
        if(GetCurrentPackagePath(ref size,root)!=0)throw new Exception("未获得 Codex 的应用包环境。请从账号管理器重新打开。");
        string app=Path.Combine(root.ToString(),"app","ChatGPT.exe");
        if(!File.Exists(app))app=Path.Combine(root.ToString(),"app","Codex.exe");
        var si=new ProcessStartInfo(app,"--user-data-dir=\""+p.Browser+"\""){WorkingDirectory=Store.User};
        SetHome(si,p);
        si.EnvironmentVariables.Remove("GAD_ID");
        si.EnvironmentVariables.Remove("GAD_EXE");
        Process.Start(si);
    }
}
}
