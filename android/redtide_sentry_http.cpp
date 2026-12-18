#include "redtide_sentry_http.hpp"
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>

namespace {
constexpr size_t MAX_BODY = 8 * 1024 * 1024;

struct JniScope {
    JavaVM* vm;
    JNIEnv* env = nullptr;
    bool attached = false;
    bool frame = false;
    explicit JniScope(JavaVM* value) : vm(value) {
        if (!vm) return;
        jint status = vm->GetEnv(reinterpret_cast<void**>(&env), JNI_VERSION_1_6);
        if (status == JNI_EDETACHED) {
#ifdef __ANDROID__
            if (vm->functions->AttachCurrentThread(vm, &env, nullptr) != JNI_OK) env = nullptr;
#else
            if (vm->functions->AttachCurrentThread(vm, reinterpret_cast<void**>(&env), nullptr) != JNI_OK) env = nullptr;
#endif
            else attached = true;
        } else if (status != JNI_OK) env = nullptr;
        if (env && !env->ExceptionCheck()) frame = env->PushLocalFrame(64) == JNI_OK;
    }
    ~JniScope() {
        if (env) {
            if (frame) {
                if (env->ExceptionCheck()) env->ExceptionClear();
                env->PopLocalFrame(nullptr);
            }
        }
        if (attached) vm->DetachCurrentThread();
    }
    bool ok() const { return env && frame && !env->ExceptionCheck(); }
};

bool read_file(const char* path, std::vector<unsigned char>& bytes) {
    if (!path) return false;
    FILE* file = std::fopen(path, "rb");
    if (!file) return false;
    bool ok = false;
    if (std::fseek(file, 0, SEEK_END) == 0) {
        long n = std::ftell(file);
        if (n >= 0 && static_cast<size_t>(n) <= MAX_BODY && std::fseek(file, 0, SEEK_SET) == 0) {
            bytes.resize(static_cast<size_t>(n));
            ok = bytes.empty() || std::fread(bytes.data(), 1, bytes.size(), file) == bytes.size();
        }
    }
    std::fclose(file);
    return ok;
}
}

