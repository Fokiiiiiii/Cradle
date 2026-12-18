#include "arm64_hook.hpp"
#include "arm64_reloc.hpp"

#include <android/log.h>

#include <cstdint>
#include <cstring>
#include <mutex>
#include <sys/mman.h>
#include <unistd.h>

namespace redtide {

namespace {

std::mutex g_tramp_mu;
uint8_t* g_tramp_page = nullptr;
size_t g_tramp_used = 0;
size_t g_tramp_cap = 0;

void* alloc_exec(size_t bytes) {
    std::lock_guard<std::mutex> lock(g_tramp_mu);
    size_t aligned = (bytes + 15U) & ~15U;
    if (!g_tramp_page || g_tramp_used + aligned > g_tramp_cap) {
        long ps = sysconf(_SC_PAGESIZE);
        size_t page_size = ps > 0 ? static_cast<size_t>(ps) : 4096U;
        size_t alloc_size = aligned > page_size ? ((aligned + page_size - 1U) & ~(page_size - 1U)) : page_size;
        void* p = mmap(nullptr, alloc_size, PROT_READ | PROT_WRITE | PROT_EXEC, MAP_PRIVATE | MAP_ANONYMOUS, -1, 0);
        if (p == MAP_FAILED) {
            return nullptr;
        }
        g_tramp_page = static_cast<uint8_t*>(p);
        g_tramp_used = 0;
        g_tramp_cap = alloc_size;
    }
    void* out = g_tramp_page + g_tramp_used;
    g_tramp_used += aligned;
    return out;
}

bool set_page_protection(void* addr, size_t len, int protection) {
    long ps = sysconf(_SC_PAGESIZE);
    size_t page_size = ps > 0 ? static_cast<size_t>(ps) : 4096U;
    uintptr_t start = reinterpret_cast<uintptr_t>(addr) & ~(page_size - 1U);
    uintptr_t end = (reinterpret_cast<uintptr_t>(addr) + len + page_size - 1U) & ~(page_size - 1U);
    return mprotect(reinterpret_cast<void*>(start), end - start, protection) == 0;
}

}

static bool install_inline_hook_impl(void* target, void* replacement,
                                     std::atomic<void*>* atomic_out, void** plain_out) {
    if (!target || !replacement || (!atomic_out && !plain_out)) {
        return false;
    }
    auto* src = reinterpret_cast<const uint32_t*>(target);
    auto reloc = relocate_arm64_prologue(src, 4, reinterpret_cast<uint64_t>(target));
    if (!reloc.ok) {
        return false;
    }
    size_t tramp_bytes = reloc.words.size() * sizeof(uint32_t);
    void* tramp = alloc_exec(tramp_bytes);
    if (!tramp) {
        return false;
    }
    std::memcpy(tramp, reloc.words.data(), tramp_bytes);
    __builtin___clear_cache(static_cast<char*>(tramp), static_cast<char*>(tramp) + tramp_bytes);

    std::vector<uint32_t> stub;
    stub.reserve(4);
    emit_abs_jump(stub, reinterpret_cast<uint64_t>(replacement), false);
    if (stub.size() != 4) {
        return false;
    }
    if (!set_page_protection(target, 16, PROT_READ | PROT_WRITE | PROT_EXEC)) {
        return false;
    }
    if (atomic_out) atomic_out->store(tramp, std::memory_order_release);
    else __atomic_store_n(plain_out, tramp, __ATOMIC_RELEASE);
    std::memcpy(target, stub.data(), 16);
    __builtin___clear_cache(static_cast<char*>(target), static_cast<char*>(target) + 16);
    if (!set_page_protection(target, 16, PROT_READ | PROT_EXEC)) {
        __android_log_print(ANDROID_LOG_WARN, "RedTide", "inline hook page could not be restored RX");
    }
    return true;
}

bool install_inline_hook(void* target, void* replacement, std::atomic<void*>* original_out) {
    return install_inline_hook_impl(target, replacement, original_out, nullptr);
}

bool install_inline_hook(void* target, void* replacement, void** original_out) {
    return install_inline_hook_impl(target, replacement, nullptr, original_out);
}

}
