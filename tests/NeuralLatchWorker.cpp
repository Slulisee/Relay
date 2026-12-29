// Isolated test build only. Hold the production worker before warm-up until
// the simulator explicitly releases it. No startup hook in the shipped app.
#define wmain productionWorker
#include "../native/dsp/worker.cpp"
#undef wmain
static DWORD WINAPI interruptFixture(void* stop){
    if(WaitForSingleObject(static_cast<HANDLE>(stop),INFINITE)==WAIT_OBJECT_0)ExitProcess(90);
    return 0;
}
int wmain(int argc,wchar_t** argv){
    wchar_t gate[128]{};
    DWORD size=GetEnvironmentVariableW(L"RELAY_LATCH_FIXTURE",gate,128);
    if(!size||size>=128)return 81;
    HANDLE start=OpenEventW(EVENT_MODIFY_STATE,FALSE,(std::wstring(gate)+L".started").c_str());
    HANDLE ready=OpenEventW(SYNCHRONIZE,FALSE,gate);
    // The test observes this particular process lifetime. Never enumerate or
    // stop another process by its executable name.
    HANDLE live=CreateEventW(nullptr,TRUE,TRUE,(std::wstring(gate)+L".live").c_str());
    if(!live||GetLastError()==ERROR_ALREADY_EXISTS)return 83;
    HANDLE stop=OpenEventW(SYNCHRONIZE,FALSE,(std::wstring(gate)+L".stop").c_str());
    if(!stop)return 84;
    HANDLE interrupt=CreateThread(nullptr,0,interruptFixture,stop,0,nullptr);
    if(!interrupt)return 85;
    CloseHandle(interrupt);
    if(!start||!ready||!SetEvent(start)||WaitForSingleObject(ready,3000)!=WAIT_OBJECT_0)return 82;
    CloseHandle(start);CloseHandle(ready);
    return productionWorker(argc,argv);
}
