import sys
from pathlib import Path

COMPILE = "target_compile_options({target} PRIVATE -O2 -fvisibility=hidden -fno-exceptions -fno-rtti)"
LINK = "target_link_options({target} PRIVATE -static-libstdc++ -Wl,-z,max-page-size=16384 -Wl,--gc-sections -Wl,--exclude-libs,ALL -Wl,--version-script=${{CMAKE_CURRENT_SOURCE_DIR}}/{exports} -Wl,--strip-all)"
GRADLE = '''        processes.exec { commandLine(cmake, "--build", native.absolutePath, "--target", "red_tide", "red_tide_shield") }
        val output = destination.file("local-router/arm64-v8a/libred_tide.so").get().asFile
        output.parentFile.mkdirs()
        native.resolve("libred_tide.so").copyTo(output, overwrite = true)
        native.resolve("libred_tide_shield.so").copyTo(
            destination.file("local-router/arm64-v8a/libred_tide_shield.so").get().asFile,
            overwrite = true
        )'''
REPLACEMENT = '''        processes.exec { commandLine(cmake, "--build", native.absolutePath, "--target", "red_tide", "red_tide_shield") }
        val prebuilt = sdkRoot.resolve("ndk/27.2.12479018/toolchains/llvm/prebuilt")
        val hosts = prebuilt.listFiles()?.filter { it.isDirectory } ?: emptyList()
        check(hosts.size == 1) { "Expected one Android NDK host toolchain" }
        val tools = hosts.single().resolve("bin")
        val symbols = native.resolve("symbols")
        if (symbols.exists()) check(symbols.deleteRecursively()) { "Cannot replace native symbols" }
        val python = if (suffix.isNotEmpty()) "python" else "python3"
        processes.exec {
            commandLine(python, sources.get().asFile.resolve("native_symbols.py").absolutePath,
                "--objcopy", tools.resolve("llvm-objcopy" + suffix).absolutePath,
                "--readelf", tools.resolve("llvm-readelf" + suffix).absolutePath,
                "--commit", System.getenv("GITHUB_SHA") ?: "unknown",
                "--abi", "arm64-v8a", "--toolchain", "ndk-27.2.12479018",
                "--output", symbols.absolutePath,
                native.resolve("libred_tide.so").absolutePath,
                native.resolve("libred_tide_shield.so").absolutePath)
        }
        val output = destination.file("local-router/arm64-v8a/libred_tide.so").get().asFile
        output.parentFile.mkdirs()
        symbols.resolve("libred_tide.so").copyTo(output, overwrite = true)
        symbols.resolve("libred_tide_shield.so").copyTo(
            destination.file("local-router/arm64-v8a/libred_tide_shield.so").get().asFile,
            overwrite = true
        )'''


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError("native build input does not match expected structure")
    return text.replace(old, new, 1)


def integrate(root):
    cmake_path = root / "Android/redtide/CMakeLists.txt"
    gradle_path = root / "Android/launcher/app/build.gradle.kts"
    cmake = cmake_path.read_text(encoding="utf-8")
    gradle = gradle_path.read_text(encoding="utf-8")
    for target, exports in (("red_tide", "exports.map"), ("red_tide_shield", "shield_exports.map")):
        old = COMPILE.format(target=target)
        cmake = replace_once(cmake, old, old.replace("-O2", "-O2 -g", 1))
        old = LINK.format(target=target, exports=exports)
        cmake = replace_once(cmake, old, old.replace(" -Wl,--strip-all", ""))
    gradle = replace_once(gradle, GRADLE, REPLACEMENT)
    cmake_path.write_text(cmake, encoding="utf-8")
    gradle_path.write_text(gradle, encoding="utf-8")


if __name__ == "__main__":
    integrate(Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd())