int redtide_sentry_http_send(sentry_http_client_t* client, sentry_http_request_t* request, sentry_http_response_t* response) {
    auto* api = static_cast<RedTideSentryHttp*>(client);
    if (!api || !request || !response || !api->method || !api->url || !api->header_count || !api->header || !api->body || !api->body_file || !api->status || !api->response_header) return 0;
    const char* url = api->url(request);
    const char* method = api->method(request);
    if (!url || !method || (std::strncmp(url, "https://", 8) != 0
#ifdef REDTIDE_SENTRY_TEST_HTTP
        && std::strncmp(url, "http://127.0.0.1:", 17) != 0
#endif
        )) return 0;
    size_t body_size = 0;
    const char* body = api->body(request, &body_size);
    std::vector<unsigned char> file_body;
    size_t file_size = 0;
    const char* file = api->body_file(request, &file_size);
    if (file) {
        if (body || !read_file(file, file_body) || file_body.size() != file_size) return 0;
        body = reinterpret_cast<const char*>(file_body.data());
        body_size = file_body.size();
    }
    if (body_size > MAX_BODY || (body_size && !body)) return 0;
    JniScope scope(api->vm);
    if (!scope.ok()) return 0;
    JNIEnv* env = scope.env;
    jclass url_class = env->FindClass("java/net/URL");
    if (!scope.ok() || !url_class) return 0;
    jmethodID url_init = env->GetMethodID(url_class, "<init>", "(Ljava/lang/String;)V");
    jmethodID open = env->GetMethodID(url_class, "openConnection", "()Ljava/net/URLConnection;");
    if (!scope.ok() || !url_init || !open) return 0;
    jstring address = env->NewStringUTF(url);
    if (!scope.ok() || !address) return 0;
    jobject url_object = env->NewObject(url_class, url_init, address);
    if (!scope.ok() || !url_object) return 0;
    jobject connection = env->CallObjectMethod(url_object, open);
    jclass http_class = env->FindClass("java/net/HttpURLConnection");
    if (!scope.ok() || !connection || !http_class || !env->IsInstanceOf(connection, http_class)) return 0;
    jmethodID timeout_connect = env->GetMethodID(http_class, "setConnectTimeout", "(I)V");
    jmethodID timeout_read = env->GetMethodID(http_class, "setReadTimeout", "(I)V");
    jmethodID set_method = env->GetMethodID(http_class, "setRequestMethod", "(Ljava/lang/String;)V");
    jmethodID set_property = env->GetMethodID(http_class, "setRequestProperty", "(Ljava/lang/String;Ljava/lang/String;)V");
    jmethodID set_output = env->GetMethodID(http_class, "setDoOutput", "(Z)V");
    jmethodID fixed_length = env->GetMethodID(http_class, "setFixedLengthStreamingMode", "(I)V");
    jmethodID output = env->GetMethodID(http_class, "getOutputStream", "()Ljava/io/OutputStream;");
    jmethodID status = env->GetMethodID(http_class, "getResponseCode", "()I");
    jmethodID get_header = env->GetMethodID(http_class, "getHeaderField", "(Ljava/lang/String;)Ljava/lang/String;");
    jmethodID disconnect = env->GetMethodID(http_class, "disconnect", "()V");
    if (!scope.ok() || !timeout_connect || !timeout_read || !set_method || !set_property || !set_output || !fixed_length || !output || !status || !get_header || !disconnect) return 0;
    jstring request_method = env->NewStringUTF(method);
    if (!scope.ok() || !request_method) return 0;
    env->CallVoidMethod(connection, timeout_connect, 5000);
    env->CallVoidMethod(connection, timeout_read, 5000);
    env->CallVoidMethod(connection, set_method, request_method);
    size_t headers = api->header_count(request);
    if (headers > 64) return 0;
    for (size_t i = 0; i < headers && scope.ok(); ++i) {
        const char* key = nullptr;
        const char* value = nullptr;
        if (!api->header(request, i, &key, &value) || !key || !value) return 0;
        jstring jkey = env->NewStringUTF(key);
        jstring jvalue = env->NewStringUTF(value);
        if (!scope.ok() || !jkey || !jvalue) return 0;
        env->CallVoidMethod(connection, set_property, jkey, jvalue);
        env->DeleteLocalRef(jkey);
        env->DeleteLocalRef(jvalue);
    }
    if (!scope.ok()) return 0;
    if (body || body_size) {
        env->CallVoidMethod(connection, set_output, JNI_TRUE);
        env->CallVoidMethod(connection, fixed_length, static_cast<jint>(body_size));
        jobject stream = env->CallObjectMethod(connection, output);
        jclass stream_class = env->FindClass("java/io/OutputStream");
        if (!scope.ok() || !stream || !stream_class) return 0;
        jmethodID write = env->GetMethodID(stream_class, "write", "([B)V");
        jmethodID close = env->GetMethodID(stream_class, "close", "()V");
        jbyteArray data = env->NewByteArray(static_cast<jsize>(body_size));
        if (!scope.ok() || !write || !close || !data) return 0;
        if (body_size) env->SetByteArrayRegion(data, 0, static_cast<jsize>(body_size), reinterpret_cast<const jbyte*>(body));
        if (!scope.ok()) return 0;
        env->CallVoidMethod(stream, write, data);
        if (!scope.ok()) return 0;
        env->CallVoidMethod(stream, close);
    }
    if (!scope.ok()) return 0;
    jint code = env->CallIntMethod(connection, status);
    if (!scope.ok() || code < 100) return 0;
    api->status(response, code);
    for (const char* key : {"Retry-After", "X-Sentry-Rate-Limits"}) {
        jstring jkey = env->NewStringUTF(key);
        auto value = static_cast<jstring>(env->CallObjectMethod(connection, get_header, jkey));
        if (!scope.ok()) return 0;
        if (value) {
            const char* chars = env->GetStringUTFChars(value, nullptr);
            if (!scope.ok() || !chars) return 0;
            api->response_header(response, key, chars);
            env->ReleaseStringUTFChars(value, chars);
            env->DeleteLocalRef(value);
        }
        env->DeleteLocalRef(jkey);
    }
    env->CallVoidMethod(connection, disconnect);
    return scope.ok() ? 1 : 0;
}
