#include <android/log.h>
#include <dlfcn.h>
#include <elf.h>
#include <jni.h>
#include <link.h>
#include <pthread.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>
#include <unistd.h>
#include "arm64_hook.hpp"

namespace {

using pcreate_fn = int (*)(pthread_t*, const pthread_attr_t*, void* (*)(void*), void*);
using sys_fn = intptr_t (*)(uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t);

struct WrapArg {
    void* (*fn)(void*);
    void* arg;
    volatile pid_t* tid_slot;
};

static void* g_orig = nullptr;
static pcreate_fn g_orig_pcreate = nullptr;
static sys_fn g_raw_sys = nullptr;
static volatile pid_t g_vm_tid = 0;
static volatile pid_t g_f6_tid = 0;
static volatile int g_vm_sleep_cnt = 0;
static volatile int g_f6_sleep_cnt = 0;
static volatile int g_seen_vm = 0;
static uintptr_t g_anort_base = 0;
static uintptr_t g_anort_size = 0;
static uintptr_t g_fb0_off = 0;
static uintptr_t g_c_off = 0;
static uintptr_t tail_dbg = 0;
static int g_patched = 0;
static int g_anort_fault_patched = 0;
static int g_anort_fault_search_logged = 0;

static int phdr_cb(struct dl_phdr_info* info, size_t, void*);
static const uint8_t* find_bytes(const uint8_t* hay, size_t hay_len, const uint8_t* needle, size_t needle_len);

static uint8_t* find_anort_fault_initializer() {
    if (!g_anort_base) return nullptr;
    const auto* code = reinterpret_cast<const uint32_t*>(g_anort_base);
    size_t words = (g_anort_size > 0 ? g_anort_size : 0x150000) / sizeof(uint32_t);
    static constexpr uint32_t mmap_setup[] = {
        0x52820001u, // mov w1, #0x1000
        0x528000e2u, // mov w2, #7
        0x52800443u, // mov w3, #0x22
        0x12800004u, // mov w4, #-1
        0xaa1f03e5u, // mov x5, xzr
    };
    for (size_t i = 0; i + sizeof(mmap_setup) / sizeof(mmap_setup[0]) < words; ++i) {
        if (memcmp(code + i, mmap_setup, sizeof(mmap_setup)) != 0) continue;
        size_t begin = i > 0x800 ? i - 0x800 : 0;
        for (size_t candidate = i; candidate >= begin; --candidate) {
            if (code[candidate] == 0xa9bc7bfdu) {
                return reinterpret_cast<uint8_t*>(const_cast<uint32_t*>(code + candidate));
            }
            if (candidate == 0) break;
        }
    }
    return nullptr;
}

static bool patch_anort_fault_initializer() {
    if (g_anort_fault_patched || !g_anort_base) return g_anort_fault_patched != 0;
    auto* target = find_anort_fault_initializer();
    if (!target) {
        if (!g_anort_fault_search_logged) {
            g_anort_fault_search_logged = 1;
            __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort fault initializer pattern not found");
        }
        return false;
    }
    long page_size = sysconf(_SC_PAGESIZE);
    if (page_size <= 0) page_size = 4096;
    uintptr_t page = reinterpret_cast<uintptr_t>(target) & ~(static_cast<uintptr_t>(page_size) - 1U);
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_WRITE | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot patch anort fault initializer");
        return false;
    }
    static constexpr uint32_t patch[] = {0x52800000u, 0xd65f03c0u};
    memcpy(target, patch, sizeof(patch));
    __builtin___clear_cache(reinterpret_cast<char*>(target), reinterpret_cast<char*>(target + sizeof(patch)));
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort patch page could not be restored RX");
    }
    g_anort_fault_patched = 1;
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "patched libanort fault initializer rva=0x%lx",
                        static_cast<unsigned long>(reinterpret_cast<uintptr_t>(target) - g_anort_base));
    return true;
}

static const uint8_t* find_bytes(const uint8_t* hay, size_t hay_len, const uint8_t* needle, size_t needle_len) {
    if (!hay || hay_len < needle_len) return nullptr;
    for (size_t i = 0; i + needle_len <= hay_len; ++i) {
        if (memcmp(hay + i, needle, needle_len) == 0) return hay + i;
    }
    return nullptr;
}

