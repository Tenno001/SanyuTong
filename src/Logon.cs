using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Sanyu {
// Current user's visible Startup shortcut. Never alter an unrelated shortcut.
internal static class Logon {
    const string Name="三语通引擎.lnk";
    internal static string Folder { get {
        string path=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if(String.IsNullOrEmpty(path))throw new IOException("无法定位当前用户的启动文件夹。");
        return path;
    }}
    internal static string Engine { get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"SanyuTong","Sanyu.exe");} }
    internal static bool Enabled(){return ReadOrChange(Folder,Engine,null);}
    internal static void Set(bool value){ReadOrChange(Folder,Engine,value);}
    internal static bool ReadOrChange(string folder,string engine,bool? change){
        string file=Path.Combine(folder,Name);
        bool exists=File.Exists(file);
        if(!exists && change!=true)return false;
        if(exists && (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("启动项是链接，未更改。");
        if(change==true){
            if(!File.Exists(engine))throw new FileNotFoundException("未找到已安装的三语通引擎。",engine);
            Directory.CreateDirectory(folder);
        }
        object shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)),shortcut=null;
        try{
            shortcut=((dynamic)shell).CreateShortcut(file);
            dynamic link=shortcut;
            if(exists){
                bool own=String.Equals((string)link.TargetPath,engine,StringComparison.OrdinalIgnoreCase) && (string)link.Arguments=="--quiet";
                if(!own){if(change==true)throw new IOException("启动文件夹中已有同名快捷方式，未覆盖。");return false;}
                if(change==false){File.Delete(file);return false;}
                return true;
            }
            link.TargetPath=engine;link.Arguments="--quiet";
            link.WorkingDirectory=Path.GetDirectoryName(engine);
            link.Description="登录 Windows 后在托盘运行三语通";
            link.Save();
            if(!File.Exists(file))throw new IOException("未能保存启动快捷方式。");
            return true;
        }finally{
            if(shortcut!=null)Marshal.ReleaseComObject(shortcut);
            Marshal.ReleaseComObject(shell);
        }
    }
}
}
