using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sanyu {
// No message history. The native service latches one numeric topic only when a
// Korean candidate was inserted successfully. This module is otherwise stateless.
internal static class Rift {
    internal const int Tone=5;
    const string Role="(?:打野|上单|中单|辅助|射手|下路双人组)";
    const string Objective="(?:远古龙|大龙|小龙|先锋|巢虫|龙)";
    const string Side="(?:对面|对方|敌方|我们|我方|我家|咱们)";
    const string Actor="(?:"+Side+"?"+Role+"|"+Side+"|我|你|他|她|他们|队友|上路|中路|下路)";
    const string Place="(?:上路|下路|中路|河道|上河道|下河道|草丛|野区|大龙坑|小龙坑|龙坑|上半区|下半区)";
    static readonly Dictionary<string,string> Lex=new Dictionary<string,string>{
        {"对面","상대"},{"对方","상대"},{"敌方","상대"},{"我们","우리"},{"咱们","우리"},{"我方","우리"},{"我家","우리"},
        {"我","나"},{"你","너"},{"他","걔"},{"她","걔"},{"他们","쟤네"},{"队友","아군"},
        {"上单","탑"},{"中单","미드"},{"打野","정글"},{"辅助","서폿"},{"射手","원딜"},{"下路双人组","바텀 듀오"},
        {"上路","탑"},{"中路","미드"},{"下路","바텀"},{"上半区","위쪽 정글"},{"下半区","아래쪽 정글"},
        {"河道","강가"},{"上河道","위쪽 강가"},{"下河道","아래쪽 강가"},{"野区","정글"},{"草丛","부쉬"},
        {"大龙坑","바론 둥지"},{"小龙坑","용 둥지"},{"龙坑","용 둥지"},{"远古龙","장로"},{"小龙","용"},{"龙","용"},{"大龙","바론"},{"先锋","전령"},{"巢虫","유충"},
        {"闪现","플"},{"闪","플"},{"惩戒","강타"},{"大招","궁"},{"大","궁"},{"传送","텔"},{"双招","스펠"},{"点燃","점화"},{"治疗","힐"},{"净化","정화"},
        {"眼","와드"},{"真眼","제어 와드"},{"扫描","렌즈"},{"视野","시야"},{"蓝","마나"},{"血","체력"},{"技能","스킬"},{"位移","이동기"},
        {"开团","이니시를 걸다"},{"团战","한타"},{"打团","한타하다"},{"带线","사이드 돌다"},{"兵线","라인"},{"推线","라인을 밀다"},{"控线","라인을 관리하다"},
        {"补刀","CS"},{"回城","귀환"},{"做眼","와드를 박다"},{"插眼","와드를 박다"},{"排眼","와드를 지우다"},{"支援","합류"},{"越塔","다이브"},{"反野","카정"},
        {"打龙","용을 치다"},{"打大龙","바론을 치다"},{"打小龙","용을 치다"},{"没闪","플 없어"},{"有闪","플 있어"},{"没大","궁 없어"},{"残血","딸피"},
        {"吃饭","밥 먹다"},{"水晶","억제기"},{"基地","넥서스"},{"防御塔","포탑"},{"小兵","미니언"},{"炮车","대포 미니언"},{"河蟹","바위 게"}
    };
    static readonly string[] Labels=MakeLabels();
    static string[] MakeLabels(){
        var a=new List<string>{"","龙","大龙","小龙","远古龙","先锋","巢虫"};
        foreach(string s in new[]{"","对面","我方"})foreach(string r in new[]{"打野","中单","上单","辅助","射手"})a.Add(s+r);
        return a.ToArray();
    }
    static string Canonical(string actor){return Regex.Replace(Regex.Replace(actor,"^(对方|敌方)","对面"),"^(我们|我家|咱们)","我方");}
    internal static int Topic(string zh){
        // Never carry a guessed player if there are competing entities, a negation
        // of identity, a question or more than one clause.
        if(Regex.IsMatch(zh,@"[?？,，;；]|不是|别管|不用管|还是|或者|可能|也许|和|跟|谁|哪|吗|呢"))return 0;
        var hits=Regex.Matches(zh,Side+"?"+Role+"|"+Objective+"(?!坑|团|魂)");
        if(hits.Count!=1)return 0;
        var h=hits[0];var label=Canonical(h.Value);
        if(Regex.IsMatch(label,"^"+Side+"?"+Role+"$")&&h.Index!=0)return 0;
        if(Regex.IsMatch(label,"^"+Objective+"$")&&!Regex.IsMatch(zh,"(?:^|打|开|拿|抢|掉|偷|守|控|去|看|让|丢|动|围绕|等)"+label+"(?:$|[了吧啊！!。.]|要刷|快刷|刷新)"))return 0;
        return Math.Max(0,Array.IndexOf(Labels,label));
    }
    internal static string Expand(string zh,int label){
        if(label<=0||label>=Labels.Length)return zh;
        string name=Labels[label];
        if(Regex.IsMatch(name,"^"+Objective+"$")){
            var m=Regex.Match(zh,@"^((?:我们|咱们)?(?:(?:等我|等我们)(?:来了|过来|到了|到|来|复活|回去|回来了|回来)?再|先别|不要|先不要|可以|先|快|继续|赶紧|直接|别|再|现在|现在可以|一起|不要再)?(?:打|开|抢|偷|拿|动))([了吧吗啊]?[。！!？?.]?)$");
            if(m.Success)return m.Groups[1].Value+name+m.Groups[2].Value;
        }else if(Regex.IsMatch(zh,"^[他她](?:(?:还|也|已经|刚才|刚|现在)?(?:没|没有|有|交了?|用了?)(?:闪现|闪|大招|大|惩戒|双招|传送|点燃|治疗|净化|技能|位移|蓝|血|眼)|(?:在|去了?|来|到)"+Place+"|残血|回城|走|跑|死|来了?|不见|消失|回家)(?:了|吗|呢)?[。！!？?.]?$"))return name+zh.Substring(1);
        return zh;
    }
    // Whole Rime syllables, never raw substring replacement. Retain the Rime
    // original so 大爷 / 打野 and 我没打 / 我没大 remain user decisions.
    static readonly Dictionary<string,string> Sound=new Dictionary<string,string>{
        {"da ye","打野"},{"shang dan","上单"},{"zhong dan","中单"},{"she shou","射手"},{"fu zhu","辅助"},{"shang lu","上路"},{"zhong lu","中路"},{"xia lu","下路"},
        {"dui mian","对面"},{"di fang","敌方"},{"wo fang","我方"},{"shang he dao","上河道"},{"xia he dao","下河道"},{"he dao","河道"},{"ye qu","野区"},{"cao cong","草丛"},
        {"shang ban qu","上半区"},{"xia ban qu","下半区"},{"mei you shan","没有闪"},{"mei da zhao","没大招"},{"you da zhao","有大招"},{"gang jiao","刚交"},{"jiao le shan","交了闪"},{"tou long","偷龙"},{"qiang long","抢龙"},{"bie qiang","别抢"},{"qing xian","清线"},{"xiao long","小龙"},{"da long keng","大龙坑"},{"xiao long keng","小龙坑"},{"long keng","龙坑"},{"yuan gu long","远古龙"},{"xian feng","先锋"},{"chao chong","巢虫"},
        {"da da long","打大龙"},{"da xiao long","打小龙"},{"da long","大龙"},{"da xian feng","打先锋"},{"da chao chong","打巢虫"},
        {"mei shan xian","没闪现"},{"mei shan","没闪"},{"you shan","有闪"},{"jiao shan","交闪"},{"shan xian","闪现"},{"mei da","没大"},{"you da","有大"},{"da zhao","大招"},
        {"cheng jie","惩戒"},{"chuan song","传送"},{"shuang zhao","双招"},{"dian ran","点燃"},{"jing hua","净化"},{"mei lan","没蓝"},{"can xue","残血"},
        {"zuo yan","做眼"},{"cha yan","插眼"},{"pai yan","排眼"},{"you yan","有眼"},{"mei yan","没眼"},{"zhen yan","真眼"},{"shi ye","视野"},{"sao miao","扫描"},
        {"kai tuan","开团"},{"da tuan","打团"},{"tuan zhan","团战"},{"tui xian","推线"},{"kong xian","控线"},{"dai xian","带线"},{"bing xian","兵线"},{"hui cheng","回城"},
        {"zhi yuan","支援"},{"yue ta","越塔"},{"fan ye","反野"},{"he xie","河蟹"},{"bu dao","补刀"},{"bu jian","不见"},{"zhi jie","直接"},{"wo qu","我去"},{"ta qu","他去"},
        {"bie kai","别开"},{"bie da","别打"},{"xian da","先打"},{"bie zhui","别追"},{"deng wo","等我"},{"xian bie","先别"},{"zai da","再打"},{"mei you","没有"}
    };
    static readonly Dictionary<string,string> Single=new Dictionary<string,string>{
        {"mei","没"},{"ta","他"},{"qu","去"},{"wo","我"},{"ni","你"},{"lai","来"},{"zai","在"},{"bie","别"},{"da","打"},{"kai","开"},{"le","了"},{"xian","先"},{"ma","吗"},{"qiang","抢"},{"deng","等"},{"na","拿"},{"zhua","抓"},{"shan","闪"},{"tou","偷"},{"long","龙"}
    };
    static string Improve(string best,string split){
        if(split.IndexOfAny(new[]{',','.','!','?'})>=0){
            var a=Regex.Split(best,@"([,.!?])");var p=Regex.Split(split,@"([,.!?])");
            if(a.Length==p.Length){for(int i=0;i<a.Length;i+=2)a[i]=Improve(a[i],p[i]);return String.Concat(a);}
            return best;
        }
        string body=best.TrimEnd('？');var s=split.Split(new[]{' ','\''},StringSplitOptions.RemoveEmptyEntries);
        if(s.Length!=body.Length||!Regex.IsMatch(split,"^[a-z ']+$"))return best;
        var b=new StringBuilder();bool hit=false;
        for(int i=0;i<s.Length;){
            string phrase=null;int n=Math.Min(3,s.Length-i);
            for(;n>=2;n--)if(Sound.TryGetValue(String.Join(" ",s,i,n),out phrase))break;
            if(phrase!=null){hit=true;b.Append(phrase);i+=n;continue;}
            string single;bool near=(i+1<s.Length&&Regex.IsMatch(s[i+1],"^(cheng|shan|shuang|chuan|dian|da|ye|xiao|zhong|xia|shang|long|ji|zuo|yan|tuan|kai|xian)$"));
            if(near&&Single.TryGetValue(s[i],out single)&&Regex.IsMatch(s[i],"^(mei|qu|bie|kai|da|qiang|tou|na|zai|zhua)$"))b.Append(single);else b.Append(body[i]);
            i++;
        }
        if(!hit)return best;
        string t=b.ToString();
        if(s.Length>1 && s[s.Length-1]=="ma" && Regex.IsMatch(t,@"(龙|闪|野|单|大|惩戒|眼|打|开|来|团|传送|招|蓝|人|先锋|么|路)(马|吗)$"))
            t=t.Substring(0,t.Length-1)+"吗"+(best.Length==body.Length?"？":"");
        t=Regex.Replace(t,"^((?:他|她|我|你)?刚交了?)[山善扇]","$1闪");
        t=Regex.Replace(t,"^((?:他|她|我|你)?(?:没|有|没有)闪)[线先县]","$1现");
        t=Regex.Replace(t,"^((?:等我|等我们)(?:来了|过来|到了|到|来|复活|回去|回来了|回来)?)在(开|拿|动|打|偷|抢)","$1再$2");
        t=Regex.Replace(t,"(可以|去|别|先|再|快|一起|直接|不要|继续|想|来|开始|赶紧|准备|能|不能|要不|我们|咱们|正在)大龙(?!坑|团|区)","$1打龙");
        t=Regex.Replace(t,"(他们|对面|敌方|我们)再打(大龙|小龙|龙|先锋|远古龙|巢虫)","$1在打$2");
        t=Regex.Replace(t,"(打野|辅助|上单|中单|射手|他|她|对面|我们)再(上路|下路|中路|河道|野区|大龙坑|小龙坑)","$1在$2");
        return t+best.Substring(body.Length);
    }
    // A comma can also convey intent within one composition, even if an app
    // creates a new text field for every chat message. Never join across a '?'.
    static string LinkClauses(string game,int last){
        var a=game.Split(',');for(int i=0;i<a.Length;i++){
            var original=a[i];a[i]=Expand(original,last);
            last=a[i]==original?Topic(original):0;
        }return String.Join(",",a);
    }
    internal static Candidates Rank(Candidates src,int last,out bool expanded,bool allow=true){
        expanded=false;if(src.Items.Count==0)return src;
        var output=new Candidates{Split=src.Split};var best=src.Items[0];string game=Improve(best,src.Split);
        string contextual=allow?LinkClauses(game,last):game;expanded=contextual!=game;
        output.Add(contextual);output.Add(game);
        if(Regex.IsMatch(game,"大龙[了吧吗？?。!！]*$")&&!Regex.IsMatch(game,"打大龙|抢大龙|拿大龙|偷大龙|开大龙"))output.Add(Regex.Replace(game,"大龙(?=[了吧吗？?。!！]*$)","打龙"));
        if(Regex.IsMatch(game,"没大[了吗？?]*$"))output.Add(game.Replace("没大","没打"));
        foreach(var x in src.Items)output.Add(x);
        return output;
    }
    static string Term(string key){string x;return Lex.TryGetValue(key,out x)?x:key;}
    static string Who(string actor){if(actor.Length==0)return "";var m=Regex.Match(actor,"^("+Side+")("+Role+")$");return (m.Success?Term(m.Groups[1].Value)+" "+Term(m.Groups[2].Value):Term(actor))+" ";}
    static string G(Match m,int index){return m.Groups[index].Value;}
    // Compositional fast path. Every rule consumes a full clause, including
    // negations, modality and question markers. Everything else goes to the model.
    internal static string Render(string zh){
        if(zh.Contains(",")){
            var ss=zh.Split(',');if(ss.Length>3||ss.Any(String.IsNullOrEmpty))return null;
            var results=ss.Select(Render).ToArray();if(results.Any(String.IsNullOrEmpty))return null;
            return String.Join(", ",results);
        }
        var z=zh.TrimEnd('。','.','!','！','?','？');if(z.Length==0||z.Contains("吗")&&!z.EndsWith("吗"))return null;
        bool ask=zh.EndsWith("?")||zh.EndsWith("？")||z.EndsWith("吗");if(z.EndsWith("吗"))z=z.Substring(0,z.Length-1);
        var end=ask?"?":zh.EndsWith("!")||zh.EndsWith("！")?"!":"";
        if(Regex.IsMatch(z,"^(?:"+Objective+"|"+Place+"|"+Role+"|闪现|惩戒|传送|大招|真眼)$"))return Term(z)+end;
        var m=Regex.Match(z,"^("+Place+")(有|没|没有)(眼|真眼|视野|人)$");
        if(m.Success)return Term(G(m,1))+"에 "+(G(m,3)=="人"?"사람":Term(G(m,3)))+(G(m,2)=="有"?" 있어":" 없어")+end;
        m=Regex.Match(z,"^("+Actor+")?(还|也|现在|已经)?(没有|没|有)(闪现|闪|大招|大|惩戒|传送|双招|点燃|治疗|净化|技能|位移|眼|视野|蓝|血)(了)?$");
        if(m.Success){string mod=G(m,2);bool has=G(m,3)=="有";return Who(G(m,1))+(mod=="还"?"아직 ":mod=="也"?"또 ":mod=="现在"?"지금 ":mod=="已经"?"이미 ":"")+Term(G(m,4))+(has?" 있어":" 없어")+end;}
        m=Regex.Match(z,"^("+Actor+")?(刚才|刚|已经)?(交了?|用了?)(闪现|闪|大招|大|惩戒|传送|双招|点燃|治疗|净化)了?$");
        if(m.Success&&(G(m,1).Length!=0||z.Contains("了")))return Who(G(m,1))+(G(m,2)=="已经"?"이미 ":G(m,2)!=""?"방금 ":"")+Term(G(m,4))+" 썼어"+end;
        m=Regex.Match(z,"^("+Actor+")(双招)(都)?(没了|交了)$");
        if(m.Success)return Who(G(m,1))+(G(m,4)=="没了"?"스펠 다 없어":"스펠 다 썼어")+end;
        m=Regex.Match(z,"^("+Actor+")在(上|下|中)$");
        if(m.Success)return Who(G(m,1))+Term(G(m,2)+"路")+"에 있어"+end;
        m=Regex.Match(z,"^("+Actor+")(现在)?(在|去了|去|来|来了|到)("+Place+")(了)?$");
        if(m.Success){string v=G(m,3);bool past=G(m,5)!=""||v.EndsWith("了");string pos=Term(G(m,4));
            if(v=="在"&&!past)return Who(G(m,1))+(G(m,2)==""?"":"지금 ")+pos+"에 있어"+end;
            if(v.StartsWith("去")||v.StartsWith("来"))return Who(G(m,1))+(G(m,2)==""?"":"지금 ")+pos+(v.StartsWith("去")?(past?" 갔어":G(m,1)=="我"&&!ask?" 갈게":" 가"):(past?" 왔어":" 와"))+end;}
        m=Regex.Match(z,"^("+Actor+")(不见|消失|残血|回城|死|跑|走|来)了$");
        if(m.Success){var v=G(m,2);return Who(G(m,1))+(v=="残血"?"딸피야":v=="回城"?"귀환했어":v=="死"?"죽었어":v=="跑"?"도망갔어":v=="走"?"갔어":v=="来"?"왔어":"안 보여")+end;}
        m=Regex.Match(z,"^("+Actor+")(?:正在|在)(?:打|偷)("+Objective+")$");
        if(m.Success)return Who(G(m,1))+Term(G(m,2))+(z.Contains("偷")?" 몰래":"")+" 치고 있어"+end;
        m=Regex.Match(z,"^(我们|咱们)?(可以|能|先别|先不要|别|不要|先|一起|快|直接|继续|赶紧|现在|现在可以)?(打|开|动)("+Objective+")(吧)?$");
        if(m.Success){var how=G(m,2);string obj=Term(G(m,4));string s=Who(G(m,1));
            if(how=="可以"||how=="能"||how=="现在可以")return s+(how=="现在可以"?"지금 ":"")+obj+" 쳐도 돼"+end;
            if(ask)return null;
            if(how.Contains("别")||how.Contains("不要"))return s+obj+(how.StartsWith("先")?" 아직":"")+(s.Length==0?" 치지 마":" 치지 말자")+end;
            return s+obj+(how=="先"?" 먼저":how=="快"||how=="赶紧"?" 빨리":how=="一起"?" 같이":how=="直接"?" 바로":how=="继续"?" 계속":how=="现在"?" 지금":"")+" 치자"+end;}
        if(ask)return null;
        m=Regex.Match(z,"^等(我|我们)(过来|到了|来|到|来了|复活|回去|回来了|回来)?再(打|开|动)("+Objective+")?(吧)?$");
        if(m.Success){var when=G(m,2);return (G(m,1)=="我"?"나":"우리")+(when=="复活"?" 부활하면 ":when.StartsWith("回")?" 복귀하면 ":" 오면 ")+(G(m,4)==""?"":Term(G(m,4))+" ")+(G(m,4)==""&&G(m,3)=="开"?"열자":"치자")+end;}
        m=Regex.Match(z,"^(先别|先不要|别|不要)(打|开|追|开团|打团|越塔|推线|回城|上|动)(了)?$");
        if(m.Success){string[] keys={"打","开","追","开团","打团","越塔","推线","回城","上","动"},verbs={"싸우","열","쫓아가","이니시 걸","한타하","다이브하","라인 밀","귀환하","들어가","움직이"};return (G(m,1).StartsWith("先")?"아직 ":G(m,3)!=""?"이제 ":"")+verbs[Array.IndexOf(keys,G(m,2))]+"지 마"+end;}
        m=Regex.Match(z,"^(我|你|辅助|打野)?(?:去|在)?("+Place+")?(做眼|插眼|排眼)$");
        if(m.Success){bool self=G(m,1)=="我",clear=G(m,3)=="排眼";return Who(G(m,1))+(G(m,2)==""?"":Term(G(m,2))+(clear?" ":"에 "))+(clear?(self?"와드 지울게":"와드 지워 줘"):(self?"와드 박을게":"와드 박아 줘"))+end;}
        
        return null;
    }
    internal static string Glossary(string zh){
        var used=new HashSet<string>();var b=new List<string>();var terms=Lex.Keys.Where(k=>k.Length>=2).OrderByDescending(k=>k.Length).ThenBy(k=>k,StringComparer.Ordinal).ToArray();
        for(int i=0;i<zh.Length&&b.Count<8;){string k=terms.FirstOrDefault(x=>String.CompareOrdinal(zh,i,x,0,x.Length)==0);if(k==null){i++;continue;}if(used.Add(k))b.Add(k+"→"+Term(k));i+=k.Length;}
        return b.Count==0?"":"。术语："+String.Join("，",b);
    }
}
}
