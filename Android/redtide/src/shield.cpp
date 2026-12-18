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

namespace {

static std::atomic<void*> g_orig{nullptr};
static std::atomic<uintptr_t> g_anort_base{0};
static std::atomic<uintptr_t> g_anort_size{0};

static int phdr_cb(struct dl_phdr_info* info, size_t, void*);

static uint8_t* find_anort_signal_initializer() {
    const uintptr_t base = g_anort_base.load(std::memory_order_acquire);
    const uintptr_t size = g_anort_size.load(std::memory_order_relaxed);
    if (!base || size < 5 * sizeof(uint32_t)) return nullptr;
    const auto* code = reinterpret_cast<const uint32_t*>(base);
    const size_t words = size / sizeof(uint32_t);
    static constexpr uint32_t mmap_setup[] = {
        0x52820001u, 0x528000e2u, 0x52800443u, 0x12800004u, 0xaa1f03e5u
    };
    for (size_t i = 0; i + 5 <= words; ++i) {
        if (memcmp(code + i, mmap_setup, sizeof(mmap_setup)) != 0) continue;
        const size_t begin = i > 0x800 ? i - 0x800 : 0;
        for (size_t candidate = i; candidate >= begin; --candidate) {
            if (code[candidate] == 0xa9bc7bfdu) {
                bool registers_signals = false;
                for (size_t pc = candidate; pc < i; ++pc) {
                    if (code[pc] == 0x528010c0u) { // mov w0, #134 (rt_sigaction)
                        registers_signals = true;
                        break;
                    }
                }
                if (registers_signals) {
                    return reinterpret_cast<uint8_t*>(const_cast<uint32_t*>(code + candidate));
                }
            }
            if (candidate == 0) break;
        }
    }
    return nullptr;
}

static bool patch_anort_signal_initializer() {
    auto* target = find_anort_signal_initializer();
    if (!target) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort signal initializer pattern not found");
        return false;
    }
    long page_size = sysconf(_SC_PAGESIZE);
    if (page_size <= 0) page_size = 4096;
    const uintptr_t page = reinterpret_cast<uintptr_t>(target) & ~(static_cast<uintptr_t>(page_size) - 1U);
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_WRITE | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot patch anort signal initializer");
        return false;
    }
    static constexpr uint32_t patch[] = {0x52800000u, 0xd65f03c0u};
    memcpy(target, patch, sizeof(patch));
    __builtin___clear_cache(reinterpret_cast<char*>(target), reinterpret_cast<char*>(target + sizeof(patch)));
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort signal patch page could not be restored RX");
    }
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "patched libanort signal initializer rva=0x%lx",
                        static_cast<unsigned long>(reinterpret_cast<uintptr_t>(target) - g_anort_base.load(std::memory_order_acquire)));
    return true;
}

static void* watch_anort_load(void*) {
    for (int attempt = 0; attempt < 5000; ++attempt) {
        dl_iterate_phdr(phdr_cb, nullptr);
        if (g_anort_base.load(std::memory_order_acquire)) {
            patch_anort_signal_initializer();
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
