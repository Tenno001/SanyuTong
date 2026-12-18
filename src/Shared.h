#pragma once
#define UNICODE 1
#define _UNICODE 1
#define NOMINMAX
#define _WIN32_WINNT 0x0A00
#include <windows.h>
#include <msctf.h>
#include <inputscope.h>
#include <string>
#include <vector>
#include <algorithm>
#include <new>
using std::wstring;
using std::vector;
constexpr GUID TipClass={0x0240d340,0x767e,0x4ed2,{0x87,0x65,0x94,0x55,0x48,0x7e,0xbf,0x9f}};
constexpr GUID TipProfile={0xa2dd795f,0x55ec,0x41ca,{0xb0,0x9a,0x2d,0xc9,0x3f,0xd8,0xae,0x3b}};
constexpr wchar_t TipName[]=L"三语通 1.1.0";
constexpr LANGID Language=0x0804;
template<class T> struct Ref {
    T* p=nullptr;
    Ref()=default;Ref(const Ref&)=delete;Ref& operator=(const Ref&)=delete;
    ~Ref(){reset();}void reset(){auto old=p;p=nullptr;if(old)old->Release();}
    T* operator->()const{return p;}explicit operator bool()const{return p!=nullptr;}
    void retain(T* q){if(q)q->AddRef();reset();p=q;}
    template<class U>bool from(U* obj,REFIID iid){reset();return obj && SUCCEEDED(obj->QueryInterface(iid,(void**)&p))&&p;}
};
extern HMODULE module;
extern LONG objects;
struct Counted {Counted(){InterlockedIncrement(&objects);} ~Counted(){InterlockedDecrement(&objects);}};
#define LIFETIME() LONG refs=1; ULONG STDMETHODCALLTYPE AddRef() override {return InterlockedIncrement(&refs);} ULONG STDMETHODCALLTYPE Release() override {LONG n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
inline wstring modulePath(){wchar_t path[1024]{};auto n=GetModuleFileNameW(module,path,1024);return n<1024?wstring(path,n):wstring();}
