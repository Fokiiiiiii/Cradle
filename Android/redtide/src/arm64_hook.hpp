#pragma once

namespace redtide {

bool install_inline_hook(void* target, void* replacement, void** original_out);

}