static uintptr_t decode_adrp(uintptr_t pc, uint32_t insn) {
    if ((insn & 0x9f000000u) != 0x90000000u) return 0;
    int64_t immlo = (insn >> 29) & 0x3;
    int64_t immhi = (insn >> 5) & 0x7ffff;
    int64_t imm = (immhi << 2) | immlo;
    if (imm & (1LL << 20)) imm |= ~((1LL << 21) - 1);
    return (pc & ~0xfffULL) + static_cast<uintptr_t>(imm << 12);
}

static uintptr_t decode_ldr64_uoff(uint32_t insn) {
    if ((insn & 0xffc00000u) == 0xf9400000u) {
        return static_cast<uintptr_t>((insn >> 10) & 0xfffu) << 3;
    }
    if ((insn & 0xffc00000u) == 0xfd400000u) {
        return static_cast<uintptr_t>((insn >> 10) & 0xfffu) << 3;
    }
    return 0;
}

static uint64_t calc_mask(uint64_t c, uint8_t k) {
    uint64_t mask = 0;
    for (int b = 0; b < 8; ++b) {
        uint8_t byte_c = static_cast<uint8_t>((c >> (b * 8)) & 0xffu);
        mask |= static_cast<uint64_t>(static_cast<uint8_t>(byte_c + k)) << (b * 8);
    }
    return mask;
}

static uint8_t calc_cksum(uint64_t ptr) {
    uint64_t x = ptr ^ (ptr >> 32);
    x ^= (x >> 16);
    x ^= (x >> 8);
    return static_cast<uint8_t>(x & 0xffu);
}

static intptr_t my_syscall(uintptr_t nr, uintptr_t a1, uintptr_t a2, uintptr_t a3, uintptr_t a4, uintptr_t a5, uintptr_t a6) {
    if (nr == 101) {
        pid_t tid = gettid();
        if (g_vm_tid != 0 && tid == g_vm_tid) {
            if (__atomic_add_fetch(&g_vm_sleep_cnt, 1, __ATOMIC_RELAXED) >= 1) {
                for (;;) sleep(3600);
            }
        }
        if (g_f6_tid != 0 && tid == g_f6_tid) {
            if (__atomic_add_fetch(&g_f6_sleep_cnt, 1, __ATOMIC_RELAXED) >= 1) {
                for (;;) sleep(3600);
            }
        }
    }
    return g_raw_sys(nr, a1, a2, a3, a4, a5, a6);
}

static void* wrapped_thread_entry(void* p) {
    WrapArg* wa = reinterpret_cast<WrapArg*>(p);
    auto fn = wa->fn;
    void* arg = wa->arg;
    volatile pid_t* slot = wa->tid_slot;
    delete wa;
    *slot = gettid();
    return fn(arg);
}

static void* nop_thread_entry(void*) {
    for (;;) sleep(3600);
    return nullptr;
}

static bool is_vm_vfunc(const void* vfn) {
    static const uint8_t pat[8] = {0x00, 0x20, 0x00, 0xd1, 0xe1, 0x03, 0x1f, 0x2a};
    return vfn && memcmp(vfn, pat, sizeof(pat)) == 0;
}

static bool is_anort_status_monitor_vfn(const void* vfn) {
    if (!vfn || !g_anort_base || g_anort_size < 5 * sizeof(uint32_t)) return false;
    Dl_info image{};
    if (!dladdr(vfn, &image) || !image.dli_fname || !strstr(image.dli_fname, "libanort.so") ||
        reinterpret_cast<uintptr_t>(image.dli_fbase) != g_anort_base) return false;
    const uintptr_t address = reinterpret_cast<uintptr_t>(vfn);
    if (address < g_anort_base || address - g_anort_base > g_anort_size - 2 * sizeof(uint32_t)) return false;
    const auto* code = reinterpret_cast<const uint32_t*>(address);
    if (code[0] != 0xd1002000u || (code[1] & 0xfc000000u) != 0x14000000u) return false;

    int64_t branch_words = code[1] & 0x03ffffffu;
    if (branch_words & 0x02000000) branch_words -= 0x04000000;
    const intptr_t target = static_cast<intptr_t>(address) + sizeof(uint32_t) + branch_words * sizeof(uint32_t);
    if (target < static_cast<intptr_t>(g_anort_base) ||
        static_cast<uintptr_t>(target) - g_anort_base > g_anort_size - 5 * sizeof(uint32_t)) return false;

    static constexpr uint32_t polling_worker_prologue[] = {
        0xd10443ffu, 0xa90e7bfdu, 0xa90f57fcu, 0xa9104ff4u, 0x910383fdu
    };
    return memcmp(reinterpret_cast<const void*>(target), polling_worker_prologue,
                  sizeof(polling_worker_prologue)) == 0;
}

