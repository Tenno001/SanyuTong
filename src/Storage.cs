using System;
using System.IO;
namespace Sanyu {
internal sealed class Options {
    internal string Endpoint="",Model="",Key="",Theme="湖蓝";
    internal int Lang,Font=18,Alpha=99;
    int[] tones=new int[3];
    internal int Tone {get{return tones[Lang];}set{tones[Lang]=value;}}
    internal string ToneName {get{return Translator.Tones[Lang][Tone];}}
    internal bool Team {get{return Lang==0&&Tone==Rift.Tone;}}
    internal Options Clone(){var x=(Options)MemberwiseClone();x.tones=(int[])tones.Clone();return x;}
    internal static Options Read(string dir){
        try{
            var a=File.ReadAllLines(Path.Combine(dir,"config.bin"));var x=new Options();
            if(a.Length==6&&Int32.TryParse(a[0],out x.Lang)&&x.Lang>=0&&x.Lang<3&&Int32.TryParse(a[4],out x.Font)&&x.Font>=14&&x.Font<=26&&Array.IndexOf(Themes,a[5])>=0){
                for(int i=0;i<3;i++)if(!Int32.TryParse(a[1+i],out x.tones[i])||x.tones[i]<0||x.tones[i]>=Translator.Tones[i].Length)return new Options();
                x.Theme=a[5];return x;
            }
        }catch(IOException){}return new Options();
    }
    internal static readonly string[] Themes={"松绿","夜松绿","湖蓝","夜湖蓝"};
    internal void Save(string dir){
        Directory.CreateDirectory(dir);
        string dest=Path.Combine(dir,"config.bin"),tmp=dest+Guid.NewGuid().ToString("N");
        File.WriteAllLines(tmp,new[]{Lang.ToString(),tones[0].ToString(),tones[1].ToString(),tones[2].ToString(),Font.ToString(),Theme});
        if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
    }
}
}
