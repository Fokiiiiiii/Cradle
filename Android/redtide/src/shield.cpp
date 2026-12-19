#include <android/log.h>
#include <atomic>
#include <cerrno>
#include <new>
#include <dlfcn.h>
#include <elf.h>
#include <jni.h>
#include <link.h>
#include <pthread.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>
#include <sys/system_properties.h>
#include <unistd.h>
#include "arm64_hook.hpp"
#include "shield_thread_probe.hpp"

namespace {

using pcreate_fn = int (*)(pthread_t*, const pthread_attr_t*, void* (*)(void*), void*);
using sleep_fn = int (*)(uintptr_t, uintptr_t);
using tree_fn = uintptr_t (*)(void*, int);

struct WrappedThread {
    void* (*entry)(void*);
    void* argument;
    std::atomic<pid_t>* tid;
    std::atomic<uintptr_t>* context;
};

static std::atomic<void*> g_orig_pcreate{nullptr};
static std::atomic<void*> g_orig_sleep{nullptr};
static std::atomic<void*> g_orig_tree{nullptr};
static std::atomic<pid_t> g_f6_tid{0};
static std::atomic<pid_t> g_vm_tid{0};
static std::atomic<uintptr_t> g_f6_context{0};
static std::atomic<bool> g_f6_sleep_logged{false};
static std::atomic<bool> g_vm_sleep_logged{false};
static std::atomic<int> g_stop_mode{0};
static std::atomic<bool> g_tree_probe_requested{false};
static std::atomic<unsigned> g_tree_logs{0};

static std::atomic<void*> g_orig{nullptr};
static std::atomic<uintptr_t> g_anort_base{0};
static std::atomic<uintptr_t> g_anort_size{0};

static int phdr_cb(struct dl_phdr_info* info, size_t, void*);

static void* wrapped_thread_entry(void* data) {
    auto* wrapped = static_cast<WrappedThread*>(data);
    auto entry = wrapped->entry;
    void* argument = wrapped->argument;
    auto* tid = wrapped->tid;
    auto* context = wrapped->context;
    delete wrapped;
    if (context) context->store(reinterpret_cast<uintptr_t>(argument), std::memory_order_release);
    tid->store(gettid(), std::memory_order_release);
    void* result = entry(argument);
    tid->store(0, std::memory_order_release);
    if (context) context->store(0, std::memory_order_release);
    return result;
}

static int hook_pcreate(pthread_t* thread, const pthread_attr_t* attrs, void* (*entry)(void*), void* arg) {
    auto original = reinterpret_cast<pcreate_fn>(g_orig_pcreate.load(std::memory_order_acquire));
    if (!original) return EAGAIN;
    Dl_info image{};
    if (!entry || !arg || !dladdr(reinterpret_cast<void*>(entry), &image) ||
        !image.dli_fname || !strstr(image.dli_fname, "libanort.so")) {
        return original(thread, attrs, entry, arg);
    }
    const uintptr_t base = reinterpret_cast<uintptr_t>(image.dli_fbase);
    const uintptr_t vtable = *reinterpret_cast<const uintptr_t*>(arg);
    Dl_info table_image{};
    if (!dladdr(reinterpret_cast<void*>(vtable), &table_image) ||
        reinterpret_cast<uintptr_t>(table_image.dli_fbase) != base) {
        return original(thread, attrs, entry, arg);
    }
    const auto* callback = *reinterpret_cast<const uint32_t* const*>(vtable + 0x10);
    const uintptr_t address = reinterpret_cast<uintptr_t>(callback);
    Dl_info code_end{};
    if (address < base || address + 39 < address ||
        !dladdr(reinterpret_cast<void*>(address + 39), &code_end) ||
        code_end.dli_fbase != image.dli_fbase) {
        return original(thread, attrs, entry, arg);
    }
    const bool f6 = redtide::is_f6_scheduler(callback, 10);
    const bool vm = redtide::is_vm_entry(callback, 2);
    if (!f6 && !vm) return original(thread, attrs, entry, arg);

    auto* wrapped = new (std::nothrow) WrappedThread{entry, arg,
        f6 ? &g_f6_tid : &g_vm_tid, f6 ? &g_f6_context : nullptr};
    if (!wrapped) return original(thread, attrs, entry, arg);
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "tracked %s thread vfn_rva=0x%lx",
                        f6 ? "F6" : "VM", static_cast<unsigned long>(address - base));
    const int result = original(thread, attrs, wrapped_thread_entry, wrapped);
    if (result != 0) delete wrapped;
    return result;
}

