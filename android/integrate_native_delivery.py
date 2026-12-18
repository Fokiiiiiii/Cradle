import sys
from pathlib import Path


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError('native delivery input does not match expected structure')
    return text.replace(old, new, 1)


def integrate(root):
    gradle_path = root / 'Android/launcher/app/build.gradle.kts'
    cmake_path = root / 'Android/redtide/CMakeLists.txt'
    gradle = gradle_path.read_text(encoding='utf-8')
    cmake = cmake_path.read_text(encoding='utf-8')
    anchor = 'abstract class BundleLocalRouter @Inject constructor(private val processes: ExecOperations) : DefaultTask() {'
    definitions = '''val redTideNativeSentry = configurations.create("redTideNativeSentry") {
    isCanBeConsumed = false
    isCanBeResolved = true
    isTransitive = false
}
dependencies.add(redTideNativeSentry.name, "io.sentry:sentry-native-ndk:0.17.7@aar")
val redTideNativeExtractor = rootProject.layout.projectDirectory.file("../redtide/extract_sentry_native.py")
val redTideNativeStage = layout.buildDirectory.dir("redtide-sentry-native")
val extractRedTideNative = tasks.register("extractRedTideNative") {
    inputs.files(redTideNativeSentry)
    inputs.file(redTideNativeExtractor)
    outputs.dir(redTideNativeStage)
    doLast {
        val archives = redTideNativeSentry.files
        check(archives.size == 1) { "Expected exactly one Sentry native AAR" }
        val output = redTideNativeStage.get().asFile
        if (output.exists()) check(output.deleteRecursively()) { "Cannot replace Sentry native stage" }
        val python = if (System.getProperty("os.name").startsWith("Windows")) "python" else "python3"
        project.exec { commandLine(python, redTideNativeExtractor.asFile.absolutePath, "--aar", archives.single().absolutePath, "--output", output.absolutePath) }
    }
}

'''
    gradle = replace_once(gradle, anchor, definitions + anchor)
    gradle = replace_once(gradle, '    @get:InputDirectory abstract val sources: DirectoryProperty\n', '    @get:InputDirectory abstract val sources: DirectoryProperty\n    @get:InputDirectory abstract val sentryNative: DirectoryProperty\n')
    gradle = replace_once(gradle, '"-DANDROID_PLATFORM=android-29", "-DCMAKE_TOOLCHAIN_FILE=${toolchain.absolutePath}")', '"-DANDROID_PLATFORM=android-29", "-DCMAKE_TOOLCHAIN_FILE=${toolchain.absolutePath}",\n            "-DSENTRY_NATIVE_INCLUDE=${sentryNative.get().asFile.resolve("include").absolutePath}")')
    marker = '        symbols.resolve("libred_tide.so").copyTo(output, overwrite = true)'
    gradle = replace_once(gradle, marker, '        sentryNative.file("lib/arm64-v8a/libsentry.so").get().asFile.copyTo(\n            destination.file("local-router/arm64-v8a/libcradle_sentry.so").get().asFile, overwrite = true)\n' + marker)
    marker = '        sources.set(rootProject.layout.projectDirectory.dir("../redtide"))'
    gradle = replace_once(gradle, marker, '        dependsOn(extractRedTideNative)\n        sentryNative.set(redTideNativeStage)\n' + marker)
    gradle_path.write_text(gradle, encoding='utf-8')


if __name__ == '__main__':
    integrate(Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd())
