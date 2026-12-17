#pragma once
#include "Shared.h"
inline vector<wstring> fields(const wstring& s){
    vector<wstring> list;size_t i=0;
    for(;;){auto end=s.find(L'\t',i);list.push_back(s.substr(i,end-i));if(end==wstring::npos)break;i=end+1;}
    return list;
}
struct Channel {
    HANDLE h=INVALID_HANDLE_VALUE;
    ~Channel(){close();}
    void close(){if(h!=INVALID_HANDLE_VALUE){CloseHandle(h);h=INVALID_HANDLE_VALUE;}}
    bool active()const{return h!=INVALID_HANDLE_VALUE;}
    enum class State { Ready, Offline, Busy, Access, Identity, Mode, Write, Other };
    State state=State::Offline;
    DWORD code=0;
    bool fail(State s,DWORD n){state=s;code=n;close();return false;}
    bool retryable()const{return state==State::Offline||state==State::Busy;}
    wstring reason()const{
        switch(state){
        case State::Offline:return L"引擎未连接 · 请检查托盘后按 F8";
        case State::Busy:return L"引擎连接繁忙 · F8 重试";
        case State::Access:return L"此窗口无权连接 · 请在普通窗口测试";
        case State::Identity:return L"引擎路径或会话不匹配 · 请选择三语通 1.0.0";
        case State::Mode:return L"连接模式不兼容 · F8 重试";
        case State::Write:return L"请求未发送 · F8 重试";
        default:return L"连接失败 · F8 重试";
        }
    }
    bool start(const wstring& packet){
        close();code=0;DWORD session=0;
        if(!ProcessIdToSessionId(GetCurrentProcessId(),&session))return fail(State::Identity,GetLastError());
        const wstring name=L"\\\\.\\pipe\\SanyuTip.100."+std::to_wstring(session);
        h=CreateFileW(name.c_str(),GENERIC_READ|GENERIC_WRITE,0,nullptr,OPEN_EXISTING,SECURITY_SQOS_PRESENT|SECURITY_IDENTIFICATION,nullptr);
        if(!active()){
            auto e=GetLastError();return fail(e==ERROR_ACCESS_DENIED?State::Access:e==ERROR_FILE_NOT_FOUND?State::Offline:
                (e==ERROR_PIPE_BUSY||e==ERROR_NO_DATA||e==ERROR_PIPE_NOT_CONNECTED||e==ERROR_BROKEN_PIPE)?State::Busy:State::Other,e);
        }
        // Never send input unless the pipe belongs to the engine beside this verified client.
        ULONG pid=0; DWORD other=0;wchar_t image[1024]{};DWORD len=1024;
        if(!GetNamedPipeServerProcessId(h,&pid)||!ProcessIdToSessionId(pid,&other))return fail(State::Identity,GetLastError());
        if(other!=session)return fail(State::Identity,0);
        HANDLE proc=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
        if(!proc)return fail(State::Access,GetLastError());
        const BOOL ok=QueryFullProcessImageName(proc,0,image,&len);DWORD e=ok?0:GetLastError();CloseHandle(proc);
        if(!ok)return fail(State::Access,e);
        auto dll=modulePath();auto slash=dll.find_last_of(L'\\');
        if(slash==wstring::npos||_wcsicmp(image,(dll.substr(0,slash+1)+L"Sanyu.exe").c_str())!=0)return fail(State::Identity,0);
        DWORD mode=PIPE_READMODE_MESSAGE|PIPE_NOWAIT,written=0,bytes=DWORD(packet.size()*2);
        if(!SetNamedPipeHandleState(h,&mode,nullptr,nullptr))return fail(State::Mode,GetLastError());
        if(!WriteFile(h,packet.data(),bytes,&written,nullptr))return fail(State::Write,GetLastError());
        if(written!=bytes)return fail(State::Write,ERROR_WRITE_FAULT);
        state=State::Ready;return true;
    }
    int read(vector<wstring>& out){
        DWORD n=0;if(!PeekNamedPipe(h,nullptr,0,nullptr,&n,nullptr))return -1;if(!n)return 0;
        wchar_t data[4096];if(!ReadFile(h,data,sizeof(data),&n,nullptr)||!n||n%2)return -1;
        out=fields(wstring(data,n/2));return 1;
    }
};
// A nonactivating TSF candidate strip, never a separate text input control.
struct Panel {
    static constexpr int pageSize=9;
    int page=0,total=0;
    int pages()const{return (total+pageSize-1)/pageSize;}
    int at=0;wstring base;
    void reset(){zh.clear();page=total=sel=at=0;base.clear();}
    int editable()const{
        if(sel>=int(zh.size())||split.empty()||raw.find_first_of(L",.?!")!=wstring::npos)return 0;
        const auto& s=zh[sel];int count=int(s.size())-(!s.empty()&&s.back()==L'？');
        if(count<2)return 0;
        int n=0;bool mid=false;
        for(auto c:split){if(c==L' '||c==L'\''){mid=false;continue;}if(c<L'a'||c>L'z')return 0;if(!mid)++n;mid=true;}
        return n==count?count:0;
    }
    wstring heading()const{
        if(split.empty())return raw;
        if(!at)return split;
        int n=0;bool mid=false;wstring s;
        for(auto c:split){
            if(c==L' '||c==L'\''){if(mid&&n==at)s+=L"】";mid=false;}
            else if(!mid){mid=true;if(++n==at)s+=L"【";}
            s+=c;
        }
        if(mid&&n==at)s+=L"】";
        return s;
    }
    HWND window=nullptr;RECT anchor{};int font=18,opacity=98,sel=0,dpi=96;
    bool dark=false,blue=false,foreignMode=true;int lang=-1;wstring kind;
    wstring raw,split,tone=L"",translated,notice;vector<wstring> zh;
    int px(int v)const{return MulDiv(v,dpi,96);}
    int extra()const{
        int width=392+(font-14)*9;
        int chars=std::max(10,lang==2?width*3/(2*(font+2)):width/(font+2));
        return std::min<int>(6,int(translated.size())/chars)*(font+9);
    }
    int height()const{return 64+font*2+extra()+(std::max(1,(int)zh.size()))*(font+9);}
    void hide(){if(window){KillTimer(window,1);ShowWindow(window,SW_HIDE);}}
    void display(){
        if(!window)return;
        MONITORINFO mi{sizeof(mi)};GetMonitorInfo(MonitorFromRect(&anchor,MONITOR_DEFAULTTONEAREST),&mi);auto r=mi.rcWork;
        dpi=GetDpiForWindow(window);if(!dpi)dpi=96;
        int w=std::min<int>(r.right-r.left,px(422+(font-14)*9)),h=px(height());
        int y=anchor.bottom+px(6);if(y+h>r.bottom)y=anchor.top-h-px(6);
        int x=std::max<int>(r.left,std::min<int>(r.right-w,anchor.left));y=std::max<int>(r.top,std::min<int>(r.bottom-h,y));
        HRGN region=CreateRoundRectRgn(0,0,w+1,h+1,px(22),px(22));if(!SetWindowRgn(window,region,FALSE))DeleteObject(region);
        SetLayeredWindowAttributes(window,0,BYTE(opacity*255/100),LWA_ALPHA);
        SetWindowPos(window,HWND_TOPMOST,x,y,w,h,SWP_NOACTIVATE|SWP_SHOWWINDOW|SWP_NOOWNERZORDER);
        InvalidateRect(window,nullptr,FALSE);
    }
    void paint(HDC target){
        RECT box{};GetClientRect(window,&box);int w=box.right,h=box.bottom;if(!w||!h)return;
        HDC dc=CreateCompatibleDC(target);HBITMAP bm=CreateCompatibleBitmap(target,w,h);auto prev=SelectObject(dc,bm);
        COLORREF bg=dark?RGB(24,33,45):RGB(255,255,255),ink=dark?RGB(243,246,250):RGB(23,43,56),muted=dark?RGB(185,200,215):RGB(83,103,119);
        COLORREF accent=blue?(dark?RGB(148,205,255):RGB(21,84,169)):(dark?RGB(128,229,210):RGB(8,108,100));
        COLORREF tint=blue?(dark?RGB(31,60,95):RGB(229,241,255)):(dark?RGB(17,70,68):RGB(227,247,242));
        auto fill=[&](RECT r,COLORREF color){auto b=CreateSolidBrush(color);FillRect(dc,&r,b);DeleteObject(b);};
        auto text=[&](const wstring& s,int l,int t,int right,int bottom,int size,COLORREF color,bool bold=false,bool translatedText=false,bool alignRight=false){
            RECT r{l,t,right,bottom};auto f=CreateFont(-px(size),0,0,0,bold?600:400,0,0,0,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,translatedText?(lang==0?L"Malgun Gothic":lang==1?L"Yu Gothic UI":L"Segoe UI"):L"Microsoft YaHei UI");
            auto old=SelectObject(dc,f);SetTextColor(dc,color);DrawText(dc,s.c_str(),int(s.size()),&r,(translatedText?DT_WORDBREAK|DT_EDITCONTROL:DT_SINGLELINE|DT_VCENTER)|DT_NOPREFIX|DT_END_ELLIPSIS|(alignRight?DT_RIGHT:0));SelectObject(dc,old);DeleteObject(f);
        };
        fill(box,bg);SetBkMode(dc,TRANSPARENT);int edge=px(14),row=px(font+9),y=px(5);
        text(foreignMode?(lang==0?L"韩":lang==1?L"日":lang==2?L"英":L"译"):L"中",edge,y,px(44),y+row,font,accent,true);
        bool many=pages()>1;
        text(heading(),px(45),y,w-edge-(many?px(146):0),y+row,font,ink);
        if(many){
            auto label=std::to_wstring(page+1)+L" / "+std::to_wstring(pages())+L" 页   ·   "+std::to_wstring(total)+L" 项";
            text(label,w-edge-px(144),y,w-edge,y+row,13,accent,true,false,true);
        }
        y+=row;for(size_t i=0;i<zh.size();i++){
            bool selected=int(i)==sel;if(selected)fill({px(6),y,w-px(6),y+row},tint);
            text(std::to_wstring(i+1),edge,y,px(42),y+row,font-2,selected?accent:muted,true);
            text(zh[i],px(44),y,w-edge,y+row,font,selected?accent:ink,selected);
            y+=row;
        }
        if(zh.empty()){text(L"三语通 1.0.0   ·   "+tone,edge,y,w-edge,y+row,14,muted);y+=row;}
        text(translated.empty()?notice:translated,edge,y+px(3),w-edge,h-px(27),translated.empty()?14:font+1,translated.empty()?muted:accent,!translated.empty(),!translated.empty());
        text(wstring(L"F6 换语言  ·  ")+tone+(kind.empty()?L"":L"  ·  "+kind),edge,h-px(28),w/2-px(16),h-px(4),12,muted);
        const wchar_t* help=editable()?(many?L"← → 改字   - / = 翻页   1–9 选   空格确认":L"← → 改字    数字选词    空格上屏"):(many?L"- / = 翻页    1–9 选词    空格上屏":L"数字选词    空格上屏    Esc 取消");
        text(help,w/2-px(16),h-px(28),w-edge,h-px(4),12,muted,false,false,true);
        BitBlt(target,0,0,w,h,dc,0,0,SRCCOPY);SelectObject(dc,prev);DeleteObject(bm);DeleteDC(dc);
    }
};
