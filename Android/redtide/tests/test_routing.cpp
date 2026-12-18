#include "arm64_reloc.hpp"
#include "routing.hpp"
#include "shield_poll.hpp"

#include <cassert>
#include <cstdint>
#include <iostream>

int main() {
    auto def = redtide::parse_config("", "com.herogame.gplay.punishing.grayraven.jp");
    assert(def.origin == "http://127.0.0.1:8080");
    assert(!def.trace);

    auto custom = redtide::parse_config("origin=http://127.0.0.1:9090/\ntrace=1\n", "com.kurogame.punishing.grayraven.en");
    assert(custom.origin == "http://127.0.0.1:9090");
    assert(custom.trace);

    auto r1 = redtide::rewrite_url(def, "https://prod-jpcdn-ak.pgr-game.com/prod/client/config/u6ub/com.kurogame.punishing.grayraven.jp/4.9.0/android/config.tab?v=1");
    assert(!r1.has_value());

    struct RegionCase {
        const char* package;
        const char* region;
    };
    constexpr RegionCase regions[] = {
        {"com.kurogame.punishing.grayraven.en", "en"},
        {"com.herogame.gplay.punishing.grayraven.jp", "jp"},
        {"com.kurogame.punishing.grayraven.kr", "kr"},
        {"com.kurogame.punishing.grayraven.tw", "tw"},
        {"com.kurogame.haru.kuro", "cn"},
        {"com.kurogame.gplay.haru.hero:worker", "cn"},
        {"com.kurogame.punishing.grayraven.jp", "jp"},
    };
    for (const auto& item : regions) {
        const auto config = redtide::parse_config("", item.package);
        const std::string expected = config.origin + "/api/Login/Login-" + item.region + "-android?v=1#keep";
        for (const char* suffix : {"", "-jp", "-kr-android"}) {
            const auto redirect = redtide::rewrite_url(
                config, std::string("https://prod-jpcdn-ak.pgr-game.com/api/Login/Login") + suffix + "?v=1#keep"
            );
            assert(redirect.has_value() && *redirect == expected);
        }
    }

    const auto unknown = redtide::parse_config("", "com.example.grayraven.jp");
    assert(!redtide::rewrite_url(unknown, "https://prod-jpcdn-ak.pgr-game.com/api/Login/Login"));
    assert(!redtide::rewrite_url(unknown, "https://server.example/sdkcom/v2/sys/conf.lg"));
    for (const char* origin : {
             "http://", "https:///", "https://public.example:8080", "http://localhost@public.example:8080",
             "http://public.example@localhost:8080", "http://127.0.0.1:65536",
             "http://127.0.0.1:0", "http://127.0.0.1:8080/path",
             "http://localhost:8080?redirect=x", "http://[::1]other:8080",
         }) {
        const auto invalid = redtide::parse_config(std::string("origin=") + origin, regions[0].package);
        assert(invalid.origin.empty());
        assert(!redtide::rewrite_url(invalid, "https://prod-jpcdn-ak.pgr-game.com/api/Login/Login"));
    }
    const auto ipv6 = redtide::parse_config("origin=https://[::1]:8443/", regions[0].package);
    assert(ipv6.origin == "https://[::1]:8443");
    assert(redtide::rewrite_url(ipv6, "https://prod-jpcdn-ak.pgr-game.com/api/Login/Login") ==
           "https://[::1]:8443/api/Login/Login-en-android");
    assert(!redtide::rewrite_url(def, "https://server.example?next=/api/Login/Login"));
    assert(!redtide::rewrite_url(def, "https://trusted.example@other.example/api/Login/Login"));
    assert(!redtide::rewrite_url(def, "https://server.example/sdkcom/../unrelated"));
    assert(!redtide::rewrite_url(def, "https://prod-jpcdn-ak.pgr-game.com/api/Login/Login-invalid"));
    assert(!redtide::rewrite_url(def, "https://[::1]:8443/api/Login/Login"));

    auto r2 = redtide::rewrite_url(def, "https://sdkapi.kurogame-service.com/sdkcom/v2/sys/conf.lg");
    assert(r2.has_value() && *r2 == "http://127.0.0.1:8080/sdkcom/v2/sys/conf.lg");

    auto r3 = redtide::rewrite_url(def, "https://sdkapi.kurogame.com/ad-service/v1/sendEvent");
    assert(!r3.has_value());

    auto r4 = redtide::rewrite_url(def, "http://prod.twzspnslog.pgr-game.com:50000/feedback?event=login");
    assert(!r4.has_value());
    assert(!redtide::rewrite_url(def, "https://unrelated.example/sdkcom/v2/sys/conf.lg"));
    assert(!redtide::rewrite_url(def, "https://unrelated.example/api/Login/Login"));

    auto r5 = redtide::rewrite_url(def, "client/notice/config/key/pkg/4.9.0/LoginNotice.json");
    assert(r5.has_value() && *r5 == "http://127.0.0.1:8080/prod/client/notice/config/key/pkg/4.9.0/LoginNotice.json");

    assert(!redtide::rewrite_url(def, "https://prod-jpcdn-ak.pgr-game.com/prod/client/patch/index").has_value());
    assert(!redtide::rewrite_url(def, "https://prod-zspnsalicdn.kurogame.com/prod/client/patch/1829549/matrix/foo.uab").has_value());
    assert(!redtide::rewrite_url(def, "https://sdkapi.kurogame.com/sdk/trade/v1/order/query").has_value());
    assert(!redtide::rewrite_url(def, "http://127.0.0.1:8080/prod/client/config/test").has_value());
    assert(!redtide::rewrite_url(def, "http://localhost:8080/api").has_value());


    uint32_t sample[4] = {
        0xA9BF7BFDU,
        0x910003FDU,
        0x90000028U,
        0x94000010U,
    };
    auto rel = redtide::relocate_arm64_prologue(sample, 4, 0x10000000ULL);
    assert(rel.ok);
    assert(rel.words.size() > 8);
    assert(rel.words[0] == 0xA9BF7BFDU);
    assert(rel.words[1] == 0x910003FDU);
    assert(rel.words[2] == (0x58000040U | 8U));
    uint64_t adrp_page = static_cast<uint64_t>(rel.words[4]) | (static_cast<uint64_t>(rel.words[5]) << 32);
    assert(adrp_page == 0x10004000ULL);

    uint32_t internal_branch[4] = {0x14000002U, 0xD503201FU, 0xD503201FU, 0xD503201FU};
    assert(!redtide::relocate_arm64_prologue(internal_branch, 4, 0x10000000ULL).ok);

    uint32_t backward_branch[4] = {0x17FFFFFFU, 0xD503201FU, 0xD503201FU, 0xD503201FU};
    auto backward = redtide::relocate_arm64_prologue(backward_branch, 4, 0x10000000ULL);
    assert(backward.ok);
    uint64_t destination = static_cast<uint64_t>(backward.words[2]) |
                           (static_cast<uint64_t>(backward.words[3]) << 32);
    assert(destination == 0x0FFFFFFCULL);

    uint32_t poll_case[80] = {};
    poll_case[0] = 0xaa1303e0U;  // mov x0, x19
    poll_case[1] = 0x52800041U;  // mov w1, #2
    poll_case[2] = 0x94000000U;  // bl VM initialization
    poll_case[3] = 0x6f00e400U;  // clear status buffer
    poll_case[4] = 0x52800655U;  // mov w21, #50
    poll_case[5] = 0xad0003e0U;
    poll_case[8] = 0xaa0003e1U;
    poll_case[9] = 0x910003e2U;
    poll_case[10] = 0xaa1403e0U;
    poll_case[11] = 0x52800403U;
    poll_case[12] = 0x94000000U;  // bl status poll
    poll_case[13] = 0xb50000c0U;
    poll_case[25] = 0xaa1f03e0U;
    poll_case[26] = 0x94000000U;
    poll_case[27] = 0xf9002660U;  // store updated timestamp
    auto poll = redtide::find_anort_status_poll(poll_case, 40);
    assert(poll && poll->call_word == 12 && poll->resume_word == 25);
    assert(poll->branch_opcode == 0x1400000dU);
    uint32_t missing[40] = {};
    assert(!redtide::find_anort_status_poll(missing, 40));
    for (int i = 0; i < 40; ++i) poll_case[i + 40] = poll_case[i];
    assert(!redtide::find_anort_status_poll(poll_case, 80));

    std::cout << "ALL_TESTS_OK" << std::endl;
    return 0;
}
