#include "offline_patch.hpp"

#include <array>
#include <cstring>

namespace redtide::offline {

namespace {

constexpr size_t kXUrlHeaderSize = 0x110;
constexpr size_t kXUrlTotalOffset = 0x18;
constexpr size_t kXUrlDataOffsetPos = 0x20;
constexpr size_t kXUrlObjectSizeOffset = 0x84;
constexpr size_t kXUrlSignatureOffset = 0xFC;
constexpr uint64_t kExpectedXUrlDataOffset = 0xE0;
constexpr char kXUrlSignature[20] = {
    0x10, 0x00, 0x00, 0x00, 'X', 'U', 'r', 'l', 'P', 'e',
    'r',  'f',  'i',  'x',  'C', 'o', 'n', 'f', 'i', 'g',
};

constexpr size_t kDexHeaderSize = 112;
constexpr size_t kDexChecksumOffset = 8;
constexpr size_t kDexSignatureOffset = 12;
constexpr size_t kDexHashStartOffset = 32;

constexpr std::string_view kClsCommonUtils = "Lcom/kr/libcommon/tools/CommonUtils;";
constexpr std::string_view kClsCpNetUtil = "Lcom/kr/libcommon/tools/CpNetUtil;";
constexpr std::string_view kClsCpNetEnum = "Lcom/kr/libcommon/tools/CpNetEnum;";
constexpr std::string_view kClsUnityNet = "Lcom/unity3d/player/NetworkConnectivity;";
constexpr std::string_view kClsUnityNetNougat = "Lcom/unity3d/player/NetworkConnectivityNougat;";

inline uint16_t read_le16(const uint8_t* p) {
    return static_cast<uint16_t>(p[0]) | (static_cast<uint16_t>(p[1]) << 8);
}

inline uint32_t read_le32(const uint8_t* p) {
    return static_cast<uint32_t>(p[0]) |
           (static_cast<uint32_t>(p[1]) << 8) |
           (static_cast<uint32_t>(p[2]) << 16) |
           (static_cast<uint32_t>(p[3]) << 24);
}

inline uint64_t read_be64(const uint8_t* p) {
    uint64_t v = 0;
    for (int i = 0; i < 8; ++i) {
        v = (v << 8) | p[i];
    }
    return v;
}

inline void write_le16(uint8_t* p, uint16_t v) {
    p[0] = static_cast<uint8_t>(v & 0xFFU);
    p[1] = static_cast<uint8_t>((v >> 8) & 0xFFU);
}

inline void write_le32(uint8_t* p, uint32_t v) {
    for (int i = 0; i < 4; ++i) {
        p[i] = static_cast<uint8_t>((v >> (i * 8)) & 0xFFU);
    }
}

inline void write_be64(uint8_t* p, uint64_t v) {
    for (int i = 7; i >= 0; --i) {
        p[i] = static_cast<uint8_t>(v & 0xFFU);
        v >>= 8;
    }
}

inline uint32_t rotl32(uint32_t x, unsigned n) {
    return (x << n) | (x >> (32U - n));
}

inline uint32_t align4(uint32_t n) {
    return (n + 3U) & ~3U;
}

std::string strip_trailing_slashes(std::string_view value) {
    while (!value.empty() && value.back() == '/') {
        value.remove_suffix(1);
    }
    return std::string(value);
}

bool read_uleb128(std::span<const uint8_t> data, size_t& pos, uint32_t& out) {
    uint32_t result = 0;
    uint32_t shift = 0;
    for (int i = 0; i < 5; ++i) {
        if (pos >= data.size()) {
            return false;
        }
        const uint8_t byte = data[pos++];
        if (i == 4 && (byte & 0xF0U) != 0) {
            return false;
        }
        result |= static_cast<uint32_t>(byte & 0x7FU) << shift;
        if ((byte & 0x80U) == 0) {
            out = result;
            return true;
        }
        shift += 7;
    }
    return false;
}

bool dex_read_string(std::span<const uint8_t> data, uint32_t string_ids_off, uint32_t string_ids_cnt,
                     uint32_t sid, std::string_view& out) {
    if (sid >= string_ids_cnt) {
        return false;
    }
    const size_t entry_off = static_cast<size_t>(string_ids_off) + static_cast<size_t>(sid) * 4U;
    if (entry_off + 4U > data.size()) {
        return false;
    }
    size_t pos = read_le32(data.data() + entry_off);
    uint32_t utf16_len = 0;
    if (!read_uleb128(data, pos, utf16_len)) {
        return false;
    }
    (void)utf16_len;
    const size_t start = pos;
    while (pos < data.size() && data[pos] != 0) {
        ++pos;
    }
    if (pos >= data.size()) {
        return false;
    }
    out = std::string_view(reinterpret_cast<const char*>(data.data() + start), pos - start);
    return true;
}

bool dex_read_type(std::span<const uint8_t> data, uint32_t string_ids_off, uint32_t string_ids_cnt,
                   uint32_t type_ids_off, uint32_t type_ids_cnt, uint32_t tid, std::string_view& out) {
    if (tid >= type_ids_cnt) {
        return false;
    }
    const size_t entry_off = static_cast<size_t>(type_ids_off) + static_cast<size_t>(tid) * 4U;
    if (entry_off + 4U > data.size()) {
        return false;
    }
    return dex_read_string(data, string_ids_off, string_ids_cnt, read_le32(data.data() + entry_off), out);
}

int32_t dex_find_field(std::span<const uint8_t> data, uint32_t string_ids_off, uint32_t string_ids_cnt,
                       uint32_t type_ids_off, uint32_t type_ids_cnt, uint32_t field_ids_off,
                       uint32_t field_ids_cnt, std::string_view cls_desc, std::string_view type_desc,
                       std::string_view field_name) {
    for (uint32_t i = 0; i < field_ids_cnt; ++i) {
        const size_t off = static_cast<size_t>(field_ids_off) + static_cast<size_t>(i) * 8U;
        if (off + 8U > data.size()) {
            return -1;
        }
        const uint16_t cidx = read_le16(data.data() + off);
        const uint16_t tidx = read_le16(data.data() + off + 2U);
        const uint32_t nidx = read_le32(data.data() + off + 4U);
        std::string_view name;
        std::string_view cls;
        std::string_view type;
        if (!dex_read_string(data, string_ids_off, string_ids_cnt, nidx, name) || name != field_name) {
            continue;
        }
        if (dex_read_type(data, string_ids_off, string_ids_cnt, type_ids_off, type_ids_cnt, cidx, cls) &&
            cls == cls_desc &&
            dex_read_type(data, string_ids_off, string_ids_cnt, type_ids_off, type_ids_cnt, tidx, type) &&
            type == type_desc) {
            return static_cast<int32_t>(i);
        }
    }
    return -1;
}

bool replace_dex_method_body(std::vector<uint8_t>& buf, uint32_t code_off,
                             std::span<const uint8_t> insns, std::string& error) {
    if (static_cast<size_t>(code_off) + 16U > buf.size()) {
        error = "DEX code_item out of bounds";
        return false;
    }
    const uint16_t regs = read_le16(buf.data() + code_off);
    const uint32_t insns_units = read_le32(buf.data() + code_off + 12U);
    const size_t total_bytes = static_cast<size_t>(insns_units) * 2U;
    const size_t insns_off = static_cast<size_t>(code_off) + 16U;
    if (regs < 1U) {
        error = "DEX method has registers_size < 1";
        return false;
    }
    if ((insns.size() % 2U) != 0 || insns.size() > total_bytes || insns_off + total_bytes > buf.size()) {
        error = "DEX replacement bytecode does not fit in method body";
        return false;
    }
    std::memset(buf.data() + insns_off, 0, total_bytes);
    std::memcpy(buf.data() + insns_off, insns.data(), insns.size());
    return true;
}

bool replace_json_string_field(std::string& json, std::string_view key, std::string_view new_value) {
    std::string needle;
    needle.reserve(key.size() + 2U);
    needle.push_back('"');
    needle.append(key);
    needle.push_back('"');

    const size_t key_pos = json.find(needle);
    if (key_pos == std::string::npos) {
        return false;
    }
    size_t pos = key_pos + needle.size();
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t' || json[pos] == '\r' || json[pos] == '\n')) {
        ++pos;
    }
    if (pos >= json.size() || json[pos] != ':') {
        return false;
    }
    ++pos;
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t' || json[pos] == '\r' || json[pos] == '\n')) {
        ++pos;
    }
    if (pos >= json.size() || json[pos] != '"') {
        return false;
    }
    const size_t value_start = pos + 1U;
    size_t value_end = value_start;
    while (value_end < json.size()) {
        if (json[value_end] == '\\') {
            value_end += 2U;
            continue;
        }
        if (json[value_end] == '"') {
            break;
        }
        ++value_end;
    }
    if (value_end >= json.size()) {
        return false;
    }
    json.replace(value_start, value_end - value_start, new_value);
    return true;
}

