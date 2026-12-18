#include "redtide_sentry_jni.hpp"
#include "redtide_sentry_http.hpp"
#ifndef REDTIDE_SENTRY_TEST_CONFIG
#include "arm64_hook.hpp"
#include <android/log.h>
#include "redtide_sentry_config.h"
#endif

#include <dlfcn.h>
#include <sys/stat.h>
#include <atomic>
#include <cerrno>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <pthread.h>
#include <string>
#include <time.h>

namespace {

struct SentryApi {
    void* handle = nullptr;
    decltype(&sentry_options_new) options_new = nullptr;
    decltype(&sentry_options_free) options_free = nullptr;
    decltype(&sentry_options_set_dsn) set_dsn = nullptr;
    decltype(&sentry_options_set_database_path) set_database = nullptr;
    decltype(&sentry_options_set_release) set_release = nullptr;
    decltype(&sentry_options_set_auto_session_tracking) set_sessions = nullptr;
    decltype(&sentry_options_set_transport) set_transport = nullptr;
    decltype(&sentry_http_transport_new) http_transport_new = nullptr;
    decltype(&sentry_init) init = nullptr;
    decltype(&sentry_set_tag) set_tag = nullptr;
    decltype(&sentry_value_new_breadcrumb) new_breadcrumb = nullptr;
    decltype(&sentry_add_breadcrumb) add_breadcrumb = nullptr;
    RedTideSentryHttp http{};
};

SentryApi api;

template <typename T> bool symbol(void* handle, const char* name, T& out) {
    out = reinterpret_cast<T>(dlsym(handle, name));
    return out != nullptr;
}

bool resolve(JavaVM* vm) {
#ifdef REDTIDE_SENTRY_TEST_CONFIG
    api.handle = dlopen("libsentry.so", RTLD_NOW | RTLD_LOCAL);
#else
    if (dlsym(RTLD_DEFAULT, "sentry_init")) return false;
    api.handle = dlopen("libcradle_sentry.so", RTLD_NOW | RTLD_LOCAL);
#endif
    if (!api.handle) return false;
    api.http.vm = vm;
    return symbol(api.handle, "sentry_options_new", api.options_new)
        && symbol(api.handle, "sentry_options_free", api.options_free)
        && symbol(api.handle, "sentry_options_set_dsn", api.set_dsn)
        && symbol(api.handle, "sentry_options_set_database_path", api.set_database)
        && symbol(api.handle, "sentry_options_set_release", api.set_release)
        && symbol(api.handle, "sentry_options_set_auto_session_tracking", api.set_sessions)
        && symbol(api.handle, "sentry_options_set_transport", api.set_transport)
        && symbol(api.handle, "sentry_http_transport_new", api.http_transport_new)
        && symbol(api.handle, "sentry_init", api.init)
        && symbol(api.handle, "sentry_set_tag", api.set_tag)
        && symbol(api.handle, "sentry_value_new_breadcrumb", api.new_breadcrumb)
        && symbol(api.handle, "sentry_add_breadcrumb", api.add_breadcrumb)
        && symbol(api.handle, "sentry_http_request_get_method", api.http.method)
        && symbol(api.handle, "sentry_http_request_get_url", api.http.url)
        && symbol(api.handle, "sentry_http_request_get_header_count", api.http.header_count)
        && symbol(api.handle, "sentry_http_request_get_header", api.http.header)
        && symbol(api.handle, "sentry_http_request_get_body", api.http.body)
        && symbol(api.handle, "sentry_http_request_get_body_file_path", api.http.body_file)
        && symbol(api.handle, "sentry_http_response_set_status_code", api.http.status)
        && symbol(api.handle, "sentry_http_response_set_header", api.http.response_header);
}

sentry_http_client_t* create_client(void* data) { return data; }
void free_client(sentry_http_client_t*) {}

#ifndef REDTIDE_SENTRY_TEST_CONFIG
using LuaType = int (*)(void*, int);
using LuaToString = const char* (*)(void*, int, size_t*);
using ObjIndexer = int (*)(void*);

ObjIndexer original_obj_indexer = nullptr;
LuaType lua_type_api = nullptr;
LuaToString lua_tolstring_api = nullptr;
std::atomic<std::uint64_t> last_lookup_breadcrumb_ns{0};

bool safe_key(const char* key, size_t length) {
    if (!key || length == 0 || length > 64) return false;
    for (size_t i = 0; i < length; ++i) {
        const unsigned char ch = static_cast<unsigned char>(key[i]);
        if (!((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') ||
              (ch >= '0' && ch <= '9') || ch == '_' || ch == '.' || ch == ':' || ch == '-')) return false;
    }
    return true;
}

int monitored_obj_indexer(void* state) {
    timespec now{};
    if (clock_gettime(CLOCK_MONOTONIC, &now) == 0) {
        const auto current = static_cast<std::uint64_t>(now.tv_sec) * 1000000000ULL + now.tv_nsec;
        auto previous = last_lookup_breadcrumb_ns.load(std::memory_order_relaxed);
        if (current - previous >= 250000000ULL &&
            last_lookup_breadcrumb_ns.compare_exchange_strong(previous, current, std::memory_order_relaxed)) {
            char message[192]{};
            const int object_type = lua_type_api(state, 1);
            const int key_type = lua_type_api(state, 2);
            size_t key_size = 0;
            const char* key = key_type == 4 ? lua_tolstring_api(state, 2, &key_size) : nullptr;
            if (safe_key(key, key_size)) {
                std::snprintf(message, sizeof(message),
                    "XLua obj_indexer lookup key=%.*s object_type=%d key_type=%d",
                    static_cast<int>(key_size), key, object_type, key_type);
            } else {
                std::snprintf(message, sizeof(message),
                    "XLua obj_indexer lookup object_type=%d key_type=%d", object_type, key_type);
            }
            api.add_breadcrumb(api.new_breadcrumb("default", message));
        }
    }
    return original_obj_indexer(state);
}

void* watch_xlua(void*) {
    const timespec delay{0, 250000000};
    for (;;) {
        void* handle = dlopen("libxlua.so", RTLD_NOW | RTLD_NOLOAD);
        if (handle) {
            void* target = dlsym(handle, "obj_indexer");
            lua_type_api = reinterpret_cast<LuaType>(dlsym(handle, "lua_type"));
            lua_tolstring_api = reinterpret_cast<LuaToString>(dlsym(handle, "lua_tolstring"));
            if (target && lua_type_api && lua_tolstring_api &&
                redtide::install_inline_hook(target, reinterpret_cast<void*>(&monitored_obj_indexer),
                                             reinterpret_cast<void**>(&original_obj_indexer))) {
                __android_log_print(ANDROID_LOG_INFO, "RedTide", "XLua lookup monitoring enabled");
            } else {
                __android_log_print(ANDROID_LOG_WARN, "RedTide", "XLua lookup monitoring unavailable; game continues");
            }
            return nullptr;
        }
        nanosleep(&delay, nullptr);
    }
}

void start_xlua_monitor() {
    pthread_t thread{};
    if (pthread_create(&thread, nullptr, watch_xlua, nullptr) == 0) pthread_detach(thread);
    else __android_log_print(ANDROID_LOG_WARN, "RedTide", "XLua lookup monitor thread unavailable; game continues");
}
#endif

std::string files_dir(JNIEnv* env, std::string& package) {
    jclass thread = env->FindClass("android/app/ActivityThread");
    if (!thread || env->ExceptionCheck()) return {};
    jmethodID current = env->GetStaticMethodID(thread, "currentApplication", "()Landroid/app/Application;");
    if (!current || env->ExceptionCheck()) return {};
    jobject app = env->CallStaticObjectMethod(thread, current);
    if (!app || env->ExceptionCheck()) return {};
    jclass application = env->GetObjectClass(app);
    if (!application || env->ExceptionCheck()) return {};
    jmethodID get_files = env->GetMethodID(application, "getFilesDir", "()Ljava/io/File;");
    if (!get_files || env->ExceptionCheck()) return {};
    jobject file = env->CallObjectMethod(app, get_files);
    if (!file || env->ExceptionCheck()) return {};
    jclass file_class = env->FindClass("java/io/File");
    if (!file_class || env->ExceptionCheck()) return {};
    jmethodID path_method = env->GetMethodID(file_class, "getAbsolutePath", "()Ljava/lang/String;");
    if (!path_method || env->ExceptionCheck()) return {};
    auto path = static_cast<jstring>(env->CallObjectMethod(file, path_method));
    if (!path || env->ExceptionCheck()) return {};
    const char* text = env->GetStringUTFChars(path, nullptr);
    if (!text || env->ExceptionCheck()) return {};
    std::string result(text);
    env->ReleaseStringUTFChars(path, text);
    jmethodID get_package = env->GetMethodID(application, "getPackageName", "()Ljava/lang/String;");
    if (env->ExceptionCheck()) env->ExceptionClear();
    if (get_package) {
        auto name = static_cast<jstring>(env->CallObjectMethod(app, get_package));
        if (!env->ExceptionCheck() && name) {
            const char* value = env->GetStringUTFChars(name, nullptr);
            if (value) {
                if (std::strlen(value) <= 255) package = value;
                env->ReleaseStringUTFChars(name, value);
            }
        }
        if (env->ExceptionCheck()) env->ExceptionClear();
    }
    return result;
}

}

bool redtide_sentry_initialize(JavaVM* vm) {
    if (!vm) return false;
    JNIEnv* env = nullptr;
    if (vm->GetEnv(reinterpret_cast<void**>(&env), JNI_VERSION_1_6) != JNI_OK || !env || env->ExceptionCheck()) return false;
    if (env->PushLocalFrame(16) != JNI_OK) {
        if (env->ExceptionCheck()) env->ExceptionClear();
        return false;
    }
    std::string package;
    std::string directory = files_dir(env, package);
    if (env->ExceptionCheck()) env->ExceptionClear();
    env->PopLocalFrame(nullptr);
    if (directory.empty()) return false;
#ifdef REDTIDE_SENTRY_TEST_CONFIG
    const char* dsn = std::getenv("REDTIDE_SENTRY_TEST_DSN");
    const char* release = std::getenv("REDTIDE_SENTRY_TEST_RELEASE");
#else
    const char* dsn = REDTIDE_SENTRY_DSN;
    const char* release = REDTIDE_SENTRY_RELEASE;
#endif
    if (!dsn || !*dsn || !release || !*release || !resolve(vm)) return false;
    std::string database = directory + "/redtide-sentry";
    if (mkdir(database.c_str(), 0700) != 0 && errno != EEXIST) return false;
    struct stat database_stat{};
    if (lstat(database.c_str(), &database_stat) != 0 || !S_ISDIR(database_stat.st_mode)) return false;
    auto* options = api.options_new();
    if (!options) return false;
    auto* transport = api.http_transport_new(create_client, &api.http, redtide_sentry_http_send, free_client);
    if (!transport) {
        api.options_free(options);
        return false;
    }
    api.set_dsn(options, dsn);
    api.set_release(options, release);
    api.set_database(options, database.c_str());
    api.set_sessions(options, 0);
    api.set_transport(options, transport);
    if (api.init(options) != 0) return false;
    api.set_tag("component", "redtide");
    api.set_tag("architecture", "arm64-v8a");
    if (!package.empty()) api.set_tag("game.package", package.c_str());
    api.add_breadcrumb(api.new_breadcrumb("default", "RedTide initialized"));
#ifndef REDTIDE_SENTRY_TEST_CONFIG
    start_xlua_monitor();
#endif
    return true;
}
