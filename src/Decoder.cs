using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Sanyu {
internal sealed class Candidates {
    public string Split="";
    public readonly List<string> Items=new List<string>();
    readonly HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);
    public void Add(string s){if(!String.IsNullOrEmpty(s)&&seen.Add(s))Items.Add(s);}
}
// Sorted all-spelling lexicon. Keep compact rows, not one object per word. Only
// parse the matching rows; different syllabifications can share a spelling.
internal sealed class Lexicon {
    readonly string[] rows;
    internal Lexicon(string path){
        rows=File.ReadAllLines(path);
        if(rows.Length==0)throw new IOException("扩展拼音词库为空");
    }
    int Lower(string prefix){
        int a=0,b=rows.Length;
        while(a<b){int mid=a+(b-a)/2;if(String.CompareOrdinal(rows[mid],prefix)<0)a=mid+1;else b=mid;}
        return a;
    }
    internal static string Normal(string text){
        return Regex.Replace(text.Trim().ToLowerInvariant().Replace('ü','v'),"[ ']+","'").Trim('\'')
            .Replace("jv","ju").Replace("qv","qu").Replace("xv","xu").Replace("yv","yu");
    }
    // Preserve both literal and alias readings: nver means nv er, while lve can mean lue or lv e.
    internal static string Alias(string s){return s.Replace("nve","nue").Replace("lve","lue");}
    static bool Boundaries(string typed,string split){
        if(typed.IndexOf('\'')<0)return true;
        int i=0,j=0;
        while(i<typed.Length){
            if(j>=split.Length)return false;
            if(typed[i]=='\''){if(split[j]!=' ')return false;i++;j++;}
            else if(split[j]==' ')j++;
            else if(typed[i++]!=split[j++])return false;
        }
        return true;
    }
    internal sealed class Group {
        public string Split;public string[] Words;
        public Group(string[] row){Split=row[1];Words=row[3].Split(' ');}
    }
    internal List<Group> Exact(string typed){
        var groups=new List<Group>();var prefix=typed.Replace("'","")+"\t";
        for(int i=Lower(prefix);i<rows.Length&&rows[i].StartsWith(prefix,StringComparison.Ordinal);i++){
            var a=rows[i].Split('\t');if(Boundaries(typed,a[1]))groups.Add(new Group(a));
        }
        return groups;
    }
    // Suggestions for unfinished spellings only. Never limit the exact matches.
    internal IEnumerable<string> Complete(string typed){
        var key=typed.Replace("'","");if(key.Length<2||key.Length>20)yield break;
        var hits=new List<KeyValuePair<int,string>>();
        for(int i=Lower(key);i<rows.Length&&rows[i].StartsWith(key,StringComparison.Ordinal);i++){
            string row=rows[i];int end=row.IndexOf('\t');if(end==key.Length)continue;
            int sep=row.IndexOf('\t',end+1),n=row.IndexOf('\t',sep+1);
            string split=row.Substring(end+1,sep-end-1);
            if(split.IndexOf(' ')<0||!Boundaries(typed,split))continue;
            int rank=Int32.Parse(row.Substring(sep+1,n-sep-1));
            if(hits.Count>=6&&hits[5].Key>=rank)continue;
            int cut=row.IndexOf(' ',n+1);var word=row.Substring(n+1,(cut<0?row.Length:cut)-n-1);
            int pos=hits.FindIndex(h=>h.Key<rank);if(pos<0)pos=hits.Count;
            hits.Insert(pos,new KeyValuePair<int,string>(rank,word));if(hits.Count>6)hits.RemoveAt(6);
        }
        foreach(var h in hits)yield return h.Value;
    }
}
internal sealed partial class Decoder : IDisposable {
    readonly Pinyin rime;
    readonly Lexicon lex;
    static readonly string[] pairs={"买卖","他她","在再","哪那","带戴","做作","坐座","蓝兰","到道","玩完","账帐","园圆","住祝"};
    internal Decoder(string user){
        lex=new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Rime","Wide.tsv"));
        rime=new Pinyin(user);
    }
    Candidates Basic(string part){
        var typed=Lexicon.Normal(part);if(typed.Length==0)throw new FormatException();
        var groups=lex.Exact(typed);
        if(Lexicon.Alias(typed)!=typed){var alt=lex.Exact(Lexicon.Alias(typed));if(alt.Count!=0){if(groups.Count==0||typed.Length==3)typed=Lexicon.Alias(typed);groups.AddRange(alt);}}
        var x=rime.Decode(part);
        string[] syll=x.Split.Split(new[]{' ','\''},StringSplitOptions.RemoveEmptyEntries);
        var split=String.Join(" ",syll);var choices=new Candidates{Split=x.Split};
        var primary=groups.FirstOrDefault(g=>g.Split==typed)??groups.FirstOrDefault(g=>g.Split==split)??groups.FirstOrDefault();
        if(primary!=null){
            choices.Split=primary.Split;
            // Dictionary hits always precede mere prefix completions. Preserve
            // Rime's top full match when it is an actual reading of this word.
            if(x.Options.Length!=0&&primary.Words.Contains(x.Options[0]))choices.Add(x.Options[0]);
            choices.Add(primary.Words[0]);
            // A free Rime sentence is a useful alternative to an exact lexicon phrase.
            if(primary.Split.Contains(" ")&&split==primary.Split&&x.Options.Length!=0&&x.Options[0].Length==syll.Length)choices.Add(x.Options[0]);
            foreach(var w in primary.Words.Take(8))choices.Add(w);
            foreach(var g in groups)if(g!=primary)choices.Add(g.Words[0]);
            foreach(var g in groups)foreach(var w in g.Words)choices.Add(w);
            syll=primary.Split.Split(' ');
        }else if(x.Options.Length>0&&x.Options[0].Length==syll.Length)choices.Add(x.Options[0]);
        if(choices.Items.Count!=0&&syll.Length>1){
            string top=choices.Items[0];
            if(top.Length==syll.Length){
                // Substitutions retain the entire input; a leading word alone is never a sentence.
                foreach(var pair in pairs)for(int i=0;i<top.Length;i++){
                    int index=pair.IndexOf(top[i]);if(index<0)continue;
                    if(pair=="买卖"||lex.Exact(syll[i]).Any(g=>g.Words.Contains(pair[1-index].ToString())))
                        choices.Add(top.Substring(0,i)+pair[1-index]+top.Substring(i+1));
                }
                if(primary==null)foreach(string text in x.Options)if(text.Length==top.Length)choices.Add(text);
                // Offer in-sentence word alternatives, e.g. 时间/事件, without
                // a combinatorial product or throwing away the rest of the sentence.
                if(primary==null&&syll.Length>=3&&String.Concat(syll)==typed.Replace("'","")){
                    for(int len=Math.Min(8,syll.Length-1);len>=2;len--)for(int start=0;start+len<=syll.Length;start++){
                        var code=String.Join("'",syll,start,len);
                        foreach(var group in lex.Exact(code))if(group.Split==code.Replace('\'',' ')&&group.Words.Contains(top.Substring(start,len))){
                            foreach(var w in group.Words)choices.Add(top.Substring(0,start)+w+top.Substring(start+len));
                        }
                    }
                }
            }
        }
        if(primary==null&&(choices.Items.Count==0||syll.Length<=2))foreach(var v in lex.Complete(typed))choices.Add(v);
        if(choices.Items.Count==0)throw new FormatException("请继续输入完整拼音");
        return choices;
    }
    static string Punctuate(string s){return s.Length>1&&(s.EndsWith("吗")||s.EndsWith("了么"))?s+"？":s;}
    // One-position correction never reads the target control. Its only inputs
    // are the active spelling and a highlighted candidate from this composition.
    internal Candidates Revise(string raw,string split,string original,int at){
        string body=original.TrimEnd('？');var codes=split.Split(new[]{' ','\''},StringSplitOptions.RemoveEmptyEntries);
        if(at<1||at>codes.Length||codes.Length<2||body.Length!=codes.Length||
            Lexicon.Alias(Lexicon.Normal(raw).Replace("'",""))!=Lexicon.Alias(String.Concat(codes))||!Regex.IsMatch(body,@"\A[\u3400-\u9fff]+\z"))throw new FormatException();
        string[] letters=null;
        for(int i=0;i<codes.Length;i++){
            var g=lex.Exact(codes[i]).FirstOrDefault(h=>h.Split==codes[i]);
            if(g==null||!g.Words.Contains(body[i].ToString()))throw new FormatException();
            if(i+1==at)letters=g.Words;
        }
        var result=new Candidates{Split=split};result.Add(Punctuate(body));
        var left=body.Substring(0,at-1);var right=body.Substring(at);
        foreach(string ch in letters)result.Add(Punctuate(left+ch+right));
        return result;
    }
    internal Candidates Run(string input,bool literal){
        string raw=Normalize(input);var output=new Candidates();
        if(raw.Length==0)return output;
        if(literal||Regex.IsMatch(raw,"[\\u3400-\\u9fff]")){output.Add(raw);output.Split="中文原文 · 可直接修改";return output;}
        var parts=Regex.Matches(raw,@"[a-zA-ZüÜ']+(?: +[a-zA-ZüÜ']+)*|[^a-zA-ZüÜ']+");
        var spans=new List<Candidates>();string best="";
        foreach(Match m in parts){
            string part=m.Value;
            if(!Regex.IsMatch(part,"^[a-zA-ZüÜ']")){best+=part;output.Split+=part;continue;}
            if(part.Length>100)throw new FormatException("每段全拼最多 100 个字符");
            var choices=Part(part);spans.Add(choices);best+=choices.Items[0];output.Split+=choices.Split;
            if(parts.Count==1&&choices.Items[0].Length==1)return choices;
        }
        if(spans.Count==0)return output;
        Action<string> add=s=>output.Add(Punctuate(s));
        add(best);int offset=0,index=0;
        foreach(Match m in parts){
            if(!Regex.IsMatch(m.Value,"^[a-zA-ZüÜ']")){offset+=m.Length;continue;}
            var options=spans[index++].Items;int length=options[0].Length;
            string left=best.Substring(0,offset),right=best.Substring(offset+length);
            for(int j=1;j<options.Count;j++)add(left+options[j]+right);
            offset+=length;
        }
        return output;
    }
    public void Dispose(){rime.Dispose();}
}
}