void sha1_process_block(const uint8_t block[64], uint32_t state[5]) {
    uint32_t w[80];
    for (int i = 0; i < 16; ++i) {
        w[i] = (static_cast<uint32_t>(block[i * 4]) << 24) |
               (static_cast<uint32_t>(block[i * 4 + 1]) << 16) |
               (static_cast<uint32_t>(block[i * 4 + 2]) << 8) |
               static_cast<uint32_t>(block[i * 4 + 3]);
    }
    for (int i = 16; i < 80; ++i) {
        w[i] = rotl32(w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16], 1U);
    }

    uint32_t a = state[0];
    uint32_t b = state[1];
    uint32_t c = state[2];
    uint32_t d = state[3];
    uint32_t e = state[4];

    for (int i = 0; i < 80; ++i) {
        uint32_t f = 0;
        uint32_t k = 0;
        if (i < 20) {
            f = (b & c) | ((~b) & d);
            k = 0x5A827999U;
        } else if (i < 40) {
            f = b ^ c ^ d;
            k = 0x6ED9EBA1U;
        } else if (i < 60) {
            f = (b & c) | (b & d) | (c & d);
            k = 0x8F1BBCDCU;
        } else {
            f = b ^ c ^ d;
            k = 0xCA62C1D6U;
        }
        const uint32_t temp = rotl32(a, 5U) + f + e + k + w[i];
        e = d;
        d = c;
        c = rotl32(b, 30U);
        b = a;
        a = temp;
    }

    state[0] += a;
    state[1] += b;
    state[2] += c;
    state[3] += d;
    state[4] += e;
}

}

