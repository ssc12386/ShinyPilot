import hashlib
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
RUNS = ROOT / "obj" / "runs"
EXTERNAL = Path(os.environ.get("SHINYPILOT_EXTERNAL", ROOT / "external"))
SRC = ROOT / "src"
SHARED = ROOT / "shared"
OBJ = RUNS / "obj-155"
OUT = Path(sys.argv[1]) if len(sys.argv)>1 else RUNS / "release-1.0.15.5"
COMP = OUT / "组件"

CSC = Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe")
COMBINE = EXTERNAL / "Combine30"
PORTABLE36 = COMBINE / "Portable36" / "lite"
MAKE_DIR = COMBINE / "MakeDirectory.exe"
ICON = EXTERNAL / "Pilot.ico"
AZAHAR_EXE = ROOT / "azahar" / "azahar.exe"
AZAHAR_QT_RT = EXTERNAL / "AzaharRuntime"
AZAHAR_LICENSE = ROOT / "azahar" / "LICENSE.txt"
GEN7_DATA = SRC / "Gen7"
GEN6_CONSOLE_LOC = GEN7_DATA / "console-locations.tsv"


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest().upper()


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        while True:
            b = f.read(1 << 20)
            if not b:
                break
            h.update(b)
    return h.hexdigest().upper()


def parse_rsp_resources(rsp_path: Path):
    res = []
    for raw in rsp_path.read_text(encoding="utf-8-sig").splitlines():
        line = raw.strip().strip('"')
        if line.startswith("/resource:"):
            res.append(line)
    return res


def run_csc(rsp_name: str, args):
    OBJ.mkdir(parents=True, exist_ok=True)
    rsp = OBJ / f"{rsp_name}.rsp"
    rsp.write_text("\r\n".join(f'"{a}"' for a in args) + "\r\n", encoding="utf-8")
    p = subprocess.run([str(CSC), f"@{rsp}"], capture_output=True, text=True, encoding="utf-8", errors="replace")
    log = (p.stdout or "") + (p.stderr or "")
    (OBJ / f"{rsp_name}.log").write_text(log, encoding="utf-8")
    if p.returncode != 0:
        print(f"=== FAILED {rsp_name} (rc={p.returncode}) ===")
        print(log)
        sys.exit(p.returncode)
    if log.strip():
        print(f"--- warnings {rsp_name} ---")
        for line in log.strip().splitlines()[:25]:
            print(" ", line)
    print(f"OK {rsp_name}")


def build_gen7():
    out = OBJ / "Gen7.dll"
    cs_files = sorted((SRC / "Gen7").glob("*.cs"))
    shared_files = [
        SHARED / "VersionInfo.cs",
        SHARED / "GraphicsProbe.cs",
        SHARED / "UnifiedSettings.cs",
        SHARED / "ShinyArchive.cs",
        SHARED / "NativeDock3DS.cs",
        SHARED / "NativeLink3DS.cs",
    ]
    args = [
        "/nologo",
        "/platform:x64",
        "/optimize+",
        "/target:library",
        "/unsafe+",
        "/codepage:65001",
        "/define:GEN7_LIVE;STANDALONE",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        f"/out:{out}",
    ]
    args.extend(str(p) for p in cs_files)
    args.extend(str(p) for p in shared_files)
    for name in ("dex.tsv", "areas.tsv", "alola-field.tsv", "alola-fish.tsv", "nursery.tsv"):
        args.append(f"/resource:{GEN7_DATA / name},{name}")
    args.append(f"/resource:{GEN6_CONSOLE_LOC},console-locations.tsv")
    run_csc("Gen7", args)
    h = sha256(out)
    (OBJ / "SevenPart.cs").write_text(f'static class SevenPart{{public const string Hash="{h}";}}\r\n', encoding="utf-8")
    print(f"Gen7.dll: {out.stat().st_size:,} bytes SHA256={h}")
    return out


