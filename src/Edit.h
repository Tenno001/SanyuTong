#pragma once
#include "Shared.h"
// Only the currently focused TSF context is consulted. No surrounding text is read.
inline bool disabled(ITfContext* context,REFGUID flag){
    Ref<ITfCompartmentMgr> cm;Ref<ITfCompartment> c;
    if(!cm.from(context,IID_ITfCompartmentMgr)||FAILED(cm->GetCompartment(flag,&c.p))||!c)return false;
    VARIANT v{};c->GetValue(&v);bool b=(v.vt==VT_I4 && v.lVal!=0)||(v.vt==VT_BOOL&&v.boolVal);VariantClear(&v);return b;
}
inline bool blockedWindow(HWND w){
    if(!w)return false;
    wchar_t cls[64]{};GetClassName(w,cls,64);
    if(_wcsicmp(cls,L"Edit")==0||_wcsnicmp(cls,L"RichEdit",8)==0){
        LONG_PTR style=GetWindowLongPtr(w,GWL_STYLE);
        if(style&(ES_PASSWORD|ES_READONLY))return true;
        if(GetWindowThreadProcessId(w,nullptr)==GetCurrentThreadId() && SendMessage(w,EM_GETPASSWORDCHAR,0,0))return true;
    }
    return false;
}
inline bool protectedScope(ITfContext* c,TfEditCookie cookie,ITfRange* r){
    // Named constants here also work with SDKs whose import libraries omit inputscope GUIDs.
    constexpr GUID scopeProp={0x1713dd5a,0x68e7,0x4a5b,{0x9a,0xf6,0x59,0x2a,0x59,0x5c,0x77,0x8d}};
    constexpr GUID scopeInterface={0xfde1eaee,0x6924,0x4cdf,{0x91,0xe7,0xda,0x38,0xcf,0xf5,0x55,0x9d}};
    Ref<ITfReadOnlyProperty> prop;
    if(FAILED(c->GetAppProperty(scopeProp,&prop.p))||!prop)return false;
    VARIANT v{};HRESULT hr=prop->GetValue(cookie,r,&v);bool reject=false;
    if(SUCCEEDED(hr)&&v.vt==VT_UNKNOWN&&v.punkVal){
        Ref<ITfInputScope> scope;InputScope* values=nullptr;UINT count=0;
        if(!scope.from(v.punkVal,scopeInterface)||FAILED(scope->GetInputScopes(&values,&count)))reject=true;
        if(values)for(UINT i=0;i<count;i++){
            auto s=values[i];if(s==IS_PASSWORD||s==IS_PRIVATE||s==IS_LOGINNAME||s==IS_EMAIL_USERNAME||s==IS_EMAIL_SMTPEMAILADDRESS||(s>=IS_NUMERIC_PASSWORD&&s<=IS_ALPHANUMERIC_PIN_SET))reject=true;
        }
        CoTaskMemFree(values);
    }
    VariantClear(&v);return reject;
}
struct Edit final:ITfEditSession,Counted {
    LIFETIME()
    Ref<ITfContext> ctx;wstring insert;RECT caret{};bool placed=false;
    Edit(ITfContext* c,const wstring& text):insert(text){ctx.retain(c);}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** pp) override{
        if(!pp)return E_POINTER;*pp=nullptr;
        if(id!=IID_IUnknown && id!=IID_ITfEditSession)return E_NOINTERFACE;
        *pp=static_cast<ITfEditSession*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE DoEditSession(TfEditCookie ec) override {
        TF_SELECTION sel{};ULONG n=0;
        if(FAILED(ctx->GetSelection(ec,TF_DEFAULT_SELECTION,1,&sel,&n))||n!=1||!sel.range)return E_ACCESSDENIED;
        Ref<ITfRange> range;range.p=sel.range;
        if(protectedScope(ctx.p,ec,range.p)||blockedWindow(GetFocus()))return E_ACCESSDENIED;
        Ref<ITfContextView> view;
        if(SUCCEEDED(ctx->GetActiveView(&view.p))&&view){
            HWND w=nullptr;view->GetWnd(&w);if(blockedWindow(w))return E_ACCESSDENIED;
            BOOL clip=FALSE;placed=SUCCEEDED(view->GetTextExt(ec,range.p,&caret,&clip))&&!clip&&caret.bottom>caret.top;
        }
        if(insert.empty())return S_OK;
        Ref<ITfInsertAtSelection> target;Ref<ITfRange> result;
        if(!target.from(ctx.p,IID_ITfInsertAtSelection))return E_NOINTERFACE;
        auto hr=target->InsertTextAtSelection(ec,0,insert.data(),LONG(insert.size()),&result.p);
        if(hr==S_OK&&result&&SUCCEEDED(result->Collapse(ec,TF_ANCHOR_END))){
            TF_SELECTION after{result.p,{TF_AE_NONE,FALSE}};ctx->SetSelection(ec,1,&after);
        }
        return hr;
    }
};
