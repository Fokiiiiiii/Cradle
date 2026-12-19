#include <android/log.h>
#include <atomic>
#include <cerrno>
#include <dlfcn.h>
#include <elf.h>
#include <jni.h>
#include <link.h>
#include <pthread.h>
#include <signal.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>
#include <sys/system_properties.h>
#include <ucontext.h>
#include <unistd.h>
#include "arm64_hook.hpp"

namespace {

using pcreate_fn = int (*)(pthread_t*, const pthread_attr_t*, void* (*)(void*), void*);
using sys_fn = intptr_t (*)(uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t, uintptr_t);
using sigaction_fn = int (*)(int, const struct sigaction*, struct sigaction*);
using malloc_fn = void* (*)(size_t);
using free_fn = void (*)(void*);
using calloc_fn = void* (*)(size_t, size_t);
using realloc_fn = void* (*)(void*, size_t);

struct AllocEntry {
    std::atomic<void*> ptr{nullptr};
    std::atomic<size_t> size{0};
    std::atomic<void*> caller{nullptr};
    std::atomic<int> tid{0};
    std::atomic<int> freed{0};
};
constexpr size_t kAllocRingSize = 65536;

struct WrapArg {
    void* (*fn)(void*);
    void* arg;
    volatile pid_t* tid_slot;
};

static void* g_orig = nullptr;
static std::atomic<void*> g_orig_pcreate{nullptr};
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
static std::atomic<int> g_ab_sig{1};
static std::atomic<int> g_ab_vm{1};
static std::atomic<int> g_ab_f6{1};
static std::atomic<int> g_ab_nop{2};
static std::atomic<int> g_ab_block_tkill{0};
static std::atomic<int> g_ab_quarantine{0};
static std::atomic<uintptr_t> g_anogs_orig_base{0};
static std::atomic<void*> g_orig_anogs_4b080c{nullptr};
static std::atomic<void*> g_orig_anogs_4b03c0{nullptr};
static std::atomic<unsigned> g_anogs_probe_4b080c_cnt{0};
static std::atomic<unsigned> g_anogs_probe_4b03c0_cnt{0};

using anogs_probe_fn = uintptr_t (*)(uintptr_t, uintptr_t, uintptr_t, uintptr_t);

static int anogs_orig_phdr_cb(struct dl_phdr_info* info, size_t, void*) {
    if (info->dlpi_name && strstr(info->dlpi_name, "libanogs_orig.so")) {
        g_anogs_orig_base.store(static_cast<uintptr_t>(info->dlpi_addr), std::memory_order_release);
        return 1;
    }
    return 0;
}

static uintptr_t hook_anogs_4b080c(uintptr_t a0, uintptr_t a1, uintptr_t a2, uintptr_t a3) {
    if (g_anogs_probe_4b080c_cnt.fetch_add(1, std::memory_order_relaxed) < 64) {
        const uintptr_t lr = reinterpret_cast<uintptr_t>(__builtin_return_address(0));
        const uintptr_t base = g_anogs_orig_base.load(std::memory_order_acquire);
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield",
                            "ANOGS_PROBE 0x4b080c tid=%d lr_rva=0x%lx a0=0x%lx a1=0x%lx",
                            gettid(), static_cast<unsigned long>(lr - base),
                            static_cast<unsigned long>(a0), static_cast<unsigned long>(a1));
    }
    auto orig = reinterpret_cast<anogs_probe_fn>(g_orig_anogs_4b080c.load(std::memory_order_acquire));
    return orig ? orig(a0, a1, a2, a3) : 0;
}

static uintptr_t hook_anogs_4b03c0(uintptr_t a0, uintptr_t a1, uintptr_t a2, uintptr_t a3) {
    if (g_anogs_probe_4b03c0_cnt.fetch_add(1, std::memory_order_relaxed) < 64) {
        const uintptr_t lr = reinterpret_cast<uintptr_t>(__builtin_return_address(0));
        const uintptr_t base = g_anogs_orig_base.load(std::memory_order_acquire);
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield",
                            "ANOGS_PROBE 0x4b03c0 tid=%d lr_rva=0x%lx a0=0x%lx a1=0x%lx",
                            gettid(), static_cast<unsigned long>(lr - base),
                            static_cast<unsigned long>(a0), static_cast<unsigned long>(a1));
    }
    auto orig = reinterpret_cast<anogs_probe_fn>(g_orig_anogs_4b03c0.load(std::memory_order_acquire));
    return orig ? orig(a0, a1, a2, a3) : 0;
}

