#pragma once
#include "Profile.h"
#include <windows.h>
#include <filesystem>
#include <cwchar>
#include <string>

namespace relay::neural {
namespace fs=std::filesystem;
inline fs::path activeLocation() {
    wchar_t folder[32768];
    DWORD size=GetEnvironmentVariableW(L"RELAY_DATA",folder,32768);
    if(size>=32768)return {};
    if(size>0)return fs::path(folder)/L"Profiles"/L"Active.rvcprofile";
    size=GetEnvironmentVariableW(L"LOCALAPPDATA",folder,32768);
    if(size==0||size>=32768)return {};
    return fs::path(folder)/L"Relay"/L"Profiles"/L"Active.rvcprofile";
}
inline bool read(const fs::path& path, Profile& p) noexcept {
    const auto h=CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_DELETE,nullptr,
                             OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(h==INVALID_HANDLE_VALUE)return false;
    LARGE_INTEGER size{};
    DWORD count=0;
    const bool success=GetFileSizeEx(h,&size) && size.QuadPart==sizeof(Profile) &&
        ReadFile(h,&p,sizeof(p),&count,nullptr) && count==sizeof(p);
    CloseHandle(h);
    return success && p.valid();
}
inline bool saveAtomic(const fs::path& path,const Profile& p) {
    if(!p.valid()||path.empty()||_wcsicmp(path.extension().c_str(),L".rvcprofile")!=0)return false;
    if(path.has_parent_path())fs::create_directories(path.parent_path());
    const auto temp=path.wstring()+L".part-"+std::to_wstring(GetCurrentProcessId());
    HANDLE h=CreateFileW(temp.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,
                         FILE_ATTRIBUTE_NORMAL,nullptr);
    if(h==INVALID_HANDLE_VALUE)return false;
    DWORD count=0;
    const bool success=WriteFile(h,&p,sizeof(p),&count,nullptr) && count==sizeof(p) && FlushFileBuffers(h);
    CloseHandle(h);
    if(success && MoveFileExW(temp.c_str(),path.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH))return true;
    DeleteFileW(temp.c_str());
    return false;
}
}
