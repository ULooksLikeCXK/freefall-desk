using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Globalization;

public class Prefs {
    public int Vendor, Timeout=60;
    public string Model="", Url="", Key="";
    public bool Dark, Remember;
    public string Notes="";
    public Dictionary<string,string> AppNotes=new Dictionary<string,string>();
    public const int NoteLineMax=200, NoteLinesMax=5, NoteAppsMax=10;
    public static readonly string[] Names={"本地快捷指令（免密钥）","OpenRouter","OpenAI","Anthropic","Google Gemini","Ollama","LM Studio","自定义 OpenAI 兼容接口"};
    public static readonly string[] Ids={"openai","openrouter","openai","anthropic","gemini","ollama","lmstudio","openai-compatible"};
    public static readonly string[] Endpoints={"http://127.0.0.1:1/v1","https://openrouter.ai/api/v1","https://api.openai.com/v1","https://api.anthropic.com/v1","https://generativelanguage.googleapis.com/v1beta","http://localhost:11434/v1","http://localhost:1234/v1","http://127.0.0.1:8000/v1"};
    public static readonly int[] Limits={30,60,90,120};
    public string Endpoint(){return Vendor>=5?Url:Endpoints[Vendor];}
    public string Validate(){
        if(Vendor<0||Vendor>=Names.Length||!Limits.Contains(Timeout)) return "请重新选择服务和任务时限。";
        if(Vendor!=0){
            if(!Regex.IsMatch(Model??"",@"^[\p{L}0-9][\p{L}0-9_./:@+\-]{0,159}$")) return "请填写有效的模型 ID，例如服务商提供的视觉模型名称。";
            if(Vendor<5 && String.IsNullOrWhiteSpace(Key)) return "请填写这个服务的 API Key。";
            if((Key??"").Any(Char.IsWhiteSpace)) return "密钥中不能有空格或换行。";
            Uri u;
            if(!Uri.TryCreate(Endpoint(),UriKind.Absolute,out u)||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||Endpoint().Contains("\\")||Endpoint().Any(Char.IsWhiteSpace)||!(u.Scheme=="https" || (u.Scheme=="http" && (u.Host=="localhost"||u.Host=="127.0.0.1"||u.Host=="[::1]")))) return "接口需要使用 HTTPS 或本机 HTTP 地址，且不能含账号、参数或片段。";
        }
        return NotesError();
    }
    // 备注里每行一条提示；brain 只接受可打印的单行文本，这里先清理再计数。
    public static List<string> NoteLines(string text){
        var lines=new List<string>();
        if(String.IsNullOrEmpty(text))return lines;
        foreach(string raw in text.Split('\n')){
            var b=new StringBuilder();
            foreach(char c in raw){if(c=='\t'){b.Append(' ');continue;}if(!Char.IsControl(c)&&Char.GetUnicodeCategory(c)!=UnicodeCategory.Format)b.Append(c);}
            string line=b.ToString().Trim();
            if(line!="")lines.Add(line);
        }
        return lines;
    }
    string NotesError(){
        var g=NoteLines(Notes);
        if(g.Count>NoteLinesMax) return "全局偏好最多 "+NoteLinesMax+" 条，每行一条。";
        if(g.Any(l=>l.Length>NoteLineMax)) return "全局偏好有一条超过 "+NoteLineMax+" 字，请精简后再保存。";
        int apps=0;
        if(AppNotes!=null)foreach(var kv in AppNotes){
            var lines=NoteLines(kv.Value);if(lines.Count==0)continue;
            string name=(kv.Key??"").Trim();
            if(name==""||name.Length>256) return "有一个应用备注缺少有效的应用名称。";
            if(lines.Count>NoteLinesMax) return "「"+name+"」的备注最多 "+NoteLinesMax+" 条，每行一条。";
            if(lines.Any(l=>l.Length>NoteLineMax)) return "「"+name+"」有一条备注超过 "+NoteLineMax+" 字，请精简后再保存。";
            apps++;
        }
        if(apps>NoteAppsMax) return "最多为 "+NoteAppsMax+" 个应用保存备注。";
        return null;
    }
    public static string Guide(string text){
        string c=Command(text);if(c==null)return null;
        if(c.StartsWith("type "))return "先点选目标应用里的文本框，确认光标位置，再输入「"+c.Substring(6,c.Length-7)+"」。";
        if(c.StartsWith("scroll "))return "把鼠标移到想要滚动的区域，然后"+text.Substring(0,2)+"转动滚轮。";
        string keys=new Dictionary<string,string>{{"全选","Ctrl + A"},{"放大","Ctrl + 加号"},{"缩小","Ctrl + 减号"},{"撤销","Ctrl + Z"},{"查找","Ctrl + F"},{"下一个标签页","Ctrl + Tab"},{"上一个标签页","Ctrl + Shift + Tab"}}[text];
        return "切换到目标应用，确认焦点在要操作的区域，按 "+keys+" 即可尝试「"+text+"」。快捷键可能因应用而异。";
    }
    public static bool RequiresShortcut(string text){var c=Command(text);return c!=null&&!c.StartsWith("type ")&&!c.StartsWith("scroll ");}
    public static string Command(string text){
        switch(text){case "向下滚动":return "scroll down";case "向上滚动":return "scroll up";case "下一个标签页":return "next tab";case "上一个标签页":return "previous tab";case "放大":return "zoom in";case "缩小":return "zoom out"; case "撤销":return "undo";case "全选":return "press ctrl+a";case "查找":return "press ctrl+f";}
        var m=Regex.Match(text,@"^输入[ ：:]+([^\p{C}\r\n]{1,2000})$");
        if(m.Success) return "type \""+m.Groups[1].Value+"\"";
        return null;
    }
}
public class Record {public string Text, When, Scope, State, Detail; public int Mode; public bool Demo;}
static class Store {
    public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FreefallDesktop");
    public static T Read<T>(string name) where T:new(){string p=Path.Combine(Root,name); if(!File.Exists(p))return new T();return new JavaScriptSerializer().Deserialize<T>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(p),null,DataProtectionScope.CurrentUser)));}
    public static void Write(string name,object obj){Directory.CreateDirectory(Root);string dst=Path.Combine(Root,name),tmp=dst+".tmp";var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(obj)); File.WriteAllBytes(tmp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser)); if(File.Exists(dst))File.Replace(tmp,dst,null);else File.Move(tmp,dst);}
}
// The brain reads per-app notes from its data folder (~/.freefall/app-notes.json)
// on every turn and never changes safety rules because of them. Freefall Desk
// points HOME there, so the file lives in the session folder; it is rewritten
// before each real task with the notes for that run's target app.
static class NoteStore {
    public static string PathOf(){return Path.Combine(Store.Root,"session",".freefall","app-notes.json");}
    static string KeyFor(Dictionary<string,string> map,string name){
        foreach(string k in map.Keys)if(String.Equals((k??"").Trim(),name,StringComparison.OrdinalIgnoreCase))return k;
        return null;
    }
    public static void Apply(Prefs cfg,string target){
        var global=Prefs.NoteLines(cfg.Notes);
        var apps=new Dictionary<string,List<string>>();
        string t=(target??"").Trim();
        if(t!=""){
            string key=cfg.AppNotes==null?null:KeyFor(cfg.AppNotes,t);
            var lines=key==null?new List<string>():Prefs.NoteLines(cfg.AppNotes[key]);
            lines.AddRange(global); // app-specific notes first; global preferences fill the rest of the 5-line cap
            if(lines.Count>Prefs.NoteLinesMax)lines=lines.Take(Prefs.NoteLinesMax).ToList();
            if(lines.Count>0)apps[t]=lines;
        }
        if(cfg.AppNotes!=null)foreach(var kv in cfg.AppNotes){
            string name=(kv.Key??"").Trim();
            if(name==""||String.Equals(name,t,StringComparison.OrdinalIgnoreCase))continue;
            var lines=Prefs.NoteLines(kv.Value);
            if(lines.Count==0)continue;
            if(apps.Count>=Prefs.NoteAppsMax)break;
            apps[name]=lines.Take(Prefs.NoteLinesMax).ToList();
        }
        string file=PathOf();
        if(apps.Count==0){if(File.Exists(file))File.Delete(file);return;}
        EnsurePrivateDir(Path.GetDirectoryName(file));
        string json=new JavaScriptSerializer().Serialize(new Dictionary<string,object>{{"version",1},{"apps",apps}});
        string tmp=file+".tmp";
        File.WriteAllText(tmp,json,new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
    // The brain refuses a data folder other accounts may write to and creates it
    // with a protected ACL (owner, SYSTEM, Administrators only). Mirror that when
    // the file has to be written before the brain has ever run.
    static void EnsurePrivateDir(string dir){
        if(Directory.Exists(dir))return;
        Directory.CreateDirectory(dir);
        try{
            var sec=new DirectorySecurity();
            sec.SetAccessRuleProtection(true,false);
            var inherit=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
            foreach(var sid in new[]{new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),WindowsIdentity.GetCurrent().User})
                sec.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,inherit,PropagationFlags.None,AccessControlType.Allow));
            new DirectoryInfo(dir).SetAccessControl(sec);
        }catch{try{Directory.Delete(dir,false);}catch{}throw;}
    }
}
// Only processes launched for this task belong to this job. Closing it also cleans up after a GUI crash.
sealed class Lifetime:IDisposable {
    [DllImport("kernel32.dll")]static extern IntPtr CreateJobObject(IntPtr a,string n);
    [DllImport("kernel32.dll")]static extern bool SetInformationJobObject(IntPtr j,int c,IntPtr info,uint size);
    [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr j,IntPtr p);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    IntPtr job=CreateJobObject(IntPtr.Zero,null);
    public Lifetime(){ // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        var bytes=new byte[144];BitConverter.GetBytes(0x2000).CopyTo(bytes,16);var a=Marshal.AllocHGlobal(bytes.Length);
        try{Marshal.Copy(bytes,0,a,bytes.Length);if(!SetInformationJobObject(job,9,a,(uint)bytes.Length))Dispose();}finally{Marshal.FreeHGlobal(a);}
    }
    public void Add(Process p){if(job!=IntPtr.Zero)AssignProcessToJobObject(job,p.Handle);}
    public void Dispose(){if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}}
}
sealed class Engine {
    static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Freefall");
    static readonly string Py=Path.Combine(Dir,@"brain\python\python.exe"), Client=Path.Combine(Dir,@"bin\freefall-windows.exe");
    public static readonly string[] Modes={"dry-run","background","guide"};
    public static readonly string[] ModeLabels={"预演","后台操作","引导"};
    static readonly Encoding Utf=new UTF8Encoding(false);
    readonly string work=Path.Combine(Store.Root,"session");
    readonly object sync=new object();
    volatile bool cancel,ready,verified,stopped,issue;
    static readonly string[] DemoSteps={"说明预演规则","移动到模拟画面中的目标","点击模拟目标","输入 hello from Freefall","结束预演"};
    int count;
    string owner,ws,error,brainError;
    Process server,client;
    Action<string,int> show;
    public void Stop(){cancel=true;lock(sync){Kill(server);}}
    static void Kill(Process p){try{if(p!=null&&!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    public static string Quote(string s){var b=new StringBuilder("\"");int n=0;foreach(char c in s){if(c=='\\'){n++;continue;}b.Append('\\',c=='"'?n*2+1:n);n=0;b.Append(c);}return b.Append('\\',2*n).Append('"').ToString();}
    Process Spawn(string exe, IEnumerable<string> args, Prefs prefs, bool brain, Lifetime job, Action<string> output,Action<string> err){
        var si=new ProcessStartInfo(exe,String.Join(" ",args.Select(Quote))){WorkingDirectory=work,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Utf,StandardErrorEncoding=Utf};
        var env=si.EnvironmentVariables;
        foreach(string name in env.Keys.Cast<string>().ToArray())if(Regex.IsMatch(name,@"^(FREEFALL_|FFDESK_)|(_API_KEY|_AUTH_TOKEN|_PROXY)$",RegexOptions.IgnoreCase))env.Remove(name);
        env["USERPROFILE"]=work;env["HOME"]=work;env["FREEFALL_OWNER_TOKEN"]=owner;env["FREEFALL_OWNER_BRAIN"]=ws;
        if(prefs!=null){var id=Prefs.Ids[prefs.Vendor];env["FREEFALL_"+id.ToUpperInvariant().Replace('-','_')+"_BASE_URL"]=prefs.Endpoint();if(brain&&prefs.Vendor>0&&prefs.Key!="")env["FFDESK_MODEL_KEY"]=prefs.Key;}
        var p=new Process{StartInfo=si};
        p.OutputDataReceived+=(s,e)=>{if(!String.IsNullOrEmpty(e.Data))output(e.Data);};p.ErrorDataReceived+=(s,e)=>{if(!String.IsNullOrEmpty(e.Data))err(e.Data);};
        lock(sync){if(cancel)throw new OperationCanceledException();p.Start();if(brain)server=p;else client=p;if(brain)job.Add(p);}
        p.BeginOutputReadLine();p.BeginErrorReadLine();return p;
    }
    static int Port(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();try{return ((IPEndPoint)l.LocalEndpoint).Port;}finally{l.Stop();}}
    static string Token(){byte[] b=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
    static string Short(string s){return s.Length>700?s.Substring(0,700)+"…":s;}
    static string Hint(string s){
        string t=s.ToLowerInvariant();
        if(t.Contains("nothing on screen moved"))return "滚动后画面没有变化，请确认目标区域还可以滚动。";
        if(t.Contains("shortcuts with modifiers"))return "Windows 后台模式不支持组合键。";
        if(t.Contains("no visible")||t.Contains("not running")||t.Contains("no window")||t.Contains("could not find")||t.Contains("not open")||t.Contains("no matching"))return "找不到目标窗口，请打开应用、还原窗口后重试。";
        if(t.Contains("timed out")||t.Contains("timeout"))return "任务超时，可在设置中延长时限。";
        if(t.Contains("missing_key")||t.Contains("api key")||t.Contains("401"))return "模型密钥缺失或无效，请检查模型设置。";
        if(t.Contains("403")||t.Contains("access is denied")||t.Contains("winerror 5"))return "访问被拒绝，请检查目标应用或模型的权限。";
        if(t.Contains("429"))return "模型服务限流或额度不足。";
        if(t.Contains("confirm")||t.Contains("refus"))return "操作需要额外确认或被安全规则拒绝，未继续执行。";
        if(t.Contains("task stopped"))return "引擎已中止任务，请检查上面的提示。";
        return Short(s);
    }
    public string Execute(Prefs cfg,string text,string target,int mode,bool demo,bool simulated,bool accepted,Action<string,int> report){
        show=report;
        if(!demo&&mode==2&&Prefs.Guide(text)!=null){show("本地引导，未读取屏幕",1);show(Prefs.Guide(text),2);return "引导完成";}
        if(!simulated&&!accepted)throw new InvalidOperationException("未授权共享。");
        if(demo&&(!simulated||mode!=0))throw new InvalidOperationException("演示仅能在模拟桌面预演。");
        if(mode==1&&target=="")throw new InvalidOperationException("后台操作必须指定应用。");
        if(!demo&&cfg.Validate()!=null)throw new InvalidOperationException(cfg.Validate());
        if(!File.Exists(Py)||!File.Exists(Client))throw new FileNotFoundException("未找到官方 Freefall Windows 核心，请先安装 0.4.0。");
        string cmd=demo?"Freefall offline demonstration":Prefs.Command(text);
        if(!demo&&cfg.Vendor==0&&cmd==null)throw new InvalidOperationException("此任务需要在设置中配置视觉模型。");
        if(cmd==null)cmd=text;
        var p=demo?null:cfg;string id=demo?"fake":Prefs.Ids[cfg.Vendor];
        string spec=demo?"fake:demo":id+":"+(cfg.Vendor==0?"instant-only":cfg.Model);
        string key=demo||cfg.Vendor==0?"":cfg.Key;
        Func<string,string> clean=s=>String.IsNullOrEmpty(key)?s:s.Replace(key,"[已隐藏]");
        int port=Port();ws="ws://127.0.0.1:"+port+"/v1/session";owner=Token();
        Directory.CreateDirectory(work);var file=Path.Combine(work,"desktop.toml");
        if(!demo)try{NoteStore.Apply(cfg,target);}catch(Exception e){show("未能写入偏好备注，本次任务不附带："+Short(e.Message),-1);}
        // Empty key lists prevent the engine from falling back to unrelated account keys in the registry.
        File.WriteAllText(file,"max_seconds = "+cfg.Timeout+"\nlog_sessions = false\n[key_envs]\n"+(id=="lmstudio"?"openai-compatible":id)+" = "+(String.IsNullOrEmpty(key)?"[]":"[\"FFDESK_MODEL_KEY\"]")+"\n",Utf);
        var sw=Stopwatch.StartNew();
        using(var job=new Lifetime())try{
            show(demo?"启动本地演示引擎":"启动本地服务",0);
            Action<string> service=s=>{if(s.Contains("brain listening on "+ws))ready=true;else if(Regex.IsMatch(s,@"^task \d+ active"))show(demo?"正在模拟桌面上预演":"任务执行中",0);else if(!s.StartsWith("note:")&&!s.StartsWith("task "))brainError=Short(clean(s));};
            Spawn(Py,new[]{"-I","-B","-u","-X","utf8","-m","freefall","serve","--host","127.0.0.1","--port",port.ToString(),"--provider",spec,"--decider","local","--stt","off","--only-named-hosted","--config",file},p,true,job,service,service);
            while(!ready&&!cancel&&!server.HasExited&&sw.Elapsed.TotalSeconds<22)Thread.Sleep(40);
            if(cancel)return "已停止";
            if(!ready||server.HasExited){if(server.HasExited)server.WaitForExit();throw new Exception("服务未就绪。"+Hint(brainError??"请检查安装或防火墙设置。"));}
            var a=new List<string>{"--brain",ws,"--mode",Modes[mode],"--seconds",cfg.Timeout.ToString(),"--text",cmd};
            if(target!="")a.AddRange(new[]{"--private",target});a.Add(simulated?"--fake":"--yes");
            Action<string> parse=s=>{
                s=clean(s);
                if(s.StartsWith("brain verified")){verified=true;show("已验证本机服务",1);}
                else if(s.StartsWith("stopped:"))stopped=true;
                else if(s.StartsWith("say: ")){show(demo?"这是预演，未向任何应用发送输入。":Short(s.Substring(5)),2);}
                else if(Regex.IsMatch(s,@"^c_\S+ ok=(true|false)")){
                    bool ok=s.Contains(" ok=true")&&!s.Contains("not verified");if(!ok)issue=true;
                    string r=s.Contains("not verified")?"已输入，结果未验证":ok?(mode==0?"已预演":mode==2?"已引导":"已返回成功"):Hint(s.Substring(s.IndexOf("ok=false")+8).Trim());
                    count++;
                    if(demo&&ok&&count<=DemoSteps.Length)r=DemoSteps[count-1];
                    show("指令 "+count+"  ·  "+r,ok?1:-1);
                }else if(s.StartsWith("first capture sent no frame")||s.StartsWith("capture:")||s.StartsWith("error:")||s.StartsWith("brain:")||s.StartsWith("log:")||s.StartsWith("session:")){
                    issue=true;show(s.Contains("no frame")?"未获得可用的窗口画面。":Hint(s),-1);
                }
            };
            Spawn(Client,a,p,false,job,parse,s=>{if(error==null)error=clean(s);});
            sw.Restart();while(!client.WaitForExit(80)){
                if(cancel||server.HasExited||sw.Elapsed.TotalSeconds>cfg.Timeout+32){Kill(server);if(!client.WaitForExit(1400))Kill(client);break;}
            }
            client.WaitForExit();if(cancel||stopped)return "已停止";
            if(client.ExitCode!=0||!verified){show(Hint(error??brainError??"无法完成任务，请检查目标窗口和模型设置。"),-1);return "未完成";}
            if(demo&&count!=5)issue=true;
            return issue?"需检查":demo?"演示完成":mode==0?"预演结束":"任务结束";
        }catch(OperationCanceledException){return "已停止";}
        finally{lock(sync){Kill(server);Kill(client);foreach(var proc in new[]{server,client})if(proc!=null){proc.WaitForExit(1500);proc.Dispose();}server=null;client=null;}try{File.Delete(Path.Combine(work,".freefall","control-"+port+".json"));}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