static void install_anogs_probe_hooks() {
    dl_iterate_phdr(anogs_orig_phdr_cb, nullptr);
    const uintptr_t base = g_anogs_orig_base.load(std::memory_order_acquire);
    if (!base) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "ANOGS_PROBE libanogs_orig base not found");
        return;
    }
    void* orig1 = nullptr;
    const bool ok1 = redtide::install_inline_hook(reinterpret_cast<void*>(base + 0x4b080c),
                                                  reinterpret_cast<void*>(hook_anogs_4b080c), &orig1);
    if (ok1) g_orig_anogs_4b080c.store(orig1, std::memory_order_release);
    void* orig2 = nullptr;
    const bool ok2 = redtide::install_inline_hook(reinterpret_cast<void*>(base + 0x4b03c0),
                                                  reinterpret_cast<void*>(hook_anogs_4b03c0), &orig2);
    if (ok2) g_orig_anogs_4b03c0.store(orig2, std::memory_order_release);
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield",
                        "ANOGS_PROBE installed base=0x%lx 0x4b080c=%d 0x4b03c0=%d",
                        static_cast<unsigned long>(base), ok1 ? 1 : 0, ok2 ? 1 : 0);
}
static std::atomic<void*> g_orig_tgkill{nullptr};
static std::atomic<void*> g_orig_tkill{nullptr};
static std::atomic<void*> g_orig_pthread_kill{nullptr};
static int g_fault_installed = 0;
static std::atomic<void*> g_orig_sigaction{nullptr};
static std::atomic<void*> g_chain_segv{nullptr};
static std::atomic<void*> g_chain_sigbus{nullptr};
static AllocEntry g_alloc_ring[kAllocRingSize];
static std::atomic<uint64_t> g_alloc_cursor{0};
static std::atomic<int> g_alloc_tracking{0};
static std::atomic<void*> g_orig_malloc{nullptr};
static std::atomic<void*> g_orig_free{nullptr};
static std::atomic<void*> g_orig_calloc{nullptr};
static std::atomic<void*> g_orig_realloc{nullptr};
static void describe_fault_address(uintptr_t addr);

using tgkill_fn = int (*)(int, int, int);
using tkill_fn = int (*)(int, int);
using pkill_fn = int (*)(pthread_t, int);

static void log_signal_sender(const char* via, long target, int sig, const void* caller) {
    Dl_info di{};
    const char* lib = "?";
    unsigned long rva = 0;
    if (caller && dladdr(caller, &di) && di.dli_fbase) {
        lib = di.dli_fname ? di.dli_fname : "?";
        const char* slash = strrchr(lib, '/');
        if (slash) lib = slash + 1;
        rva = static_cast<unsigned long>(reinterpret_cast<uintptr_t>(caller) - reinterpret_cast<uintptr_t>(di.dli_fbase));
    }
    __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
                        "SIGNAL_SEND via=%s tid=%d target=%ld sig=%d caller=%s+0x%lx",
                        via, gettid(), target, sig, lib, rva);
}

