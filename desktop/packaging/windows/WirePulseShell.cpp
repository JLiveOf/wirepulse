#include <windows.h>
#include <shobjidl.h>
#include <atomic>
#include <new>
#include <string>

namespace {
// Matches the COM registration in WirePulse.Shell.appxmanifest.
constexpr CLSID EditCommand = {0x0f317b63,0x71af,0x4ab1,{0xb7,0xda,0x20,0x3f,0x3c,0x9d,0x5b,0x85}};
HMODULE module = nullptr;
std::atomic<long> objects = 0;

HRESULT copyText(const wchar_t* text, wchar_t** result) {
    if (!result) return E_POINTER;
    *result = nullptr;
    const size_t bytes = (wcslen(text) + 1) * sizeof(wchar_t);
    auto memory = static_cast<wchar_t*>(CoTaskMemAlloc(bytes));
    if (!memory) return E_OUTOFMEMORY;
    memcpy(memory, text, bytes);
    *result = memory;
    return S_OK;
}

std::wstring executable() {
    wchar_t path[32768] = {};
    const DWORD length = GetModuleFileNameW(module, path, ARRAYSIZE(path));
    if (!length || length == ARRAYSIZE(path)) return {};
    std::wstring result(path, length);
    const auto slash = result.find_last_of(L"\\/");
    if (slash == std::wstring::npos) return {};
    result.resize(slash + 1);
    return result + L"WirePulse.exe";
}

class Command final : public IExplorerCommand {
    std::atomic<ULONG> references{1};
public:
    Command() { ++objects; }
    ~Command() { --objects; }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** value) override {
        if (!value) return E_POINTER;
        *value = nullptr;
        if (id == IID_IUnknown || id == IID_IExplorerCommand) *value = static_cast<IExplorerCommand*>(this);
        if (!*value) return E_NOINTERFACE;
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++references; }
    ULONG STDMETHODCALLTYPE Release() override { auto count = --references; if (!count) delete this; return count; }
    HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray*, LPWSTR* title) override {
        const bool spanish = PRIMARYLANGID(GetUserDefaultUILanguage()) == LANG_SPANISH;
        return copyText(spanish ? L"Editar escritorio con WirePulse" : L"Edit desktop with WirePulse", title);
    }
    HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*, LPWSTR* icon) override {
        const auto path = executable();
        return path.empty() ? E_FAIL : copyText(path.c_str(), icon);
    }
    HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*, LPWSTR* tip) override {
        return copyText(L"WirePulse", tip);
    }
    HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* guid) override {
        if (!guid) return E_POINTER;
        *guid = EditCommand;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetState(IShellItemArray*, BOOL, EXPCMDSTATE* state) override {
        if (!state) return E_POINTER;
        *state = ECS_ENABLED;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray*, IBindCtx*) override {
        const auto path = executable();
        if (path.empty() || GetFileAttributesW(path.c_str()) == INVALID_FILE_ATTRIBUTES) return HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND);
        std::wstring command = L"\"" + path + L"\" --edit-desktop";
        STARTUPINFOW startup{sizeof(startup)};
        PROCESS_INFORMATION process{};
        if (!CreateProcessW(path.c_str(), command.data(), nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, nullptr, &startup, &process))
            return HRESULT_FROM_WIN32(GetLastError());
        CloseHandle(process.hThread);
        CloseHandle(process.hProcess);
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* flags) override {
        if (!flags) return E_POINTER;
        *flags = ECF_DEFAULT;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** commands) override {
        if (commands) *commands = nullptr;
        return E_NOTIMPL;
    }
};

class Factory final : public IClassFactory {
    std::atomic<ULONG> references{1};
public:
    Factory() { ++objects; }
    ~Factory() { --objects; }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** value) override {
        if (!value) return E_POINTER;
        *value = nullptr;
        if (id == IID_IUnknown || id == IID_IClassFactory) *value = static_cast<IClassFactory*>(this);
        if (!*value) return E_NOINTERFACE;
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++references; }
    ULONG STDMETHODCALLTYPE Release() override { auto count = --references; if (!count) delete this; return count; }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID id, void** value) override {
        if (outer) return CLASS_E_NOAGGREGATION;
        auto command = new (std::nothrow) Command();
        if (!command) return E_OUTOFMEMORY;
        const HRESULT result = command->QueryInterface(id, value);
        command->Release();
        return result;
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) override { objects += lock ? 1 : -1; return S_OK; }
};
}

BOOL APIENTRY DllMain(HMODULE instance, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) { module = instance; DisableThreadLibraryCalls(instance); }
    return TRUE;
}
STDAPI DllGetClassObject(REFCLSID clsid, REFIID iid, void** value) {
    if (clsid != EditCommand) return CLASS_E_CLASSNOTAVAILABLE;
    auto factory = new (std::nothrow) Factory();
    if (!factory) return E_OUTOFMEMORY;
    const HRESULT result = factory->QueryInterface(iid, value);
    factory->Release();
    return result;
}
STDAPI DllCanUnloadNow(void) { return objects == 0 ? S_OK : S_FALSE; }