def build_gen6():
    COMP.mkdir(parents=True, exist_ok=True)
    out = COMP / "ShinyPilot.Gen6.dll"
    cs_files = sorted((SRC / "Gen6").glob("*.cs"))
    shared_files = [
        SHARED / "GraphicsProbe.cs",
        SHARED / "UnifiedSettings.cs",
        SHARED / "ShinyArchive.cs",
        SHARED / "UnifiedFilterForm.cs",
        SHARED / "NativeDock3DS.cs",
        SHARED / "NativeLink3DS.cs",
    ]
    part6_res = parse_rsp_resources(COMBINE / "lite" / "obj" / "part6.rsp")
    part6_res = [r for r in part6_res if not r.endswith(",native.azahar_libretro.dll")]
    args = [
        "/nologo",
        "/platform:x64",
        "/optimize+",
        "/target:winexe",
        "/unsafe+",
        "/codepage:65001",
        "/define:GEN3456;GEN345;SIX_DESK;STANDALONE",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.IO.Compression.dll",
        f"/out:{out}",
    ]
    args.extend(str(p) for p in cs_files)
    args.extend(str(p) for p in shared_files)
    args.extend(part6_res)
    run_csc("Gen6", args)
    print(f"ShinyPilot.Gen6.dll: {out.stat().st_size:,} bytes SHA256={sha256(out)}")
    return out


def build_gen5():
    COMP.mkdir(parents=True, exist_ok=True)
    out = COMP / "ShinyPilot.Gen5.dll"
    cs_files = sorted((SRC / "Gen5").glob("*.cs"))
    shared_files = [
        SHARED / "GraphicsProbe.cs",
        SHARED / "UnifiedSettings.cs",
        SHARED / "ShinyArchive.cs",
        SHARED / "UnifiedFilterForm.cs",
    ]
    part5_res = parse_rsp_resources(COMBINE / "lite" / "obj" / "part5.rsp")
    fixed_res = []
    for r in part5_res:
        if r.endswith(",capture"):
            fixed_res.append(f"/resource:{SRC / 'Gen5' / 'Capture.lua'},capture")
        elif r.endswith(",bridge"):
            fixed_res.append(f"/resource:{SRC / 'Gen5' / 'bridge.lua'},bridge")
        elif r.endswith(",fixed.tsv"):
            fixed_res.append(f"/resource:{SRC / 'Gen5' / 'data' / 'fixed.tsv'},fixed.tsv")
        else:
            fixed_res.append(r)
    args = [
        "/nologo",
        "/platform:x64",
        "/optimize+",
        "/target:winexe",
        "/codepage:65001",
        "/define:GEN345",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.IO.Compression.dll",
        f"/out:{out}",
    ]
    args.extend(str(p) for p in cs_files)
    args.extend(str(p) for p in shared_files)
    args.extend(fixed_res)
    run_csc("Gen5", args)
    print(f"ShinyPilot.Gen5.dll: {out.stat().st_size:,} bytes SHA256={sha256(out)}")
    return out


def build_gen4():
    COMP.mkdir(parents=True, exist_ok=True)
    out = COMP / "ShinyPilot.Gen4.dll"
    cs_files = sorted((SRC / "Gen4").glob("*.cs"))
    shared_files = [
        SHARED / "GraphicsProbe.cs",
        SHARED / "UnifiedSettings.cs",
        SHARED / "ShinyArchive.cs",
        SHARED / "UnifiedFilterForm.cs",
    ]
    part4_res = parse_rsp_resources(COMBINE / "lite" / "obj" / "part4.rsp")
    fixed_res = []
    for r in part4_res:
        if r.endswith(",capture"):
            fixed_res.append(f"/resource:{SRC / 'Gen4' / 'Capture.lua'},capture")
        elif r.endswith(",bridge"):
            fixed_res.append(f"/resource:{SRC / 'Gen4' / 'bridge.lua'},bridge")
        else:
            fixed_res.append(r)
    args = [
        "/nologo",
        "/platform:x64",
        "/optimize+",
        "/target:winexe",
        "/codepage:65001",
        "/define:FOURTH;GEN345",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.IO.Compression.dll",
        f"/out:{out}",
    ]
    args.extend(str(p) for p in cs_files)
    args.extend(str(p) for p in shared_files)
    args.extend(fixed_res)
    run_csc("Gen4", args)
    print(f"ShinyPilot.Gen4.dll: {out.stat().st_size:,} bytes SHA256={sha256(out)}")
    return out