static void fault_handler(int sig, siginfo_t* info, void* ucontext_raw) {
    auto* uc = reinterpret_cast<ucontext_t*>(ucontext_raw);
    unsigned long pc = uc->uc_mcontext.pc;
    unsigned long lr = uc->uc_mcontext.regs[30];
    unsigned long sp = uc->uc_mcontext.sp;
    Dl_info di{};
    const char* lib = "?";
    unsigned long rva = 0;
    if (dladdr(reinterpret_cast<void*>(pc), &di) && di.dli_fbase) {
        lib = di.dli_fname ? di.dli_fname : "?";
        const char* slash = strrchr(lib, '/');
        if (slash) lib = slash + 1;
        rva = static_cast<unsigned long>(pc - reinterpret_cast<uintptr_t>(di.dli_fbase));
    }
    Dl_info ldi{};
    const char* llib = "?";
    unsigned long lrva = 0;
    if (dladdr(reinterpret_cast<void*>(lr), &ldi) && ldi.dli_fbase) {
        llib = ldi.dli_fname ? ldi.dli_fname : "?";
        const char* slash = strrchr(llib, '/');
        if (slash) llib = slash + 1;
        lrva = static_cast<unsigned long>(lr - reinterpret_cast<uintptr_t>(ldi.dli_fbase));
    }
    __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
                        "FIRST_FAULT sig=%d code=%d addr=%p tid=%d pc=0x%lx(%s+0x%lx) lr=0x%lx(%s+0x%lx) sp=0x%lx",
                        sig, info->si_code, info->si_addr, gettid(), pc, lib, rva, lr, llib, lrva, sp);
    describe_fault_address(reinterpret_cast<uintptr_t>(info->si_addr));

    // Quarantine: kill only the faulting worker thread (pthread_exit) instead of letting the
    // process die, by rewriting the signal context to resume at pthread_exit(NULL). The main
    // thread is excluded and still goes through the normal chain/SIG_DFL path below, since
    // killing it would leave the process in an unknown state anyway.
    if (g_ab_quarantine.load(std::memory_order_acquire) != 0 && gettid() != getpid()) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
                            "QUARANTINE killing tid=%d in place of process", gettid());
        uc->uc_mcontext.pc = reinterpret_cast<unsigned long>(pthread_exit);
        uc->uc_mcontext.regs[0] = 0;
        return;
    }

    // CrashSight installs its own handler after us; chain to whatever it registered so the
    // existing crash-report/tombstone flow still runs, and we only add the first-fault log.
    std::atomic<void*>& chain_slot = (sig == SIGBUS) ? g_chain_sigbus : g_chain_segv;
    if (auto* chained = reinterpret_cast<struct sigaction*>(chain_slot.load(std::memory_order_acquire))) {
        if ((chained->sa_flags & SA_SIGINFO) && chained->sa_sigaction) {
            chained->sa_sigaction(sig, info, ucontext_raw);
            return;
        }
        if (chained->sa_handler && chained->sa_handler != SIG_DFL && chained->sa_handler != SIG_IGN) {
            chained->sa_handler(sig);
            return;
        }
    }
    // Bypass our own sigaction hook: hook_sigaction swallows real syscalls for SIGSEGV/SIGBUS,
    // so signal(sig, SIG_DFL) here would just re-chain to itself and spin forever.
    struct sigaction dfl{};
    dfl.sa_handler = SIG_DFL;
    sigemptyset(&dfl.sa_mask);
    auto real_sigaction = reinterpret_cast<sigaction_fn>(g_orig_sigaction.load(std::memory_order_acquire));
    if (real_sigaction) real_sigaction(sig, &dfl, nullptr);
    else signal(sig, SIG_DFL);
    raise(sig);
}

static int hook_sigaction(int signum, const struct sigaction* act, struct sigaction* oldact) {
    if (g_fault_installed && (signum == SIGSEGV || signum == SIGBUS)) {
        std::atomic<void*>& chain_slot = (signum == SIGBUS) ? g_chain_sigbus : g_chain_segv;
        if (oldact) {
            if (auto* prev = reinterpret_cast<struct sigaction*>(chain_slot.load(std::memory_order_acquire))) {
                *oldact = *prev;
            } else {
                memset(oldact, 0, sizeof(*oldact));
            }
        }
        if (act) {
            chain_slot.store(new struct sigaction(*act), std::memory_order_release);
        }
        return 0;
    }
    auto orig = reinterpret_cast<sigaction_fn>(g_orig_sigaction.load(std::memory_order_acquire));
    return orig ? orig(signum, act, oldact) : -1;
}



static void record_alloc(void* ptr, size_t size, void* caller, bool freed) {
    if (!ptr) return;
    const uint64_t idx = g_alloc_cursor.fetch_add(1, std::memory_order_relaxed) % kAllocRingSize;
    AllocEntry& e = g_alloc_ring[idx];
    e.ptr.store(ptr, std::memory_order_relaxed);
    e.size.store(size, std::memory_order_relaxed);
    e.caller.store(caller, std::memory_order_relaxed);
    e.tid.store(gettid(), std::memory_order_relaxed);
    e.freed.store(freed ? 1 : 0, std::memory_order_release);
}

static void* hook_malloc(size_t size) {
    auto orig = reinterpret_cast<malloc_fn>(g_orig_malloc.load(std::memory_order_acquire));
    void* p = orig ? orig(size) : nullptr;
    if (g_alloc_tracking.load(std::memory_order_relaxed)) record_alloc(p, size, __builtin_return_address(0), false);
    return p;
}