static int hook_sleep(uintptr_t request, uintptr_t remaining) {
    const pid_t tid = gettid();
    const bool f6 = tid != 0 && tid == g_f6_tid.load(std::memory_order_acquire);
    const bool vm = tid != 0 && tid == g_vm_tid.load(std::memory_order_acquire);
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    if ((f6 && !g_f6_sleep_logged.exchange(true)) || (vm && !g_vm_sleep_logged.exchange(true))) {
        const uintptr_t caller = reinterpret_cast<uintptr_t>(__builtin_return_address(0));
        __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "%s first sleep caller_rva=0x%lx",
                            f6 ? "F6" : "VM", static_cast<unsigned long>(caller - base));
    }
    const int mode = g_stop_mode.load(std::memory_order_acquire);
    if (f6 && mode == 1) {
        const uintptr_t context = g_f6_context.load(std::memory_order_acquire);
        if (context) __atomic_store_n(reinterpret_cast<uint8_t*>(context + 8), 0, __ATOMIC_RELEASE);
        g_f6_tid.store(0, std::memory_order_release);
        g_f6_context.store(0, std::memory_order_release);
        __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "stopped F6 after first sleep, mode=%d", mode);
        pthread_exit(nullptr);
    }
    auto original = reinterpret_cast<sleep_fn>(g_orig_sleep.load(std::memory_order_acquire));
    return original ? original(request, remaining) : -ENOSYS;
}



// shortcut: mincore checks mapping, not object ownership; trace allocations if mapped corruption persists.
static bool mapped_tree_node(uintptr_t address) {
    static const long configured = sysconf(_SC_PAGESIZE);
    const uintptr_t page_size = configured > 0 ? static_cast<uintptr_t>(configured) : 4096U;
    if (!address || address + 31 < address) return false;
    const uintptr_t mask = ~(page_size - 1U);
    unsigned char resident = 0;
    const uintptr_t first = address & mask;
    if (mincore(reinterpret_cast<void*>(first), page_size, &resident) != 0) return false;
    const uintptr_t last = (address + 31) & mask;
    return last == first || mincore(reinterpret_cast<void*>(last), page_size, &resident) == 0;
}

static uintptr_t hook_tree_lookup(void* tree, int key) {
    auto original = reinterpret_cast<tree_fn>(g_orig_tree.load(std::memory_order_acquire));
    const uintptr_t map = reinterpret_cast<uintptr_t>(tree);
    uintptr_t node = 0;
    uintptr_t parent = 0;
    int parent_key = 0;
    unsigned edge = 0;
    size_t depth = 0;
    bool invalid = !mapped_tree_node(map);
    if (!invalid) {
        node = *reinterpret_cast<const uintptr_t*>(map + 16);
        for (; node && depth < 64; ++depth) {
            if (!mapped_tree_node(node)) {
                invalid = true;
                break;
            }
            const int node_key = *reinterpret_cast<const int*>(node + 24);
            if (node_key == key) break;
            parent = node;
            parent_key = node_key;
            edge = node_key < key ? 16U : 8U;
            node = *reinterpret_cast<const uintptr_t*>(node + edge);
        }
    }
    if (invalid && g_tree_logs.fetch_add(1, std::memory_order_relaxed) < 16) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
            "invalid VM tree key=%d depth=%zu map=0x%lx parent=0x%lx parent_key=%d edge=%u node=0x%lx",
            key, depth, static_cast<unsigned long>(map), static_cast<unsigned long>(parent),
            parent_key, edge, static_cast<unsigned long>(node));
    }
    return original ? original(tree, key) : 0;
}

