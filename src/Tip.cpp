#include "Edit.h"
#include "HostList.h"
HMODULE module=nullptr;
LONG objects=0;
struct Service final:ProcessorEx,ITfKeyEventSink,ITfThreadMgrEventSink,ITfThreadFocusSink,Counted {
    LIFETIME()
    Ref<ITfThreadMgr> mgr;Ref<ITfContext> composing;
    DWORD events=TF_INVALID_COOKIE,focus=TF_INVALID_COOKIE;
    TfClientId tid=0;bool browsing=false,advised=false,down[256]{},pending=false;
    int requested=-1,delayedCycles=0;
    HWND origin=nullptr;ULONGLONG since=0;Panel panel;Channel link;
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** pp) override{
        if(!pp)return E_POINTER;*pp=nullptr;
        if(id==IID_IUnknown||id==IID_ITfTextInputProcessor)*pp=static_cast<ITfTextInputProcessor*>(this);
        if(id==TipExId)*pp=static_cast<ProcessorEx*>(this);
        if(id==IID_ITfKeyEventSink)*pp=static_cast<ITfKeyEventSink*>(this);
        if(id==IID_ITfThreadMgrEventSink)*pp=static_cast<ITfThreadMgrEventSink*>(this);
        if(id==IID_ITfThreadFocusSink)*pp=static_cast<ITfThreadFocusSink*>(this);
        if(!*pp)return E_NOINTERFACE;AddRef();return S_OK;
    }
    Ref<ITfUIElementMgr> ui;
    Ref<CandidateView> candidates;
    DWORD element=0;
    bool inBegin=false,hostRequired=false,localPanel=false;
    void endCandidates(){
        localPanel=false;
        if(!candidates)return;
        DWORD id=element;
        candidates->detach();candidates.reset();
        if(ui)ui->EndUIElement(id);
    }
    bool beginCandidates(){
        if(!ui||localPanel||candidates)return true;
        if(inBegin||!composing)return false;
        Ref<ITfUIElementMgr> manager;manager.retain(ui.p);
        Ref<CandidateView> view;view.p=new CandidateView();
        if(FAILED(composing->GetDocumentMgr(&view->doc.p))||!view->doc)return false;
        view->snapshot(panel);
        BOOL show=TRUE;DWORD id=0;
        inBegin=true;
        HRESULT hr=manager->BeginUIElement(view.p,&show,&id);
        inBegin=false;
        // An ordinary text field may not implement the optional UI manager.
        // Never show a fallback popup if the application requires UI elements.
        if(hr!=S_OK){
            if(hostRequired||!composing||!ui||origin!=GetFocus())return false;
            localPanel=true;
            return true;
        }
        if(!composing||!ui||origin!=GetFocus()){
            view->detach();manager->EndUIElement(id);return false;
        }
        candidates.retain(view.p);element=id;
        view->panel=&panel;view->visible=!!show;
        return true;
    }
    void display(){
        if(!ui||localPanel){panel.display();return;}
        if(!candidates)return;
        candidates->snapshot(panel);
        if(candidates->visible)panel.display();
        ui->UpdateUIElement(element);
    }
    void cancel(){
        link.close();panel.kind.clear();pending=browsing=false;panel.hide();panel.reset();
        requested=panel.lang=-1;delayedCycles=0;panel.tone.clear();panel.raw.clear();panel.split.clear();panel.translated.clear();panel.notice.clear();origin=nullptr;composing.reset();endCandidates();
    }
    void lost(){cancel();std::fill_n(down,256,false);}
    HRESULT STDMETHODCALLTYPE Activate(ITfThreadMgr* m,TfClientId id) override {
        return ActivateEx(m,id,0);
    }
    HRESULT STDMETHODCALLTYPE ActivateEx(ITfThreadMgr* m,TfClientId id,DWORD flags) override {
        if(!m||mgr)return E_INVALIDARG;
        Ref<ITfThreadMgrEx> ex;DWORD activeFlags=0;
        if(ex.from(m,IID_ITfThreadMgrEx)&&SUCCEEDED(ex->GetActiveFlags(&activeFlags)))flags|=activeFlags;
        if(flags&TF_TMF_SECUREMODE)return E_ACCESSDENIED;
        // Applications can subscribe to candidate updates even without the
        // UI-only flag. Negotiate ownership for every composition.
        hostRequired=(flags&TF_TMF_UIELEMENTENABLEDONLY)!=0;
        if(!ui.from(m,ElementMgrId)&&hostRequired)return E_NOINTERFACE;
        mgr.retain(m);tid=id;Ref<ITfKeystrokeMgr> keys;Ref<ITfSource> s;
        if(!keys.from(m,IID_ITfKeystrokeMgr)||!s.from(m,IID_ITfSource)){Deactivate();return E_NOINTERFACE;}
        HRESULT hr=s->AdviseSink(IID_ITfThreadMgrEventSink,static_cast<ITfThreadMgrEventSink*>(this),&events);
        if(FAILED(hr)){Deactivate();return hr;}
        hr=s->AdviseSink(IID_ITfThreadFocusSink,static_cast<ITfThreadFocusSink*>(this),&focus);
        if(FAILED(hr)){Deactivate();return hr;}
        hr=keys->AdviseKeyEventSink(id,this,TRUE);
        if(FAILED(hr)){Deactivate();return hr;}
        advised=true;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Deactivate() override {
        lost();if(panel.window){DestroyWindow(panel.window);panel.window=nullptr;}
        Ref<ITfKeystrokeMgr> keys;Ref<ITfSource> s;
        if(advised&&keys.from(mgr.p,IID_ITfKeystrokeMgr))keys->UnadviseKeyEventSink(tid);
        advised=false;
        if(s.from(mgr.p,IID_ITfSource)){
            if(events!=TF_INVALID_COOKIE)s->UnadviseSink(events);
            if(focus!=TF_INVALID_COOKIE)s->UnadviseSink(focus);
        }
        events=focus=TF_INVALID_COOKIE;ui.reset();mgr.reset();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnSetFocus(BOOL first) override{if(!first)lost();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnSetFocus(ITfDocumentMgr*,ITfDocumentMgr*) override{lost();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnInitDocumentMgr(ITfDocumentMgr*) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE OnUninitDocumentMgr(ITfDocumentMgr*) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE OnPushContext(ITfContext*) override{lost();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnPopContext(ITfContext*) override{lost();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnSetThreadFocus() override{return S_OK;}
    HRESULT STDMETHODCALLTYPE OnKillThreadFocus() override{lost();return S_OK;}
    bool allowed(ITfContext* c){
        if(!c||!mgr||blockedWindow(GetFocus()))return false;
        TF_STATUS status{};if(FAILED(c->GetStatus(&status))||(status.dwDynamicFlags&TF_SD_READONLY))return false;
        if(disabled(c,GUID_COMPARTMENT_KEYBOARD_DISABLED)||disabled(c,GUID_COMPARTMENT_EMPTYCONTEXT))return false;
        Ref<ITfDocumentMgr> doc;Ref<ITfContext> top;
        return SUCCEEDED(mgr->GetFocus(&doc.p))&&doc&&SUCCEEDED(doc->GetTop(&top.p))&&top.p==c;
    }
    HRESULT edit(ITfContext* c,const wstring& text=L""){
        Ref<Edit> action;action.p=new Edit(c,text);HRESULT result=E_FAIL;
        HRESULT hr=c->RequestEditSession(tid,action.p,TF_ES_SYNC|(text.empty()?TF_ES_READ:TF_ES_READWRITE),&result);
        if(hr!=S_OK)return hr;
        if(result==S_OK&&text.empty()){
            if(action->placed)panel.anchor=action->caret;
            else {
                POINT pos{};auto w=GetFocus();
                if(GetCaretPos(&pos)&&w)ClientToScreen(w,&pos);else GetCursorPos(&pos);
                panel.anchor={pos.x,pos.y,pos.x+1,pos.y+20};
            }
        }
        return result;
    }
    static LRESULT CALLBACK Proc(HWND hwnd,UINT msg,WPARAM wp,LPARAM lp){
        auto self=reinterpret_cast<Service*>(GetWindowLongPtr(hwnd,GWLP_USERDATA));
        if(!self)return DefWindowProc(hwnd,msg,wp,lp);
        if(msg==WM_MOUSEACTIVATE)return MA_NOACTIVATE;
        if(msg==WM_NCHITTEST)return HTTRANSPARENT;
        if(msg==WM_ERASEBKGND)return 1;
        
        if(msg==WM_TIMER&&wp==1){self->AddRef();try{self->tick();}catch(...){self->cancel();}self->Release();return 0;}
        if(msg==WM_PAINT){PAINTSTRUCT ps{};HDC dc=BeginPaint(hwnd,&ps);try{self->panel.paint(dc);}catch(...){}EndPaint(hwnd,&ps);return 0;}
        if(msg==WM_NCDESTROY){SetWindowLongPtr(hwnd,GWLP_USERDATA,0);self->panel.window=nullptr;}
        return DefWindowProc(hwnd,msg,wp,lp);
    }
    bool ensure(){
        if(panel.window)return true;
        wchar_t name[96];swprintf(name,96,L"SanyuTip.110.Panel.%p",(void*)module);
        WNDCLASS wc{};wc.hInstance=module;wc.lpfnWndProc=Proc;wc.lpszClassName=name;
        if(!RegisterClass(&wc)&&GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)return false;
        panel.window=CreateWindowEx(WS_EX_LAYERED|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE|WS_EX_TOPMOST|WS_EX_TRANSPARENT,name,L"三语通候选",WS_POPUP,0,0,0,0,nullptr,nullptr,module,nullptr);
        if(!panel.window)return false;
        SetWindowLongPtr(panel.window,GWLP_USERDATA,(LONG_PTR)this);return true;
    }
    ULONGLONG retryAt=0;unsigned retries=0;
    void queue(bool browse=false){
        retryAt=70;retries=0;
        browsing=browse;
        link.close();panel.kind.clear();panel.translated.clear();
        panel.notice=L"正在识别拼音…";pending=true;since=GetTickCount64();
        if(browse){pending=false;send();}
        SetTimer(panel.window,1,35,nullptr);display();
    }
    void send(){
        wstring msg=panel.foreignMode?(browsing?L"B":L"T"):L"C";
        if(panel.foreignMode&&!browsing&&requested>=0)msg=std::to_wstring(requested);
        msg+=L"\t"+std::to_wstring(panel.page*Panel::pageSize+panel.sel)+L"\t"+panel.raw+L"\t";
        if(panel.sel<int(panel.zh.size()))msg+=panel.zh.at(panel.sel);

        msg+=L"\t"+std::to_wstring(panel.at)+L"\t"+panel.base;
        if(!link.start(msg)){
            // Only retry a local request before writing any data.
            if(link.retryable() && retries<7 && GetTickCount64()-since<2400){
                retryAt=GetTickCount64()-since+(65u<<std::min(retries,3u));
                ++retries;pending=true;panel.notice=L"正在连接本机引擎…";
            }else{
                pending=false;panel.notice=link.reason();
                if(link.code)panel.notice+=L" ("+std::to_wstring(link.code)+L")";
            }
            display();
        }
    }
    void tick(){
        if(!composing||origin!=GetFocus()||!allowed(composing.p)){lost();return;}
        auto elapsed=GetTickCount64()-since;
        if(panel.raw.empty()){if(elapsed>1200)cancel();return;}
        if(pending&&elapsed>=retryAt){pending=false;send();}
        if(!link.active())return;
        vector<wstring> f;int n=link.read(f);
        if(n==0&&elapsed<88000)return;
        if(n<1||f.size()<2){link.close();panel.notice=L"引擎未响应，按 F8 重试";}
        else if(f[0]==L"C"&&f.size()>=9&&f.size()<=8+Panel::pageSize){
            const int page=_wtoi(f[6].c_str()),total=_wtoi(f[7].c_str());
            const int count=int(f.size())-8;
            if(page!=panel.page||total<1||total>100000||panel.sel>=count||count!=std::min(Panel::pageSize,total-panel.page*Panel::pageSize)){
                link.close();panel.reset();panel.notice=L"候选已变化，请按 F8 刷新";display();return;
            }
            panel.total=total;
            panel.font=std::clamp(_wtoi(f[1].c_str()),14,26);panel.opacity=std::clamp(_wtoi(f[2].c_str()),75,100);
            panel.dark=f[3].find(L"夜")!=wstring::npos;panel.blue=f[3].find(L"湖蓝")!=wstring::npos;
            if(f[4].size()<2||f[4][0]<L'0'||f[4][0]>L'2'){cancel();return;}
            panel.lang=f[4][0]-L'0';panel.tone=f[4].substr(1);panel.split=f[5];panel.zh.assign(f.begin()+8,f.end());
            if(panel.foreignMode&&!browsing){
                if(requested>=0&&requested!=panel.lang){link.close();panel.notice=L"设置已变化，请按 F8 刷新";display();return;}
                requested=-1;
                if(delayedCycles){requested=panel.lang=(panel.lang+delayedCycles)%3;delayedCycles=0;panel.tone.clear();queue();return;}
            }
            panel.notice=!panel.foreignMode?L"中文模式   ·   Ctrl + ; 切回译文":browsing?L"按数字选词后翻译，空格选本页首项":L"正在翻译…";
            if(!panel.foreignMode||browsing)link.close();
        }else{
            link.close();
            if(f[0]==L"R"&&f.size()==3&&panel.foreignMode&&panel.sel<int(panel.zh.size())&&f[1].size()<=1200){
                panel.translated=f[1];panel.notice.clear();panel.kind=f[2]==L"常用句"?L"常用句":L"AI";
            }
            else {
                if(f[0]==L"E"&&(panel.zh.empty()||f[1].find(L"候选已变化")!=wstring::npos)){panel.reset();browsing=false;}
                panel.notice=f[1];
            }
        }
        display();
    }
    static bool pressed(int code){return (GetKeyState(code)&0x8000)!=0;}
    static bool toggle(WPARAM k){return k==VK_OEM_1&&pressed(VK_CONTROL)&&!pressed(VK_MENU)&&!pressed(VK_SHIFT);}
    wchar_t punctuation(WPARAM k)const{
        if(pressed(VK_SHIFT))return k==VK_OEM_2?L'?':k=='1'?L'!':0;
        return k==VK_OEM_7?L'\'':k==VK_OEM_COMMA?L',':k==VK_OEM_PERIOD?L'.':0;
    }
    static int direction(WPARAM k){
        if(pressed(VK_SHIFT))return 0;
        if(k==VK_NEXT||k==VK_OEM_PLUS)return 1;
        if(k==VK_PRIOR||k==VK_OEM_MINUS)return -1;
        return 0;
    }
    bool wants(WPARAM k){
        if(pressed(VK_LWIN)||pressed(VK_RWIN))return false;
        if(toggle(k))return true;
        if(pressed(VK_CONTROL)||pressed(VK_MENU))return false;
        if(!pressed(VK_SHIFT)&&k>='A'&&k<='Z'&&!(GetKeyState(VK_CAPITAL)&1)){
            if(!panel.raw.empty())return true;
            HANDLE ready=OpenEventW(SYNCHRONIZE,FALSE,L"Local\\SanyuTIP.110.Ready");
            if(!ready)return false;
            bool ok=WaitForSingleObject(ready,0)==WAIT_OBJECT_0;CloseHandle(ready);return ok;
        }
        if(panel.raw.empty())return false;
        if(!pressed(VK_SHIFT)&&k==VK_F6&&panel.foreignMode)return true;
        if(!pressed(VK_SHIFT)&&(k==VK_LEFT||k==VK_RIGHT))return true;
        return punctuation(k)||k==VK_BACK||k==VK_ESCAPE||k==VK_SPACE||k==VK_F8||k==VK_RETURN||direction(k)||(!pressed(VK_SHIFT)&&k>='1'&&k<='9');
    }
    bool process(ITfContext* c,WPARAM k,LPARAM lp){
        if(composing&&(composing.p!=c||GetFocus()!=origin))lost();
        if(!wants(k)){if(k!=VK_CONTROL&&k!=VK_SHIFT&&k!=VK_MENU)cancel();return false;}
        if(!allowed(c)||edit(c)!=S_OK||!ensure()){lost();return false;}
        if(!composing){composing.retain(c);origin=GetFocus();}
        if(!beginCandidates()){lost();return false;}
        if(toggle(k)){
            requested=-1;delayedCycles=0;panel.reset();if(!(lp&(1LL<<30)))panel.foreignMode=!panel.foreignMode;
            queue();if(panel.raw.empty()){panel.notice=panel.foreignMode?L"已切换为译文输出":L"已切换为中文输出";display();}return true;
        }
        if(k==VK_ESCAPE){cancel();return true;}
        if(k==VK_F6){
            if(lp&(1LL<<30))return true;
            // Coalesce rapid presses and preserve the selected row / character edit.
            if(panel.lang<0){delayedCycles=(delayedCycles+1)%3;if(!link.active()&&!pending)queue();return true;}
            requested=panel.lang=(panel.lang+1)%3;panel.tone.clear();
            queue();panel.notice=L"正在切换语言…";display();return true;
        }
        if(k==VK_LEFT||k==VK_RIGHT){
            int n=panel.editable();
            if(n){
                int next=k==VK_LEFT?(panel.at<=1?n:panel.at-1):(panel.at>=n?1:panel.at+1);
                auto source=panel.zh[panel.sel];panel.reset();panel.base=source;panel.at=next;
                queue(true);
            }
            return true;
        }
        int delta=direction(k);
        if(delta){
            int target=panel.page+delta;
            if(target>=0&&target<panel.pages()){
                panel.page=target;panel.zh.clear();panel.sel=0;
                queue(true);
            }
            return true;
        }
        if(k==VK_SPACE||k==VK_RETURN){
            if(lp&(1LL<<30))return true;
            if(k==VK_SPACE&&panel.foreignMode&&browsing){if(!panel.zh.empty())queue();return true;}
            wstring text;
            if(k==VK_RETURN)text=panel.raw;
            else if(panel.foreignMode)text=panel.translated;
            else if(panel.sel<int(panel.zh.size()))text=panel.zh[panel.sel];
            if(!text.empty()){
                if(edit(c,text)==S_OK)cancel();
                else {panel.translated.clear();panel.notice=L"当前输入框未接受文字，Esc 取消";display();}
            }
            return true;
        }
        if(k==VK_F8){if(!(lp&(1LL<<30)))queue();return true;}
        auto mark=punctuation(k);
        if(!mark&&k>='1'&&k<='9'){
            int i=int(k-'1');if(i<int(panel.zh.size())){panel.sel=i;if(panel.foreignMode)queue();else display();}return true;
        }
        if(k==VK_BACK)panel.raw.pop_back();
        else if(panel.raw.size()<100)panel.raw+=mark?mark:wchar_t(L'a'+k-'A');
        panel.split.clear();panel.reset();
        if(panel.raw.empty())cancel();else queue();return true;
    }
    HRESULT STDMETHODCALLTYPE OnTestKeyDown(ITfContext* c,WPARAM k,LPARAM,BOOL* eat) override{
        if(!eat)return E_POINTER;*eat=FALSE;
        try{
            if(!wants(k)){if(k!=VK_CONTROL&&k!=VK_SHIFT&&k!=VK_MENU)cancel();return S_OK;}
            if(allowed(c)&&edit(c)==S_OK)*eat=TRUE;else lost();
        }catch(...){cancel();}return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnKeyDown(ITfContext* c,WPARAM k,LPARAM lp,BOOL* eat) override{
        if(!eat)return E_POINTER;*eat=FALSE;
        try{*eat=process(c,k,lp);if(k<256)down[k]=*eat;}catch(...){cancel();}return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnTestKeyUp(ITfContext*,WPARAM k,LPARAM,BOOL* eat) override{if(!eat)return E_POINTER;*eat=k<256&&down[k];return S_OK;}
    HRESULT STDMETHODCALLTYPE OnKeyUp(ITfContext*,WPARAM k,LPARAM,BOOL* eat) override{if(!eat)return E_POINTER;*eat=k<256&&down[k];if(k<256)down[k]=false;return S_OK;}
    HRESULT STDMETHODCALLTYPE OnPreservedKey(ITfContext*,REFGUID,BOOL* eat) override{if(!eat)return E_POINTER;*eat=FALSE;return S_OK;}
};
HRESULT NewTip(REFIID id,void** out){try{auto tip=new Service();HRESULT hr=tip->QueryInterface(id,out);tip->Release();return hr;}catch(...){return E_OUTOFMEMORY;}}
