#pragma once
#include "HostUI.h"
#include "Panel.h"
// A host can hold a reference after EndUIElement. Disconnect it on teardown.
struct CandidateView final:HostList,Counted {
    LIFETIME()
    Ref<ITfDocumentMgr> doc;
    Panel* panel=nullptr;
    vector<wstring> rows;
    UINT selection=0;
    bool visible=false;
    void detach(){panel=nullptr;visible=false;doc.reset();rows.clear();selection=0;}
    void snapshot(const Panel& state){
        rows=state.zh;
        if(rows.empty())rows.push_back(state.raw);
        selection=state.sel>=0&&UINT(state.sel)<rows.size()?UINT(state.sel):0;
        auto& current=rows[selection];
        if(state.foreignMode&&!state.translated.empty())current=state.translated+L"  ·  "+current;
        else if(!state.notice.empty())current+=L"  "+state.notice;
        if(!state.raw.empty()&&!state.zh.empty())current+=L"  ["+state.heading()+L"]";
    }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {
        if(!out)return E_POINTER;*out=nullptr;
        if(id!=IID_IUnknown&&id!=ElementId&&id!=ListId)return E_NOINTERFACE;
        *out=static_cast<HostList*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetDescription(BSTR* text) override {
        if(!text)return E_POINTER;*text=SysAllocString(L"三语通候选");return *text?S_OK:E_OUTOFMEMORY;
    }
    HRESULT STDMETHODCALLTYPE GetGUID(GUID* g) override {if(!g)return E_POINTER;*g=SanyuListId;return S_OK;}
    HRESULT STDMETHODCALLTYPE Show(BOOL show) override {
        if(!panel)return E_UNEXPECTED;
        visible=!!show;
        if(visible)panel->display();else if(panel->window)ShowWindow(panel->window,SW_HIDE);
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE IsShown(BOOL* out) override {
        if(!out)return E_POINTER;*out=visible&&panel&&IsWindowVisible(panel->window);return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetUpdatedFlags(DWORD* flags) override {
        if(!flags)return E_POINTER;*flags=0x3f;return S_OK; // all six TF_CLUIE fields
    }
    HRESULT STDMETHODCALLTYPE GetDocumentMgr(ITfDocumentMgr** out) override {
        if(!out)return E_POINTER;*out=doc.p;if(!doc)return E_UNEXPECTED;doc->AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetCount(UINT* count) override {if(!count)return E_POINTER;*count=UINT(rows.size());return S_OK;}
    HRESULT STDMETHODCALLTYPE GetSelection(UINT* sel) override {if(!sel)return E_POINTER;*sel=selection;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetString(UINT i,BSTR* text) override {
        if(!text)return E_POINTER;*text=nullptr;if(i>=rows.size())return E_INVALIDARG;
        *text=SysAllocStringLen(rows[i].data(),UINT(rows[i].size()));return *text?S_OK:E_OUTOFMEMORY;
    }
    // The broker delivers a single page, replaced when the user pages with -/+.
    HRESULT STDMETHODCALLTYPE GetPageIndex(UINT* idx,UINT size,UINT* count) override {
        if(!count)return E_POINTER;*count=rows.empty()?0:1;
        if(!*count||!size)return S_OK;if(!idx)return E_POINTER;idx[0]=0;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE SetPageIndex(UINT* idx,UINT count) override {
        return count==1&&idx&&idx[0]==0?S_OK:E_NOTIMPL;
    }
    HRESULT STDMETHODCALLTYPE GetCurrentPage(UINT* page) override {if(!page)return E_POINTER;*page=0;return S_OK;}
};
