#!/usr/bin/env python3
"""Builds the loader and any mods in mods/ into dist/. Works on Windows, Linux and macOS.

Needs Python 3.8+ and LLVM (clang and lld-link). On Windows:  winget install LLVM.LLVM
    python build.py          the loader and your mods
    python build.py --test   also a small stand-in game and test mod, into build/test
"""
import pathlib, re, shutil, subprocess, sys

ROOT = pathlib.Path(__file__).resolve().parent
OUT, DIST = ROOT / "build", ROOT / "dist"
CC = ["--target=x86_64-pc-windows-msvc", "-c", "-O2", "-Wall", "-Wextra", "-Werror"]
CXX = CC + ["-std=c++17", "-ffreestanding", "-fno-exceptions", "-fno-rtti", "-fno-stack-protector",
            "-fno-threadsafe-statics", "-fno-builtin", f"-I{ROOT / 'sdk'}"]


def tool(name):
    if sys.platform == "win32":
        p = pathlib.Path(r"C:\Program Files\LLVM\bin") / (name + ".exe")
        if p.exists():
            return str(p)
    found = shutil.which(name) or shutil.which(name + "-18")
    if not found:
        sys.exit(f"{name} was not found. Install LLVM first (see README.md).")
    return found


def run(*args):
    subprocess.run([str(a) for a in args], check=True)


def compile_(src, name):
    obj = OUT / (name + ".obj")
    run(tool("clang"), *(CC if src.suffix == ".S" else CXX), src, "-o", obj)
    return obj


def import_lib(definition, name):
    lib = OUT / (name + ".lib")
    run(tool("lld-link"), "/lib", f"/def:{definition}", "/machine:x64", f"/out:{lib}")
    return lib


def link(target, objects, *extra):
    run(tool("lld-link"), "/nodefaultlib", "/machine:x64", "/Brepro", "/dynamicbase", "/nxcompat", "/opt:ref",
        f"/out:{target}", f"/implib:{OUT / (target.stem + '-out.lib')}", *extra, *objects)


def version_info():
    """The name and version Windows shows under Properties > Details. The version comes from loader.cpp."""
    text = (ROOT / "loader/loader.cpp").read_text()
    version = re.search(r'ModLoaderVersion\[\] = "[^"0-9]*([0-9]+\.[0-9]+\.[0-9]+)"', text).group(1)
    rc, res = OUT / "version.rc", OUT / "version.res"
    rc.write_text((ROOT / "loader/version.rc.in").read_text()
                  .replace("@NUMBERS@", version.replace(".", ",") + ",0").replace("@VERSION@", version))
    run(tool("llvm-rc"), "/FO", res, rc)
    return res


def build_mod(folder, dest, runtime):
    name = folder.name
    objects = [compile_(s, f"{name}-{s.stem}") for s in sorted(folder.glob("*.cpp"))]
    dest.mkdir(parents=True)
    link(dest / f"{name}.dll", objects + runtime, "/dll", "/noentry")
    for extra in ("mod.ini", "config.ini", "settings.ini"):
        if (folder / extra).exists():
            shutil.copy(folder / extra, dest)


def main():
    for d in (OUT, DIST):
        shutil.rmtree(d, ignore_errors=True)
        d.mkdir()
    runtime = [compile_(ROOT / "sdk/runtime.cpp", "runtime"), compile_(ROOT / "sdk/runtime.S", "chkstk")]
    kernel32 = import_lib(ROOT / "loader/kernel32.def", "kernel32")
    link(DIST / "version.dll",
         [compile_(ROOT / "loader/loader.cpp", "loader"), compile_(ROOT / "loader/proxy.S", "proxy"),
          version_info(), *runtime, kernel32],
         "/dll", f"/def:{ROOT / 'loader/version.def'}", "/entry:DllMain")
    for folder in sorted((ROOT / "mods").iterdir()):
        if folder.is_dir() and not folder.name.startswith("_"):
            build_mod(folder, DIST / "mods" / folder.name, runtime)

    if "--test" in sys.argv[1:]:
        test = OUT / "test"
        test.mkdir()
        libs = [import_lib(ROOT / "tests/fake-game/kernel32.def", "fake-kernel32"),
                import_lib(ROOT / "tests/fake-game/version.def", "fake-version")]
        link(test / "dirttown.exe", [compile_(ROOT / "tests/fake-game/game.cpp", "game"), *libs],
             "/entry:Main", "/subsystem:console")
        build_mod(ROOT / "tests/test-mod", test / "mods" / "test-mod", runtime)
    print("Built into", DIST)


if __name__ == "__main__":
    main()
