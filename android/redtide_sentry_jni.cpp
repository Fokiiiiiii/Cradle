#include "redtide_sentry_jni.hpp"
#include "redtide_sentry_http.hpp"
#ifndef REDTIDE_SENTRY_TEST_CONFIG
#include "redtide_sentry_config.h"
#endif

#include <dlfcn.h>
#include <sys/stat.h>
#include <cerrno>
#include <cstdlib>
#include <cstring>
#include <string>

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
    return true;
}
