#include <android/log.h>
#include <atomic>
#include <dlfcn.h>
#include <elf.h>
#include <jni.h>
#include <link.h>
#include <pthread.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>
#include <unistd.h>
#include "shield_apk_signature.hpp"

namespace {

static std::atomic<void*> g_orig{nullptr};
static std::atomic<uintptr_t> g_anort_base{0};
static std::atomic<uintptr_t> g_anort_size{0};

static int phdr_cb(struct dl_phdr_info* info, size_t, void*);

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

static bool patch_anort_apk_signature_probe() {
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    const uintptr_t size = g_anort_size.load(std::memory_order_relaxed);
    const auto probe = redtide::find_apk_signature_probe(
        reinterpret_cast<const uint32_t*>(base), size / sizeof(uint32_t));
    if (!probe) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort APK signature probe missing or ambiguous");
        return false;
    }
    auto* target = reinterpret_cast<uint32_t*>(base) + *probe;
    long page_size = sysconf(_SC_PAGESIZE);
    if (page_size <= 0) page_size = 4096;
    const uintptr_t page = reinterpret_cast<uintptr_t>(target) & ~(static_cast<uintptr_t>(page_size) - 1U);
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_WRITE | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot patch anort APK signature probe");
        return false;
    }
    __atomic_store_n(target, 0x52800020U, __ATOMIC_RELEASE); // mov w0, #1; keep the task and its caller running
    __builtin___clear_cache(reinterpret_cast<char*>(target), reinterpret_cast<char*>(target + 1));
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort APK probe page could not be restored RX");
    }
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "bypassed anort APK signature probe rva=0x%lx",
                        static_cast<unsigned long>(reinterpret_cast<uintptr_t>(target) - base));
    return true;
}

static void* watch_anort_load(void*) {
    for (int attempt = 0; attempt < 5000; ++attempt) {
        dl_iterate_phdr(phdr_cb, nullptr);
        if (g_anort_base.load(std::memory_order_acquire)) {
            patch_anort_signal_initializer();
            patch_anort_apk_signature_probe();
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

}  // namespace

extern "C" jint JNI_OnLoad(JavaVM* vm, void* reserved) {
    dl_iterate_phdr(phdr_cb, nullptr);
    if (g_anort_base.load(std::memory_order_acquire)) {
        patch_anort_signal_initializer();
        patch_anort_apk_signature_probe();
    } else {
        pthread_t thread;
        if (pthread_create(&thread, nullptr, watch_anort_load, nullptr) == 0) {
            pthread_detach(thread);
        } else {
            __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot start anort signal guard");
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
