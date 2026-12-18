import sys
from pathlib import Path


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError("redtide startup input does not match expected structure")
    return text.replace(old, new, 1)


def integrate(root):
    cmake_path = root / "Android/redtide/CMakeLists.txt"
    entry_path = root / "Android/redtide/src/entry.cpp"
    cmake = cmake_path.read_text(encoding="utf-8")
    entry = entry_path.read_text(encoding="utf-8")
    cmake = replace_once(cmake, "        src/entry.cpp\n    )", "        src/entry.cpp\n        src/redtide_sentry_jni.cpp\n        src/redtide_sentry_http.cpp\n    )\n    if(NOT SENTRY_NATIVE_INCLUDE OR NOT EXISTS \"${SENTRY_NATIVE_INCLUDE}/sentry.h\")\n        message(FATAL_ERROR \"Missing native Sentry headers\")\n    endif()\n    target_include_directories(red_tide PRIVATE \"${SENTRY_NATIVE_INCLUDE}\")")
    entry = replace_once(entry, '#include "routing.hpp"\n', '#include "routing.hpp"\n#include "redtide_sentry_jni.hpp"\n')
    entry = replace_once(entry, "    return orig_on_load(vm, reserved);", "    jint result = orig_on_load(vm, reserved);\n    if (result != JNI_ERR) {\n        bool ready = redtide_sentry_initialize(vm);\n        __android_log_print(ready ? ANDROID_LOG_INFO : ANDROID_LOG_WARN, \"RedTide\", ready ? \"Sentry initialized\" : \"Sentry unavailable\");\n    }\n    return result;")
    cmake_path.write_text(cmake, encoding="utf-8")
    entry_path.write_text(entry, encoding="utf-8")


if __name__ == "__main__":
    integrate(Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd())
