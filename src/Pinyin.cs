using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Sanyu {
// Pinned to librime 1.18, Windows x64, with UTF-8 paths. All calls are serialized.
internal sealed class Pinyin : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Traits {
        public int size;
        public IntPtr shared, user, name, code, version, app, modules;
        public int logLevel;
        public IntPtr log, prebuilt, staging;
    }
    [StructLayout(LayoutKind.Sequential)] struct Context {
        public int size, pad, length, cursor, start, end;
        public IntPtr preedit;
        public int pageSize, page, last, highlight, count;
        public IntPtr items, keys, preview, labels;
    }
    [DllImport("rime.dll")] static extern void RimeSetup(ref Traits t);
    [DllImport("rime.dll")] static extern void RimeInitialize(ref Traits t);
    [DllImport("rime.dll")] static extern void RimeFinalize();
    [DllImport("rime.dll")] static extern IntPtr RimeCreateSession();
    [DllImport("rime.dll")] static extern int RimeSelectSchema(IntPtr id,string schema);
    [DllImport("rime.dll")] static extern void RimeClearComposition(IntPtr id);
    [DllImport("rime.dll")] static extern int RimeProcessKey(IntPtr id,int key,int modifier);
    [DllImport("rime.dll")] static extern int RimeGetContext(IntPtr id,ref Context c);
    [DllImport("rime.dll")] static extern int RimeFreeContext(ref Context c);
    [DllImport("rime.dll")] static extern int RimeDestroySession(IntPtr id);
    readonly List<IntPtr> allocated=new List<IntPtr>();
    readonly object gate=new object();
    IntPtr session; bool initialized, disposed;
    IntPtr Str(string s){var b=Encoding.UTF8.GetBytes(s+"\0");var p=Marshal.AllocHGlobal(b.Length);Marshal.Copy(b,0,p,b.Length);allocated.Add(p);return p;}
    static string Read(IntPtr p){if(p==IntPtr.Zero)return "";int n=0;while(n<4096 && Marshal.ReadByte(p,n)!=0)n++;var b=new byte[n];Marshal.Copy(p,b,0,n);return Encoding.UTF8.GetString(b);}
    internal Pinyin(string user){
        string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Rime");
        Directory.CreateDirectory(user);
        if(!File.Exists(Path.Combine(dir,"build","pinyin_simp.table.bin")))throw new IOException("Rime 词库缺失");
        var t=new Traits {size=Marshal.SizeOf(typeof(Traits))-4,shared=Str(dir),user=Str(user),name=Str("Sanyu"),code=Str("sanyu"),version=Str("1"),app=Str("rime.sanyu"),logLevel=3,log=Str(""),prebuilt=Str(Path.Combine(dir,"build")),staging=Str(Path.Combine(dir,"build"))};
        RimeSetup(ref t);RimeInitialize(ref t);initialized=true;
        session=RimeCreateSession();
        if(session==IntPtr.Zero || RimeSelectSchema(session,"pinyin_simp")==0){Dispose();throw new IOException("Rime 初始化失败");}
    }
    public void Dispose(){lock(gate){if(disposed)return;disposed=true;if(session!=IntPtr.Zero)RimeDestroySession(session);if(initialized)RimeFinalize();foreach(var p in allocated)Marshal.FreeHGlobal(p);}}
    internal sealed class Result {public string Split;public string[] Options;}
    internal Result Decode(string raw){lock(gate){
        if(disposed)throw new ObjectDisposedException("Rime");
        var keys=Regex.Replace(raw.Trim().ToLowerInvariant().Replace('ü','v'),@"\s+", "'");
        if(!Regex.IsMatch(keys,"^[a-z']{1,100}$"))return new Result {Options=new string[0],Split=""};
        RimeClearComposition(session);
        try{
            foreach(char ch in keys) if(RimeProcessKey(session,ch,0)==0)return new Result{Options=new string[0],Split=""};
            Context c=new Context{size=Marshal.SizeOf(typeof(Context))-4};
            if(RimeGetContext(session,ref c)==0)throw new IOException("Rime 候选不可用");
            try{
                var split=Read(c.preedit);var result=new List<string>();
                for(int i=0;i<c.count;i++){
                    string text=Read(Marshal.ReadIntPtr(c.items,i*3*IntPtr.Size));
                    if(!String.IsNullOrEmpty(text)&&!result.Contains(text))result.Add(text);
                }
                return new Result{Split=split,Options=result.ToArray()};
            } finally {RimeFreeContext(ref c);}
        }finally{RimeClearComposition(session);}
    }}
}
}
