"""Turns C# logic into JavaScript with the compiler that comes with Unity. Used by build.py; on its own: python csharp.py Logic.cs prints the JavaScript."""
import hashlib
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent


def unity_data():
    """The Data folder of this project's Unity, or of the newest one there is."""
    chosen = os.environ.get("UNITY_EDITOR_DATA")
    if chosen:
        return Path(chosen)
    version = Path("ProjectSettings/ProjectVersion.txt")
    wanted = re.search(r"m_EditorVersion: (\S+)", version.read_text(encoding="utf8")).group(1) if version.exists() else ""
    found = []
    for hub, inside in ((Path("C:/Program Files/Unity/Hub/Editor"), "Editor/Data"), (Path("/Applications/Unity/Hub/Editor"), "Unity.app/Contents"), (Path.home() / "Unity/Hub/Editor", "Editor/Data")):
        found += [e / inside for e in hub.glob("*") if compiler(e / inside)] if hub.is_dir() else []
    found.sort(key=lambda d: (wanted and wanted in str(d), str(d)), reverse=True)
    if not found:
        sys.exit("ERROR: no Unity found, and its C# compiler is needed for the page's logic. Set UNITY_EDITOR_DATA to its Data folder.")
    return found[0]


def compiler(data):
    for roslyn in (data / "DotNetSdkRoslyn", *sorted(data.glob("DotNetSdk/sdk/*/Roslyn/bincore"), reverse=True), data / "Resources/Scripting/DotNetSdkRoslyn"):
        for runtime in (data / "NetCoreRuntime", data / "DotNetSdk", data / "Resources/Scripting/NetCoreRuntime"):
            dotnet = runtime / ("dotnet.exe" if os.name == "nt" else "dotnet")
            if (roslyn / "csc.dll").exists() and dotnet.exists():
                return roslyn, dotnet
    return None


def program(source, extra=()):
    """Builds a C# file once and keeps it for the next time. Gives back what to call to run it."""
    roslyn, dotnet = compiler(unity_data())
    shared = sorted((dotnet.parent / "shared/Microsoft.NETCore.App").iterdir(), key=lambda d: [int(n) for n in re.findall(r"\d+", d.name)])[-1]
    code = "".join(Path(f).read_text(encoding="utf-8-sig") for f in (source, *extra))
    folder = Path(tempfile.gettempdir()) / "utilitytools-csharp" / hashlib.sha256((code + str(roslyn) + shared.name).encode()).hexdigest()[:16]
    done = folder / "logic.dll"
    if not done.exists():
        work = Path(tempfile.mkdtemp(prefix="utilitytools-"))
        libraries = [d for d in shared.glob("*.dll") if re.match(r"(System\.|Microsoft\.(CSharp|Win32)|mscorlib|netstandard)", d.name) and "Native" not in d.name]
        own = list(roslyn.glob("Microsoft.CodeAnalysis*.dll"))
        r = subprocess.run([str(dotnet), str(roslyn / "csc.dll"), "-nologo", "-noconfig", "-nostdlib", "-langversion:9", "-optimize", "-nowarn:CS1701,CS1702,CS8632", f"-out:{work / 'logic.dll'}",
                            *[f"-r:{d}" for d in libraries + own], str(source), *map(str, extra)], capture_output=True, text=True, encoding="utf8", errors="replace")
        if r.returncode:
            shutil.rmtree(work, ignore_errors=True)
            sys.exit("ERROR: the C# could not be compiled:\n" + (r.stdout + r.stderr).strip()[:3000])
        for d in own:
            shutil.copy(d, work)
        (work / "logic.runtimeconfig.json").write_text('{"runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": "%s"}, "configProperties": {"System.Globalization.Invariant": true}}}' % shared.name)
        folder.parent.mkdir(exist_ok=True)
        try:
            work.rename(folder)
        except OSError:  # another one was faster
            shutil.rmtree(work, ignore_errors=True)
    return [str(dotnet), str(done)]


def to_javascript(files):
    """Only a changed file is converted again; otherwise the last result is used."""
    parts = [HERE / "csharp.cs", *map(Path, files)]
    done = Path(tempfile.gettempdir()) / "utilitytools-csharp" / (hashlib.sha256(b"\0".join(f.name.encode() + b"\0" + f.read_bytes() for f in parts)).hexdigest()[:24] + ".js")
    if done.exists():
        return done.read_text(encoding="utf8")
    r = subprocess.run([*program(HERE / "csharp.cs"), *map(str, files)], capture_output=True, text=True, encoding="utf8")
    if r.returncode:
        sys.exit("ERROR: this logic can't run on a page:\n" + r.stderr.strip())
    done.parent.mkdir(exist_ok=True)
    done.write_text(r.stdout, encoding="utf8", newline="\n")
    return r.stdout


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf8")
    print(to_javascript(sys.argv[1:]))
