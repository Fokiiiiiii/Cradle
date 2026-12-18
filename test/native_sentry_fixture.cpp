#include "redtide_sentry_jni.hpp"
#include <jni.h>
#include <signal.h>

extern "C" JNIEXPORT jboolean JNICALL Java_test_NativeSentryFixture_initialize(JNIEnv* env, jclass) {
    JavaVM* vm = nullptr;
    return env->GetJavaVM(&vm) == JNI_OK && redtide_sentry_initialize(vm) ? JNI_TRUE : JNI_FALSE;
}

extern "C" JNIEXPORT void JNICALL Java_test_NativeSentryFixture_crash(JNIEnv*, jclass) {
    raise(SIGBUS);
}