static int hook_pcreate(pthread_t* t, const pthread_attr_t* a, void* (*fn)(void*), void* arg) {
    Dl_info di = {};
    dladdr(reinterpret_cast<void*>(fn), &di);
    if (di.dli_fname && (strstr(di.dli_fname, "libanort.so") || strstr(di.dli_fname, "libtprt.so")) && arg) {
        dl_iterate_phdr(phdr_cb, nullptr);
        patch_anort_fault_initializer();
        uintptr_t vt = *reinterpret_cast<uintptr_t*>(arg);
        if (vt > 0x10000 && vt < 0x800000000000ULL) {
            void* vfn = *reinterpret_cast<void**>(vt + 0x10);
            if (is_anort_status_monitor_vfn(vfn)) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "NOP identified libanort poll worker vfn=%p", vfn);
                return g_orig_pcreate(t, a, nop_thread_entry, nullptr);
            }
            if (is_vm_vfunc(vfn)) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "VM thread vfn=%p", vfn);
                __atomic_store_n(&g_seen_vm, 1, __ATOMIC_RELEASE);
                WrapArg* wa = new WrapArg{fn, arg, &g_vm_tid};
                return g_orig_pcreate(t, a, wrapped_thread_entry, wa);
            }
            if (!__atomic_load_n(&g_seen_vm, __ATOMIC_ACQUIRE)) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "F6 thread vfn=%p", vfn);
                WrapArg* wa = new WrapArg{fn, arg, &g_f6_tid};
                return g_orig_pcreate(t, a, wrapped_thread_entry, wa);
            }
            __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "unmatched libanort thread passed through vfn=%p", vfn);
            return g_orig_pcreate(t, a, fn, arg);
        }
    }
    return g_orig_pcreate(t, a, fn, arg);
}

static int phdr_cb(struct dl_phdr_info* info, size_t, void*) {
    if (g_anort_base || !info->dlpi_name) return 0;
    if (strstr(info->dlpi_name, "libanort.so") || strstr(info->dlpi_name, "libtprt.so")) {
        g_anort_base = static_cast<uintptr_t>(info->dlpi_addr);
        uintptr_t text_end = 0;
        for (ElfW(Half) i = 0; i < info->dlpi_phnum; ++i) {
            const auto& ph = info->dlpi_phdr[i];
            if (ph.p_type == PT_LOAD && (ph.p_flags & PF_X)) {
                uintptr_t end = ph.p_vaddr + ph.p_memsz;
                if (end > text_end) text_end = end;
            }
        }
        g_anort_size = text_end;
    }
    return 0;
}

