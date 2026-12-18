#include <android/log.h>
#include <atomic>
#include <dlfcn.h>
#include <elf.h>
#include <jni.h>
#include <link.h>
#include <pthread.h>
#include <stdint.h>
#include <string.h>
#include "arm64_hook.hpp"

namespace {

using pcreate_fn = int (*)(pthread_t*, const pthread_attr_t*, void* (*)(void*), void*);

static pcreate_fn g_orig_pcreate = nullptr;
static void* g_orig = nullptr;
static std::atomic<uintptr_t> g_anort_base{0};
static std::atomic<uintptr_t> g_anort_size{0};

static int phdr_cb(struct dl_phdr_info* info, size_t, void*);

static bool is_anort_status_monitor_vfn(const void* vfn) {
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    const uintptr_t size = g_anort_size.load(std::memory_order_relaxed);
    if (!vfn || !base || size < 5 * sizeof(uint32_t)) return false;
    Dl_info image{};
    if (!dladdr(vfn, &image) || !image.dli_fname || !strstr(image.dli_fname, "libanort.so") ||
        reinterpret_cast<uintptr_t>(image.dli_fbase) != base) return false;
    const uintptr_t address = reinterpret_cast<uintptr_t>(vfn);
    if (address < base || address - base > size - 2 * sizeof(uint32_t)) return false;
    const auto* code = reinterpret_cast<const uint32_t*>(address);
    if (code[0] != 0xd1002000u || (code[1] & 0xfc000000u) != 0x14000000u) return false;

    int64_t branch_words = code[1] & 0x03ffffffu;
    if (branch_words & 0x02000000) branch_words -= 0x04000000;
    const intptr_t target = static_cast<intptr_t>(address) + sizeof(uint32_t) + branch_words * sizeof(uint32_t);
    if (target < static_cast<intptr_t>(base) ||
        static_cast<uintptr_t>(target) - base > size - 5 * sizeof(uint32_t)) return false;

    static constexpr uint32_t polling_worker_prologue[] = {
        0xd10443ffu, 0xa90e7bfdu, 0xa90f57fcu, 0xa9104ff4u, 0x910383fdu
    };
    return memcmp(reinterpret_cast<const void*>(target), polling_worker_prologue,
                  sizeof(polling_worker_prologue)) == 0;
}

static void* suppressed_poll_worker(void*) {
    return nullptr;
}

static int hook_pcreate(pthread_t* t, const pthread_attr_t* a, void* (*fn)(void*), void* arg) {
    Dl_info image{};
    dladdr(reinterpret_cast<void*>(fn), &image);
    if (image.dli_fname && (strstr(image.dli_fname, "libanort.so") || strstr(image.dli_fname, "libtprt.so")) && arg) {
        dl_iterate_phdr(phdr_cb, nullptr);
        const uintptr_t vtable = *reinterpret_cast<uintptr_t*>(arg);
        if (vtable > 0x10000 && vtable < 0x800000000000ULL) {
            void* vfn = *reinterpret_cast<void**>(vtable + 0x10);
            if (is_anort_status_monitor_vfn(vfn)) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "stopped identified libanort poll worker vfn=%p", vfn);
                return g_orig_pcreate(t, a, suppressed_poll_worker, nullptr);
            }
        }
    }
    return g_orig_pcreate(t, a, fn, arg);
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
    if (g_orig) return g_orig;
    Dl_info info = {};
    if (dladdr(reinterpret_cast<void*>(&load_orig), &info) && info.dli_fname) {
        char path[512];
        strncpy(path, info.dli_fname, sizeof(path) - 1);
        path[sizeof(path) - 1] = 0;
        char* slash = strrchr(path, '/');
        if (slash) {
            const char* base = slash + 1;
            const char* orig_name = (strcmp(base, "libtersafe2.so") == 0) ? "libtersafe2_orig.so" : "libanogs_orig.so";
            strcpy(slash + 1, orig_name);
            g_orig = dlopen(path, RTLD_NOW | RTLD_GLOBAL);
        }
    }
    return g_orig;
}

static uintptr_t fwd_sym(const char* name, uintptr_t a, uintptr_t b, uintptr_t c, uintptr_t d, uintptr_t e, uintptr_t f) {
    void* h = load_orig();
    auto fn = reinterpret_cast<uintptr_t (*)(uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t)>(
        h ? dlsym(h, name) : nullptr);
    return fn ? fn(a, b, c, d, e, f) : 0;
}

}  // namespace

extern "C" jint JNI_OnLoad(JavaVM* vm, void* reserved) {
    dl_iterate_phdr(phdr_cb, nullptr);
    void* p = dlsym(RTLD_DEFAULT, "pthread_create");
    void* tr = nullptr;
    if (p && redtide::install_inline_hook(p, reinterpret_cast<void*>(hook_pcreate), &tr)) {
        g_orig_pcreate = reinterpret_cast<pcreate_fn>(tr);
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