uint32_t compute_adler32(std::span<const uint8_t> data) {
    constexpr uint32_t kMod = 65521U;
    uint32_t a = 1U;
    uint32_t b = 0U;
    for (uint8_t byte : data) {
        a += byte;
        if (a >= kMod) {
            a -= kMod;
        }
        b += a;
        if (b >= kMod) {
            b -= kMod;
        }
    }
    return (b << 16) | a;
}

void compute_sha1(std::span<const uint8_t> data, uint8_t out_digest[20]) {
    uint32_t state[5] = {
        0x67452301U, 0xEFCDAB89U, 0x98BADCFEU, 0x10325476U, 0xC3D2E1F0U,
    };

    size_t offset = 0;
    while (offset + 64U <= data.size()) {
        sha1_process_block(data.data() + offset, state);
        offset += 64U;
    }

    uint8_t tail[128] = {};
    const size_t rem = data.size() - offset;
    if (rem > 0) {
        std::memcpy(tail, data.data() + offset, rem);
    }
    tail[rem] = 0x80U;

    const size_t tail_len = (rem + 9U <= 64U) ? 64U : 128U;
    const uint64_t bit_len = static_cast<uint64_t>(data.size()) * 8ULL;
    write_be64(tail + tail_len - 8U, bit_len);

    sha1_process_block(tail, state);
    if (tail_len == 128U) {
        sha1_process_block(tail + 64U, state);
    }

    for (int i = 0; i < 5; ++i) {
        out_digest[i * 4] = static_cast<uint8_t>((state[i] >> 24) & 0xFFU);
        out_digest[i * 4 + 1] = static_cast<uint8_t>((state[i] >> 16) & 0xFFU);
        out_digest[i * 4 + 2] = static_cast<uint8_t>((state[i] >> 8) & 0xFFU);
        out_digest[i * 4 + 3] = static_cast<uint8_t>(state[i] & 0xFFU);
    }
}