static uint32_t* find_anort_signal_registration_call() {
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    const uintptr_t size = g_anort_size.load(std::memory_order_relaxed);
    if (!base || size < 8 * sizeof(uint32_t)) return nullptr;
    const auto* code = reinterpret_cast<const uint32_t*>(base);
    const size_t words = size / sizeof(uint32_t);
    uint32_t* match = nullptr;
    for (size_t i = 0; i + 8 <= words; ++i) {
        if (code[i] != 0x528010c0u ||                  // mov w0, #134 (rt_sigaction)
            code[i + 2] != 0xaa1f03e3u ||             // mov x3, xzr
            code[i + 3] != 0x52800104u ||             // mov w4, #8
            code[i + 5] != 0xf90003e8u ||             // str x8, [sp]
            (code[i + 6] & 0xfffffc1fu) != 0xd63f0000u || // blr xN
            (code[i + 7] & 0xff00001fu) != 0x35000000u) continue; // cbnz w0
        if (match) return nullptr;
        match = const_cast<uint32_t*>(code + i + 6);
    }
    return match;
}

static bool patch_anort_signal_initializer() {
    auto* target = find_anort_signal_registration_call();
    if (!target) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort signal registration call missing or ambiguous");
        return false;
    }
    long page_size = sysconf(_SC_PAGESIZE);
    if (page_size <= 0) page_size = 4096;
    const uintptr_t page = reinterpret_cast<uintptr_t>(target) & ~(static_cast<uintptr_t>(page_size) - 1U);
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_WRITE | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot patch anort signal registration call");
        return false;
    }
    __atomic_store_n(target, 0x52800000u, __ATOMIC_RELEASE); // mov w0, #0; preserve initialization and cleanup
    __builtin___clear_cache(reinterpret_cast<char*>(target), reinterpret_cast<char*>(target + 1));
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort signal patch page could not be restored RX");
    }
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "skipped libanort signal registration call rva=0x%lx",
                        static_cast<unsigned long>(reinterpret_cast<uintptr_t>(target) - g_anort_base.load(std::memory_order_acquire)));
    return true;
}

static bool install_anort_sleep_hook() {
    if (g_orig_sleep.load(std::memory_order_acquire)) return true;
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    const uintptr_t size = g_anort_size.load(std::memory_order_relaxed);
    const auto match = redtide::find_anort_sleep(
        reinterpret_cast<const uint32_t*>(base), size / sizeof(uint32_t));
    if (!match) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort sleep function missing or ambiguous");
        return false;
    }
    void* target = reinterpret_cast<void*>(base + *match * sizeof(uint32_t));
    if (!redtide::install_inline_hook(target, reinterpret_cast<void*>(hook_sleep), &g_orig_sleep)) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "cannot hook anort sleep function");
        return false;
    }
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "hooked anort sleep rva=0x%lx",
                        static_cast<unsigned long>(*match * sizeof(uint32_t)));
    return true;
}

static bool install_anort_tree_hook() {
    if (!g_tree_probe_requested.load(std::memory_order_acquire) ||
        g_orig_tree.load(std::memory_order_acquire)) return true;
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    const uintptr_t size = g_anort_size.load(std::memory_order_relaxed);
    const auto match = redtide::find_anort_tree_lookup(
        reinterpret_cast<const uint32_t*>(base), size / sizeof(uint32_t));
    if (!match) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort tree lookup missing or ambiguous");
        return false;
    }
    void* target = reinterpret_cast<void*>(base + *match * sizeof(uint32_t));
    if (!redtide::install_inline_hook(target, reinterpret_cast<void*>(hook_tree_lookup), &g_orig_tree)) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "cannot hook anort tree lookup");
        return false;
    }
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "hooked anort tree lookup rva=0x%lx",
                        static_cast<unsigned long>(*match * sizeof(uint32_t)));
    return true;
}

static void* watch_anort_load(void*) {
    for (int attempt = 0; attempt < 5000; ++attempt) {
        dl_iterate_phdr(phdr_cb, nullptr);
        if (g_anort_base.load(std::memory_order_acquire)) {
            patch_anort_signal_initializer();
            if (g_stop_mode.load(std::memory_order_acquire) != 3) install_anort_sleep_hook();
            install_anort_tree_hook();
            return nullptr;
        }
        usleep(1000);
    }
    __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "libanort not loaded before signal patch timeout");
    return nullptr;
}

