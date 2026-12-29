// Compile only with RELAY_MIX_EXPORT_TEST. Every controller here is synthetic.
#include "Commands.h"
#include <chrono>
#include <filesystem>
#include <functional>
#include <iostream>

namespace relay {
static std::function<void()> afterFlush;
void mixExportFlushed(){afterFlush();}
}
using namespace std::chrono_literals;
namespace fs=std::filesystem;
static void check(bool valid,const std::string& message){if(!valid)throw std::runtime_error(message);}
int main(){
    try{
        auto app=std::make_unique<relay::Controller>(true);
        auto send=[&](const std::string& command){
            auto response=app->execute(command);
            check(response=="OK"||response.starts_with("OK\t"),command+" "+response);
            return response;
        };
        auto wait=[&](){
            auto deadline=std::chrono::steady_clock::now()+4s;
            while(!send("MIX\tSTATUS").starts_with("OK\tready\t")){
                check(std::chrono::steady_clock::now()<deadline,"no ready mix");
                std::this_thread::sleep_for(20ms);
            }
        };
        std::string dest=relay::utf8(fs::absolute(L"synthetic-race.wav").wstring());
        std::string save="MIX\tEND\t"+dest;
        check(!fs::exists(L"synthetic-race.wav"),"choose a new fixture folder");
        send("INSPECT");send("ATTACH");send("ARM\t1");
        for(std::string action:{"MIX\tRESET","MUTE\t1","DETACH","LOCK","SUSPEND"}){
            send("MIX\tSTART\t1");wait();
            bool called=false;
            relay::afterFlush=[&]{
                called=true;
                auto other=std::async(std::launch::async,[&]{return app->execute(save);});
                check(other.get().starts_with("ERR\tA mix export"),"duplicate END unexpectedly succeeded");
                send(action);
                if(action=="MUTE\t1")send("MUTE\t0");
                if(action=="LOCK")send("UNLOCK");
                if(action=="DETACH")send("ATTACH");
                if(action!="MIX\tRESET")send("ARM\t1");
                send("MIX\tSTART\t2");
            };
            auto result=app->execute(save);
            check(called&&result=="ERR\tMix canceled or route changed while saving","unexpected save result "+result);
            check(!fs::exists(L"synthetic-race.wav"),"canceled output remained after close");
            auto newer=send("MIX\tSTATUS");
            check(newer.starts_with("OK\tcapturing\t")&&newer.ends_with("\t96000\t48000"),"older save consumed the newer mix");
            send("MIX\tRESET");
            std::cout<<"PASS "<<action<<" between flush and commit, no output, newer capture retained\n";
        }
        send("QUIT");
        return 0;
    } catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<"\n";return 1;}
}
