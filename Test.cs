using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
class Test {
 static void Check(bool b,string info){if(!b)throw new Exception(info);Console.WriteLine("PASS "+info);}
 static int Main(){try{
 Store.Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"FFDesktop-Test-"+Guid.NewGuid().ToString("N"));
 var cfg=new Prefs();var log=new List<string>();Action<string,int> print=(s,n)=>{lock(log){log.Add(s);Console.WriteLine(s);}};
 Check(new Prefs{Vendor=7,Url="http://example.com",Model="test"}.Validate()!=null,"Block cleartext remote endpoints");
 Check(Prefs.Command("输入 你好") =="type \"你好\"" && Prefs.Command("输入一份报告")==null,"Literal commands");
 bool refused=false;try{new Engine().Execute(cfg,"向下滚动","notepad",0,false,false,false,print);}catch(InvalidOperationException){refused=true;}Check(refused,"Consent before real session");
 Store.Write("test.dat",new Prefs{Key="secret-fixture"});Check(Store.Read<Prefs>("test.dat").Key=="secret-fixture"&&!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(Store.Root,"test.dat"))).Contains("secret-fixture"),"DPAPI round trip");
 var result=new Engine().Execute(cfg,"","",0,true,true,false,print);Check(result=="演示完成"&&log.Count(s=>s.StartsWith("指令"))==5,"Official demo");
 log.Clear();result=new Engine().Execute(cfg,"输入 中文 \"hello world\" \\","FixtureApp",0,false,true,false,print);Check(result=="预演结束"&&log.Any(s=>s.StartsWith("指令")),"Simulated private instant command");
 Check(Prefs.RequiresShortcut("全选")&&!Prefs.RequiresShortcut("输入 你好")&&!Prefs.RequiresShortcut("向下滚动"),"Windows background shortcut limits");
 log.Clear();result=new Engine().Execute(cfg,"向下滚动","FixtureApp",1,false,true,false,print);Check(result=="未完成"&&log.Any(s=>s.Contains("滚动后画面没有变化")),"Unchanged fake desktop is not reported as success");
 log.Clear();result=new Engine().Execute(cfg,"输入 你好","FixtureApp",1,false,true,false,print);Check(result=="任务结束"&&log.Any(s=>s.Contains("已返回成功")),"Simulated background type");
 log.Clear();result=new Engine().Execute(cfg,"全选","FixtureApp",2,false,true,false,print);Check(result=="引导完成"&&log.Any(s=>s.Contains("Ctrl + A"))&&Prefs.Guide("输入 你好").Contains("「你好」"),"Offline guide");
 Check(String.Join("|",Prefs.NoteLines(" 第一行 \r\n\t第二行\n\n第三行 "))=="第一行|第二行|第三行","Note lines are trimmed, one per line");
 Check(new Prefs{Notes="一\n二\n三\n四\n五"}.Validate()==null&&new Prefs{Notes="一\n二\n三\n四\n五\n六"}.Validate()!=null,"Global notes: five lines at most");
 Check(new Prefs{Notes=new string('长',200)}.Validate()==null&&new Prefs{Notes=new string('长',201)}.Validate()!=null,"One note line: 200 characters at most");
 Check(new Prefs{AppNotes=new Dictionary<string,string>{{"notepad","1\n2\n3\n4\n5"}}}.Validate()==null&&new Prefs{AppNotes=new Dictionary<string,string>{{"notepad","1\n2\n3\n4\n5\n6"}}}.Validate()!=null,"App notes: five lines at most");
 Check(new Prefs{AppNotes=Enumerable.Range(1,11).ToDictionary(i=>"app"+i,i=>"备注")}.Validate()!=null,"Notes for ten apps at most");
 var noteCfg=new Prefs{Notes="全局一\n全局二",AppNotes=new Dictionary<string,string>{{"notepad","应用一"},{"explorer","资源备注"}}};
 NoteStore.Apply(noteCfg,"notepad");string saved=File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8);
 Check(saved.Contains("\"version\":1")&&saved.IndexOf("应用一")>=0&&saved.IndexOf("应用一")<saved.IndexOf("全局一")&&saved.IndexOf("全局一")<saved.IndexOf("全局二")&&saved.Contains("资源备注"),"Notes file puts app notes before global preferences");
 var capCfg=new Prefs{Notes="全局一",AppNotes=new Dictionary<string,string>{{"notepad","1\n2\n3\n4\n5"}}};NoteStore.Apply(capCfg,"notepad");saved=File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8);
 Check(!saved.Contains("全局一")&&saved.Contains("\"5\""),"App notes win when five lines are filled");
 NoteStore.Apply(new Prefs{Notes="只有全局"},"CalculatorApp");saved=File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8);
 Check(saved.Contains("CalculatorApp")&&saved.Contains("只有全局"),"Global preferences apply to a target without its own notes");
 NoteStore.Apply(noteCfg,"");saved=File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8);
 Check(!saved.Contains("全局一")&&saved.Contains("应用一"),"Whole-screen runs get no global preferences");
 NoteStore.Apply(new Prefs(),"notepad");Check(!File.Exists(NoteStore.PathOf()),"No notes removes the notes file");
 log.Clear();result=new Engine().Execute(new Prefs{Notes="偏好接线"},"输入 你好","FixtureApp",0,false,true,false,print);
 Check(result=="预演结束"&&File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8).Contains("偏好接线"),"Engine writes notes before the run");
 var savedNotes=File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8);new Engine().Execute(cfg,"","",0,true,true,false,print);
 Check(File.ReadAllText(NoteStore.PathOf(),System.Text.Encoding.UTF8)==savedNotes,"Demo leaves the notes file untouched");
 string mainRoot=Store.Root;Store.Root=Path.Combine(Path.GetTempPath(),"FFDesktop-Notes-"+Guid.NewGuid().ToString("N"));
 log.Clear();result=new Engine().Execute(new Prefs{Notes="新目录备注"},"输入 你好","FixtureApp",0,false,true,false,print);
 var notesDir=Path.GetDirectoryName(NoteStore.PathOf());var sec=new DirectoryInfo(notesDir).GetAccessControl();
 Check(result=="预演结束"&&log.Any(s=>s.StartsWith("指令"))&&sec.AreAccessRulesProtected&&sec.GetAccessRules(true,true,typeof(System.Security.Principal.SecurityIdentifier)).Count==3,"Private notes folder is created before the brain and accepted by it");
 Store.Root=mainRoot;
 var engine=new Engine();var job=Task.Run(()=>engine.Execute(cfg,"","",0,true,true,false,print));Thread.Sleep(100);engine.Stop();Check(job.Result=="已停止","Stop during startup");return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}}
}
