using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace Sanyu {
internal static class Daily {
    internal static readonly Dictionary<string,string[]> Codes=new Dictionary<string,string[]>();
    static readonly Dictionary<string,string[]> Phrases=new Dictionary<string,string[]>();
    static Daily(){
        using(var reader=new StreamReader(typeof(Daily).Assembly.GetManifestResourceStream("Daily.txt"),Encoding.UTF8)){
            string line;
            while((line=reader.ReadLine())!=null){
                if(String.IsNullOrWhiteSpace(line))continue;
                string[] r=line.Split('|');
                if(r.Length!=11||r[0].Split(' ').Length!=r[1].Length||r.Take(2).Any(x=>x.Trim().Length==0))throw new FormatException(line);
                Codes.Add(r[0].Replace(" ",""),r);Phrases.Add(r[1],r);
            }
        }
    }
    internal static string Render(string zh,Options cfg){
        if(cfg.Team)return Rift.Render(zh);
        if(cfg.Tone>=3)return null;
        int col=2+cfg.Lang*3+cfg.Tone;bool japanese=cfg.Lang==1;
        var units=Regex.Split(zh.Trim(),@"([、,，。.!！?？;；:：]+)");
        var result=new StringBuilder();bool lower=false,found=false;
        for(int i=0;i<units.Length;i++){
            var u=units[i].Trim();if(u.Length==0)continue;
            if(i%2==1){
                var marks=u.Replace('、',',').Replace('，',',').Replace('！','!').Replace('？','?').Replace('。','.').Replace('；',';').Replace('：',':');
                if(japanese)marks=marks.Replace(',','、').Replace('!','！').Replace('?','？').Replace('.','。').Replace(';','；').Replace(':','：');
                result.Append(marks);lower=cfg.Lang==2&&",;:".IndexOf(marks[marks.Length-1])>=0;continue;
            }
            string[] r;if(!Phrases.TryGetValue(u,out r)||r[col].Length==0)return null;
            string target=r[col];found=true;
            if(i<units.Length-1)target=target.TrimEnd('.','!','?','。','！','？');
            if(lower&&!Regex.IsMatch(target,@"^I\b"))target=Char.ToLowerInvariant(target[0])+target.Substring(1);
            if(result.Length>0&&!japanese)result.Append(' ');
            result.Append(target);
        }
        return found?result.ToString():null;
    }
}
}
