# sentry-overlay

Error reporting for this repository's own test builds. This branch shares no history with `main`:
**never merge it, and never open a pull request from it.** The SDK, the packages and these files are never
committed to `main`; the release workflows copy them into one build.

| Secret (Settings > Secrets and variables > Actions) | Used by |
|---|---|
| `SENTRY_DSN_ANDROID` | Android release |
| `SENTRY_DSN_SERVER` | Android release, rolling Android server |

An unset secret leaves that part out. The DSN is not in the source, but anyone can read it from a published
APK or server archive.

Pushing to this branch runs "Sentry overlay check", which builds `main` with the overlay and publishes nothing.
