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
static void checkHistoryExports(bool capture){
    auto app=std::make_unique<relay::Controller>(true);
    auto send=[&](const std::string& command){
        auto response=app->execute(command);
        check(response=="OK",command+" "+response);
    };
    const std::string kind=capture?"CAPTURE":"REPLAY";
    const std::string start=capture?"CAPTURE\tBEGIN":"REPLAY\t5";
    const std::string cancel=capture?"CAPTURE\tCANCEL":"REPLAY\t0";
    const std::string save=capture?"CAPTURE\tEND\t":"SAVE\t5\t";
    const auto out=fs::absolute(L"synthetic-history.wav");
    const auto other=fs::absolute(L"synthetic-duplicate.wav");
    check(!fs::exists(out)&&!fs::exists(other),"choose a new history fixture folder");
    const auto dest=save+relay::utf8(out.wstring());
    const auto wait=[&]{
        const auto limit=std::chrono::steady_clock::now()+3s;
        const auto required=app->count()+4;
        while(app->count()<required){
            check(std::chrono::steady_clock::now()<limit,"synthetic clock stopped");
            std::this_thread::sleep_for(10ms);
        }
    };
    // Saving a recording consumes it once. Saving a replay keeps it available.
    const auto confirm=[&]{
        wait();
        relay::afterFlush=[]{};
        send(dest);
        check(fs::file_size(out)>44,"missing audio after valid save");
        check(app->execute(dest).starts_with("ERR\t"),"existing file overwritten");
        check(fs::remove(out),"could not remove synthetic audio");
        if(capture)check(app->execute(dest).starts_with("ERR\t"),"recording reused");
        else{
            send(dest);
            check(fs::file_size(out)>44&&fs::remove(out),"replay could not be saved again");
            send(cancel);
        }
    };
    send("ATTACH");
    send(start);
    confirm(); // Recording and replay work without arming live sends.
    for(std::string action:{"cancel","mute","detach","disarm","lock","suspend","replace","owner exit"}){
        send("ARM\t1");
        send(start);
        wait();
        int called=0;
        relay::afterFlush=[&]{
            ++called;
            if(action=="cancel")send(cancel);
            if(action=="mute"){send("MUTE\t1");send("MUTE\t0");}
            if(action=="detach"){send("DETACH");send("ATTACH");}
            if(action=="disarm")send("ARM\t0");
            if(action=="lock"){send("LOCK");send("UNLOCK");}
            if(action=="suspend")send("SUSPEND");
            if(action=="replace"){
                // A fresh start with the same mode must require a new ticket.
                if(capture)send(cancel);
                send(start);
                return;
            }
            if(action=="owner exit"){check(!app->ownerExited(),"lost armed insert on owner exit");return;}
            send("ARM\t1");
            send(start);
        };
        const auto result=app->execute(dest);
        check(called==1&&result=="ERR\tRecording canceled or route changed while saving",
              kind+" "+action+" returned "+result);
        check(!fs::exists(out),"canceled history output remained after close");
        if(action=="owner exit"){
            wait();
            check(app->execute("STATUS").ends_with("\t1"),"expected held owner flag");
            check(app->recoverMuted("RECOVER\tVM")=="OK","recovery after canceled export");
            wait();
            check(app->execute(dest).starts_with("ERR\t")&&!fs::exists(out),"recovered a stale recording");
            send("MUTE\t0");
            send(start);
        }
        confirm();
        std::cout<<"PASS "<<kind<<" "<<action<<" at flush, no stale WAV"<<std::endl;
    }
    relay::afterFlush={};
}
static void checkDuplicateRecording(){
    auto app=std::make_unique<relay::Controller>(true);
    const auto a=fs::absolute(L"synthetic-history.wav"),b=fs::absolute(L"synthetic-duplicate.wav");
    check(!fs::exists(a)&&!fs::exists(b),"choose a new duplicate fixture folder");
    check(app->execute("ATTACH")=="OK"&&app->execute("CAPTURE\tBEGIN")=="OK","begin recording");
    auto initial=app->count();
    const auto limit=std::chrono::steady_clock::now()+3s;
    while(app->count()<initial+4){
        check(std::chrono::steady_clock::now()<limit,"synthetic clock stopped");
        std::this_thread::sleep_for(10ms);
    }
    int calls=0;
    relay::afterFlush=[&]{
        if(++calls==1){
            auto nested=app->execute("CAPTURE\tEND\t"+relay::utf8(b.wstring()));
            check(nested=="OK","second writer failed to claim recording");
        }
    };
    auto result=app->execute("CAPTURE\tEND\t"+relay::utf8(a.wstring()));
    check(calls==2&&result.starts_with("ERR\t")&&!fs::exists(a)&&fs::file_size(b)>44,
          "the same recording committed twice");
    check(fs::remove(b),"cannot remove duplicate fixture");
    relay::afterFlush={};
    std::cout<<"PASS two CAPTURE END writers, exactly one committed WAV"<<std::endl;
}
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
        checkHistoryExports(true);
        checkHistoryExports(false);
        checkDuplicateRecording();
        return 0;
    } catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<"\n";return 1;}
}
