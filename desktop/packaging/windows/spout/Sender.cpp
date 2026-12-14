#include "SpoutDX.h"
#include <new>

extern "C" __declspec(dllexport) spoutDX* WirePulseSpoutOpen() noexcept
{
    auto sender = new (std::nothrow) spoutDX();
    if (!sender || !sender->OpenDirectX11()) {
        delete sender;
        return nullptr;
    }
    sender->SetSenderName("WirePulse");
    sender->SetSenderFormat(DXGI_FORMAT_B8G8R8A8_UNORM);
    return sender;
}

extern "C" __declspec(dllexport) int WirePulseSpoutSend(spoutDX* sender,
    const unsigned char* pixels, unsigned width, unsigned height, unsigned pitch) noexcept
{
    return sender && sender->SendImage(pixels, width, height, pitch);
}

extern "C" __declspec(dllexport) void WirePulseSpoutClose(spoutDX* sender) noexcept
{
    if (!sender) return;
    sender->ReleaseSender();
    delete sender;
}