static int phdr_cb(struct dl_phdr_info* info, size_t, void*) {
    if (!info->dlpi_name || !strstr(info->dlpi_name, "libanort.so") ||
        g_anort_base.load(std::memory_order_acquire)) return 0;
    uintptr_t size = 0;
    for (ElfW(Half) i = 0; i < info->dlpi_phnum; ++i) {
        const auto& ph = info->dlpi_phdr[i];
        if (ph.p_type == PT_LOAD && (ph.p_flags & PF_X)) {
            const uintptr_t end = ph.p_vaddr + ph.p_memsz;
            if (end > size) size = end;
        }
    }
    if (size) {
        g_anort_size.store(size, std::memory_order_relaxed);
        uintptr_t empty = 0;
        g_anort_base.compare_exchange_strong(empty, static_cast<uintptr_t>(info->dlpi_addr),
                                             std::memory_order_release, std::memory_order_relaxed);
    }
    return 0;
}

static void* load_orig() {
    if (void* handle = g_orig.load(std::memory_order_acquire)) return handle;
    Dl_info info = {};
    if (dladdr(reinterpret_cast<void*>(&load_orig), &info) && info.dli_fname) {
        char path[512];
        strncpy(path, info.dli_fname, sizeof(path) - 1);
        path[sizeof(path) - 1] = 0;
        char* slash = strrchr(path, '/');
        if (slash) {
            const char* base = slash + 1;
            const char* orig_name = (strcmp(base, "libtersafe2.so") == 0) ? "libtersafe2_orig.so" : "libanogs_orig.so";
            const size_t remaining = sizeof(path) - static_cast<size_t>((slash + 1) - path);
            if (strlen(orig_name) + 1 <= remaining) {
                strcpy(slash + 1, orig_name);
                g_orig.store(dlopen(path, RTLD_NOW | RTLD_GLOBAL), std::memory_order_release);
            }
        }
    }
    return g_orig.load(std::memory_order_acquire);
}

static uintptr_t fwd_sym(const char* name, uintptr_t a, uintptr_t b, uintptr_t c, uintptr_t d, uintptr_t e, uintptr_t f) {
    void* h = load_orig();
    auto fn = reinterpret_cast<uintptr_t (*)(uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t)>(
        h ? dlsym(h, name) : nullptr);
    return fn ? fn(a, b, c, d, e, f) : 0;
}

static void load_diagnostic_gadget() {
    char enabled[PROP_VALUE_MAX] = {};
    __system_property_get("debug.redtide.frida", enabled);
    if (strcmp(enabled, "1") != 0) return;
    Dl_info info{};
    if (!dladdr(reinterpret_cast<void*>(&load_diagnostic_gadget), &info) || !info.dli_fname) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "Frida library path unavailable");
        return;
    }
    char path[512];
    strncpy(path, info.dli_fname, sizeof(path) - 1);
    path[sizeof(path) - 1] = 0;
    char* slash = strrchr(path, '/');
    constexpr char name[] = "libfrida-gadget.so";
    if (!slash || strlen(name) + 1 > sizeof(path) - static_cast<size_t>(slash + 1 - path)) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "Frida library path too long");
        return;
    }
    strcpy(slash + 1, name);
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "loading diagnostic Frida Gadget");
    if (!dlopen(path, RTLD_NOW | RTLD_LOCAL)) {
        const char* error = dlerror();
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "Frida Gadget unavailable: %s",
                            error ? error : "unknown");
    }
}

static void* load_diagnostic_gadget_thread(void*) {
    load_diagnostic_gadget();
    return nullptr;
}

}  // namespace