def build_gen3():
    COMP.mkdir(parents=True, exist_ok=True)
    out = COMP / "ShinyPilot.Gen3.dll"
    ref_dll = PORTABLE36 / "release" / "组件" / "ShinyPilot.Gen3.dll"
    g3_obj = OBJ / "gen3"
    g3_obj.mkdir(parents=True, exist_ok=True)
    orig_files_zip = g3_obj / "orig_Pilot.files"
    orig_startup = g3_obj / "orig_Pilot.startup"
    # Extract Pilot.files and Pilot.startup from existing Gen3 assembly via PowerShell Reflection.
    ps = (
        f"$a=[System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes('{ref_dll}'));"
        f"foreach($n in 'Pilot.files','Pilot.startup'){{"
        f"$s=$a.GetManifestResourceStream($n);if($s){{"
        f"$o=if($n -eq 'Pilot.files'){{'{orig_files_zip}'}}else{{'{orig_startup}'}};"
        f"$f=[System.IO.File]::Create($o);$s.CopyTo($f);$f.Close();$s.Close()}}}}"
    )
    subprocess.run(["powershell", "-NoProfile", "-Command", ps], check=True)

    # Overlay modified Python files from src\Gen3\content onto Pilot.files and build Pilot.inventory.
    overlay_root = SRC / "Gen3" / "content"
    overlays = {}
    for p in overlay_root.rglob("*"):
        if p.is_file():
            rel = p.relative_to(overlay_root).as_posix()
            overlays[rel] = p

    new_zip_path = g3_obj / "Pilot.files"
    inventory_lines = []
    seen = set()
    with zipfile.ZipFile(orig_files_zip, "r") as zin, zipfile.ZipFile(new_zip_path, "w", compression=zipfile.ZIP_DEFLATED) as zout:
        for info in zin.infolist():
            name = info.filename.replace("\\", "/")
            if name.endswith("/"):
                continue
            seen.add(name)
            if name in overlays:
                data = overlays[name].read_bytes()
            else:
                data = zin.read(info.filename)
            zout.writestr(name, data)
            inventory_lines.append(f"{hashlib.sha256(data).hexdigest()}  {name}")
        for name, path in sorted(overlays.items()):
            if name in seen:
                continue
            data = path.read_bytes()
            zout.writestr(name, data)
            inventory_lines.append(f"{hashlib.sha256(data).hexdigest()}  {name}")

    inventory_lines.sort(key=lambda s: s.split("  ", 1)[1].lower())
    inv_bytes = ("\n".join(inventory_lines) + "\n").encode("utf-8")
    inv_path = g3_obj / "Pilot.inventory"
    inv_path.write_bytes(inv_bytes)
    build_id = hashlib.sha256(inv_bytes).hexdigest()

    # Patch Launcher.cs copy with new Build hash (keeps PreviousDesk intact).
    launcher_src = (SRC / "Gen3" / "Launcher.cs").read_text(encoding="utf-8")
    launcher_src = re.sub(r'const string Build = "[0-9a-fA-F]{64}";', f'const string Build = "{build_id}";', launcher_src, count=1)
    launcher_out = g3_obj / "Launcher.cs"
    launcher_out.write_text(launcher_src, encoding="utf-8")

    args = [
        "/nologo",
        "/platform:x64",
        "/optimize+",
        "/target:winexe",
        "/codepage:65001",
        "/define:PILOT_RECOVERABLE",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.IO.Compression.dll",
        f"/resource:{new_zip_path},Pilot.files",
        f"/resource:{inv_path},Pilot.inventory",
        f"/out:{out}",
        str(launcher_out),
        str(SRC / "Gen3" / "DesktopAssets.cs"),
    ]
    if orig_startup.exists() and orig_startup.stat().st_size > 4:
        args.append(f"/resource:{orig_startup},Pilot.startup")
    run_csc("Gen3", args)
    print(f"ShinyPilot.Gen3.dll: {out.stat().st_size:,} bytes SHA256={sha256(out)} Build={build_id[:16]}")
    return out