static bool resolve_offsets() {
    if (g_fb0_off && g_c_off) return true;
    const uint8_t* base = reinterpret_cast<const uint8_t*>(g_anort_base);
    size_t scan_len = g_anort_size > 0 ? g_anort_size : 0x150000;

    static const uint8_t tail_pat[16] = {
        0x09, 0x29, 0x40, 0xf9, 0x4a, 0x01, 0x80, 0x52,
        0x29, 0x09, 0x40, 0x92, 0x20, 0x21, 0xaa, 0x9b
    };
    const uint8_t* search = base;
    size_t rem = scan_len;
    while (const uint8_t* tail = find_bytes(search, rem, tail_pat, sizeof(tail_pat))) {
        if (tail >= base + 0x20) {
            uintptr_t tail_va = reinterpret_cast<uintptr_t>(tail);
            for (int back = 4; back <= 0x24; back += 4) {
                uint32_t insn = *reinterpret_cast<const uint32_t*>(tail - back);
                uintptr_t page = decode_adrp(tail_va - back, insn);
                if (page) {
                    uint32_t ldr = *reinterpret_cast<const uint32_t*>(tail - 4);
                    uintptr_t uoff = decode_ldr64_uoff(ldr);
                    if (uoff) {
                        g_fb0_off = (page + uoff) - g_anort_base;
                        tail_dbg = static_cast<uintptr_t>(tail - base);
                        break;
                    }
                }
            }
            if (g_fb0_off) break;
        }
        size_t adv = static_cast<size_t>((tail - search) + 4);
        if (adv >= rem) break;
        search += adv;
        rem -= adv;
    }

    static const uint8_t dec_pat[16] = {
        0xe8, 0x0f, 0x1e, 0xfc, 0xfd, 0x7b, 0x01, 0xa9,
        0xfd, 0x43, 0x00, 0x91, 0x09, 0x20, 0x00, 0x91
    };
    const uint8_t* dec = find_bytes(base, scan_len, dec_pat, sizeof(dec_pat));
    if (dec) {
        uintptr_t dec_va = reinterpret_cast<uintptr_t>(dec);
        uint32_t adrp = *reinterpret_cast<const uint32_t*>(dec + 0x10);
        uint32_t ldr = *reinterpret_cast<const uint32_t*>(dec + 0x18);
        uintptr_t page = decode_adrp(dec_va + 0x10, adrp);
        uintptr_t uoff = decode_ldr64_uoff(ldr);
        if (page && uoff) {
            g_c_off = (page + uoff) - g_anort_base;
        }
    }
    return g_fb0_off != 0 && g_c_off != 0;
}

static void* watch_thread(void*) {
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "watch_thread started");
    int logged_res = 0;
    for (;;) {
        if (!g_anort_base) {
            dl_iterate_phdr(phdr_cb, nullptr);
        }
        patch_anort_fault_initializer();
        if (g_anort_base) {
            bool ok = resolve_offsets();
            if (!logged_res) {
                logged_res = 1;
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield",
                    "anort base=0x%lx size=0x%lx ok=%d tail=0x%lx fb0=0x%lx c=0x%lx",
                    (unsigned long)g_anort_base, (unsigned long)g_anort_size, ok ? 1 : 0,
                    (unsigned long)(tail_dbg), (unsigned long)g_fb0_off, (unsigned long)g_c_off);
            }
            if (ok) {
            uintptr_t fb0 = *reinterpret_cast<volatile uintptr_t*>(g_anort_base + g_fb0_off);
            if (fb0 > 0x10000) {
                uint64_t idx = *reinterpret_cast<volatile uint64_t*>(fb0 + 0x50) & 7u;
                uint8_t* sl0 = reinterpret_cast<uint8_t*>(fb0 + idx * 10);
                uint64_t enc0 = 0;
                memcpy(&enc0, sl0, 8);
                if (enc0 != 0) {
                    uint64_t c = *reinterpret_cast<const uint64_t*>(g_anort_base + g_c_off);
                    uint64_t orig = enc0 ^ calc_mask(c, sl0[8]);
                    if (orig > 0x10000 && calc_cksum(orig) == sl0[9]) {
                        g_raw_sys = reinterpret_cast<sys_fn>(orig);
                        uint64_t target = reinterpret_cast<uint64_t>(&my_syscall);
                        uint8_t ck = calc_cksum(target);
                        for (int s = 0; s < 8; ++s) {
                            uint8_t* sl = reinterpret_cast<uint8_t*>(fb0 + s * 10);
                            uint64_t enc = target ^ calc_mask(c, sl[8]);
                            memcpy(sl, &enc, 8);
                            sl[9] = ck;
                        }
                        g_patched = 1;
                        __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "patched fb0=0x%lx c=0x%lx",
                            (unsigned long)g_fb0_off, (unsigned long)g_c_off);
                        break;
                    }
                }
            }
            }
        }
        usleep(1000);
    }
    return nullptr;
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
    patch_anort_fault_initializer();
    void* p = dlsym(RTLD_DEFAULT, "pthread_create");
    void* tr = nullptr;
    if (p && redtide::install_inline_hook(p, reinterpret_cast<void*>(hook_pcreate), &tr)) {
        g_orig_pcreate = reinterpret_cast<pcreate_fn>(tr);
        pthread_t th;
        if (g_orig_pcreate(&th, nullptr, watch_thread, nullptr) == 0) {
            pthread_detach(th);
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