XUrlPatchResult patch_xurl_config(std::span<const uint8_t> input, std::string_view server_origin) {
    XUrlPatchResult result;
    const std::string base = strip_trailing_slashes(server_origin);
    if (base.empty()) {
        result.error = "Server origin is empty";
        return result;
    }
    if (input.size() < kXUrlHeaderSize) {
        result.error = "XUrlPerfixConfig is smaller than header size";
        return result;
    }
    if (read_be64(input.data() + kXUrlTotalOffset) != input.size()) {
        result.error = "XUrlPerfixConfig header total size mismatch";
        return result;
    }
    if (read_be64(input.data() + kXUrlDataOffsetPos) != kExpectedXUrlDataOffset) {
        result.error = "Unexpected XUrlPerfixConfig data offset";
        return result;
    }
    if (std::memcmp(input.data() + kXUrlSignatureOffset, kXUrlSignature, sizeof(kXUrlSignature)) != 0) {
        result.error = "Unexpected XUrlPerfixConfig signature";
        return result;
    }

    size_t pos = kXUrlHeaderSize;
    while (pos + 8U <= input.size()) {
        const uint32_t flag = read_le32(input.data() + pos);
        const uint32_t str_len = read_le32(input.data() + pos + 4U);
        pos += 8U;
        const size_t padded = align4(str_len);
        if (flag != 1U || pos + padded > input.size()) {
            result.error = "Malformed XUrlPerfixConfig entry";
            return result;
        }
        result.original_urls.emplace_back(reinterpret_cast<const char*>(input.data() + pos), str_len);
        pos += padded;
    }
    if (pos != input.size() || result.original_urls.empty()) {
        result.error = "XUrlPerfixConfig trailing bytes or missing entries";
        return result;
    }

    result.target_url = base + "/prod";
    const uint32_t target_len = static_cast<uint32_t>(result.target_url.size());
    const uint32_t target_padded = align4(target_len);

    std::vector<uint8_t> entry(8U + target_padded, 0);
    write_le32(entry.data(), 1U);
    write_le32(entry.data() + 4U, target_len);
    std::memcpy(entry.data() + 8U, result.target_url.data(), target_len);

    const size_t entry_count = result.original_urls.size();
    result.bytes.reserve(kXUrlHeaderSize + entry_count * entry.size());
    result.bytes.insert(result.bytes.end(), input.begin(), input.begin() + static_cast<ptrdiff_t>(kXUrlHeaderSize));
    for (size_t i = 0; i < entry_count; ++i) {
        result.bytes.insert(result.bytes.end(), entry.begin(), entry.end());
    }

    const uint64_t new_total = result.bytes.size();
    const uint32_t new_obj_size = static_cast<uint32_t>(new_total - kExpectedXUrlDataOffset);
    write_be64(result.bytes.data() + kXUrlTotalOffset, new_total);
    write_le32(result.bytes.data() + kXUrlObjectSizeOffset, new_obj_size);
    result.ok = true;
    return result;
}

SdkConfigPatchResult patch_sdk_config(std::string_view input_json, std::string_view server_origin) {
    SdkConfigPatchResult result;
    const std::string base = strip_trailing_slashes(server_origin);
    if (base.empty()) {
        result.error = "Server origin is empty";
        return result;
    }

    result.json.assign(input_json);
    const std::pair<std::string_view, std::string> replacements[] = {
        {"KR_HOST", base},
        {"KR_HOST_STANDBY", base},
        {"KR_DATA_HOST", base},
        {"KR_TE_HOST", base + "/"},
        {"KR_PRIVACY_HOST", base + "/pro"},
        {"KR_PRIVACY_HOST_STANDBY", base + "/pro"},
    };
    for (const auto& [key, val] : replacements) {
        if (replace_json_string_field(result.json, key, val)) {
            ++result.replaced_keys;
        }
    }
    if (result.replaced_keys == 0) {
        result.error = "No matching KR_* host keys found in SDK config";
        return result;
    }
    result.ok = true;
    return result;
}

