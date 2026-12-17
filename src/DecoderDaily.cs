using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
namespace Sanyu {
internal sealed partial class Decoder {
    internal static string Normalize(string input){
        var str=input.Trim();if(Regex.IsMatch(str,@"[\u3400-\u9fff]"))return str;
        str=str.ToLowerInvariant().Replace('’','\'').Replace('‘','\'').Replace("u:","v");
        var s=new StringBuilder();
        foreach(var c in str.Normalize(NormalizationForm.FormD)){
            if(c=='\u0308'&&s.Length>0&&s[s.Length-1]=='u'){s[s.Length-1]='v';continue;}
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)s.Append(c);
        }
        var v=Regex.Replace(s.ToString(),@"\s+"," ");
        return Regex.Replace(v,@"\s*([,，。!！?？、.])\s*","$1");
    }
    Candidates Part(string part){
        string typed=Lexicon.Normal(part);string[] phrase;
        if(!Daily.Codes.TryGetValue(typed.Replace("'",""),out phrase)){
            var regular=Basic(part);string first=regular.Items[0];
            if(first.Length>3&&first.EndsWith("号码")&&Regex.IsMatch(first,@"(吧|散步|吃饭|一起|回来|出去|见面|看电影|聊天|休息|这样|试试|帮我|过来|好吗|可以|好不好|再说|喝茶|喝咖啡|明天|约会|等我|出发|睡觉|买东西|旅行|去玩|坐车|回家)号码$")){
                var revised=new Candidates{Split=regular.Split};revised.Add(first.Substring(0,first.Length-2)+"好吗");
                foreach(var alt in regular.Items)revised.Add(alt);return revised;
            }
            return regular;
        }
        int offset=0;
        foreach(var ch in typed){if(ch=='\''){if(offset>=phrase[0].Length||phrase[0][offset]!=' ')return Basic(part);}
            else{while(offset<phrase[0].Length&&phrase[0][offset]==' ')offset++;offset++;}}
        var c=new Candidates{Split=phrase[0]};c.Add(phrase[1]);
        try{foreach(var w in Basic(part).Items)c.Add(w);}catch(FormatException){}
        return c;
    }
}
}
