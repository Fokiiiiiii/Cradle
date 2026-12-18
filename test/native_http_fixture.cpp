#include "redtide_sentry_http.hpp"
#include <pthread.h>
#include <string>
#include <vector>

struct Request { std::string url; std::vector<char> body; std::string file; size_t size = 0; };
struct Response { int code = 0; std::string retry; std::string limits; };
static const char* method(const sentry_http_request_t*) { return "POST"; }
static const char* url(const sentry_http_request_t* req) { return reinterpret_cast<const Request*>(req)->url.c_str(); }
static size_t count(const sentry_http_request_t*) { return 1; }
static int header(const sentry_http_request_t*, size_t index, const char** key, const char** value) { if (index) return 0; *key = "Content-Type"; *value = "application/x-sentry-envelope"; return 1; }
static const char* body(const sentry_http_request_t* req, size_t* n) { auto* r = reinterpret_cast<const Request*>(req); *n = r->file.empty() ? r->body.size() : 0; return r->file.empty() ? r->body.data() : nullptr; }
static const char* body_file(const sentry_http_request_t* req, size_t* n) { auto* r = reinterpret_cast<const Request*>(req); *n = r->file.empty() ? 0 : r->size; return r->file.empty() ? nullptr : r->file.c_str(); }
static void status(sentry_http_response_t* res, int n) { reinterpret_cast<Response*>(res)->code = n; }
static void response_header(sentry_http_response_t* res, const char* key, const char* value) { auto* r = reinterpret_cast<Response*>(res); if (std::string(key) == "Retry-After") r->retry = value; if (std::string(key) == "X-Sentry-Rate-Limits") r->limits = value; }
struct Work { RedTideSentryHttp api; Request req; Response res; int success = 0; };
static void* run(void* data) { auto* w = static_cast<Work*>(data); w->success = redtide_sentry_http_send(&w->api, reinterpret_cast<sentry_http_request_t*>(&w->req), reinterpret_cast<sentry_http_response_t*>(&w->res)); return nullptr; }
extern "C" JNIEXPORT jint JNICALL Java_test_NativeHttpTest_send(JNIEnv* env, jclass, jstring address, jbyteArray data, jstring path) {
    Work work{};
    env->GetJavaVM(&work.api.vm);
    work.api.method = method; work.api.url = url; work.api.header_count = count; work.api.header = header; work.api.body = body; work.api.body_file = body_file; work.api.status = status; work.api.response_header = response_header;
    const char* chars = env->GetStringUTFChars(address, nullptr); if (!chars) return -1; work.req.url = chars; env->ReleaseStringUTFChars(address, chars);
    jsize n = env->GetArrayLength(data); work.req.body.resize(n); if (n) env->GetByteArrayRegion(data, 0, n, reinterpret_cast<jbyte*>(work.req.body.data()));
    if (path) { chars = env->GetStringUTFChars(path, nullptr); if (!chars) return -1; work.req.file = chars; env->ReleaseStringUTFChars(path, chars); work.req.size = n; }
    pthread_t thread; if (pthread_create(&thread, nullptr, run, &work)) return -1; pthread_join(thread, nullptr);
    if (work.success && work.res.code == 429 && (work.res.retry != "3" || work.res.limits != "4:error:organization")) return -2;
    return work.success ? work.res.code : 0;
}
