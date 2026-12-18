#pragma once

#include <atomic>

namespace redtide {

bool install_inline_hook(void* target, void* replacement, std::atomic<void*>* original_out);

}
