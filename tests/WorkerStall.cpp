// Private test executable. The converter, ring and wake logic are production code.
// Freeze at the normal timer wait, leaving the worker process and ring alive.
#include <windows.h>
#include <string>

namespace {
HANDLE requestStall,held,resumeWorker,continued;
bool notifyNextWait;

DWORD stallWait(DWORD count,const HANDLE* handles,BOOL all,DWORD timeout){
    if(notifyNextWait){
        if(!SetEvent(continued))return WAIT_FAILED;
        notifyNextWait=false;
    }
    if(WaitForSingleObject(requestStall,0)==WAIT_OBJECT_0){
        if(!SetEvent(held))return WAIT_FAILED;
        // The first wait handle in the live worker belongs to its real parent.
        // Never block a fixture past parent exit, even if the Python run fails.
        HANDLE release[]={handles[0],resumeWorker};
        const auto result=WaitForMultipleObjects(2,release,FALSE,8000);
        ResetEvent(held);
        if(result!=WAIT_OBJECT_0+1)return WAIT_FAILED;
        notifyNextWait=true;
    }
    return WaitForMultipleObjects(count,handles,all,timeout);
}
}
#define wmain productionWorker
#define WaitForMultipleObjects stallWait
#include "dsp/worker.cpp"
#undef WaitForMultipleObjects
#undef wmain

int wmain(int argc,wchar_t** argv){
    wchar_t prefix[128]{};
    const auto len=GetEnvironmentVariableW(L"RELAY_STALL_FIXTURE",prefix,128);
    if(!len||len>=128||argc!=4||wcscmp(argv[1],L"--relay-worker"))return 81;
    const std::wstring name(prefix);
    const auto starts=OpenSemaphoreW(SEMAPHORE_MODIFY_STATE,FALSE,(name+L".starts").c_str());
    const auto duplicate=OpenEventW(EVENT_MODIFY_STATE,FALSE,(name+L".overlap").c_str());
    if(!starts||!duplicate||!ReleaseSemaphore(starts,1,nullptr))return 82;
    const auto lifetime=CreateEventW(nullptr,TRUE,TRUE,(name+L".live").c_str());
    if(!lifetime||GetLastError()==ERROR_ALREADY_EXISTS){SetEvent(duplicate);return 83;}
    requestStall=OpenEventW(SYNCHRONIZE,FALSE,(name+L".request").c_str());
    held=OpenEventW(EVENT_MODIFY_STATE,FALSE,(name+L".held").c_str());
    resumeWorker=OpenEventW(SYNCHRONIZE,FALSE,(name+L".resume").c_str());
    continued=OpenEventW(EVENT_MODIFY_STATE,FALSE,(name+L".continued").c_str());
    if(!requestStall||!held||!resumeWorker||!continued)return 84;
    const int result=productionWorker(argc,argv);
    for(auto h:{continued,resumeWorker,held,requestStall,lifetime,duplicate,starts})CloseHandle(h);
    return result;
}
