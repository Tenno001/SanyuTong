using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
[assembly:System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly:System.Reflection.AssemblyTitle("三语通 · 拼音转韩语、日语、英语")]
[assembly:System.Reflection.AssemblyDescription("本机离线 · 韩日英输入与翻译")]
namespace Sanyu {
internal sealed class Agent {
    Broker broker; Window win; Application app; Forms.NotifyIcon tray; Options opt;
    bool installed,quiet,quitting,changing; int page,perPage=4; Candidates words=new Candidates();
    Revision rev=new Revision(); TextBox input,zh,output; Button copy;
    T Get<T>(string n) where T:class{return win.FindName(n) as T;}
    Button Btn(string n){return Get<Button>(n);}
    TextBlock L(string n){return Get<TextBlock>(n);}
    static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    static Visibility V(bool x){return x?Visibility.Visible:Visibility.Collapsed;}
    void Signal(string text){L("Status").Text=text;}
    void Save(){try{broker.Configure(opt);}catch{Signal("偏好保存失败，本次窗口仍可使用。");}}
    readonly string[] accent={"#3659AF","#B53E57","#08746C"};
    readonly string[] wash={"#F6F9FF","#FFF7F7","#F6FCFB"};
    readonly string[] line={"#CDDAF4","#F0D4D9","#C9E5E0"};
    readonly string[] fonts={"Malgun Gothic,Microsoft YaHei UI","Yu Gothic UI,Meiryo,Microsoft YaHei UI","Segoe UI,Microsoft YaHei UI"};
    readonly string[] culture={"ko-KR","ja-JP","en-US"};
    readonly Forms.ToolStripMenuItem[] trayLanguages=new Forms.ToolStripMenuItem[3];
    void StyleChoice(Button b,bool active,string color){
        b.Background=Color(active?color:"#FFFFFF");b.BorderBrush=Color(active?color:"#D7DFE9");b.Foreground=Color(active?"#FFFFFF":"#455675");
    }
    void DisplayMode(){
        int lang=opt.Lang;string color=accent[lang];
        for(int i=0;i<3;i++){
            StyleChoice(Btn("Lang"+i),i==lang,color);
            var b=Btn("Tone"+i);b.Content=Translator.Tones[lang][i];StyleChoice(b,i==opt.Tone,"#273960");
            if(trayLanguages[i]!=null)trayLanguages[i].Checked=i==lang;
        }
        var more=Btn("More");more.Visibility=V(lang==0);more.Content=(opt.Tone<3?"更多":opt.ToneName)+"  ▾";StyleChoice(more,opt.Tone>=3,"#273960");
        var card=Get<Border>("ResultCard");card.Background=Color(wash[lang]);card.BorderBrush=Color(line[lang]);
        L("LabelTarget").Text=Translator.Written[lang];L("Native").Text=Translator.Native[lang];
        L("LabelTarget").Foreground=L("Native").Foreground=Color(color);
        output.FontFamily=new FontFamily(fonts[lang]);output.Language=XmlLanguage.GetLanguage(culture[lang]);
        copy.Content="复制"+Translator.Written[lang]+"    Ctrl + Enter";copy.Background=copy.BorderBrush=Color(color);
        if(installed)tray.Text="三语通 · "+Translator.Languages[lang]+" · "+opt.ToneName;
    }
    void UpdateMode(bool persist,bool rerank){
        if(persist)Save();DisplayMode();
        // Never replace a manually corrected sentence when switching languages.
        if(rerank&&input.Text.Trim().Length>0&&words.Items.Count>0&&zh.Text==words.Items[0])Refresh(true,true);
        else if(zh.Text.Trim().Length!=0)Refresh(false,false);
        else if(input.Text.Trim().Length!=0)Refresh(true,false);
        else Result("","输入后自动翻译","");
    }
    void Language(int lang){if(lang==opt.Lang)return;opt.Lang=lang;UpdateMode(true,false);}
    void Cycle(){Language((opt.Lang+1)%3);}
    void Tone(int t,bool save){bool was=opt.Team;opt.Tone=t;UpdateMode(save,was!=opt.Team);}
    void ExternalChange(){
        if(app.Dispatcher.HasShutdownStarted)return;
        app.Dispatcher.BeginInvoke(new Action(()=>{var cfg=broker.Current;if(opt.Lang!=cfg.Lang){opt=cfg;UpdateMode(false,false);}}));
    }
    void Result(string text,string hint,string source){output.Text=text;copy.IsEnabled=text.Length!=0;L("OutHint").Text=hint;L("OutHint").Visibility=V(text.Length==0);L("Source").Text=source;}
    void SetZh(string text){changing=true;try{zh.Text=text;zh.CaretIndex=0;zh.ScrollToHome();L("ZhHint").Visibility=V(text.Length==0);}finally{changing=false;}}
    void Choose(string word){SetZh(word);Draw();Refresh(false,true);}
    void Draw(){
        var choices=Get<StackPanel>("Choices");choices.Children.Clear();int total=words.Items.Count;
        int longest=total==0?1:words.Items.Max(w=>w.Length);
        perPage=longest>11?1:longest>6?2:longest>4?3:4;
        int pages=(total+perPage-1)/perPage;page=Math.Max(0,Math.Min(page,pages-1));
        Get<StackPanel>("Pages").Visibility=V(pages>1);Btn("Prev").IsEnabled=page>0;Btn("Next").IsEnabled=page+1<pages;L("Page").Text=(page+1)+" / "+pages;
        L("Empty").Visibility=V(total==0);L("Empty").Text=zh.Text.Length==0?"支持连写、空格分音和带声调的拼音。":"已使用手动输入的中文。";
        int i=0;
        foreach(string value in words.Items.Skip(page*perPage).Take(perPage)){
            var word=value;bool active=word==zh.Text;var b=new Button{ToolTip=word,Margin=new Thickness(0,0,6,0),Padding=new Thickness(9,5,9,5),FontSize=13,Background=Color(active?"#E5F6F2":"#F6F7F8"),BorderBrush=Color(active?"#91CEBF":"#F0F1F1"),Foreground=Color(active?"#09665F":"#415166")};
            b.Style=(Style)win.FindResource(typeof(Button));b.Content=new TextBlock{Text=(++i)+"  "+word,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=(pages>1?442:542)/perPage-28};
            b.Click+=(sender,e)=>{Choose(word);input.Focus();input.CaretIndex=input.Text.Length;};choices.Children.Add(b);
        }
    }
    async void Refresh(bool decode,bool immediate){
        int n;var ct=rev.Begin(out n);string raw=input.Text.Trim();
        try{
            if(decode){page=0;words=new Candidates();SetZh("");L("Split").Text="";Draw();}
            string text=decode?raw:zh.Text.Trim();
            Btn("Translate").IsEnabled=text.Length>0;Btn("Clear").IsEnabled=raw.Length!=0||zh.Text.Length!=0;
            if(text.Length==0){Result("","输入后自动翻译","");Signal("只在这台电脑上处理，不保存输入记录。");return;}
            Result("",decode?"正在识别拼音…":"正在翻译…","");Signal("正在本机处理…");
            if(decode){
                if(!immediate)await Task.Delay(105,ct);
                bool team=opt.Team;var c=await Task.Run(()=>broker.Decode(raw,team),ct);
                if(!rev.Current(n))return;
                if(c.Items.Count==0)throw new FormatException();words=c;L("Split").Text=words.Split;L("Split").ToolTip=words.Split;SetZh(words.Items[0]);Draw();text=zh.Text;
            }
            if(Translator.Sensitive(text)||Translator.Sensitive(raw))throw new Tip("疑似敏感内容，已暂停翻译。");
            var cfg=opt.Clone();string translation=Daily.Render(text,cfg);bool fixedText=translation!=null;
            if(!fixedText){
                Result("","正在翻译…","离线模型");Signal("首次使用需加载模型，请稍候。");
                if(!immediate)await Task.Delay(395,ct);
                translation=await Task.Run(()=>broker.Translate(cfg,text,ct),ct);
            }
            if(!rev.Current(n))return;
            Result(translation,"",(fixedText?"常用句":"离线模型")+"   /   "+cfg.ToneName);
            Signal("如有同音字，可在上方修改中文。");
        }catch(OperationCanceledException){if(rev.Current(n)){Result("","翻译超时","");Signal("请按 Enter 重试。");}}
        catch(Exception e){if(!rev.Current(n))return;Result("","暂时没有译文","");Signal(e is Tip?e.Message:e is FormatException?(e.Message.Contains("100")?e.Message:"请继续输入完整拼音，或直接修改中文。 "):"本机引擎暂不可用，请重试或重新打开。");}
    }
    void FromPinyin(){L("Watermark").Visibility=V(input.Text.Length==0);Refresh(true,false);}
    void SetInput(string val){if(input.Text==val)FromPinyin();else input.Text=val;input.Focus();input.CaretIndex=input.Text.Length;}
    void Help(bool on){
        if(!on&&installed){opt.Theme=Options.Themes[Get<ComboBox>("Theme").SelectedIndex];opt.Font=(int)Get<Slider>("Size").Value;Save();}
        Get<Border>("Help").Visibility=V(on);if(!on)input.Focus();
    }
    void Show(){win.Show();if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;win.Activate();input.Focus();}
    void Copy(){if(!copy.IsEnabled)return;try{Clipboard.SetText(output.Text);Signal("已复制译文，可粘贴到其他应用。 ");}catch{output.Focus();output.SelectAll();Signal("剪贴板忙，请按 Ctrl + C 复制。");}}
    void AddLogonItem(Forms.ContextMenuStrip menu){
        var start=new Forms.ToolStripMenuItem("登录 Windows 时自动启动");
        menu.Opening+=(sender,args)=>{
            try{start.Checked=Logon.Enabled();start.Enabled=true;}
            catch{start.Checked=false;start.Enabled=false;}
        };
        start.Click+=(sender,args)=>{
            try{Logon.Set(!start.Checked);start.Checked=Logon.Enabled();}
            catch(Exception e){MessageBox.Show("自启动设置未更改。\n"+e.Message,"三语通");}
        };
        menu.Items.Add(start);
    }
    void Init(){
        using(var stream=typeof(Agent).Assembly.GetManifestResourceStream("Preferences.xaml"))win=(Window)XamlReader.Load(stream);
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Agent).Assembly.Location))win.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        opt=broker.Current;input=Get<TextBox>("Input");zh=Get<TextBox>("Chinese");output=Get<TextBox>("Translation");copy=Btn("Copy");
        for(int i=0;i<3;i++){int index=i;Btn("Tone"+i).Click+=(a,b)=>Tone(index,true);}
        for(int i=0;i<3;i++){int index=i;Btn("Lang"+i).Click+=(a,b)=>{Language(index);input.Focus();};}
        var extras=new ContextMenu();for(int i=3;i<Translator.Tones[0].Length;i++){
            int index=i;var item=new MenuItem{Header=Translator.Tones[0][i]};item.Click+=(a,b)=>{if(opt.Lang==0)Tone(index,true);};extras.Items.Add(item);
        }
        Btn("More").Click+=(a,b)=>{extras.PlacementTarget=Btn("More");extras.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;extras.IsOpen=true;};
        Btn("Cycle").Click+=(a,b)=>{Cycle();input.Focus();};broker.Changed=ExternalChange;
        DisplayMode();
        L("HelpText").Text="在第一行用全拼输入，例如 nimingtianyoukongma。可用空格分音，也可直接粘贴中文。按数字选候选，或在「中文确认」中改字。\n自动翻译后按 Ctrl + Enter 复制，Esc 清空。按 F6 依次切换韩语、日语、英语。每种语言单独记住语气，切换不清空原句。";
        L("TipHelp").Text=(installed?"保持托盘引擎运行，":"如需直接在其他应用输入，请先运行配套的系统输入法安装包，再")+"按 Win + 空格选择「三语通 1.1.0」。\n小写全拼输入；数字选词，- / = 翻页，← / → 逐字改选。确认译文后按空格上屏。Esc 取消，回车保留拼音，候选显示时按 F6 换语言，Ctrl + ; 切换中文与译文，F8 重试。\n请勿在密码、验证码等敏感输入框使用。";
        if(installed){L("Foot").Text="系统输入法   /   1.1   ·   关闭后在托盘运行";Btn("Config").Content="候选窗设置与帮助";Get<StackPanel>("TipOptions").Visibility=Visibility.Visible;Get<ComboBox>("Theme").ItemsSource=Options.Themes;Get<ComboBox>("Theme").SelectedItem=opt.Theme;Get<Slider>("Size").Value=opt.Font;Btn("Dismiss").Content="保存并返回";}
        Btn("Config").Click+=(a,b)=>Help(true);Btn("Dismiss").Click+=(a,b)=>Help(false);
        input.TextChanged+=(a,b)=>FromPinyin();zh.TextChanged+=(a,b)=>{if(!changing){L("ZhHint").Visibility=V(zh.Text.Length==0);Draw();Refresh(false,false);}};
        Btn("Clear").Click+=(a,b)=>SetInput("");Btn("Translate").Click+=(a,b)=>Refresh(zh.Text.Trim().Length==0,true);
        Btn("Prev").Click+=(a,b)=>{page--;Draw();input.Focus();};Btn("Next").Click+=(a,b)=>{page++;Draw();input.Focus();};copy.Click+=(a,b)=>Copy();
        Btn("Ex0").Click+=(a,b)=>SetInput("jintiantianqibucuo");Btn("Ex1").Click+=(a,b)=>SetInput("nimingtianyoukongma");Btn("Ex2").Click+=(a,b)=>SetInput("womenmingtianjidianjianmian");
        win.PreviewKeyDown+=(a,e)=>{
            if(Get<Border>("Help").IsVisible){if(e.Key==Key.Escape){Help(false);e.Handled=true;}return;}
            if(e.Key==Key.F6&&Keyboard.Modifiers==ModifierKeys.None){if(!e.IsRepeat)Cycle();e.Handled=true;return;}
            if(e.Key==Key.Escape){SetInput("");e.Handled=true;}
            else if(e.Key==Key.Enter&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){Copy();e.Handled=true;}
            else if(e.Key==Key.Enter&&!(e.OriginalSource is Button)){Refresh(zh.Text.Trim().Length==0,true);e.Handled=true;}
            else if(input.IsKeyboardFocused&&Keyboard.Modifiers==ModifierKeys.None&&e.Key>=Key.D1&&e.Key<=Key.D4){int k=e.Key-Key.D1;int idx=page*perPage+k;if(k<perPage&&idx<words.Items.Count){Choose(words.Items[idx]);e.Handled=true;}}
        };
        win.Closing+=(a,b)=>{rev.Reset();if(installed&&!quitting){b.Cancel=true;SetInput("");win.Hide();}else app.Shutdown();};
        FromPinyin();
    }
    async void Preview(string dir){
        try{
            win.ShowInTaskbar=false;win.ShowActivated=false;win.Left=-16000;win.Top=-16000;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Show();
            SetInput("jintiantianqibucuo");
            for(int i=0;i<60&&!copy.IsEnabled;i++)await Task.Delay(80);
            if(output.Text!="오늘 날씨가 좋네요."||zh.Text!="今天天气不错")throw new Exception("Preview failed");
            win.UpdateLayout();var v=(FrameworkElement)win.Content;
            var image=new RenderTargetBitmap((int)v.ActualWidth+54,(int)v.ActualHeight+34,96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){dc.DrawRectangle(win.Background,null,new Rect(0,0,image.PixelWidth,image.PixelHeight));dc.DrawRectangle(new VisualBrush(v),null,new Rect(27,17,v.ActualWidth,v.ActualHeight));}
            image.Render(visual);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));using(var stream=File.Create(Path.Combine(dir,"preview.png")))enc.Save(stream);
            Cycle();if(output.Text!="今日はいい天気ですね。")throw new Exception("Japanese switch");
            Cycle();if(output.Text!="It's nice out today.")throw new Exception("English switch");
            Cycle();if(input.Text!="jintiantianqibucuo"||zh.Text!="今天天气不错"||output.Text!="오늘 날씨가 좋네요.")throw new Exception("Input not preserved");
            string log="";
            SetInput("womenmingtianjidianjianmian");
            for(int lang=0;lang<3;lang++){
                Language(lang);for(int i=0;i<550&&!copy.IsEnabled;i++)await Task.Delay(100);
                if(!Translator.LooksRight(lang,output.Text)||zh.Text!="我们明天几点见面")throw new Exception("Unexpected result: "+zh.Text+" => "+output.Text);
                log+=zh.Text+" => "+output.Text+Environment.NewLine;
            }
            SetInput("wojintianwanshangyaojiaban");await Task.Delay(535);Cycle();Cycle();SetInput("xiexie");
            for(int i=0;i<60&&!copy.IsEnabled;i++)await Task.Delay(80);
            Tone(1,true);if(output.Text!="ありがとう")throw new Exception("Japanese casual");
            Cycle();Tone(2,true);if(output.Text!="Thank you very much.")throw new Exception("English formal");
            Cycle();if(output.Text!="감사합니다")throw new Exception("Korean polite");
            Cycle();if(output.Text!="ありがとう")throw new Exception("Per-language register");
            zh.Text="你好";Cycle();if(output.Text!="Hello."||input.Text!="xiexie")throw new Exception("Preserve manual correction");
            await Task.Delay(650);if(output.Text!="Hello.")throw new Exception("Stale result");
            SetInput("");if(output.Text.Length!=0||copy.IsEnabled)throw new Exception("Stale text");
            File.WriteAllText(Path.Combine(dir,"preview.log"),log+"PASS window switch, tone memory, revision, manual edit");
            quitting=true;app.Shutdown(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(dir,"error"),e.ToString());quitting=true;app.Shutdown(1);}
    }
    int Run(string[] args){
        bool test=args.Length==2&&args[0]=="--selftest",preview=args.Length==2&&args[0]=="--preview";quiet=args.Length==1&&args[0]=="--quiet";
        installed=test||(!preview&&String.Equals(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"SanyuTong"),StringComparison.OrdinalIgnoreCase));
        var path=(test||preview)?Path.GetFullPath(args[1]):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),installed?"SanyuTong":"SanyuTongPortable");
        bool fresh;var id="Local\\SanyuTIP.110."+(installed?"Agent":preview?"Preview":"Portable");
        using(var m=new Mutex(true,id,out fresh))using(var open=new EventWaitHandle(false,EventResetMode.AutoReset,id+".Show")){
            if(!fresh){if(test||preview)return 2;if(!quiet)open.Set();return 0;}
            app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            using(broker=new Broker(path))using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,installed?"Local\\SanyuTIP.110.Ready":null))using(tray=new Forms.NotifyIcon()){
                Init();if(installed){broker.Start();ready.Set();}
                var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
                tick.Tick+=(a,b)=>{if(test&&File.Exists(Path.Combine(path,"stop"))){quitting=true;tick.Stop();app.Shutdown();}else if(open.WaitOne(0))Show();};tick.Start();
                if(preview)app.Startup+=(a,b)=>Preview(path);
                else if(!test){
                    if(installed){tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Agent).Assembly.Location);tray.DoubleClick+=(a,b)=>Show();var menu=new Forms.ContextMenuStrip();menu.Items.Add("打开三语通",null,(a,b)=>Show());menu.Items.Add(new Forms.ToolStripSeparator());for(int i=0;i<3;i++){int lang=i;var item=new Forms.ToolStripMenuItem(Translator.Languages[i]+"   "+Translator.Native[i]);item.Click+=(a,b)=>Language(lang);trayLanguages[i]=item;menu.Items.Add(item);}DisplayMode();menu.Items.Add(new Forms.ToolStripSeparator());AddLogonItem(menu);menu.Items.Add("退出引擎",null,(a,b)=>{quitting=true;app.Shutdown();});tray.ContextMenuStrip=menu;tray.Visible=true;}
                    if(!quiet||!installed)Show();
                }
                int value=app.Run();tick.Stop();rev.Reset();tray.Visible=false;ready.Reset();return value;
            }
        }
    }
    [STAThread] public static int Main(string[] args){try{return new Agent().Run(args);}catch(Exception e){if(args.Length==2){File.WriteAllText(Path.Combine(args[1],"error"),e.ToString());return 1;}MessageBox.Show("无法启动三语通，请确认 Rime、Engine 文件夹与程序在一起。\n"+e.Message,"三语通");return 1;}}
}
}