static void hook_free(void* ptr) {
    if (g_alloc_tracking.load(std::memory_order_relaxed) && ptr) record_alloc(ptr, 0, __builtin_return_address(0), true);
    auto orig = reinterpret_cast<free_fn>(g_orig_free.load(std::memory_order_acquire));
    if (orig) orig(ptr);
}

static void* hook_calloc(size_t n, size_t size) {
    auto orig = reinterpret_cast<calloc_fn>(g_orig_calloc.load(std::memory_order_acquire));
    void* p = orig ? orig(n, size) : nullptr;
    if (g_alloc_tracking.load(std::memory_order_relaxed)) record_alloc(p, n * size, __builtin_return_address(0), false);
    return p;
}

static void* hook_realloc(void* ptr, size_t size) {
    if (g_alloc_tracking.load(std::memory_order_relaxed) && ptr) record_alloc(ptr, 0, __builtin_return_address(0), true);
    auto orig = reinterpret_cast<realloc_fn>(g_orig_realloc.load(std::memory_order_acquire));
    void* p = orig ? orig(ptr, size) : nullptr;
    if (g_alloc_tracking.load(std::memory_order_relaxed)) record_alloc(p, size, __builtin_return_address(0), false);
    return p;
}

static void install_alloc_tracking() {
    bool ok = true;
    if (void* fn = dlsym(RTLD_DEFAULT, "malloc")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_malloc), &orig)) g_orig_malloc.store(orig, std::memory_order_release);
        else ok = false;
    } else { ok = false; }
    if (void* fn = dlsym(RTLD_DEFAULT, "free")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_free), &orig)) g_orig_free.store(orig, std::memory_order_release);
        else ok = false;
    } else { ok = false; }
    if (void* fn = dlsym(RTLD_DEFAULT, "calloc")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_calloc), &orig)) g_orig_calloc.store(orig, std::memory_order_release);
        else ok = false;
    } else { ok = false; }
    if (void* fn = dlsym(RTLD_DEFAULT, "realloc")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_realloc), &orig)) g_orig_realloc.store(orig, std::memory_order_release);
        else ok = false;
    } else { ok = false; }
    g_alloc_tracking.store(ok ? 1 : 0, std::memory_order_release);
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "alloc tracking installed=%d ring=%zu", ok ? 1 : 0, kAllocRingSize);
}

// Scans the most recent allocations (newest first) for one whose [ptr, ptr+size) range
// contains the crash address, or whose freed pointer matches it exactly (UAF signal).
static void describe_fault_address(uintptr_t addr) {
    if (!g_alloc_tracking.load(std::memory_order_acquire)) return;
    const uint64_t end = g_alloc_cursor.load(std::memory_order_acquire);
    const uint64_t begin = end > kAllocRingSize ? end - kAllocRingSize : 0;
    for (uint64_t i = end; i-- > begin;) {
        AllocEntry& e = g_alloc_ring[i % kAllocRingSize];
        void* ptr = e.ptr.load(std::memory_order_relaxed);
        const size_t size = e.size.load(std::memory_order_relaxed);
        if (!ptr) continue;
        const auto start = reinterpret_cast<uintptr_t>(ptr);
        const bool in_range = size != 0 && addr >= start && addr < start + size;
        const bool exact_free = size == 0 && addr == start;
        if (!in_range && !exact_free) continue;
        Dl_info di{};
        const char* lib = "?";
        unsigned long rva = 0;
        void* caller = e.caller.load(std::memory_order_relaxed);
        if (caller && dladdr(caller, &di) && di.dli_fbase) {
            lib = di.dli_fname ? di.dli_fname : "?";
            const char* slash = strrchr(lib, '/');
            if (slash) lib = slash + 1;
            rva = static_cast<unsigned long>(reinterpret_cast<uintptr_t>(caller) - reinterpret_cast<uintptr_t>(di.dli_fbase));
        }
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
                            "FAULT_ADDR_OWNER addr=0x%lx block=0x%lx size=%zu freed=%d op_tid=%d op_caller=%s+0x%lx",
                            static_cast<unsigned long>(addr), static_cast<unsigned long>(start), size,
                            e.freed.load(std::memory_order_relaxed), e.tid.load(std::memory_order_relaxed), lib, rva);
        return;
    }
    __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "FAULT_ADDR_OWNER addr=0x%lx not found in tracked allocations", static_cast<unsigned long>(addr));
}

