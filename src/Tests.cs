using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
namespace Sanyu {
internal static class Tests {
    static void Check(bool x,string label){if(!x)throw new Exception(label);Console.WriteLine("PASS "+label);}
    static async Task Test(string dir){
        using(var b=new Broker(dir,".qa")){
            var opt=b.Current;
            Check(opt.Lang==0&&opt.Tone==0,"Korean by default");
            int[] counts=new int[3];
            foreach(var r in Daily.Codes.Values){
                var c=b.Decode(r[0].Replace(" ",""));if(c.Items[0].TrimEnd('？')!=r[1])throw new Exception(r[0]+" => "+c.Items[0]+" / "+r[1]);
                for(int l=0;l<3;l++)for(int i=0;i<3;i++){
                    opt.Lang=l;opt.Tone=i;string j=Daily.Render(c.Items[0],opt);string expected=r[2+l*3+i];
                    if(expected.Length==0){if(j!=null)throw new Exception("Wrong language fallback");continue;}
                    if(j!=expected||!Translator.LooksRight(l,j))throw new Exception(r[1]+" / "+l+" / "+i+" / "+j+" / "+expected);
                    counts[l]++;
                }
            }
            Check(Daily.Codes.Count==186&&counts.All(x=>x>=350),"built-in outputs KO / JA / EN: "+string.Join(" / ",counts));
            opt.Lang=0;opt.Tone=1;opt.Lang=1;opt.Tone=2;opt.Lang=2;opt.Tone=0;b.Configure(opt);
            var again=Options.Read(dir);Check(again.Lang==2&&again.Tone==0,"remember language and English tone");
            again.Lang=1;Check(again.Tone==2,"remember Japanese tone");again.Lang=0;Check(again.Tone==1,"remember Korean tone");
            again.Tone=5;Check(Daily.Render("先别打龙",again)=="용 아직 치지 마","Korean team vocabulary");
            again.Lang=1;Check(!again.Team&&Daily.Render("先别打龙",again)==null,"team vocabulary isolated");
            Check(!Translator.LooksRight(0,"hello")&&!Translator.LooksRight(2,"こんにちは")&&!Translator.LooksRight(1,"안녕"),"reject wrong languages");
            opt=new Options();Check(Daily.Render("你好，谢谢！",opt)=="안녕하세요, 감사합니다!","Korean punctuation");
            opt.Lang=1;Check(Daily.Render("你好，谢谢！",opt)=="こんにちは、ありがとうございます！","Japanese punctuation");
            opt.Lang=2;
            Check(b.Decode("Nǐ HǎO").Items[0]=="你好","accented pinyin");
            Check(b.Decode("xi'an").Items[0]=="西安","boundary");
            Check(b.Decode("yu").Items.Contains("鱼")&&b.Decode("yu").Items.Contains("羽"),"homophones");
            Check(b.Decode("nǚ ér").Items.Contains("女儿"),"umlaut");
            Check(Daily.Render(b.Decode("nihao, xiexie!").Items[0],opt)=="Hello, thank you!","punctuation");
            Check(Daily.Render(b.Decode("woxihuanni").Items[0],new Options{Lang=2,Tone=1})=="I like you.","friend register");
            Check(Daily.Render(b.Decode("xiexie").Items[0],new Options{Lang=2,Tone=2})=="Thank you very much.","formal register");
            Check(b.Decode("我想去伦敦").Items[0]=="我想去伦敦","literal Chinese");
            Check(b.Decode("xiagezhoumowomenyiqiqugongyuansanbuhaoma").Items[0].EndsWith("好吗？"),"question ending");
            Check(b.Decode("dianhuahaoma").Items[0]=="电话号码","phone number meaning");
            Check(Daily.Render("你好，我在路上。谢谢！",opt)=="Hello, I'm on my way. Thank you!","English capitalization and spacing");
            Check(Daily.Render("你好。你明天有空吗？",opt)=="Hello. Are you free tomorrow?","sentences");
            Check(Daily.Render("我在路上，明天见！",opt)=="I'm on my way, see you tomorrow!","lowercase after comma");
            Check(Daily.Render("你好，我明天想去超市买苹果",opt)==null,"unknown clause falls back to whole sentence");
            Check(Daily.Render("？",opt)==null,"punctuation alone is not a translation");
            for(int lang=0;lang<3;lang++){
                opt.Lang=lang;opt.Tone=0;
                foreach(var spelling in new[]{"womenmingtianjidianjianmian","womingtianxiangquchaoshimaipingguo"}){
                    var txt=b.Decode(spelling).Items[0];var translation=await b.Translate(opt,txt,CancellationToken.None);
                    Console.WriteLine(Translator.Languages[lang]+" | "+txt+" -> "+translation);
                    Check(Translator.LooksRight(lang,translation)&&translation!=txt,"real model target "+lang);
                }
            }
            foreach(string p in new[]{"womingtianxiangquchaoshimaipingguo","woxiangqulundunkan zuqiu","xiagezhoumowomenyiqiqugongyuansanbuhaoma","womenmingtianjidianjianmian","woxiangmai yiben shu","qingwennengbangwopaizhaoma","wojintianwanshangyaojiaban"}){
                var c=b.Decode(p); var zh=c.Items[0];var en=await b.Translate(opt,zh,CancellationToken.None);
                Console.WriteLine(p+" | "+zh+" | "+en);Check(Regex.IsMatch(en,@"[A-Za-z]{2,}")&&!Regex.IsMatch(en,@"[\u3400-\u9fff\u3041-\u30ff\uac00-\ud7af]"),"offline output");
            }
            for(int t=0;t<3;t++){opt.Tone=t;var en=await b.Translate(opt,"我会晚十分钟到，请先进去吧。",CancellationToken.None);Console.WriteLine(opt.ToneName+" | "+en); Check(Regex.IsMatch(en,"(?i)ten|10"),"time retained");}
            var business=await b.Translate(opt,"麻烦你明天上午把文件发给我。",CancellationToken.None);
            Console.WriteLine("Business request: "+business);Check(Regex.IsMatch(business,"(?i)tomorrow"),"business message");
            Check(Translator.Payload(opt,"原句",true)!=Translator.Payload(opt,"原句"),"fallback uses plain English translation");
            var rev=new Revision();int n;var token=rev.Begin(out n);rev.Reset();Check(!rev.Current(n)&&token.IsCancellationRequested,"superseded result cancelled");
        }
    }
    static void TestLogon(string dir){
        var temp=System.IO.Path.Combine(dir,"startup");
        var exe=typeof(Logon).Assembly.Location;
        Check(!Logon.ReadOrChange(temp,exe,null),"clean profile");
        Logon.ReadOrChange(temp,exe,true);
        Check(Logon.ReadOrChange(temp,exe,null),"quiet startup shortcut");
        Logon.ReadOrChange(temp,exe,true);
        Check(System.IO.Directory.GetFiles(temp).Length==1,"no duplicate shortcuts");
        Logon.ReadOrChange(temp,exe+".other",false);
        Check(Logon.ReadOrChange(temp,exe,null),"foreign shortcut retained");
        Logon.ReadOrChange(temp,exe,false);
        Check(!Logon.ReadOrChange(temp,exe,null),"startup removed");
    }
    [STAThread]
    public static int Main(string[] args){try{Console.OutputEncoding=new UTF8Encoding(false);TestLogon(args[0]);Test(args[0]).GetAwaiter().GetResult();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}}
