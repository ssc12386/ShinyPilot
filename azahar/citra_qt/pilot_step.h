// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "citra_qt/pilot_control.h"
#include "common/settings.h"
#include <QLocalSocket>
#include <QElapsedTimer>
#include "core/hle/kernel/kernel.h"
#include "core/hle/service/hid/hid.h"
#include "core/frontend/framebuffer_layout.h"
#include "video_core/gpu.h"
#include "video_core/renderer_base.h"
namespace Pilot7 {
// Win64 little endian. Request [magic, serial, operation, length, keys, stick, touch, capture].
struct Header { u32 magic, serial, op, length, keys, stick, touch, capture; };
static_assert(sizeof(Header)==32);
constexpr u32 tag=0x37414e53;
constexpr u32 limit=512u<<20;
class Channel {
    QLocalSocket pipe;
    Core::System& sys;
    u32 serial=0;
    bool attached=false;
    bool Read(void* buf,u32 size) {
        auto p=static_cast<char*>(buf);
        while(size) {
            if (!pipe.bytesAvailable() && !pipe.waitForReadyRead(10000)) return false;
            auto n=pipe.read(p,size);
            if(n<=0) return false;
            size-=static_cast<u32>(n); p+=n;
        }
        return true;
    }
    bool Write(const void* buf,u32 size) {
        auto p=static_cast<const char*>(buf);
        while(size) {
            auto n=pipe.write(p,std::min<u32>(size,1u<<20));
            if(n<=0) return false;
            size-=static_cast<u32>(n);p+=n;
            while(pipe.bytesToWrite()) if(!pipe.waitForBytesWritten(10000))return false;
        }
        return true;
    }
    bool Reply(u32 code=0,const void* data=nullptr,u32 length=0,u32 elapsed=0) {
        Header reply{tag,serial,code,length,elapsed,0,0,0};
        return Write(&reply,sizeof(reply)) && (!length||Write(data,length));
    }
    void Release(bool clearPad=true){
        if(auto hid=Service::HID::GetModule(sys))hid->SetInputOverride({});
        if(clearPad)pad=0;
    }
    static u32 Buttons(u32 raw) {
        constexpr unsigned map[]{1,11,2,3,6,7,5,4,0,10,9,8};
        u32 result=0;
        for(int i=0;i<12;++i) if(raw&(1u<<i))result|=1u<<map[i];
        return result;
    }
    bool Step(const Header& h) {
        auto hid=Service::HID::GetModule(sys);
        if(!hid && h.keys) return Reply(2);
        if(hid){
            auto axis=[](u32 v){return static_cast<s16>(std::lround(static_cast<s16>(v)*154.0/32768.0));};
            hid->SetInputOverride({.buttons=Buttons(h.keys|(locked?0:pad.load())),
                .touch_pressed=bool(h.touch&0x80000000u),.touch_x=static_cast<u16>(h.touch&0xffff),
                .touch_y=static_cast<u16>((h.touch>>16)&0x7fff),
                .circle_pad_set=locked||h.stick!=0,.circle_pad_x=axis(h.stick),.circle_pad_y=axis(0u-(h.stick>>16)),
                .exclusive=locked.load()});
        }
        auto& renderer=sys.GPU().Renderer();
        auto frame=renderer.GetCurrentFrame();
        struct Capture {std::array<u8,400*480*4> pixels; bool ready=false;bool flip=false;};
        std::shared_ptr<Capture> image;
        if(h.capture) {
            image=std::make_shared<Capture>();
            renderer.RequestScreenshot(image->pixels.data(),[image](bool bottom) {
                image->flip=!bottom;image->ready=true;
            },Layout::DefaultFrameLayout(400,480,false,false));
        }
        QElapsedTimer timer;timer.start();
        do {
            if(timer.elapsed()>15000 || sys.RunLoop()!=Core::System::ResultStatus::Success) {
                Release();return Reply(3);
            }
        } while(frame==renderer.GetCurrentFrame());
        Release(false);
        if(!image)return Reply();
        if(!image->ready){Release();return Reply(4);}
        if(image->flip)for(size_t i=0;i<240;++i)
            std::swap_ranges(image->pixels.begin()+i*1600,image->pixels.begin()+(i+1)*1600,
                             image->pixels.begin()+(479-i)*1600);
        return Reply(0,image->pixels.data(),static_cast<u32>(image->pixels.size()));
    }
public:
    explicit Channel(Core::System& s):sys(s){}
    bool Start(u64 id) {
        auto endpoint=Endpoint();
        // File/Open and Restart are normal Qt operations once the task is stopped.
        // Never connect a replacement title to the previous controller.
        static std::atomic_bool claimed{false};
        if(endpoint.isEmpty()||claimed.exchange(true))return true;
        pipe.connectToServer(QStringLiteral("sp7-")+endpoint);
        attached=pipe.waitForConnected(6000);
        return attached && Reply(0,&id,sizeof(id));
    }
    ~Channel(){
        if(attached) {Release();SetMode(false,0);}
    }
    bool Attached()const{return attached;}
    bool Poll(const std::atomic_bool& stop,bool paused=false) {
        if(!pipe.bytesAvailable()&&!pipe.waitForReadyRead(10))
            return pipe.state()==QLocalSocket::ConnectedState;
        Header h{};
        if(!Read(&h,sizeof(h))||h.magic!=tag||h.serial!=++serial||h.length>limit||
            ((h.op==3)!=(h.length!=0)))return false;
        try {
            if(paused && (h.op==1||h.op==4))return Reply(11);
            if(h.op==1)return Step(h);
            if(h.op==4||h.op==5){
                Release();SetMode(h.op==4,serial);
                QElapsedTimer wait;wait.start();
                while(!stop && ack!=serial && wait.elapsed()<5000) QThread::msleep(1);
                return Reply(ack==serial?0:5);
            }
            if(h.op==6||h.op==7){
                Release();
                if(Reply()&&h.op==7&&!locked) Finish();
                return false;
            }
            if(h.op==8){
                const auto api = static_cast<int>(Settings::GetWorkingGraphicsAPI());
                const auto res = static_cast<int>(Settings::values.resolution_factor.GetValue());
                std::string gpu = GetActiveGpu();
                std::string info = "api=" + std::to_string(api) + "\nres=" + std::to_string(res) + "\ngpu=" + gpu + "\n";
                return Reply(0, info.data(), static_cast<u32>(info.size()));
            }
            if(h.op==2||h.op==3) {
                std::vector<u8> buf(h.length);
                if(h.length && !Read(buf.data(),h.length))return false;
                Release();
                // As in the original frontend, drain in-flight HLE (not a wall-clock sleep).
                // Never serialize an active request, inject keys, or repeat the requested action.
                const auto frame=sys.GPU().Renderer().GetCurrentFrame();
                if(sys.Kernel().AreAsyncOperationsPending()){
                    if(paused)return Reply(13);
                    QElapsedTimer drain;drain.start();
                    while(sys.Kernel().AreAsyncOperationsPending()){
                        if(stop)return Reply(14);
                        if(drain.elapsed()>5000)return Reply(h.op==2?15:16);
                        if(sys.RunLoop()!=Core::System::ResultStatus::Success)return Reply(3);
                    }
                }
                // A restore replaces the old timeline. For a snapshot report the true
                // number of elapsed presentation frames; never attach data to an old index.
                auto elapsed=sys.GPU().Renderer().GetCurrentFrame()-frame;
                if(elapsed>65535)return Reply(17);
                if(h.op==3)return Reply(sys.LoadStateBuffer(std::move(buf))?0:8,nullptr,0,u32(elapsed));
                buf=sys.SaveStateBuffer();
                if(buf.empty()||buf.size()>limit)return Reply(9);
                return Reply(elapsed?12:0,buf.data(),static_cast<u32>(buf.size()),u32(elapsed));
            }
            return false;
        } catch(const std::exception&) {
            Release();return Reply(10);
        }
    }
};
}
