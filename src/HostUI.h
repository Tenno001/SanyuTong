#pragma once
#include "Shared.h"
// Windows SDK interfaces omitted by this version of MinGW's msctf.h.
// Same ABI as ITfTextInputProcessorEx and ITfCandidateListUIElement.
constexpr GUID TipExId={0x6e4e2102,0xf9cd,0x433d,{0xb4,0x96,0x30,0x3c,0xe0,0x3a,0x65,0x07}};
constexpr GUID ListId={0xea1ea138,0x19df,0x11d7,{0xa6,0xd2,0,6,0x5b,0x84,0x43,0x5c}};
constexpr GUID ElementId={0xea1ea137,0x19df,0x11d7,{0xa6,0xd2,0,6,0x5b,0x84,0x43,0x5c}};
constexpr GUID ElementMgrId={0xea1ea135,0x19df,0x11d7,{0xa6,0xd2,0,6,0x5b,0x84,0x43,0x5c}};
constexpr GUID UiCapability={0x49d2f9cf,0x1f5e,0x11d7,{0xa6,0xd3,0,6,0x5b,0x84,0x43,0x5c}};
constexpr GUID SanyuListId={0xa2b34d9e,0xc687,0x49f0,{0xa5,0x68,0x2b,0x2c,0xd8,0x88,0x6d,0xe1}};
struct ProcessorEx:ITfTextInputProcessor {
    virtual HRESULT STDMETHODCALLTYPE ActivateEx(ITfThreadMgr*,TfClientId,DWORD)=0;
};
struct HostList:ITfUIElement {
    virtual HRESULT STDMETHODCALLTYPE GetUpdatedFlags(DWORD*)=0;
    virtual HRESULT STDMETHODCALLTYPE GetDocumentMgr(ITfDocumentMgr**)=0;
    virtual HRESULT STDMETHODCALLTYPE GetCount(UINT*)=0;
    virtual HRESULT STDMETHODCALLTYPE GetSelection(UINT*)=0;
    virtual HRESULT STDMETHODCALLTYPE GetString(UINT,BSTR*)=0;
    virtual HRESULT STDMETHODCALLTYPE GetPageIndex(UINT*,UINT,UINT*)=0;
    virtual HRESULT STDMETHODCALLTYPE SetPageIndex(UINT*,UINT)=0;
    virtual HRESULT STDMETHODCALLTYPE GetCurrentPage(UINT*)=0;
};