static void install_fault_trap() {
    struct sigaction sa{};
    sa.sa_sigaction = fault_handler;
    sa.sa_flags = SA_SIGINFO | SA_ONSTACK | SA_RESETHAND;
    sigemptyset(&sa.sa_mask);
    sigaction(SIGSEGV, &sa, nullptr);
    sigaction(SIGBUS, &sa, nullptr);
    g_fault_installed = 1;
    if (void* fn = dlsym(RTLD_DEFAULT, "sigaction")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_sigaction), &orig)) {
            g_orig_sigaction.store(orig, std::memory_order_release);
        }
    }
}

static int hook_tgkill(int tgid, int tid, int sig) {
    if (sig == SIGSEGV || sig == SIGBUS || sig == SIGABRT) {
        log_signal_sender("libc_tgkill", tid, sig, __builtin_return_address(0));
        if (g_ab_block_tkill.load(std::memory_order_acquire) != 0 && sig == SIGSEGV) return 0;
    }
    auto orig = reinterpret_cast<tgkill_fn>(g_orig_tgkill.load(std::memory_order_acquire));
    return orig ? orig(tgid, tid, sig) : -1;
}

static int hook_tkill(int tid, int sig) {
    if (sig == SIGSEGV || sig == SIGBUS || sig == SIGABRT) {
        log_signal_sender("libc_tkill", tid, sig, __builtin_return_address(0));
        if (g_ab_block_tkill.load(std::memory_order_acquire) != 0 && sig == SIGSEGV) return 0;
    }
    auto orig = reinterpret_cast<tkill_fn>(g_orig_tkill.load(std::memory_order_acquire));
    return orig ? orig(tid, sig) : -1;
}

static int hook_pthread_kill(pthread_t thread, int sig) {
    if (sig == SIGSEGV || sig == SIGBUS || sig == SIGABRT) {
        log_signal_sender("pthread_kill", static_cast<long>(thread), sig, __builtin_return_address(0));
        if (g_ab_block_tkill.load(std::memory_order_acquire) != 0 && sig == SIGSEGV) return 0;
    }
    auto orig = reinterpret_cast<pkill_fn>(g_orig_pthread_kill.load(std::memory_order_acquire));
    return orig ? orig(thread, sig) : -1;
}

static int read_prop_int(const char* name, int fallback) {
    char value[PROP_VALUE_MAX] = {};
    if (__system_property_get(name, value) <= 0) return fallback;
    if (value[0] >= '0' && value[0] <= '9' && value[1] == 0) return value[0] - '0';
    return fallback;
}

static int phdr_cb(struct dl_phdr_info* info, size_t, void*);
static const uint8_t* find_bytes(const uint8_t* hay, size_t hay_len, const uint8_t* needle, size_t needle_len);

static uint32_t* find_anort_fault_initializer() {
    if (!g_anort_base || g_anort_size < 8 * sizeof(uint32_t)) return nullptr;
    const auto* code = reinterpret_cast<const uint32_t*>(g_anort_base);
    const size_t words = g_anort_size / sizeof(uint32_t);
    uint32_t* match = nullptr;
    for (size_t i = 0; i + 8 <= words; ++i) {
        if (code[i] != 0x528010c0u ||                       // mov w0, #134 (rt_sigaction)
            code[i + 2] != 0xaa1f03e3u ||                  // mov x3, xzr
            code[i + 3] != 0x52800104u ||                  // mov w4, #8
            code[i + 5] != 0xf90003e8u ||                  // str x8, [sp]
            (code[i + 6] & 0xfffffc1fu) != 0xd63f0000u || // blr xN
            (code[i + 7] & 0xff00001fu) != 0x35000000u) continue; // cbnz w0
        if (match) return nullptr;
        match = const_cast<uint32_t*>(code + i + 6);
    }
    return match;
}

