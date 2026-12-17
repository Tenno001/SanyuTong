using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Sanyu {
// Every spelling revision has its own connection. A disconnected peer cancels inference.
internal sealed class Broker : IDisposable {
    readonly string root;
    readonly LocalHost host=new LocalHost();
    readonly object gate=new object(), decodeLock=new object();
    readonly PipeSecurity acl=new PipeSecurity();
    readonly string pipeName;
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    volatile Options settings; volatile bool closed;
    NamedPipeServerStream pending; Decoder decoder;
    public Options Current {get{return settings.Clone();}}
    public void Configure(Options x){lock(gate){x.Save(root);settings=x.Clone();}}
    internal Action Changed {get;set;}
    void Switch(int lang){
        lock(gate){if(settings.Lang==lang)return;var next=settings.Clone();next.Lang=lang;next.Save(root);settings=next;}
        var action=Changed;if(action!=null)action();
    }
    public Candidates Decode(string text){return Decode(text,false);}
    public Candidates Decode(string text,bool team){lock(decodeLock){var c=decoder.Run(text,false);bool linked;return team?Rift.Rank(c,0,out linked,false):c;}}
    public async Task<string> Translate(Options cfg,string zh,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var direct=Daily.Render(zh,cfg);if(direct!=null)return direct;
        var endpoint=await host.Resolve(cfg,ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return await Translator.Request(endpoint,zh,ct).ConfigureAwait(false);
    }
    public Broker(string path,string testSuffix=""){
        root=path;Directory.CreateDirectory(root);
        settings=File.Exists(Path.Combine(root,"config.bin"))?Options.Read(root):new Options();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        pipeName="SanyuTip.100."+Process.GetCurrentProcess().SessionId+testSuffix;
        decoder=new Decoder(Path.Combine(root,"Rime"));
    }
    NamedPipeServerStream Create(){return new NamedPipeServerStream(pipeName,PipeDirection.InOut,16,PipeTransmissionMode.Message,PipeOptions.Asynchronous,4096,8192,acl);}
    public void Start(){var first=Create();pending=first;Task.Run(()=>Loop(first));}
    async Task Loop(NamedPipeServerStream p){
        while(!closed){
            try{
                if(p==null){lock(gate){if(closed)return;pending=p=Create();}}
                await p.WaitForConnectionAsync().ConfigureAwait(false);
                var client=p;p=null;
                lock(gate){pending=null;if(closed){client.Dispose();return;}}
                Dispatch(client);
            }catch{if(p!=null)p.Dispose();p=null;} if(p==null && pending!=null && !closed)await Task.Delay(100);
        }
    }
    static Task Send(NamedPipeServerStream p,string msg,CancellationToken cancel){
        byte[] bytes=Encoding.Unicode.GetBytes(msg);return p.WriteAsync(bytes,0,bytes.Length,cancel);
    }
    static async Task Watch(NamedPipeServerStream p,CancellationTokenSource c){
        try{await p.ReadAsync(new byte[1],0,1);}catch{}try{c.Cancel();}catch(ObjectDisposedException){}
    }
    async void Dispatch(NamedPipeServerStream p){
        try{using(p)using(var c=CancellationTokenSource.CreateLinkedTokenSource(stop.Token)){
            c.CancelAfter(85000);var ct=c.Token;
            var bytes=new byte[2048];int n=await p.ReadAsync(bytes,0,bytes.Length,ct);
            if(n<8||n%2!=0||!p.IsMessageComplete)return;
            var f=Encoding.Unicode.GetString(bytes,0,n).Split('\t');int selected;
            if(f.Length!=6||!Regex.IsMatch(f[4],@"\A[0-9]{1,3}\z")||f[5].Length>101||((f[4]=="0")!=(f[5].Length==0))||
               !Regex.IsMatch(f[0],@"\A[CTB012]\z")||!Int32.TryParse(f[1],out selected)||selected<0||selected>99999||
               !Regex.IsMatch(f[1],@"\A[0-9]{1,5}\z")||!Regex.IsMatch(f[2],@"\A[a-z][a-z',.?!]{0,99}\z"))return;
            Task watch=Watch(p,c);
            string hint=null;try{await Serve(p,f,selected,ct);}catch(OperationCanceledException){}catch(Exception ex){
                hint=ex is Tip?ex.Message:ex is FormatException?"请继续输入完整拼音":"翻译失败，请检查离线引擎";
                
            }
            if(hint!=null&&!ct.IsCancellationRequested)await Send(p,"E\t"+hint,ct);GC.KeepAlive(watch);
        }}catch{} // disconnects are normal; never log source, model output or credentials
    }
    internal const int PageSize=9;
    async Task Serve(NamedPipeServerStream p,string[] f,int index,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        if(Char.IsDigit(f[0][0])){Switch(f[0][0]-'0');f[0]="T";}
        Options cfg=settings;Candidates words;
        lock(decodeLock){ct.ThrowIfCancellationRequested();words=decoder.Run(f[2],false);}
        if(f[4]!="0"){
            try{words=decoder.Revise(f[2],words.Split,f[5],Int32.Parse(f[4]));}
            catch(FormatException){throw new Tip("这句无法逐字改选，请继续输入或用分音符");}
        }
        else if(cfg.Team&&f[0]!="C"){bool expanded;words=Rift.Rank(words,0,out expanded,false);}
        if(f[3].Length!=0&&index<words.Items.Count&&f[3]!=words.Items[index]){
            int selected=words.Items.IndexOf(f[3]);if(selected>=0){words.Items.RemoveAt(selected);words.Items.Insert(index,f[3]);}
        }
        if(words.Items.Count<=index)throw new Tip("候选已变化，请重新选择");
        string zh=words.Items[index];
        if(f[3].Length!=0 && f[3]!=zh)throw new Tip("候选已变化，请重新输入");
        int page=index/PageSize,start=page*PageSize,total=words.Items.Count;
        var row=words.Items.GetRange(start,Math.Min(PageSize,total-start));
        var info=String.Join("\t","C",cfg.Font,cfg.Alpha,cfg.Theme,cfg.Lang.ToString()+cfg.ToneName,words.Split,page,total,String.Join("\t",row));
        if(info.Length>4096)throw new Tip("这段拼音过长，请分句");
        await Send(p,info,ct);
        if(f[0]!="T")return;
        if(Translator.Sensitive(zh)||Translator.Sensitive(f[2]))throw new Tip("疑似敏感内容，已暂停翻译");
        var en=Daily.Render(zh,cfg);string mode="常用句";
        if(en==null){mode="AI";await Task.Delay(320,ct);en=await Translate(cfg,zh,ct);}
        if(cfg!=settings)throw new Tip("设置已更新，请按 F8 刷新");
        await Send(p,String.Join("\t","R",en,mode),ct);
    }
    public void Dispose(){lock(gate){closed=true;stop.Cancel();if(pending!=null)pending.Dispose();}host.Dispose();lock(decodeLock)decoder.Dispose();}
}
}