extern "C" jint JNI_OnLoad(JavaVM* vm, void* reserved) {
    char mode[PROP_VALUE_MAX] = {};
    __system_property_get("debug.redtide.mode", mode);
    const int diagnostic_mode = mode[1] == 0 && (mode[0] == '1' || mode[0] == '2' || mode[0] == '3')
        ? mode[0] - '0' : 0;
    g_stop_mode.store(diagnostic_mode, std::memory_order_release);
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "selective thread diagnostic mode=%d", diagnostic_mode);
    char tree_probe[PROP_VALUE_MAX] = {};
    __system_property_get("debug.redtide.tree_probe", tree_probe);
    g_tree_probe_requested.store(strcmp(tree_probe, "1") == 0, std::memory_order_release);
    if (diagnostic_mode < 2) {
        void* create = dlsym(RTLD_DEFAULT, "pthread_create");
        if (!create || !redtide::install_inline_hook(create, reinterpret_cast<void*>(hook_pcreate), &g_orig_pcreate)) {
            __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "pthread_create tracking unavailable");
        }
    }
    dl_iterate_phdr(phdr_cb, nullptr);
    if (g_anort_base.load(std::memory_order_acquire)) {
        patch_anort_signal_initializer();
        if (diagnostic_mode != 3) install_anort_sleep_hook();
        install_anort_tree_hook();
    } else {
        pthread_t thread;
        auto original = reinterpret_cast<pcreate_fn>(g_orig_pcreate.load(std::memory_order_acquire));
        const int started = original ? original(&thread, nullptr, watch_anort_load, nullptr)
                                     : pthread_create(&thread, nullptr, watch_anort_load, nullptr);
        if (started == 0) {
            pthread_detach(thread);
        } else {
            __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot start anort signal guard");
        }
    }
    char frida[PROP_VALUE_MAX] = {};
    __system_property_get("debug.redtide.frida", frida);
    if (strcmp(frida, "1") == 0) {
        pthread_t thread;
        if (pthread_create(&thread, nullptr, load_diagnostic_gadget_thread, nullptr) == 0) {
            pthread_detach(thread);
        } else {
            __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "cannot start Frida Gadget thread");
        }
    }
    void* h = load_orig();
    if (!h) return JNI_VERSION_1_6;
    auto fn = reinterpret_cast<jint (*)(JavaVM*, void*)>(dlsym(h, "JNI_OnLoad"));
    return fn ? fn(vm, reserved) : JNI_VERSION_1_6;
}

#define FWD(name) extern "C" __attribute__((visibility("default"))) uintptr_t name(uintptr_t a, uintptr_t b, uintptr_t c, uintptr_t d, uintptr_t e, uintptr_t f) { \
    return fwd_sym(#name, a, b, c, d, e, f); \
}

FWD(AnoSDKInit)
FWD(AnoSDKInitEx)
FWD(AnoSDKGetReportData)
FWD(AnoSDKGetReportData2)
FWD(AnoSDKGetReportData3)
FWD(AnoSDKGetReportData4)
FWD(AnoSDKDelReportData3)
FWD(AnoSDKDelReportData4)
FWD(AnoSDKOnRecvData)
FWD(AnoSDKOnRecvSignature)
FWD(AnoSDKIoctl)
FWD(AnoSDKIoctlOld)
FWD(AnoSDKSetUserInfo)
FWD(AnoSDKSetUserInfoWithLicense)
FWD(AnoSDKFree)
FWD(AnoSDKForExport)
FWD(AnoSDKOnPause)
FWD(AnoSDKOnResume)
FWD(AnoSDKRegistInfoListener)
FWD(TssSDKInit)
FWD(TssSDKInitEx)
FWD(TssSDKGetReportData)
FWD(TssSDKGetReportData2)
FWD(TssSDKDelReportData)
FWD(TssSDKOnRecvData)
FWD(TssSDKIoctl)
FWD(TssSDKSetUserInfo)
FWD(TssSDKOnPause)
FWD(TssSDKOnResume)
FWD(TssSDKRegistInfoListener)
FWD(tss_sdk_init)
FWD(tss_sdk_ioctl)
FWD(tss_sdk_setuserinfo)
FWD(tss_sdk_setuserinfo_ex)
FWD(tss_sdk_setgamestatus)
FWD(tss_sdk_on_recv_data)
FWD(tss_sdk_get_report_data)
FWD(tss_sdk_del_report_data)
FWD(tp2_sdk_init)
FWD(tp2_sdk_ioctl)
FWD(GetTssExportFunc2)