static bool patch_anort_fault_initializer() {
    if (g_ab_sig.load(std::memory_order_acquire) == 0) return false;
    if (g_anort_fault_patched || !g_anort_base) return g_anort_fault_patched != 0;
    auto* target = find_anort_fault_initializer();
    if (!target) {
        if (!g_anort_fault_search_logged) {
            g_anort_fault_search_logged = 1;
            __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort signal registration call missing or ambiguous");
        }
        return false;
    }
    long page_size = sysconf(_SC_PAGESIZE);
    if (page_size <= 0) page_size = 4096;
    uintptr_t page = reinterpret_cast<uintptr_t>(target) & ~(static_cast<uintptr_t>(page_size) - 1U);
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_WRITE | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_ERROR, "RedTideShield", "cannot patch anort signal registration call");
        return false;
    }
    __atomic_store_n(target, 0x52800000u, __ATOMIC_RELEASE); // mov w0, #0; keep initialization and cleanup
    __builtin___clear_cache(reinterpret_cast<char*>(target), reinterpret_cast<char*>(target + 1));
    if (mprotect(reinterpret_cast<void*>(page), static_cast<size_t>(page_size), PROT_READ | PROT_EXEC) != 0) {
        __android_log_print(ANDROID_LOG_WARN, "RedTideShield", "anort patch page could not be restored RX");
    }
    g_anort_fault_patched = 1;
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "skipped libanort signal registration call rva=0x%lx",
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
    if (nr == 129 || nr == 130 || nr == 131 || nr == 240) {
        const int sig = (nr == 131 || nr == 240) ? static_cast<int>(a3) : static_cast<int>(a2);
        const long target = (nr == 131 || nr == 240) ? static_cast<long>(a2) : static_cast<long>(a1);
        if (sig == SIGSEGV || sig == SIGBUS || sig == SIGABRT) {
            log_signal_sender(nr == 131 ? "raw_tgkill" : (nr == 130 ? "raw_tkill" : "raw_kill"),
                              target, sig, __builtin_return_address(0));
            if (g_ab_block_tkill.load(std::memory_order_acquire) != 0 && sig == SIGSEGV) return 0;
        }
    }
    if (nr == 101) {
        pid_t tid = gettid();
        if (g_vm_tid != 0 && tid == g_vm_tid) {
            if (__atomic_add_fetch(&g_vm_sleep_cnt, 1, __ATOMIC_RELAXED) == 1) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "VM first nanosleep ab_vm=%d", g_ab_vm.load(std::memory_order_acquire));
            }
            if (g_ab_vm.load(std::memory_order_acquire) != 0) {
                for (;;) sleep(3600);
            }
        }
        if (g_f6_tid != 0 && tid == g_f6_tid) {
            if (__atomic_add_fetch(&g_f6_sleep_cnt, 1, __ATOMIC_RELAXED) == 1) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "F6 first nanosleep ab_f6=%d", g_ab_f6.load(std::memory_order_acquire));
            }
            if (g_ab_f6.load(std::memory_order_acquire) != 0) {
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
    auto original = reinterpret_cast<pcreate_fn>(g_orig_pcreate.load(std::memory_order_acquire));
    if (!original) return EAGAIN;
    Dl_info di = {};
    dladdr(reinterpret_cast<void*>(fn), &di);
    if (di.dli_fname && (strstr(di.dli_fname, "libanort.so") || strstr(di.dli_fname, "libtprt.so")) && arg) {
        dl_iterate_phdr(phdr_cb, nullptr);
        patch_anort_fault_initializer();
        uintptr_t vt = *reinterpret_cast<uintptr_t*>(arg);
        if (vt > 0x10000 && vt < 0x800000000000ULL) {
            void* vfn = *reinterpret_cast<void**>(vt + 0x10);
            if (is_vm_vfunc(vfn)) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "VM thread vfn=%p", vfn);
                __atomic_store_n(&g_seen_vm, 1, __ATOMIC_RELEASE);
                WrapArg* wa = new WrapArg{fn, arg, &g_vm_tid};
                return original(t, a, wrapped_thread_entry, wa);
            }
            if (!__atomic_load_n(&g_seen_vm, __ATOMIC_ACQUIRE)) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "F6 thread vfn=%p", vfn);
                WrapArg* wa = new WrapArg{fn, arg, &g_f6_tid};
                return original(t, a, wrapped_thread_entry, wa);
            }
            const int nop_mode = g_ab_nop.load(std::memory_order_acquire);
            const uintptr_t vfn_addr = reinterpret_cast<uintptr_t>(vfn);
            const unsigned long vfn_rva = (g_anort_base && vfn_addr >= g_anort_base)
                ? static_cast<unsigned long>(vfn_addr - g_anort_base) : 0UL;
            const bool is_e4030 = vfn_rva == 0xe4030UL;
            const bool is_de92c = vfn_rva == 0xde92cUL;
            const bool should_nop =
                nop_mode == 2 ||
                (nop_mode == 1 && is_anort_status_monitor_vfn(vfn)) ||
                (nop_mode == 3 && is_e4030) ||
                (nop_mode == 4 && is_de92c) ||
                (nop_mode == 5 && (is_e4030 || is_de92c));
            if (should_nop) {
                __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "NOP thread vfn=%p rva=0x%lx mode=%d", vfn, vfn_rva, nop_mode);
                return original(t, a, nop_thread_entry, nullptr);
            }
            __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "pass thread vfn=%p rva=0x%lx mode=%d", vfn, vfn_rva, nop_mode);
        }
    }
    return original(t, a, fn, arg);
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
                        if (read_prop_int("debug.redtide.probe_fb0", 0) != 0) {
                            uint8_t valid = 0;
                            uint8_t same = 0;
                            for (unsigned s = 0; s < 8; ++s) {
                                const uint8_t* slot = reinterpret_cast<const uint8_t*>(fb0 + s * 10);
                                uint64_t encoded = 0;
                                memcpy(&encoded, slot, sizeof(encoded));
                                const uint64_t decoded = encoded ^ calc_mask(c, slot[8]);
                                if (encoded && decoded > 0x10000 && calc_cksum(decoded) == slot[9]) valid |= 1U << s;
                                if (decoded == orig) same |= 1U << s;
                            }
                            __android_log_print(ANDROID_LOG_INFO, "RedTideShield",
                                "FB0_PROBE before index=%llu valid=0x%02x same=0x%02x selected=0x%llx",
                                static_cast<unsigned long long>(idx), valid, same,
                                static_cast<unsigned long long>(orig));
                        }
                        g_raw_sys = reinterpret_cast<sys_fn>(orig);
                        uint64_t target = reinterpret_cast<uint64_t>(&my_syscall);
                        uint8_t ck = calc_cksum(target);
                        uint64_t enc = target ^ calc_mask(c, sl0[8]);
                        memcpy(sl0, &enc, sizeof(enc));
                        sl0[9] = ck;
                        g_patched = 1;
                        __android_log_print(ANDROID_LOG_INFO, "RedTideShield", "patched fb0=0x%lx c=0x%lx",
                            (unsigned long)g_fb0_off, (unsigned long)g_c_off);
                        if (read_prop_int("debug.redtide.probe_fb0", 0) != 0) {
                            uint8_t expected[80];
                            memcpy(expected, reinterpret_cast<const void*>(fb0), sizeof(expected));
                            unsigned seen = 1U << idx;
                            bool changed = false;
                            for (unsigned tick = 1; tick <= 9000; ++tick) {
                                usleep(100000);
                                const uintptr_t current = *reinterpret_cast<volatile uintptr_t*>(g_anort_base + g_fb0_off);
                                if (current != fb0) {
                                    __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
                                        "FB0_PROBE table_changed old=0x%lx new=0x%lx",
                                        static_cast<unsigned long>(fb0), static_cast<unsigned long>(current));
                                    break;
                                }
                                const unsigned selected = *reinterpret_cast<volatile uint64_t*>(fb0 + 0x50) & 7U;
                                if ((seen & (1U << selected)) == 0) {
                                    seen |= 1U << selected;
                                    __android_log_print(ANDROID_LOG_INFO, "RedTideShield",
                                        "FB0_PROBE new_index=%u seen=0x%02x", selected, seen);
                                }
                                if (!changed && memcmp(expected, reinterpret_cast<const void*>(fb0), sizeof(expected)) != 0) {
                                    changed = true;
                                    __android_log_print(ANDROID_LOG_ERROR, "RedTideShield",
                                        "FB0_PROBE slot_changed index=%u seen=0x%02x", selected, seen);
                                }
                                if (tick % 300 == 0) {
                                    __android_log_print(ANDROID_LOG_INFO, "RedTideShield",
                                        "FB0_PROBE heartbeat seconds=%u index=%u seen=0x%02x changed=%d",
                                        tick / 10, selected, seen, changed ? 1 : 0);
                                }
                            }
                        }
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

