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
 var engine=new Engine();var job=Task.Run(()=>engine.Execute(cfg,"","",0,true,true,false,print));Thread.Sleep(100);engine.Stop();Check(job.Result=="已停止","Stop during startup");return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}}
}
