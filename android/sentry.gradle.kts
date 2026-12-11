
// Appended at release build time by the sentry-overlay branch; not part of main.
android.defaultConfig.manifestPlaceholders["sentryDsn"] = System.getenv("SENTRY_DSN_ANDROID").orEmpty()
dependencies {
    implementation("io.sentry:sentry-android-core:8.68.0")
}
