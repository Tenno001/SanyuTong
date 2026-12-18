#include "HostUI.h"
HRESULT NewTip(REFIID,void**);
struct Factory final:IClassFactory,Counted {
    LIFETIME()
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override{
        if(!out)return E_POINTER;*out=nullptr;
        if(id!=IID_IClassFactory&&id!=IID_IUnknown)return E_NOINTERFACE;
        *out=static_cast<IClassFactory*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID id,void** out) override{
        if(!out)return E_POINTER;*out=nullptr;if(outer)return CLASS_E_NOAGGREGATION;return NewTip(id,out);
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) override{if(lock)InterlockedIncrement(&objects);else InterlockedDecrement(&objects);return S_OK;}
};
extern "C" BOOL WINAPI DllMain(HINSTANCE dll,DWORD reason,LPVOID){if(reason==DLL_PROCESS_ATTACH)module=dll;return TRUE;}
#define API extern "C" __declspec(dllexport) HRESULT WINAPI
API DllCanUnloadNow(){return InterlockedCompareExchange(&objects,0,0)?S_FALSE:S_OK;}
API DllGetClassObject(REFCLSID cls,REFIID id,void** out){
    if(!out)return E_POINTER;*out=nullptr;if(cls!=TipClass)return CLASS_E_CLASSNOTAVAILABLE;
    auto f=new(std::nothrow) Factory();if(!f)return E_OUTOFMEMORY;HRESULT hr=f->QueryInterface(id,out);f->Release();return hr;
}
struct Apartment {HRESULT init=CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);~Apartment(){if(SUCCEEDED(init))CoUninitialize();}};
static wstring clsKey(){wchar_t id[40]{};StringFromGUID2(TipClass,id,40);return wstring(L"Software\\Classes\\CLSID\\")+id;}
static HRESULT set(const wstring& sub,const wchar_t* name,const wstring& data){
    return HRESULT_FROM_WIN32(RegSetKeyValueW(HKEY_LOCAL_MACHINE,sub.c_str(),name,REG_SZ,data.c_str(),DWORD((data.size()+1)*2)));
}
static HRESULT profiles(bool install,const wstring& path){
    Apartment apartment;Ref<ITfInputProcessorProfiles> p;Ref<ITfCategoryMgr> cat;
    HRESULT hr=CoCreateInstance(CLSID_TF_InputProcessorProfiles,nullptr,CLSCTX_INPROC_SERVER,IID_ITfInputProcessorProfiles,(void**)&p.p);
    if(FAILED(hr))return hr;
    hr=CoCreateInstance(CLSID_TF_CategoryMgr,nullptr,CLSCTX_INPROC_SERVER,IID_ITfCategoryMgr,(void**)&cat.p);
    if(FAILED(hr))return hr;
    if(!install){
        cat->UnregisterCategory(TipClass,UiCapability,TipClass);
        cat->UnregisterCategory(TipClass,GUID_TFCAT_TIP_KEYBOARD,TipClass);
        p->RemoveLanguageProfile(TipClass,Language,TipProfile);return p->Unregister(TipClass);
    }
    if(FAILED(hr=p->Register(TipClass)))return hr;
    if(FAILED(hr=p->AddLanguageProfile(TipClass,Language,TipProfile,TipName,ULONG(std::size(TipName)-1),path.c_str(),ULONG(path.size()),0)))return hr;
    if(FAILED(hr=cat->RegisterCategory(TipClass,GUID_TFCAT_TIP_KEYBOARD,TipClass)))return hr;
    if(FAILED(hr=cat->RegisterCategory(TipClass,UiCapability,TipClass)))return hr;
    return p->EnableLanguageProfileByDefault(TipClass,Language,TipProfile,TRUE);
}
API DllRegisterServer(){
    try{
        const auto key=clsKey(),inproc=key+L"\\InprocServer32",path=modulePath();if(path.empty())return E_FAIL;
        HRESULT hr=set(key,nullptr,TipName);if(FAILED(hr))return hr;
        if(SUCCEEDED(hr=set(inproc,nullptr,path))&&SUCCEEDED(hr=set(inproc,L"ThreadingModel",L"Apartment")))hr=profiles(true,path);
        if(FAILED(hr)){profiles(false,path);RegDeleteTree(HKEY_LOCAL_MACHINE,key.c_str());}return hr;
    }catch(...){return E_FAIL;}
}
API DllUnregisterServer(){
    try{
        auto hr=profiles(false,modulePath());auto result=RegDeleteTree(HKEY_LOCAL_MACHINE,clsKey().c_str());
        if(result!=ERROR_SUCCESS&&result!=ERROR_FILE_NOT_FOUND)return HRESULT_FROM_WIN32(result);
        return hr==E_INVALIDARG?S_OK:hr;
    }catch(...){return E_FAIL;}
}