DexPatchResult patch_dex_offline_checks(std::vector<uint8_t>& dex_bytes, std::string_view dex_name) {
    DexPatchResult result;
    if (dex_bytes.size() < kDexHeaderSize || std::memcmp(dex_bytes.data(), "dex\n", 4) != 0) {
        result.ok = true;
        return result;
    }

    const std::span<const uint8_t> data(dex_bytes);
    const uint32_t string_ids_cnt = read_le32(data.data() + 0x38U);
    const uint32_t string_ids_off = read_le32(data.data() + 0x3CU);
    const uint32_t type_ids_cnt = read_le32(data.data() + 0x40U);
    const uint32_t type_ids_off = read_le32(data.data() + 0x44U);
    const uint32_t proto_ids_cnt = read_le32(data.data() + 0x48U);
    const uint32_t proto_ids_off = read_le32(data.data() + 0x4CU);
    const uint32_t field_ids_cnt = read_le32(data.data() + 0x50U);
    const uint32_t field_ids_off = read_le32(data.data() + 0x54U);
    const uint32_t method_ids_cnt = read_le32(data.data() + 0x58U);
    const uint32_t method_ids_off = read_le32(data.data() + 0x5CU);
    const uint32_t class_defs_cnt = read_le32(data.data() + 0x60U);
    const uint32_t class_defs_off = read_le32(data.data() + 0x64U);

    int32_t type_wifi_field = -1;

    for (uint32_t i = 0; i < class_defs_cnt; ++i) {
        const size_t cd_off = static_cast<size_t>(class_defs_off) + static_cast<size_t>(i) * 32U;
        if (cd_off + 32U > data.size()) {
            result.error = "DEX class_def out of bounds";
            return result;
        }
        const uint32_t cls_idx = read_le32(data.data() + cd_off);
        const uint32_t cdata_off = read_le32(data.data() + cd_off + 24U);
        if (cdata_off == 0) {
            continue;
        }
        std::string_view cls_desc;
        if (!dex_read_type(data, string_ids_off, string_ids_cnt, type_ids_off, type_ids_cnt, cls_idx, cls_desc)) {
            continue;
        }
        if (cls_desc != kClsCommonUtils && cls_desc != kClsCpNetUtil &&
            cls_desc != kClsUnityNet && cls_desc != kClsUnityNetNougat) {
            continue;
        }

        size_t pos = cdata_off;
        uint32_t static_fields = 0;
        uint32_t instance_fields = 0;
        uint32_t direct_methods = 0;
        uint32_t virtual_methods = 0;
        if (!read_uleb128(data, pos, static_fields) || !read_uleb128(data, pos, instance_fields) ||
            !read_uleb128(data, pos, direct_methods) || !read_uleb128(data, pos, virtual_methods)) {
            result.error = "Truncated DEX class_data_item";
            return result;
        }
        for (uint32_t f = 0; f < static_fields + instance_fields; ++f) {
            uint32_t dummy = 0;
            if (!read_uleb128(data, pos, dummy) || !read_uleb128(data, pos, dummy)) {
                result.error = "Truncated DEX field entry";
                return result;
            }
        }

        for (uint32_t method_count : {direct_methods, virtual_methods}) {
            uint32_t mid = 0;
            for (uint32_t m = 0; m < method_count; ++m) {
                uint32_t diff = 0;
                uint32_t access_flags = 0;
                uint32_t code_off = 0;
                if (!read_uleb128(data, pos, diff) || !read_uleb128(data, pos, access_flags) ||
                    !read_uleb128(data, pos, code_off)) {
                    result.error = "Truncated DEX method entry";
                    return result;
                }
                (void)access_flags;
                mid += diff;
                if (code_off == 0 || mid >= method_ids_cnt) {
                    continue;
                }
                const size_t mp = static_cast<size_t>(method_ids_off) + static_cast<size_t>(mid) * 8U;
                if (mp + 8U > data.size()) {
                    continue;
                }
                const uint16_t pidx = read_le16(data.data() + mp + 2U);
                const uint32_t nidx = read_le32(data.data() + mp + 4U);
                if (pidx >= proto_ids_cnt) {
                    continue;
                }
                const size_t pp = static_cast<size_t>(proto_ids_off) + static_cast<size_t>(pidx) * 12U;
                if (pp + 12U > data.size()) {
                    continue;
                }

                std::string_view mname;
                std::string_view shorty;
                std::string_view ret_type;
                if (!dex_read_string(data, string_ids_off, string_ids_cnt, nidx, mname) ||
                    !dex_read_string(data, string_ids_off, string_ids_cnt, read_le32(data.data() + pp), shorty) ||
                    !dex_read_type(data, string_ids_off, string_ids_cnt, type_ids_off, type_ids_cnt,
                                   read_le32(data.data() + pp + 4U), ret_type)) {
                    continue;
                }

                if (cls_desc == kClsCommonUtils && mname == "isNetworkConnected" && shorty == "ZL" && ret_type == "Z") {
                    constexpr uint8_t kReturnTrue[] = {0x12, 0x10, 0x0F, 0x00};
                    if (!replace_dex_method_body(dex_bytes, code_off, kReturnTrue, result.error)) {
                        return result;
                    }
                    result.patch_mask |= kCommonUtilsConnected;
                    result.modified = true;
                    result.patched_methods.push_back(std::string(dex_name) + ":CommonUtils.isNetworkConnected");
                } else if (cls_desc == kClsCpNetUtil && mname == "getNetType" && shorty == "L" &&
                           ret_type == kClsCpNetEnum) {
                    if (type_wifi_field < 0) {
                        type_wifi_field = dex_find_field(data, string_ids_off, string_ids_cnt, type_ids_off,
                                                         type_ids_cnt, field_ids_off, field_ids_cnt,
                                                         kClsCpNetEnum, kClsCpNetEnum, "TYPE_WIFI");
                    }
                    if (type_wifi_field < 0) {
                        result.error = "CpNetEnum.TYPE_WIFI field not found";
                        return result;
                    }
                    std::array<uint8_t, 6> ins = {0x62, 0x00, 0x00, 0x00, 0x11, 0x00};
                    write_le16(ins.data() + 2U, static_cast<uint16_t>(type_wifi_field));
                    if (!replace_dex_method_body(dex_bytes, code_off, ins, result.error)) {
                        return result;
                    }
                    result.patch_mask |= kCpNetUtilWifi;
                    result.modified = true;
                    result.patched_methods.push_back(std::string(dex_name) + ":CpNetUtil.getNetType");
                } else if (cls_desc == kClsUnityNet && mname == "b" && shorty == "I" && ret_type == "I") {
                    constexpr uint8_t kReturnWifi[] = {0x12, 0x20, 0x0F, 0x00};
                    if (!replace_dex_method_body(dex_bytes, code_off, kReturnWifi, result.error)) {
                        return result;
                    }
                    result.patch_mask |= kUnityNetworkConnectivity;
                    result.modified = true;
                    result.patched_methods.push_back(std::string(dex_name) + ":NetworkConnectivity.b");
                } else if (cls_desc == kClsUnityNetNougat && mname == "b" && shorty == "I" && ret_type == "I") {
                    constexpr uint8_t kReturnWifi[] = {0x12, 0x20, 0x0F, 0x00};
                    if (!replace_dex_method_body(dex_bytes, code_off, kReturnWifi, result.error)) {
                        return result;
                    }
                    result.patch_mask |= kUnityNetworkConnectivityNougat;
                    result.modified = true;
                    result.patched_methods.push_back(std::string(dex_name) + ":NetworkConnectivityNougat.b");
                }
            }
        }
    }

    if (result.modified) {
        compute_sha1(std::span<const uint8_t>(dex_bytes).subspan(kDexHashStartOffset),
                     dex_bytes.data() + kDexSignatureOffset);
        const uint32_t adler = compute_adler32(std::span<const uint8_t>(dex_bytes).subspan(kDexSignatureOffset));
        write_le32(dex_bytes.data() + kDexChecksumOffset, adler);
    }
    result.ok = true;
    return result;
}

}