static void load_diagnostic_gadget() {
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
    // Frida Gadget init blocks long enough that ActivityManager's process-start
    // watchdog SIGKILLs the app ("failed to complete startup" ANR); delay past that window.
    timespec ts{10, 0};
    nanosleep(&ts, nullptr);
    load_diagnostic_gadget();
    return nullptr;
}

}  // namespace

extern "C" jint JNI_OnLoad(JavaVM* vm, void* reserved) {
    if (read_prop_int("debug.redtide.first_fault", 0) != 0) install_fault_trap();
    const int ab_sig = read_prop_int("debug.redtide.sig", 1);
    const int ab_vm = read_prop_int("debug.redtide.vm", 1);
    const int ab_f6 = read_prop_int("debug.redtide.f6", 1);
    const int ab_nop = read_prop_int("debug.redtide.nop", 2);
    const int ab_frida = read_prop_int("debug.redtide.frida", 0);
    const int ab_block_tkill = read_prop_int("debug.redtide.block_tkill", 0);
    // Off by default: inline-patching malloc/free/calloc/realloc races with any thread
    // already running inside them (e.g. ART's JIT thread pool), and its diagnostic
    // payoff (FAULT_ADDR_OWNER) has observed almost nothing in practice. Opt in only
    // for a dedicated investigation.
    const int ab_alloc = read_prop_int("debug.redtide.alloc", 0);
    const int ab_quarantine = read_prop_int("debug.redtide.quarantine", 0);
    if (ab_alloc != 0) install_alloc_tracking();
    g_ab_quarantine.store(ab_quarantine, std::memory_order_release);
    g_ab_sig.store(ab_sig, std::memory_order_release);
    g_ab_vm.store(ab_vm, std::memory_order_release);
    g_ab_f6.store(ab_f6, std::memory_order_release);
    g_ab_nop.store(ab_nop, std::memory_order_release);
    g_ab_block_tkill.store(ab_block_tkill, std::memory_order_release);
    __android_log_print(ANDROID_LOG_INFO, "RedTideShield",
                        "1.6.4 A/B config sig=%d vm=%d f6=%d nop=%d frida=%d block_tkill=%d alloc=%d",
                        ab_sig, ab_vm, ab_f6, ab_nop, ab_frida, ab_block_tkill, ab_alloc);
    if (void* fn = dlsym(RTLD_DEFAULT, "tgkill")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_tgkill), &orig)) {
            g_orig_tgkill.store(orig, std::memory_order_release);
        }
    }
    if (void* fn = dlsym(RTLD_DEFAULT, "tkill")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_tkill), &orig)) {
            g_orig_tkill.store(orig, std::memory_order_release);
        }
    }
    if (void* fn = dlsym(RTLD_DEFAULT, "pthread_kill")) {
        void* orig = nullptr;
        if (redtide::install_inline_hook(fn, reinterpret_cast<void*>(hook_pthread_kill), &orig)) {
            g_orig_pthread_kill.store(orig, std::memory_order_release);
        }
    }
    dl_iterate_phdr(phdr_cb, nullptr);
    patch_anort_fault_initializer();
    void* p = dlsym(RTLD_DEFAULT, "pthread_create");
    if (p && redtide::install_inline_hook(p, reinterpret_cast<void*>(hook_pcreate), &g_orig_pcreate)) {
        auto original = reinterpret_cast<pcreate_fn>(g_orig_pcreate.load(std::memory_order_acquire));
        pthread_t th;
        if (original && original(&th, nullptr, watch_thread, nullptr) == 0) {
            pthread_detach(th);
        }
    }
    if (ab_frida == 1) {
        pthread_t fth;
        auto original = reinterpret_cast<pcreate_fn>(g_orig_pcreate.load(std::memory_order_acquire));
        const int started = original ? original(&fth, nullptr, load_diagnostic_gadget_thread, nullptr)
                                     : pthread_create(&fth, nullptr, load_diagnostic_gadget_thread, nullptr);
        if (started == 0) pthread_detach(fth);
    }
    void* h = load_orig();
    if (h && read_prop_int("debug.redtide.probe_anogs", 0) != 0) {
        install_anogs_probe_hooks();
    }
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
