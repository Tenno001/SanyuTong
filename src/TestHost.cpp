#include "HostUI.h"
#include <cstdio>
#include <cstdlib>
// Minimal, in-memory ITextStoreACP. Only msctf.dll talks to this store; no injected input.
struct Store final:ITextStoreACP {
    LIFETIME()
    Ref<ITextStoreACPSink> sink;wstring value;LONG start=0,end=0;HWND hwnd=nullptr;bool ro=false,reject=false;
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** pp) override{
        *pp=nullptr;if(id!=IID_IUnknown&&id!=IID_ITextStoreACP)return E_NOINTERFACE;
        *pp=static_cast<ITextStoreACP*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE AdviseSink(REFIID id,IUnknown* p,DWORD) override{return sink.from(p,id)?S_OK:E_NOINTERFACE;}
    HRESULT STDMETHODCALLTYPE UnadviseSink(IUnknown*) override{sink.reset();return S_OK;}
    HRESULT STDMETHODCALLTYPE RequestLock(DWORD flags,HRESULT* hr) override{if(!sink)return E_FAIL;*hr=sink->OnLockGranted(flags);return S_OK;}
    HRESULT STDMETHODCALLTYPE GetStatus(TS_STATUS* s) override{s->dwDynamicFlags=ro?TS_SD_READONLY:0;s->dwStaticFlags=TS_SS_NOHIDDENTEXT;return S_OK;}
    HRESULT STDMETHODCALLTYPE QueryInsert(LONG a,LONG b,ULONG,LONG* x,LONG* y) override{*x=a;*y=b;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetSelection(ULONG,ULONG n,TS_SELECTION_ACP* ss,ULONG* fetched) override{*fetched=n?1:0;if(n)ss[0]={start,end,{TS_AE_END,FALSE}};return S_OK;}
    HRESULT STDMETHODCALLTYPE SetSelection(ULONG n,const TS_SELECTION_ACP* ss) override{if(!n)return E_FAIL;start=ss->acpStart;end=ss->acpEnd;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetText(LONG a,LONG b,WCHAR* p,ULONG cap,ULONG* size,TS_RUNINFO* out,ULONG runs,ULONG* used,LONG* next) override{
        if(b<0)b=LONG(value.size());if(reject||a<0||b<a||b>LONG(value.size()))return E_FAIL;
        ULONG len=p?std::min<ULONG>(cap,b-a):ULONG(b-a);if(p)wmemcpy(p,value.data()+a,len);
        if(size)*size=p?len:0;if(next)*next=a+len;if(used)*used=(runs&&len)?1:0;if(runs&&len)*out={len,TS_RT_PLAIN};return S_OK;
    }
    HRESULT STDMETHODCALLTYPE SetText(DWORD,LONG a,LONG b,const WCHAR* p,ULONG len,TS_TEXTCHANGE* delta) override{
        if(reject||a<0||b<a||b>LONG(value.size()))return E_FAIL;
        value.replace(a,b-a,p,len);start=end=a+len;if(delta)*delta={a,b,end};return S_OK;
    }
    HRESULT STDMETHODCALLTYPE InsertTextAtSelection(DWORD flags,const WCHAR* p,ULONG len,LONG* a,LONG* b,TS_TEXTCHANGE* delta) override{
        if(a)*a=start;if(b)*b=start+len;if(flags&TS_IAS_QUERYONLY)return S_OK;return SetText(0,start,end,p,len,delta);
    }
    HRESULT STDMETHODCALLTYPE GetFormattedText(LONG,LONG,IDataObject**) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetEmbedded(LONG,REFGUID,REFIID,IUnknown**) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE QueryInsertEmbedded(const GUID*,const FORMATETC*,BOOL* b) override{*b=FALSE;return S_OK;}
    HRESULT STDMETHODCALLTYPE InsertEmbedded(DWORD,LONG,LONG,IDataObject*,TS_TEXTCHANGE*) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE InsertEmbeddedAtSelection(DWORD,IDataObject*,LONG*,LONG*,TS_TEXTCHANGE*) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE RequestSupportedAttrs(DWORD,ULONG,const TS_ATTRID*) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE RequestAttrsAtPosition(LONG,ULONG,const TS_ATTRID*,DWORD) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE RequestAttrsTransitioningAtPosition(LONG,ULONG,const TS_ATTRID*,DWORD) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE FindNextAttrTransition(LONG,LONG limit,ULONG,const TS_ATTRID*,DWORD,LONG* next,BOOL* found,LONG* off) override{*next=limit;*found=FALSE;*off=0;return S_OK;}
    HRESULT STDMETHODCALLTYPE RetrieveRequestedAttrs(ULONG,TS_ATTRVAL*,ULONG* count) override{*count=0;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetEndACP(LONG* p) override{*p=LONG(value.size());return S_OK;}
    HRESULT STDMETHODCALLTYPE GetActiveView(TsViewCookie* v) override{*v=1;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetACPFromPoint(TsViewCookie,const POINT*,DWORD,LONG* p) override{*p=end;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetTextExt(TsViewCookie,LONG,LONG,RECT* r,BOOL* clip) override{*r={135,135,136,155};*clip=FALSE;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetScreenExt(TsViewCookie,RECT* r) override{*r={0,0,800,400};return S_OK;}
    HRESULT STDMETHODCALLTYPE GetWnd(TsViewCookie,HWND* w) override{*w=hwnd;return S_OK;}
};
void check(bool ok,const char* name){printf("%s %s\n",ok?"PASS":"FAIL",name);fflush(stdout);if(!ok)exit(1);}
void hr(HRESULT code,const char* label){if(FAILED(code)){printf("FAILED %s: 0x%08lx\n",label,(long)code);exit(2);}printf("OK %s\n",label);}
void pump(int ms){ULONGLONG until=GetTickCount64()+ms;while(GetTickCount64()<until){MSG msg;while(PeekMessage(&msg,nullptr,0,0,PM_REMOVE)){TranslateMessage(&msg);DispatchMessage(&msg);}Sleep(5);}}
void show(const wstring& text){char buf[8192]{};WideCharToMultiByte(CP_UTF8,0,text.c_str(),-1,buf,sizeof(buf),nullptr,nullptr);printf("COMMIT: %s\n",buf);}
bool latin(const wstring& text){return std::any_of(text.begin(),text.end(),[](wchar_t ch){return (ch>='a'&&ch<='z')||(ch>='A'&&ch<='Z');});}
// TSF will not register a foreground sink for an uninstalled TIP. The harness
// substitutes just that subscription; edit locks, focus, ranges and insertion are real.
struct Harness final:ITfThreadMgr,ITfKeystrokeMgr {
    LIFETIME()
    Ref<ITfThreadMgr> real;Ref<ITfKeyEventSink> keys;
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** pp) override{
        if(id==IID_ITfKeystrokeMgr){*pp=static_cast<ITfKeystrokeMgr*>(this);AddRef();return S_OK;}
        return real->QueryInterface(id,pp);
    }
    HRESULT STDMETHODCALLTYPE Activate(TfClientId *ptid) override{return real->Activate(ptid);}
    HRESULT STDMETHODCALLTYPE Deactivate() override{return real->Deactivate();}
    HRESULT STDMETHODCALLTYPE CreateDocumentMgr(ITfDocumentMgr **ppdim) override{return real->CreateDocumentMgr(ppdim);}
    HRESULT STDMETHODCALLTYPE EnumDocumentMgrs(IEnumTfDocumentMgrs **ppEnum) override{return real->EnumDocumentMgrs(ppEnum);}
    HRESULT STDMETHODCALLTYPE GetFocus(ITfDocumentMgr **ppdimFocus) override{return real->GetFocus(ppdimFocus);}
    HRESULT STDMETHODCALLTYPE SetFocus(ITfDocumentMgr *pdimFocus) override{return real->SetFocus(pdimFocus);}
    HRESULT STDMETHODCALLTYPE AssociateFocus(HWND hwnd, ITfDocumentMgr *pdimNew, ITfDocumentMgr **ppdimPrev) override{return real->AssociateFocus(hwnd, pdimNew, ppdimPrev);}
    HRESULT STDMETHODCALLTYPE IsThreadFocus(WINBOOL *pfThreadFocus) override{return real->IsThreadFocus(pfThreadFocus);}
    HRESULT STDMETHODCALLTYPE GetFunctionProvider(REFCLSID clsid, ITfFunctionProvider **ppFuncProv) override{return real->GetFunctionProvider(clsid, ppFuncProv);}
    HRESULT STDMETHODCALLTYPE EnumFunctionProviders(IEnumTfFunctionProviders **ppEnum) override{return real->EnumFunctionProviders(ppEnum);}
    HRESULT STDMETHODCALLTYPE GetGlobalCompartment(ITfCompartmentMgr **ppCompMgr) override{return real->GetGlobalCompartment(ppCompMgr);}
    HRESULT STDMETHODCALLTYPE AdviseKeyEventSink(TfClientId tid, ITfKeyEventSink *pSink, WINBOOL fForeground) override{keys.retain(pSink);return S_OK;}
    HRESULT STDMETHODCALLTYPE UnadviseKeyEventSink(TfClientId tid) override{keys.reset();return S_OK;}
    HRESULT STDMETHODCALLTYPE GetForeground(CLSID *pclsid) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE TestKeyDown(WPARAM wParam, LPARAM lParam, WINBOOL *pfEaten) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE TestKeyUp(WPARAM wParam, LPARAM lParam, WINBOOL *pfEaten) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE KeyDown(WPARAM wParam, LPARAM lParam, WINBOOL *pfEaten) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE KeyUp(WPARAM wParam, LPARAM lParam, WINBOOL *pfEaten) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetPreservedKey(ITfContext *pic, const TF_PRESERVEDKEY *pprekey, GUID *pguid) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE IsPreservedKey(REFGUID rguid, const TF_PRESERVEDKEY *pprekey, WINBOOL *pfRegistered) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE PreserveKey(TfClientId tid, REFGUID rguid, const TF_PRESERVEDKEY *prekey, const WCHAR *pchDesc, ULONG cchDesc) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE UnpreserveKey(REFGUID rguid, const TF_PRESERVEDKEY *pprekey) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE SetPreservedKeyDescription(REFGUID rguid, const WCHAR *pchDesc, ULONG cchDesc) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetPreservedKeyDescription(REFGUID rguid, BSTR *pbstrDesc) override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE SimulatePreservedKey(ITfContext *pic, REFGUID rguid, WINBOOL *pfEaten) override{return E_NOTIMPL;}
};
// Application-side TSF sink: suppress the TIP's window and read its candidate strings.
struct ChatSink final:ITfUIElementSink {
    LIFETIME()
    ITfUIElementMgr* manager=nullptr;
    int begins=0,ends=0;
    bool hidden=true;
    wstring selected;
    static constexpr GUID sinkId={0xea1ea136,0x19df,0x11d7,{0xa6,0xd2,0,6,0x5b,0x84,0x43,0x5c}};
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {
        if(!out)return E_POINTER;*out=nullptr;if(id!=IID_IUnknown&&id!=sinkId)return E_NOINTERFACE;
        *out=static_cast<ITfUIElementSink*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE BeginUIElement(DWORD,BOOL* show) override {
        if(!show)return E_POINTER;*show=FALSE;++begins;selected.clear();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE UpdateUIElement(DWORD id) override {
        Ref<ITfUIElement> base;Ref<HostList> list;
        if(FAILED(manager->GetUIElement(id,&base.p))||!list.from(base.p,ListId))return E_FAIL;
        BSTR s=nullptr;UINT index=0,count=0;BOOL visible=TRUE;
        if(FAILED(list->GetCount(&count))||FAILED(list->GetSelection(&index))||index>=count||FAILED(list->GetString(index,&s)))return E_FAIL;
        selected.assign(s,SysStringLen(s));SysFreeString(s);
        if(FAILED(list->IsShown(&visible))||visible)hidden=false;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE EndUIElement(DWORD) override {++ends;return S_OK;}
};
int main(){
    SetConsoleOutputCP(CP_UTF8);setvbuf(stdout,nullptr,_IONBF,0);
    hr(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED),"STA");
    auto dll=LoadLibrary(sizeof(void*)==8?L"Sanyu64.dll":L"Sanyu32.dll");check(dll,"load native service");
    auto factory=(decltype(&DllGetClassObject))GetProcAddress(dll,"DllGetClassObject");
    auto unload=(decltype(&DllCanUnloadNow))GetProcAddress(dll,"DllCanUnloadNow");
    {
    Ref<IClassFactory> f;Ref<ITfTextInputProcessor> tip;Ref<ITfKeyEventSink> keys;
    hr(factory(TipClass,IID_IClassFactory,(void**)&f.p),"class factory");
    hr(f->CreateInstance(nullptr,IID_ITfTextInputProcessor,(void**)&tip.p),"create TIP");check(keys.from(tip.p,IID_ITfKeyEventSink),"key sink");
    Ref<ITfThreadMgrEx> mgr;Ref<ITfDocumentMgr> doc;Ref<ITfContext> ctx;Ref<Store> store;store.p=new Store();
    hr(CoCreateInstance(CLSID_TF_ThreadMgr,nullptr,CLSCTX_INPROC_SERVER,IID_ITfThreadMgrEx,(void**)&mgr.p),"Windows TSF manager");
    TfClientId tid;hr(mgr->ActivateEx(&tid,TF_TMAE_NOACTIVATETIP),"initialize TSF without installed services");
    hr(mgr->CreateDocumentMgr(&doc.p),"TSF document");TfEditCookie ec;
    hr(doc->CreateContext(tid,0,store.p,&ctx.p,&ec),"TSF ACP context");hr(doc->Push(ctx.p),"push");hr(mgr->SetFocus(doc.p),"focus");
    Ref<ITfClientId> ids;check(ids.from(mgr.p,IID_ITfClientId),"client ID manager");TfClientId client;hr(ids->GetClientId(TipClass,&client),"TIP client ID");Ref<Harness> harness;harness.p=new Harness();harness->real.retain(mgr.p);hr(tip->Activate(harness.p,client),"activate TIP (test key dispatcher, real Windows TSF store)");check(harness->keys.p==keys.p,"subscribed key sink");
    BYTE state[256]{};SetKeyboardState(state);
    auto key=[&](WPARAM k){for(int tries=0;tries<50;tries++){SetKeyboardState(state);if((GetKeyState(VK_CONTROL)&0x8000)==(state[VK_CONTROL]<<8)&&!(GetKeyState(VK_SHIFT)&0x8000)&&!(GetKeyState(VK_MENU)&0x8000)&&!(GetKeyState(VK_LWIN)&0x8000)&&!(GetKeyState(VK_RWIN)&0x8000)&&!(GetKeyState(VK_CAPITAL)&1))break;Sleep(20);}BOOL eat=FALSE;keys->OnTestKeyDown(ctx.p,k,0,&eat);if(!eat)return false;keys->OnKeyDown(ctx.p,k,0,&eat);BOOL up;keys->OnKeyUp(ctx.p,k,0,&up);return eat!=0;};
    auto input=[&](const char* s){while(*s){auto ch=*s++;if(!key(ch)){printf("Key not processed: %c\n",ch);exit(3);}}};
    auto toggle=[&](){state[VK_CONTROL]=128;SetKeyboardState(state);bool b=key(VK_OEM_1);state[VK_CONTROL]=0;SetKeyboardState(state);check(b,"Ctrl+; toggle");};
    auto confirm=[&](int limit){auto len=store->value.size();for(int i=0;i<limit&&len==store->value.size();i++){pump(120);if(!key(VK_SPACE))break;}auto s=store->value.substr(len);show(s);pump(80);return s;};
    check(!key(VK_SPACE),"idle space passes through");
    input("NIHAO");key(VK_ESCAPE);check(store->value.empty()&&!key(VK_SPACE),"cancel leaves store untouched");
    input("ABC");keys->OnSetFocus(FALSE);check(!key(VK_SPACE),"focus loss clears spelling");keys->OnSetFocus(TRUE);
    toggle();input("WOAINIX");key(VK_BACK);check(confirm(30)==L"我爱你","Chinese commit via TSF + backspace");
    input("WOXIANGMAISHU");pump(480);key('2');check(confirm(30)==L"我想卖书","candidate two");
    input("NIHOA");check(confirm(30)==L"你好","Rime typo correction");
    check(!key(VK_NEXT)&&!key(VK_OEM_PLUS)&&!key(VK_LEFT),"navigation passes through while idle");
    auto choose=[&](const char* s,std::initializer_list<int> seq,const wchar_t* expected,const char* label){
        input(s);pump(285);for(int k:seq){check(key(k),"candidate key handled");pump(160);}check(confirm(25)==expected,label);
    };
    choose("YU",{'7'},L"余","yu: #7");
    choose("YU",{'3'},L"鱼","yu: #3");
    choose("YU",{VK_OEM_PLUS,'2'},L"羽","yu: next page #2");
    choose("SHI",{VK_NEXT,'3'},L"诗","shi: PgDn #3");
    choose("LI",{VK_OEM_PLUS,VK_NEXT,VK_PRIOR,'2'},L"礼","li: paging back");
    choose("YI",{VK_NEXT,VK_NEXT,'4'},L"译","yi: page 3 #4");
    choose("ZHANG",{VK_OEM_MINUS,'9'},L"仗","zhang: first page boundary / digit 9");
    choose("SHIJIE",{VK_NEXT,VK_OEM_MINUS,'2'},L"师姐","phrase: page back with minus");
    choose("SHOUJI",{VK_NEXT,VK_NEXT,'4','9'},L"首集","phrase: short last page boundary and unused digit");
    choose("WOXIANGMAISHU",{VK_LEFT,'3',VK_LEFT,'2'},L"我想卖树","correct two syllables without discarding the sentence");
    choose("NIHAO",{VK_RIGHT,VK_NEXT,'1'},L"倪好","replace first syllable on later page");
    choose("XIAN",{'9'},L"西安","ambiguous syllable boundary");
    input("XI");key(VK_OEM_7);input("AN");check(confirm(20)==L"西安","apostrophe disambiguates");
    input("YU");pump(250);key(VK_NEXT);pump(150);input("MAOQIU");check(confirm(20)==L"羽毛球","typing resets page");
    input("SHI");pump(250);key(VK_NEXT);pump(150);key(VK_BACK);input("I");check(confirm(20)==L"是","backspace resets page");
    input("LI");pump(250);key(VK_NEXT);key(VK_ESCAPE);check(!key(VK_SPACE),"escape during paging clears candidate");
    toggle();
    auto expect=[&](const char* spelling,const wchar_t* expected,const char* description){input(spelling);auto actual=confirm(90);check(actual==expected,description);};
    check(!key(VK_F6),"F6 passes through when idle");
    expect("NIHAO",L"안녕하세요","default Korean greeting");
    input("NIHAO");pump(260);check(key(VK_F6),"F6 switches without retyping");check(confirm(40)==L"こんにちは","Japanese uses the same pinyin");
    expect("XIEXIE",L"ありがとうございます","language saved for next composition");
    input("NIHAO");check(key(VK_F6),"F6 while decoding");check(confirm(50)==L"Hello!","deferred English switch");
    input("XIEXIE");pump(295);check(key(VK_F6)&&key(VK_F6),"two fast language switches");check(confirm(40)==L"ありがとうございます","two presses go EN to JA via KO");
    input("WOMINGTIANXIANGQUCHAOSHIMAIPINGGUO");pump(510);check(key(VK_F6),"F6 during live translation");check(confirm(520).find(L"apple")!=wstring::npos,"stale Japanese result cannot commit in English");
    expect("NIHAO",L"Hello!","everyday greeting");
    expect("NIMINGTIANYOUKONGMA",L"Are you free tomorrow?","English question");
    expect("WOZAILUSHANG",L"I'm on my way.","English apostrophe");
    expect("XIEXIE",L"Thank you.","thanks");
    expect("JINTIANTIANQIBUCUO",L"It's nice out today.","weather");
    expect("MINGTIANJIAN",L"See you tomorrow!","see you tomorrow");
    input("NIHAO");key(VK_OEM_COMMA);input("XIEXIE");auto clauses=confirm(100);check(clauses==L"Hello, thank you.","combined phrases");
    input("WOMINGTIANXIANGQUCHAOSHIMAIPINGGUO");auto en=confirm(490);check(latin(en)&&en.find(L"apple")!=wstring::npos,"real offline English model through TSF");
    input("WOMINGTIANXIANGQUTUSHUGUANKANSHU");pump(510);key(VK_ESCAPE);expect("WANAN",L"Good night!","stale translation cannot win");
    input("WOAINI");pump(300);auto before=store->value;store->reject=true;key(VK_SPACE);store->reject=false;
    check(store->value==before,"refused insertion");key(VK_ESCAPE);
    input("XIEXIE");key(VK_RETURN);check(store->value.substr(before.size())==L"xiexie","return preserves spelling");
    hr(tip->Deactivate(),"deactivate");
    Ref<ProcessorEx> extended;check(extended.from(tip.p,TipExId),"extended IME interface");
    check(extended->ActivateEx(harness.p,client,TF_TMF_SECUREMODE)==E_ACCESSDENIED,"secure inputs excluded");
    Ref<ITfSource> events;Ref<ITfUIElementMgr> ui;Ref<ChatSink> chat;chat.p=new ChatSink();
    check(events.from(mgr.p,IID_ITfSource)&&ui.from(mgr.p,ElementMgrId),"Windows TSF UI manager");
    chat->manager=ui.p;DWORD subscription=TF_INVALID_COOKIE;
    hr(events->AdviseSink(ChatSink::sinkId,chat.p,&subscription),"app takes ownership of candidates");
    hr(extended->ActivateEx(harness.p,client,TF_TMF_UIELEMENTENABLEDONLY),"activate UI-less mode");
    auto original=store->value;
    input("NIHAO");
    for(int i=0;i<100&&chat->selected.find(L"Hello!")==wstring::npos;++i)pump(35);
    check(chat->hidden&&chat->selected.find(L"Hello!")!=wstring::npos&&chat->selected.find(L"你好")!=wstring::npos,"chat host sees translation and candidates without popup");
    check(store->value==original&&key(VK_SPACE)&&store->value==original+L"Hello!","space commits only translation once");
    input("NIHAO");key(VK_ESCAPE);pump(160);
    check(store->value==original+L"Hello!"&&chat->begins==2&&chat->ends==2,"escape ends candidate session without text");
    hr(tip->Deactivate(),"deactivate UI-less mode");
    hr(tip->Activate(harness.p,client),"activate ordinary host with candidate sink");
    input("NIHAO");
    for(int i=0;i<100&&chat->selected.find(L"Hello!")==wstring::npos;++i)pump(35);
    check(chat->begins==3&&chat->hidden&&chat->selected.find(L"Hello!")!=wstring::npos,"ordinary host can also own candidates");
    keys->OnSetFocus(FALSE);keys->OnSetFocus(TRUE);pump(120);
    check(chat->ends==3&&!key(VK_SPACE)&&store->value==original+L"Hello!","switching windows cancels without inserting");
    input("XIEXIE");
    for(int i=0;i<100&&chat->selected.find(L"Thank you.")==wstring::npos;++i)pump(35);
    check(chat->begins==4&&key(VK_SPACE)&&store->value==original+L"Hello!Thank you."&&chat->ends==4,"new composition after focus return commits once");
    hr(tip->Deactivate(),"deactivate ordinary chat host");hr(events->UnadviseSink(subscription),"unsubscribe chat host");
    mgr->SetFocus(nullptr);doc->Pop(TF_POPF_ALL);mgr->Deactivate();
    }
    check(unload()==S_OK,"COM server can unload");FreeLibrary(dll);CoUninitialize();return 0;
}
