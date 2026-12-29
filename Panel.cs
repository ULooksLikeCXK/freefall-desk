using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Speech.Recognition;
using Forms=System.Windows.Forms;
using Async=System.Threading.Tasks.Task;

class PanelApp {
    Window win;
    Forms.NotifyIcon tray;
    SpeechRecognitionEngine speech;
    Prefs prefs=new Prefs();
    List<Record> history=new List<Record>();
    List<string> targets=new List<string>(),targetNames=new List<string>(),noteTargets=new List<string>(),noteNames=new List<string>();
    Dictionary<string,string> notes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    string noteCurrent;
    bool loadingNotes;
    List<string> lines=new List<string>();
    DispatcherTimer timer=new DispatcherTimer();
    Stopwatch watch=new Stopwatch();
    int selected,hot;
    bool preparing,testing,exit,hotRegistered;
    volatile Engine engine;
    Record active;
    IntPtr hwnd;
    static EventWaitHandle wake;
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr w,int id,uint mod,uint vk);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr w,int id);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [STAThread]static int Main(string[] args){
        bool test=args.Contains("--preview"),first=true;
        string baseDir=AppDomain.CurrentDomain.BaseDirectory;
        if(test)Store.Root=Path.Combine(baseDir,"preview");
        using(var mutex=new Mutex(true,"Local\\FreefallDesktop_GUI_04"+(test?"_Preview":""),out first)){
            if(!test){wake=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\FreefallDesktop_Open_04");if(!first){wake.Set();return 0;}}
            try{
                var app=new Application();var ui=new PanelApp();ui.Init(test);
                if(test){ui.Preview();return 0;}
                ThreadPool.RegisterWaitForSingleObject(wake,(o,t)=>ui.Dispatch(ui.Reveal),null,-1,false);
                return app.Run(ui.win);
            }catch(Exception e){
                if(test)File.WriteAllText(Path.Combine(baseDir,"preview-failed.txt"),e.ToString());
                else MessageBox.Show("界面启动失败。\n"+e.GetBaseException().Message,"Freefall Desk");return 1;
            }
        }
    }
    T Get<T>(string n) where T:FrameworkElement{return (T)win.FindName(n);}
    Button B(string n){return Get<Button>(n);} TextBox X(string n){return Get<TextBox>(n);}TextBlock T(string n){return Get<TextBlock>(n);}ComboBox C(string n){return Get<ComboBox>(n);}
    void On(string name,Action f){B(name).Click+=(s,e)=>f();}
    void Show(string n,bool v){Get<FrameworkElement>(n).Visibility=v?Visibility.Visible:Visibility.Collapsed;}
    void Dispatch(Action f){if(!exit)win.Dispatcher.BeginInvoke(f);}
    void Message(string s){MessageBox.Show(win,s,"Freefall Desk",MessageBoxButton.OK,MessageBoxImage.Information);}
    bool Confirm(string title,string text){return MessageBox.Show(win,text,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
    static Brush ColorOf(string x){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(x);b.Freeze();return b;}
    Brush R(string n){return (Brush)win.Resources[n];}
    void Theme(bool dark){
        string[] names={"Paper","Ink","Subtle","Tile","Rule","Rim","Accent","Badge"};
        string[] colors=dark?new[]{"#202227","#F1F2F4","#B0B6C1","#2C2F36","#3D4148","#4D5056","#FF825E","#48332F"}:new[]{"#FFFFFF","#1B1D24","#606778","#F3F4F6","#E3E5E9","#D6D9DE","#DE471E","#FFE5DA"};
        for(int i=0;i<names.Length;i++)win.Resources[names[i]]=ColorOf(colors[i]);
        Mode(selected);if(active!=null)RebuildEvents();
    }
    void Init(bool test){
        testing=test;string problem=null;
        if(!test)try{prefs=Store.Read<Prefs>("settings.dat");if(prefs.Validate()!=null)throw new InvalidDataException();if(prefs.Remember)history=Store.Read<List<Record>>("history.dat");}catch{problem="无法读取保存的设置或历史，已使用本地默认设置。";prefs=new Prefs();}
        using(Stream x=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))win=(Window)XamlReader.Load(x);
        var icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);win.Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        if(!test){win.MaxHeight=Math.Max(455,SystemParameters.WorkArea.Height);win.Height=Math.Min(win.Height,win.MaxHeight);}
        Get<DockPanel>("Header").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
        On("Close",()=>win.Hide());On("Min",()=>win.WindowState=WindowState.Minimized);On("Exit",Quit);
        On("Dry",()=>Mode(0));On("Back",()=>Mode(1));On("Guide",()=>Mode(2));On("Refresh",()=>Refresh(true));
        On("History",Past);On("Settings",Settings);On("Model",Settings);On("Cancel",Home);On("Save",Save);On("Clear",Clear);On("Home",Home);
        On("Run",()=>Run(false));On("Demo",()=>Run(true));On("Stop",Stop);On("Mic",Mic);
        foreach(string n in new[]{"Example1","Example2","Example3"}){string button=n;On(button,()=>Fill((string)B(button).Content));}
        X("Task").TextChanged+=(s,e)=>Show("Prompt",X("Task").Text=="");
        X("Task").PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers!=ModifierKeys.Shift&&!e.ImeProcessedKey.Equals(Key.Enter)){e.Handled=true;Run(false);}};
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(speech!=null)EndSpeech();else if(Get<Grid>("Main").Visibility!=Visibility.Visible)Home();else if(engine==null)win.Hide();e.Handled=true;}};
        C("Vendor").ItemsSource=Prefs.Names;C("Theme").ItemsSource=new[]{"浅色","深色"};C("Limit").ItemsSource=Prefs.Limits.Select(v=>v+" 秒").ToArray();
        C("Vendor").SelectionChanged+=(s,e)=>{if(!preparing)Vendor();};
        X("Address").TextChanged+=(s,e)=>{if(!preparing){Get<PasswordBox>("Secret").Clear();T("KeyLabel").Text="API Key（地址已变更，请重新填写）";}};
        X("GlobalNotes").TextChanged+=(s,e)=>Show("GlobalPrompt",X("GlobalNotes").Text=="");
        X("AppNote").TextChanged+=(s,e)=>Show("AppNotePrompt",X("AppNote").Text=="");
        C("NoteApp").SelectionChanged+=(s,e)=>{if(!loadingNotes)PickNote();};
        Refresh(false);Theme(prefs.Dark);ModelLabel();
        timer.Interval=TimeSpan.FromMilliseconds(220);timer.Tick+=(s,e)=>Clock();
        if(test)return;
        tray=new Forms.NotifyIcon{Icon=icon,Text="Freefall Desk",Visible=true};
        var menu=new Forms.ContextMenuStrip();menu.Items.Add("打开 Freefall Desk",null,(s,e)=>Reveal());menu.Items.Add("停止当前任务",null,(s,e)=>{if(engine!=null)Stop();});menu.Items.Add("设置",null,(s,e)=>{Reveal();Settings();});menu.Items.Add("退出",null,(s,e)=>Quit());
        tray.ContextMenuStrip=menu;tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Reveal();};
        win.SourceInitialized+=(s,e)=>{
            hwnd=new WindowInteropHelper(win).Handle;hot=0x46;hotRegistered=RegisterHotKey(hwnd,77,0x4003,(uint)hot);
            T("Hotkey").Text=hotRegistered?"Ctrl + Alt + F  唤起":"从系统托盘唤起";
            HwndSource.FromHwnd(hwnd).AddHook(HotProc);
        };
        win.ContentRendered+=(s,e)=>{X("Task").Focus();if(problem!=null){Message(problem);problem=null;}};
        win.IsVisibleChanged+=(s,e)=>{if(!win.IsVisible)EndSpeech();};
        win.Closing+=(s,e)=>{if(!exit){e.Cancel=true;win.Hide();}};
        win.Closed+=(s,e)=>{EndSpeech();if(engine!=null)engine.Stop();if(hotRegistered)UnregisterHotKey(hwnd,77);tray.Visible=false;tray.Dispose();};
    }
    IntPtr HotProc(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){if(msg==0x312&&wp.ToInt32()==77){Reveal();handled=true;}return IntPtr.Zero;}
    void Reveal(){if(exit)return;win.Show();win.WindowState=WindowState.Normal;win.Activate();SetForegroundWindow(hwnd);if(Get<Grid>("Main").IsVisible)X("Task").Focus();}
    void Quit(){if(engine!=null){Reveal();if(!Confirm("退出 Freefall Desk","当前任务将停止。确定退出吗？"))return;engine.Stop();}exit=true;win.Close();}
    void Status(string text,string color){T("Status").Text=text;Get<System.Windows.Shapes.Ellipse>("Dot").Fill=ColorOf(color);}
    void Mode(int m){
        selected=m;var names=new[]{"Dry","Back","Guide"};for(int i=0;i<3;i++){var b=B(names[i]);b.Background=i==m?R("Paper"):Brushes.Transparent;b.FontWeight=i==m?FontWeights.SemiBold:FontWeights.Normal;b.BorderBrush=i==m?R("Rule"):Brushes.Transparent;}
        T("Hint").Text=new[]{"读取画面并预演步骤，不点击或输入。","在指定应用内操作，不移动鼠标，不支持组合键。","根据画面提供操作指引，由你完成点击和输入。"}[m];
        T("IdleText").Text=m==2?"快捷指令直接显示操作方法，不读取屏幕。":"选择示例填入任务框，按「开始」后确认共享。";
        B("Example3").Content=m==1?"向上滚动":"下一个标签页";
        if(m==1&&C("Target").SelectedIndex==targets.Count-1)C("Target").SelectedIndex=0;
    }
    void Refresh(bool keep){
        var box=C("Target");string prev=keep&&box.SelectedIndex>=0?targets[box.SelectedIndex]:"notepad";
        targets=new List<string>{"notepad","CalculatorApp","explorer","SystemSettings"};targetNames=new List<string>{"记事本   ·   notepad","计算器   ·   CalculatorApp","文件资源管理器   ·   explorer","Windows 设置   ·   SystemSettings"};
        if(!testing){var list=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in Process.GetProcesses())using(p)try{if(p.MainWindowHandle!=IntPtr.Zero)list.Add(p.ProcessName);}catch{}
            foreach(string n in list)if(!targets.Contains(n,StringComparer.OrdinalIgnoreCase)&&!new[]{"FreefallDesktop","ApplicationFrameHost","WindowsTerminal"}.Contains(n,StringComparer.OrdinalIgnoreCase)){targets.Add(n);targetNames.Add(n);}}
        targets.Add("");targetNames.Add("整个主屏幕（预演或引导）");box.ItemsSource=targetNames;box.SelectedIndex=Math.Max(0,targets.IndexOf(prev));
    }
    void Fill(string text){X("Task").Text=text;X("Task").Focus();X("Task").CaretIndex=text.Length;}
    void Page(string name,string title){EndSpeech();foreach(string p in new[]{"Main","Prefs","Past"})Show(p,p==name);T("Heading").Text=title;Show("Settings",name=="Main");Show("History",name=="Main");}
    void Home(){Get<PasswordBox>("Secret").Clear();Page("Main","Freefall Desk");if(engine==null)X("Task").Focus();}
    void ModelLabel(){T("ModelLabel").Text=prefs.Vendor==0?"本地指令   ·   设置模型  ›":Prefs.Names[prefs.Vendor]+"  ·  "+prefs.Model;B("Model").ToolTip=prefs.Vendor==0?"无需密钥。配置模型后可执行自然语言任务。":prefs.Model+"  ·  "+prefs.Endpoint();}
    void Settings(){if(engine!=null)return;Page("Prefs","设置");preparing=true;C("Vendor").SelectedIndex=prefs.Vendor;C("Limit").SelectedIndex=Array.IndexOf(Prefs.Limits,prefs.Timeout);C("Theme").SelectedIndex=prefs.Dark?1:0;Get<CheckBox>("Keep").IsChecked=prefs.Remember;preparing=false;Vendor();LoadNotes();}
    void LoadNotes(){
        notes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if(prefs.AppNotes!=null)foreach(var kv in prefs.AppNotes)if(!String.IsNullOrWhiteSpace(kv.Key))notes[kv.Key.Trim()]=kv.Value??"";
        X("GlobalNotes").Text=prefs.Notes??"";
        noteTargets=new List<string>();noteNames=new List<string>();
        for(int i=0;i<targets.Count;i++){if(targets[i]=="")continue;noteTargets.Add(targets[i]);noteNames.Add(targetNames[i]);}
        foreach(string key in notes.Keys)if(!noteTargets.Contains(key,StringComparer.OrdinalIgnoreCase)){noteTargets.Add(key);noteNames.Add(key);}
        noteCurrent=null;loadingNotes=true;C("NoteApp").ItemsSource=noteNames;C("NoteApp").SelectedIndex=-1;loadingNotes=false;
        if(noteTargets.Count>0)C("NoteApp").SelectedIndex=0;
    }
    void PickNote(){
        int i=C("NoteApp").SelectedIndex;if(i<0)return;
        if(noteCurrent!=null)notes[noteCurrent]=X("AppNote").Text;
        noteCurrent=noteTargets[i];string text;notes.TryGetValue(noteCurrent,out text);X("AppNote").Text=text??"";
    }
    void Vendor(){int i=C("Vendor").SelectedIndex;if(i<0)return;preparing=true;bool same=i==prefs.Vendor;
        Show("AI",i!=0);Show("AddressBox",i>=5);X("ModelId").Text=same?prefs.Model:"";X("Address").Text=same?prefs.Url:Prefs.Endpoints[i];
        Get<PasswordBox>("Secret").Password=same?prefs.Key:"";T("KeyLabel").Text="API Key"+(i>=5?"（可选）":"")+(same&&prefs.Key!=""?"  ·  已加密保存":"");
        T("ProviderNote").Text=i==0?"试试「输入 你好」「向上滚动」或「向下滚动」。切换标签页、放大、缩小、撤销、全选和查找涉及组合键，仅供预演或引导。":(i<5?"接收地址  "+Prefs.Endpoints[i]+"\n":"")+"任务文字和所选画面可能发给模型，服务商可能收费。切换服务并保存会替换当前配置。";preparing=false;
    }
    void Save(){int i=C("Vendor").SelectedIndex;if(noteCurrent!=null)notes[noteCurrent]=X("AppNote").Text;
        var cleaned=new Dictionary<string,string>();foreach(var kv in notes)if(!String.IsNullOrWhiteSpace(kv.Key)&&Prefs.NoteLines(kv.Value).Count>0)cleaned[kv.Key.Trim()]=kv.Value;
        var p=new Prefs{Vendor=i,Model=i==0?"":X("ModelId").Text.Trim(),Url=i>=5?X("Address").Text.Trim().TrimEnd('/'):"",Key=i==0?"":Get<PasswordBox>("Secret").Password.Trim(),Timeout=Prefs.Limits[C("Limit").SelectedIndex],Dark=C("Theme").SelectedIndex==1,Remember=Get<CheckBox>("Keep").IsChecked==true,Notes=X("GlobalNotes").Text,AppNotes=cleaned};
        if(p.Validate()!=null){Message(p.Validate());return;}
        if(!p.Remember&&prefs.Remember&&history.Count>0&&!Confirm("关闭历史记录","将删除已保存的任务记录，确定继续吗？"))return;
        try{if(!p.Remember){File.Delete(Path.Combine(Store.Root,"history.dat"));if(prefs.Remember)history.Clear();}else Store.Write("history.dat",history);Store.Write("settings.dat",p);}catch(Exception ex){Message("未能保存设置。\n"+ex.Message);return;}
        prefs=p;Theme(p.Dark);ModelLabel();Home();
    }
    void Mic(){if(speech!=null){EndSpeech();return;}if(engine!=null)return;
        try{var list=SpeechRecognitionEngine.InstalledRecognizers();var info=list.FirstOrDefault(r=>r.Culture.Name=="zh-CN")??list.FirstOrDefault();if(info==null)throw new Exception("请先在 Windows 中安装语音识别语言包。");
            var rec=new SpeechRecognitionEngine(info);speech=rec;rec.LoadGrammar(new DictationGrammar());rec.SetInputToDefaultAudioDevice();rec.InitialSilenceTimeout=TimeSpan.FromSeconds(8);
            rec.RecognizeCompleted+=(s,e)=>Dispatch(()=>{if(speech!=rec)return;EndSpeech();if(e.Error!=null){Message(e.Error.Message);return;}if(!e.Cancelled&&e.Result!=null)Fill(e.Result.Text);else Status("未听清","#E59A15");});
            Status("聆听中","#F0582C");B("Mic").Background=R("Badge");B("Mic").Content="\uE71A";rec.RecognizeAsync(RecognizeMode.Single);
        }catch(Exception e){EndSpeech();Message("语音输入不可用。请检查麦克风权限和 Windows 语音识别。\n"+e.Message);}}
    void EndSpeech(){var rec=speech;if(rec==null)return;speech=null;try{rec.RecognizeAsyncCancel();rec.Dispose();}catch{}B("Mic").Content="\uE720";B("Mic").Background=R("Paper");Status("待命","#F4A309");}
    void Busy(bool isBusy){Get<StackPanel>("Composer").IsEnabled=!isBusy;foreach(string n in new[]{"Demo","Settings","History","Model"})B(n).IsEnabled=!isBusy;B("Stop").IsEnabled=true;B("Stop").Content=isBusy?"■  停止":"收起";B("Stop").Foreground=isBusy?ColorOf("#E84255"):R("Subtle");}
    void Clock(){T("Time").Text=watch.Elapsed.ToString(@"m\:ss");}
    void Stop(){if(engine!=null){engine.Stop();B("Stop").IsEnabled=false;Status("停止中","#F4A309");}else{Show("Active",false);Show("Idle",true);active=null;lines.Clear();Status("待命","#F4A309");T("Now").Text="当前任务";}}
    void Run(bool demo){
        if(engine!=null)return;EndSpeech();string text=demo?"离线演示":X("Task").Text.Trim();if(text==""){X("Task").Focus();return;}
        int mode=demo?0:selected;string target=demo?"":targets[C("Target").SelectedIndex];
        if(!demo&&mode==1&&target==""){Message("后台操作需要指定一个应用，请先选择共享范围。");return;}
        if(!demo&&mode==1&&Prefs.RequiresShortcut(text)){Message("Windows 后台模式不支持这条组合键指令。请切换到预演或引导模式。");return;}
        if(!demo&&prefs.Vendor==0&&Prefs.Command(text)==null){if(Confirm("需要模型","这条任务超出了本地快捷指令的范围。要打开模型设置吗？\n\n本地可直接试用「输入 你好」或「向下滚动」。"))Settings();return;}
        bool localGuide=!demo&&mode==2&&Prefs.Guide(text)!=null;string scope=demo?"模拟桌面":localGuide?"本地说明":target==""?"整个主屏幕":target+" 的应用窗口";
        bool accepted=false;
        if(!demo&&!localGuide){string destination=prefs.Vendor==0?"仅本机运行快捷指令，不调用云端模型。":"任务文字和窗口画面可能发送给以下模型，可能产生费用。\n"+Prefs.Names[prefs.Vendor]+"  /  "+prefs.Model+"\n"+prefs.Endpoint();
            string risk=mode==1?"允许在目标应用执行真实点击和输入，可能打开应用或更改文件。":"只读取画面，不发送点击或按键。";
            accepted=Confirm("确认本次共享 · "+Engine.ModeLabels[mode],"任务　"+(text.Length>160?text.Substring(0,160)+"…":text)+"\n共享　"+scope+"\n\n"+destination+"\n\n"+risk+"请先隐藏敏感内容。可点击停止或连按两次 Esc。\n\n同意本次共享并开始吗？");if(!accepted)return;}
        active=new Record{Text=text,Scope=scope,Mode=mode,When=DateTime.Now.ToString("MM-dd HH:mm"),Demo=demo};
        var task=new Engine();engine=task;Busy(true);Status("运行中","#F4A309");T("Title").Text=text;T("Title").ToolTip=text;T("Now").Text=Engine.ModeLabels[mode]+"  ·  "+scope;
        Show("Idle",false);Show("Active",true);Get<StackPanel>("Events").Children.Clear();lines.Clear();watch.Restart();Clock();timer.Start();
        if(!demo&&!localGuide&&Prefs.Command(text)!=null)Add("快捷指令  ·  "+Prefs.Command(text),1);
        Async.Run(()=>{string result;try{result=task.Execute(prefs,text,target,mode,demo,demo,accepted,(line,n)=>Dispatch(()=>{if(engine==task)Add(line,n);}));}catch(Exception e){Dispatch(()=>Add(e.Message,-1));result="未完成";}
            Dispatch(()=>{if(engine==task)Done(result);});});
    }
    void Done(string result){watch.Stop();timer.Stop();Clock();engine=null;Busy(false);bool bad=result=="未完成"||result=="需检查";Status(result,bad?"#DC4355":result=="已停止"?"#F4A309":"#28AA78");
        if(active.Demo&&!bad&&result=="演示完成"){Get<StackPanel>("Events").Children.Clear();lines.RemoveAll(s=>!s.Substring(1).StartsWith("指令 "));RebuildEvents();Add("未读取真实屏幕，未发送输入。",2);Get<ScrollViewer>("Scroll").ScrollToTop();}else Add(result+"  ·  "+T("Time").Text,bad?-1:1);active.State=result;active.Detail=String.Join("\n",lines.Select(s=>s.Substring(1)));history.Insert(0,active);if(history.Count>30)history.RemoveAt(30);
        if(prefs.Remember)try{Store.Write("history.dat",history);}catch{Add("记录保存失败，仅本次会话可见。",-1);}
        if(!win.IsVisible&&tray!=null)tray.ShowBalloonTip(2500,"Freefall Desk",result,Forms.ToolTipIcon.Info);
    }
    void Add(string s,int kind){lines.Add((kind<0?"!":kind.ToString())+s);DrawLine(s,kind);Get<ScrollViewer>("Scroll").ScrollToEnd();}
    void RebuildEvents(){Get<StackPanel>("Events").Children.Clear();foreach(var s in lines)DrawLine(s.Substring(1),s[0]=='!'?-1:s[0]-'0');}
    TextBlock Text(string s,int size,Brush color){return new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=color};}
    void DrawLine(string s,int kind){var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
        var mark=Text(kind<0?"!":kind==0?"•":kind==2?"›":"✓",13,kind<0?ColorOf("#E44854"):R("Accent"));mark.HorizontalAlignment=HorizontalAlignment.Center;mark.FontWeight=FontWeights.Bold;mark.FontFamily=new FontFamily("Segoe UI Symbol");
        row.Children.Add(new Border{CornerRadius=new CornerRadius(10),Width=19,Height=19,Background=R("Badge"),Child=mark,Margin=new Thickness(0,1,9,0),VerticalAlignment=VerticalAlignment.Top});
        row.Children.Add(Text(s,14,kind==0?R("Subtle"):R("Ink")));Get<StackPanel>("Events").Children.Add(row);
    }
    void Clear(){if(history.Count==0||!Confirm("清空记录","确定删除图形版中全部任务记录吗？"))return;try{File.Delete(Path.Combine(Store.Root,"history.dat"));history.Clear();Stop();Fill("");Past();}catch(Exception e){Message(e.Message);}}
    void Past(){if(engine!=null)return;Page("Past","任务历史");var list=Get<StackPanel>("Records");list.Children.Clear();
        list.Children.Add(Text(prefs.Remember?"已加密保存最近 30 条记录":"仅本次会话可见，可在设置中开启加密保存。",13,R("Subtle")));
        if(history.Count==0)list.Children.Add(new TextBlock{Text="还没有任务记录",Margin=new Thickness(0,40,0,0),HorizontalAlignment=HorizontalAlignment.Center});
        foreach(var record in history){var r=record;var card=new StackPanel();var top=new DockPanel();var fill=new Button{Content=r.Demo?"再演示":"填入",Background=R("Paper"),FontSize=12};DockPanel.SetDock(fill,Dock.Right);top.Children.Add(fill);top.Children.Add(Text(r.When+"  ·  "+Engine.ModeLabels[r.Mode]+"  ·  "+r.State,12,R("Subtle")));card.Children.Add(top);
            var h=Text(r.Text,15,R("Ink"));h.FontWeight=FontWeights.SemiBold;h.Margin=new Thickness(0,5,0,6);card.Children.Add(h);
            var more=new Expander{Header=r.Scope+"  ·  查看过程",Foreground=R("Ink"),Content=Text(r.Detail,13,R("Subtle")),FontSize=13};card.Children.Add(more);
            list.Children.Add(new Border{Background=R("Tile"),CornerRadius=new CornerRadius(13),Padding=new Thickness(13),Margin=new Thickness(0,10,5,0),Child=card});
            fill.Click+=(s,e)=>{Home();if(r.Demo){Run(true);return;}Mode(0);int i=targets.IndexOf(r.Scope.Split(' ')[0]);if(i>=0)C("Target").SelectedIndex=i;Fill(r.Text);};}
    }
    void Snapshot(string file){var surface=Get<Border>("Surface");var size=new Size(win.Width-20,win.Height-20);surface.Margin=new Thickness(0);surface.Measure(size);surface.Arrange(new Rect(size));surface.UpdateLayout();var bmp=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);bmp.Render(surface);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var fs=File.Create(Path.Combine(Store.Root,file+".png")))enc.Save(fs);}
    void Preview(){Directory.CreateDirectory(Store.Root);T("Hotkey").Text="Ctrl + Alt + F  唤起";Snapshot("Home");Settings();Snapshot("Local");C("Vendor").SelectedIndex=7;Snapshot("Custom");C("Vendor").SelectedIndex=1;Snapshot("Settings");X("GlobalNotes").Text="称呼我为小陈；回复用简体中文";X("AppNote").Text="记事本里一律用简体中文署名";var prefScroll=Get<ScrollViewer>("PrefsScroll");prefScroll.ScrollToEnd();win.UpdateLayout();Snapshot("Notes");prefScroll.ScrollToTop();Home();Theme(true);Snapshot("Dark");Theme(false);Run(true);var limit=Stopwatch.StartNew();while(engine!=null&&limit.Elapsed.TotalSeconds<40){win.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));Thread.Sleep(25);}if(active==null||active.State!="演示完成")throw new Exception(String.Join("\n",lines));Snapshot("Demo");Past();Snapshot("History");}
}
