using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Sanyu {
internal sealed class Tip:Exception { internal Tip(string s):base(s){} }
internal sealed class LocalHost:IDisposable {
    static string Folder { get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Engine");} }
    const string ModelHash="DC5F44FCF1FA496EE7AD725982C0C8C553A4DE00259B53AF84C4B89FB0C06699";
    internal static bool Available {get{return File.Exists(Path.Combine(Folder,"translator.gguf"))&&File.Exists(Path.Combine(Folder,"llama-server.exe"));}}
    readonly SemaphoreSlim guard=new SemaphoreSlim(1,1);
    readonly object gate=new object();
    bool verified;
    volatile bool closed;Process process;string url,key;
    static void CheckModel(){
        using(var stream=File.OpenRead(Path.Combine(Folder,"translator.gguf")))using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=ModelHash)throw new Tip("本地模型不完整，请重新解压离线包。");
    }
    internal async Task<Options> Resolve(Options cfg,CancellationToken cancel){
        await guard.WaitAsync(cancel);
        try{
            if(closed)throw new OperationCanceledException();
            if(!Available)throw new Tip("找不到本地模型。请使用完整离线包。");
            if(process==null||process.HasExited){
                if(!verified){await Task.Run((Action)CheckModel,cancel);verified=true;}cancel.ThrowIfCancellationRequested();
                var socket=new TcpListener(IPAddress.Loopback,0);socket.Start();int port=((IPEndPoint)socket.LocalEndpoint).Port;socket.Stop();
                url="http://127.0.0.1:"+port+"/v1";key=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
                var start=new ProcessStartInfo(Path.Combine(Folder,"llama-server.exe"),"--offline --no-webui --log-disable --no-warmup --host 127.0.0.1 --port "+port+" -m translator.gguf -a sanyu --reasoning off -t 4 -c 2048 -np 1");
                start.UseShellExecute=false;start.CreateNoWindow=true;start.WorkingDirectory=Folder;
                start.EnvironmentVariables["LLAMA_API_KEY"]=key;
                lock(gate){if(closed)throw new OperationCanceledException();process=Process.Start(start);}
            }
            using(var h=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})){
                h.Timeout=TimeSpan.FromSeconds(3);
                for(int i=0;i<80;i++){
                    cancel.ThrowIfCancellationRequested();
                    if(closed||process.HasExited)throw new Tip("本地模型未能启动，请检查文件是否齐全及内存是否足够。");
                    try{
                        using(var ping=await h.GetAsync(url+"/models",cancel)){
                            if(ping.StatusCode==HttpStatusCode.Unauthorized){
                                var result=cfg.Clone();result.Endpoint=url;result.Key=key;result.Model="sanyu";return result;
                            }
                            if(ping.IsSuccessStatusCode)throw new Tip("本机引擎没有启用访问验证，已停止发送。");
                        }
                    }catch(HttpRequestException){}catch(TaskCanceledException){cancel.ThrowIfCancellationRequested();}
                    await Task.Delay(250,cancel);
                }
            }
            throw new Tip("本地模型准备超时，可稍后重试。");
        }finally{guard.Release();}
    }
    public void Dispose(){lock(gate){closed=true;try{if(process!=null&&!process.HasExited){process.Kill();process.WaitForExit(2000);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}}
}
internal static class Translator {
    sealed class WrongLanguage : Exception { }
    internal static readonly string[] Languages={"韩语","日语","英语"};
    internal static readonly string[] Written={"韩文","日文","英文"};
    internal static readonly string[] Native={"한국어","日本語","English"};
    internal static readonly string[][] Tones={new[]{"日常敬语","朋友口语","正式敬语","恋人语气","游戏聊天","韩服队聊"},new[]{"日常礼貌","朋友口语","正式敬语"},new[]{"日常自然","朋友口语","商务正式"}};
    static readonly string[][] Styles={
        new[]{"韩语，使用自然的韩语日常礼貌体（해요체），句末用 요，不用书面体","韩语，使用朋友间轻松自然的口语（반말），不要用敬语","韩语，使用正式敬语（하십시오체），句末用 습니다 或 습니까","韩语，使用恋人间亲切、柔和的口语（반말），不要添加称呼或额外信息","韩语，使用简短地道的游戏队聊用语，保留玩家名和游戏术语","韩语，使用英雄联盟韩服队聊口语（반말），注意否定、疑问、敌我和行动顺序，不添加信息"},
        new[]{"自然的日语，日常礼貌体（です・ます体）","自然的日语，朋友间轻松的口语（タメ口、普通体），不用敬语","自然的日语，适合商务场合的正式敬语"},
        new[]{"自然地道的日常英语","轻松自然的日常英语口语（朋友间聊天）","礼貌、简洁的正式商务英语"}
    };
    internal static bool Sensitive(string text){return Regex.IsMatch(text,@"(?i)(密码|口令|验证码|私钥|密钥|password|passcode|secret|bearer\s+|api[_ -]?key|sk-[a-zA-Z0-9_-]{8}|\b\S+@\S+\.\S+|(?:\d[ -]?){6,}|https?://)");}
    class Msg{public string content{get;set;}}
    class Item{public Msg message{get;set;}public string finish_reason{get;set;}}
    class Reply{public Item[] choices{get;set;}}
    internal static bool LooksRight(int lang,string text){
        if(text.Length==0||text.Length>1200||text.Contains("�")||Regex.IsMatch(text,@"<think>|[\x00-\x08\x0b\x0c\x0e-\x1f]"))return false;
        bool hangul=Regex.IsMatch(text,@"[가-힣ㄱ-ㅎㅏ-ㅣ]"),kana=Regex.IsMatch(text,@"[\u3041-\u30ff]"),han=Regex.IsMatch(text,@"[\u3400-\u9fff]");
        if(lang==0)return hangul&&!kana;
        if(lang==1)return !hangul&&(kana||han);
        return Regex.IsMatch(text,@"[a-zA-Z]")&&!hangul&&!kana&&!han;
    }
    internal static string Parse(string json,int lang){
        try{
            var x=new JavaScriptSerializer().Deserialize<Reply>(json).choices[0];
            if(x.finish_reason=="length")throw new Tip("译文被截断，请缩短原句。");
            var en=x.message.content.Trim();
            if(!LooksRight(lang,en))throw new WrongLanguage();
            if(lang==1)return Regex.Replace(en,@"[\r\n\t]+"," ");
            en=Regex.Replace(en,@"\s+"," ").Replace('，',',').Replace('。','.').Replace('？','?').Replace('！','!').Replace('：',':').Replace('；',';');
            return Regex.Replace(en,@" +([,.;:!?])","$1");
        }catch(WrongLanguage){throw;}catch(Tip){throw;}catch(Exception){throw new Tip("本机模型没有返回有效译文。");}
    }
    internal static string Payload(Options cfg,string zh,bool retry=false){
        var prompt="将以下文本翻译为"+(retry?Languages[cfg.Lang]:Styles[cfg.Lang][cfg.Tone]+(cfg.Team?Rift.Glossary(zh):""))+"，只输出翻译后的结果，不要额外解释：\n\n"+zh;
        return new JavaScriptSerializer().Serialize(new {model=cfg.Model,messages=new[]{new {role="user",content=prompt}},temperature=0,max_tokens=512,stream=false});
    }
    internal static async Task<string> Request(Options cfg,string zh,CancellationToken token){
        // If a style instruction made the model echo Chinese, retry exactly once with the plain translation prompt.
        try{return await RequestOnce(cfg,zh,token,false).ConfigureAwait(false);}
        catch(WrongLanguage){}
        token.ThrowIfCancellationRequested();
        try{return await RequestOnce(cfg,zh,token,true).ConfigureAwait(false);}
        catch(WrongLanguage){throw new Tip("未得到有效"+Written[cfg.Lang]+"，请尝试换个说法。");}
    }
    static async Task<string> RequestOnce(Options cfg,string zh,CancellationToken token,bool retry){
        var endpoint=new Uri(cfg.Endpoint+"/chat/completions");
        if(endpoint.Host!="127.0.0.1"||String.IsNullOrEmpty(cfg.Key))throw new Tip("需要本机离线引擎。");
        using(var h=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false})){
            h.Timeout=TimeSpan.FromSeconds(60);h.MaxResponseContentBufferSize=131072;
            if(!String.IsNullOrWhiteSpace(cfg.Key))h.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",cfg.Key.Trim());
            using(var data=new StringContent(Payload(cfg,zh,retry),Encoding.UTF8,"application/json"))
            using(var res=await h.PostAsync(endpoint,data,token).ConfigureAwait(false)){
                int code=(int)res.StatusCode;
                if(!res.IsSuccessStatusCode)throw new Tip(code==401||code==403?"本机服务未就绪，请重启三语通。":code==429?"本机引擎忙，请稍后重试。":"翻译服务返回 HTTP "+code+"，请重试。");
                token.ThrowIfCancellationRequested();return Parse(await res.Content.ReadAsStringAsync().ConfigureAwait(false),cfg.Lang);
            }
        }
    }
}
// All changes that invalidate an output advance this counter on the UI thread.
internal sealed class Revision {
    int sequence; CancellationTokenSource active;
    public int Reset(){sequence++;if(active!=null){active.Cancel();active.Dispose();active=null;}return sequence;}
    public bool Current(int ticket){return ticket==sequence;}
    public CancellationToken Begin(out int ticket){ticket=Reset();active=new CancellationTokenSource();return active.Token;}
}
}
