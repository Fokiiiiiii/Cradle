#pragma once

#include <cstddef>
#include <cstdint>
#include <optional>

namespace redtide {

struct ShieldPollPatch {
    size_t call_word;
    size_t resume_word;
    uint32_t branch_opcode;
};

inline std::optional<ShieldPollPatch> find_anort_status_poll(const uint32_t* code, size_t words) {
    if (!code || words < 30) return std::nullopt;
    std::optional<ShieldPollPatch> found;
    for (size_t i = 3; i + 2 < words; ++i) {
        if (code[i - 2] != 0x52800041U || (code[i - 1] & 0xfc000000U) != 0x94000000U ||
            code[i] != 0x6f00e400U || code[i + 1] != 0x52800655U ||
            code[i + 2] != 0xad0003e0U) continue;

        size_t call = words;
        for (size_t j = i + 3; j + 1 < words && j <= i + 24; ++j) {
            if (code[j - 4] == 0xaa0003e1U && code[j - 3] == 0x910003e2U &&
                code[j - 2] == 0xaa1403e0U && code[j - 1] == 0x52800403U &&
                (code[j] & 0xfc000000U) == 0x94000000U &&
                (code[j + 1] & 0xff00001fU) == 0xb5000000U) {
                if (call != words) return std::nullopt;
                call = j;
            }
        }
        if (call == words) continue;

        size_t resume = words;
        for (size_t k = call + 2; k + 2 < words && k <= call + 64; ++k) {
            if (code[k] == 0xaa1f03e0U && (code[k + 1] & 0xfc000000U) == 0x94000000U &&
                code[k + 2] == 0xf9002660U) {
                if (resume != words) return std::nullopt;
                resume = k;
            }
        }
        if (resume == words || resume - call >= (1U << 25) || found) return std::nullopt;
        found = ShieldPollPatch{call, resume, 0x14000000U | static_cast<uint32_t>(resume - call)};
    }
    return found;
}

}  // namespace redtide
