"""Package the already-built Windows host and a game-data-free source snapshot."""
from pathlib import Path
import argparse
import zipfile
import os
import subprocess

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / "out" / "build" / "release"
PROJECT_FILES = (
    ".gitattributes", ".gitignore", "CMakeLists.txt", "CMakePresets.json", "README.md",
    "build.bat", "release.bat", "package_release.py", "Launch-MechAssault.cmd", "Launch-MechAssault.ps1", "version.txt",
)
COMPILER_FILES = ("clang.exe", "lld-link.exe", "xbe_recomp.exe", "MechAssault.lib", "LLVM-LICENSE.txt")
CRT_FILES = ("msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll")
EXCLUDED = {".git", ".vs", "__pycache__", "assets", "generated", "out", "work"}


def source_files(folder):
    for file in sorted(folder.rglob("*")):
        if file.is_file() and not EXCLUDED.intersection(file.relative_to(folder).parts):
            if file.suffix.lower() in {".xbe", ".iso", ".dll", ".exe", ".pdb", ".obj", ".zip"}:
                raise ValueError(f"Unexpected binary in source tree: {file}")
            yield file


def write_zip(destination, entries):
    missing = [str(file) for file, _ in entries if not file.is_file()]
    if missing:
        raise FileNotFoundError("\n".join(missing))
    temporary = destination.with_suffix(".zip.tmp")
    with zipfile.ZipFile(temporary, "w", zipfile.ZIP_DEFLATED, compresslevel=5) as archive:
        for file, name in entries:
            archive.write(file, name)
    with zipfile.ZipFile(temporary) as archive:
        if archive.testzip() is not None:
            raise ValueError(f"ZIP integrity check failed: {destination}")
    temporary.replace(destination)
    print(destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--crt", type=Path, required=True, help="Visual Studio x64 Microsoft.VC143.CRT directory")
    parser.add_argument("--output", type=Path, default=ROOT / "out" / "private-test", help="Directory for release ZIPs")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)

    source = [(ROOT / name, name) for name in PROJECT_FILES]
    for directory in ("config", "src", "sdk", "launcher", "docs"):
        source.extend((file, file.relative_to(ROOT).as_posix()) for file in source_files(ROOT / directory))

    # Existing launchers only accept the updater's fixed runtime paths.
    version_file = ROOT / "version.txt"
    version = version_file.read_text(encoding="utf-8").strip()
    screenshot_url = f"https://raw.githubusercontent.com/Ss7GoKu2000/MechAssault-PC-Recomp/v{version}/docs/screenshots/"
    windows_readme = output / "README.md"
    windows_readme.write_text(
        (ROOT / "README.md").read_text(encoding="utf-8").replace("](docs/screenshots/", f"]({screenshot_url}"),
        encoding="utf-8",
    )
    windows = [(windows_readme, "README.md"), (version_file, "version.txt")]
    launcher = output / "MechAssault.exe"
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    subprocess.run(
        [str(csc), "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
         "/reference:System.Windows.Forms.dll", "/reference:System.Drawing.dll",
         "/reference:System.Web.Extensions.dll", "/reference:System.IO.Compression.dll",
         "/reference:System.IO.Compression.FileSystem.dll", f"/out:{launcher}",
         f"/resource:{ROOT / 'launcher/LauncherArt.jpg'},MechAssault.LauncherArt.jpg",
         f"/win32icon:{ROOT / 'launcher/MechAssault.ico'}",
         str(ROOT / "launcher/Launcher.cs"), str(ROOT / "launcher/Installer.cs")],
        check=True,
    )
    windows.append((launcher, "MechAssault.exe"))
    windows.append((BUILD / "MechAssault.exe", "game/MechAssault.exe"))
    for name in ("LICENSE", "THIRD_PARTY.txt"):
        windows.append((ROOT / "sdk" / name, "SDK-" + name))
    windows.extend((args.crt / name, f"game/{name}") for name in CRT_FILES)
    windows.extend((args.crt / name, f"game/compiler/{name}") for name in CRT_FILES)
    compiler = BUILD / "compiler"
    windows.extend((compiler / name, f"game/compiler/{name}") for name in COMPILER_FILES)
    windows.append((ROOT / "config" / "game.toml", "game/compiler/config/game.toml"))
    for directory in ("include", "xdk"):
        windows.extend((file, "game/" + file.relative_to(BUILD).as_posix()) for file in source_files(compiler / directory))

    write_zip(output / "MechAssault-Rev1-source.zip", source)
    write_zip(output / "MechAssault-Rev1-Windows-x64.zip", windows)


if __name__ == "__main__":
    main()