def build_host(gen7_dll: Path):
    hashes = [sha256(COMP / f"ShinyPilot.Gen{g}.dll") for g in (3, 4, 5, 6)]
    sizes = [(COMP / f"ShinyPilot.Gen{g}.dll").stat().st_size for g in (3, 4, 5, 6)]
    (OBJ / "DeskModules.cs").write_text(
        'static class Parts{public static readonly string[] Hashes={"","","","'
        + '","'.join(hashes)
        + '"};public static readonly long[] Sizes={0,0,0,'
        + ",".join(f"{s}L" for s in sizes)
        + "};}\r\n",
        encoding="utf-8",
    )
    desk_modules = OBJ / "desk.modules"
    if desk_modules.exists():
        desk_modules.unlink()
    p = subprocess.run([str(MAKE_DIR), str(COMP), str(desk_modules), *hashes], capture_output=True, text=True)
    if p.returncode != 0:
        print("MakeDirectory failed:", p.stdout, p.stderr)
        sys.exit(p.returncode)

    out = OUT / "三四五六代乱数工具.exe"
    cs_files = [p for p in sorted((SRC / "Host").glob("*.cs")) if p.name not in ("DeskModules.cs", "SevenPart.cs")]
    cs_files.extend([
        OBJ / "DeskModules.cs",
        OBJ / "SevenPart.cs",
        SHARED / "GraphicsProbe.cs",
        SHARED / "UnifiedSettings.cs",
        SHARED / "ShinyArchive.cs",
        SHARED / "UnifiedFilterForm.cs",
    ])

    part0_res = parse_rsp_resources(COMBINE / "lite" / "obj" / "part0.rsp")
    fixed_res = []
    for r in part0_res:
        if r.endswith(",desk.modules"):
            fixed_res.append(f"/resource:{desk_modules},desk.modules")
        elif r.endswith(",desk.seven"):
            fixed_res.append(f"/resource:{gen7_dll},desk.seven")
        elif r.endswith(",desk.third.py"):
            fixed_res.append(f"/resource:{SRC / 'Host' / 'DeskShared.py'},desk.third.py")
        else:
            fixed_res.append(r)

    args = [
        "/nologo",
        "/platform:x64",
        "/optimize+",
        "/target:winexe",
        "/main:ResidentHost",
        "/codepage:65001",
        "/define:GEN345;GEN3456;RESIDENT;SHARED_TABLE;SESSION_SETUP;DESK_DIRECTORY;HAS_STANDBY;LOCAL_IMPORT",
        "/r:System.Core.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.Drawing.dll",
        "/r:System.Security.dll",
        "/r:System.Web.Extensions.dll",
        f"/win32icon:{ICON}",
        f"/out:{out}",
    ]
    args.extend(str(p) for p in cs_files)
    args.extend(fixed_res)
    run_csc("Host", args)
    print(f"三四五六代乱数工具.exe: {out.stat().st_size:,} bytes SHA256={sha256(out)}")
    return out


def stage_azahar():
    dst = COMP / "Azahar"
    dst.mkdir(parents=True, exist_ok=True)
    copied = 0
    for item in AZAHAR_QT_RT.rglob("*"):
        rel = item.relative_to(AZAHAR_QT_RT)
        target = dst / rel
        if item.is_dir():
            target.mkdir(parents=True, exist_ok=True)
        else:
            if rel.as_posix().lower() == "azahar.exe":
                continue
            if not target.exists() or target.stat().st_size != item.stat().st_size:
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(item, target)
                copied += 1
    dst_exe = dst / "azahar.exe"
    if not dst_exe.exists() or dst_exe.stat().st_size != AZAHAR_EXE.stat().st_size or sha256(dst_exe) != sha256(AZAHAR_EXE):
        shutil.copy2(AZAHAR_EXE, dst_exe)
        copied += 1
    if AZAHAR_LICENSE.exists():
        shutil.copy2(AZAHAR_LICENSE, dst / "LICENSE.txt")
    print(f"Azahar runtime staged in {dst} ({copied} files updated, azahar.exe SHA256={sha256(dst_exe)})")


def main():
    gen7 = build_gen7()
    build_gen6()
    build_gen5()
    build_gen4()
    build_gen3()
    build_host(gen7)
    stage_azahar()
    print("=== BUILD 1.0.15.5 ALL-GENS COMPLETE ===")


if __name__ == "__main__":
    main()
