using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyTitle("三语通 · 离线一体安装程序")]
[assembly:System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.1.0")]

internal static class Setup {
    const string Name="三语通 1.1.0 · 离线输入法";
    const string Tip="{0240D340-767E-4ED2-8765-9455487EBF9F}";
    const string Profile="0x0804:"+Tip+"{A2DD795F-55EC-41CA-B09A-2DC93FD8AE3B}";
    const string LegacyHelp="检测到其他版本或残留文件。请先用旧版安装包卸载；若提示重启，请重启后再安装 1.1.0。个人偏好将保留。";
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"SanyuTong");
    static readonly string Run=Path.Combine(Root,"Sanyu.exe");
    static readonly Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    [DllImport("input.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern bool InstallLayoutOrTip(string profile,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool MoveFileEx(string from,string to,int flags);
    static bool Admin(){return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}
    static string Dll(bool x64){return x64?"Sanyu64.dll":"Sanyu32.dll";}
    static void Require(bool good,string message){if(!good)throw new IOException(message);}
    static void Guard(string path){Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"安装路径中存在链接，已停止。");}
    static void Load(){
        using(var s=typeof(Setup).Assembly.GetManifestResourceStream("Files.txt"))
        using(var r=new StreamReader(s)){
            string line;
            while((line=r.ReadLine())!=null){
                var n=line.Substring(65);
                Require(line[64]==' ' && !Path.IsPathRooted(n) && !n.Contains(":") && !n.Contains("\\") &&
                    !n.Split('/').Any(p=>p=="."||p==".."||p.Length==0||p.TrimEnd(' ','.')!=p),"文件清单无效");
                hashes.Add(n,line.Substring(0,64));
            }
        }
        foreach(var n in new[]{Dll(true),Dll(false),"Sanyu.exe","Engine/translator.gguf","Engine/llama-server.exe","rime.dll","Rime/Wide.tsv"})
            Require(hashes.ContainsKey(n),"缺少组件："+n);
    }
    static void Check(Stream s,string n){
        using(var sha=SHA256.Create())Require(BitConverter.ToString(sha.ComputeHash(s)).Replace("-","")==hashes[n],"校验失败："+n);
    }
    static string FileAt(string n){return Path.Combine(Root,n.Replace('/','\\'));}
    static void CheckInstalled(string n){var path=FileAt(n);Guard(path);using(var f=File.OpenRead(path))Check(f,n);}
    // Zip offsets include the executable prefix. Only embedded manifest entries may be installed.
    static void Payload(bool extract){
        using(var input=File.OpenRead(Application.ExecutablePath))
        using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){
            Require(zip.Entries.Count==hashes.Count,"安装文件数量不符");
            foreach(var n in hashes.Keys){
                var item=zip.GetEntry(n);Require(item!=null,"缺失："+n);
                using(var data=item.Open()){
                    if(!extract){Check(data,n);continue;}
                    var dest=FileAt(n);var dir=Path.GetDirectoryName(dest);
                    Directory.CreateDirectory(dir);
                    for(var d=dir;d!=Root;d=Path.GetDirectoryName(d))Guard(d);
                    using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))data.CopyTo(output);
                    CheckInstalled(n);
                }
            }
        }
    }
    static string Registration(string id,bool x64){
        var view=x64?RegistryView.Registry64:RegistryView.Registry32;
        var key=@"SOFTWARE\Classes\CLSID\"+id;
        using(var user=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,view))
        using(var c=user.OpenSubKey(key))if(c!=null)return "user";
        using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
        using(var c=machine.OpenSubKey(key)){
            if(c==null)return null;
            using(var d=c.OpenSubKey("InprocServer32"))return d==null?"unknown":(d.GetValue(null) as string??"unknown");
        }
    }
    static bool Registered(bool x64){return String.Equals(Registration(Tip,x64),FileAt(Dll(x64)),StringComparison.OrdinalIgnoreCase);}
    // 0 = fresh, 10 = this build, 20 = legacy/foreign. Never remove a stand-alone patch as an integrated build.
    static int Status(){
        bool ours=false;
        foreach(bool arch in new[]{true,false}){

            if(Registration(Tip,arch)!=null){if(!Registered(arch))return 20;ours=true;}
        }
        if(!Directory.Exists(Root))return ours?20:0;
        Guard(Root);
        if(!ours)return 20;
        try{CheckInstalled(Dll(true));CheckInstalled(Dll(false));CheckInstalled("Sanyu.exe");}catch(IOException){return 20;}
        return 10;
    }
    static void Reg(bool x64,bool remove){
        string name=Dll(x64);CheckInstalled(name);
        Require(remove?Registered(x64):Registration(Tip,x64)==null,LegacyHelp);
        var tool=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),x64?"System32":"SysWOW64","regsvr32.exe");
        var info=new ProcessStartInfo(tool,"/s "+(remove?"/u ":"")+"\""+FileAt(name)+"\""){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(info)){
            p.WaitForExit();Require(p.ExitCode==0 && (remove?Registration(Tip,x64)==null:Registered(x64)),(remove?"注销":"注册")+name+" 失败，代码 "+p.ExitCode);
        }
    }
    static bool Clean(){
        Guard(Root);bool reboot=false;
        foreach(var n in hashes.Keys){
            var file=FileAt(n);if(!File.Exists(file))continue;
            for(var d=Path.GetDirectoryName(file);d!=Root;d=Path.GetDirectoryName(d))Guard(d);
            Guard(file);
            try{File.Delete(file);}catch(IOException){if(!MoveFileEx(file,null,4))throw;reboot=true;}
            catch(UnauthorizedAccessException){if(!MoveFileEx(file,null,4))throw;reboot=true;}
        }
        foreach(var sub in new[]{@"Rime\build","Rime","Notices","Engine","docs",""}){
            var dir=Path.Combine(Root,sub);if(!Directory.Exists(dir))continue;Guard(dir);
            if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
            else if(reboot)MoveFileEx(dir,null,4);
        }
        return reboot;
    }
    static int Machine(bool remove){
        Require(Admin(),"需要管理员确认");
        using(var gate=new System.Threading.Mutex(false,@"Global\SanyuTIP100.Install")){
            Require(gate.WaitOne(0),"另一个三语通安装任务正在运行");
            try{
                Require(Status()==(remove?10:0),LegacyHelp);
                if(remove){
                    if(Registered(false))Reg(false,true);if(Registered(true))Reg(true,true);
                    return Clean()?3:0;
                }
                Directory.CreateDirectory(Root);Guard(Root);
                try{Payload(true);Reg(true,false);Reg(false,false);return 0;}
                catch{
                    if(Registered(false))Reg(false,true);if(Registered(true))Reg(true,true);
                    Clean();throw;
                }
            }finally{gate.ReleaseMutex();}
        }
    }
    static int Elevate(bool remove){
        var start=new ProcessStartInfo(Application.ExecutablePath,remove?"--remove-machine":"--install-machine"){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(start)){p.WaitForExit();return p.ExitCode;}
    }
    static void StartMenu(bool remove){
        var lnk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"三语通引擎.lnk");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic s=shell.CreateShortcut(lnk);
        if(remove){if(File.Exists(lnk)&&String.Equals((string)s.TargetPath,Run,StringComparison.OrdinalIgnoreCase))File.Delete(lnk);return;}
        s.TargetPath=Run;s.WorkingDirectory=Root;s.Save();
    }
    [STAThread] public static int Main(string[] args){
        string mode=args.Length==0?"":args[0];
        if(args.Length>1)return 2;
        try{
            Load();
            if(mode=="--verify"){Payload(false);return 0;}
            if(mode=="--status")return Status();
            if(mode=="--install-machine"||mode=="--remove-machine")return Machine(mode=="--remove-machine");
            if(mode!="")return 2;
            Application.EnableVisualStyles();
            var state=Status();Require(state!=20,LegacyHelp);bool remove=state==10;
            string prompt=remove?"卸载三语通 1.1.0 输入法？\n\n请先切换到其他输入法，退出托盘引擎并关闭使用输入法的应用。保留个人语气偏好。":"安装三语通 1.1.0 输入法？\n\n请先添加简体中文语言。将离线模型、拼音词库与 32 / 64 位输入组件安装到：\n"+Root+"\n\n需要约 1.2 GB 和管理员确认。默认在当前用户登录 Windows 后自动启动托盘引擎，可右键托盘图标关闭。不会修改默认输入法。安装和校验可能需要一点时间，请勿重复打开。";
            if(MessageBox.Show(prompt,Name,MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return 0;
            int code=Elevate(remove);if(code!=0&&code!=3)return code;
            bool enabled=InstallLayoutOrTip(Profile,remove?1u:0u);
            try{StartMenu(remove);}catch{if(!remove)MessageBox.Show("创建快捷方式失败，可手动启动："+Run,Name);}
            string startup="";
            try{Sanyu.Logon.Set(!remove);}
            catch(Exception e){startup="\n"+(remove?"请检查启动文件夹中的三语通快捷方式。":"未能开启自启动。可从开始菜单打开「三语通引擎」。")+"\n"+e.Message;}
            if(remove){MessageBox.Show((code==3?"注册已移除，部分文件被占用，请重启完成清理。":"卸载完成。若列表未刷新，请重新登录 Windows。")+startup,Name);return 0;}
            bool started=false;
            if(!Admin())try{Process.Start(new ProcessStartInfo(Run,"--quiet"){UseShellExecute=false,WorkingDirectory=Root});started=true;}catch{}
            MessageBox.Show((enabled?"已安装。":"已安装。请在简体中文键盘选项中添加三语通 1.1.0。")+(started?"":"\n请以普通用户身份从开始菜单打开「三语通引擎」。")+"\n在记事本按 Win + 空格选择三语通 1.1.0，输入 nihao，核对候选后按空格。\n\n可双击托盘图标切换韩语、日语、英语和语气。右键托盘图标可设置登录自启动。再次打开同一个安装程序可卸载。"+startup,Name);
            return 0;
        }catch(Exception e){if(mode!="--verify"&&mode!="--status")MessageBox.Show(e.Message,Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
