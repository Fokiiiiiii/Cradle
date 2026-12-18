#pragma once
#include <jni.h>
#include <sentry.h>

struct RedTideSentryHttp {
    JavaVM* vm;
    decltype(&sentry_http_request_get_method) method;
    decltype(&sentry_http_request_get_url) url;
    decltype(&sentry_http_request_get_header_count) header_count;
    decltype(&sentry_http_request_get_header) header;
    decltype(&sentry_http_request_get_body) body;
    decltype(&sentry_http_request_get_body_file_path) body_file;
    decltype(&sentry_http_response_set_status_code) status;
    decltype(&sentry_http_response_set_header) response_header;
};

int redtide_sentry_http_send(sentry_http_client_t* client, sentry_http_request_t* request, sentry_http_response_t* response);
