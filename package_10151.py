import hashlib
import os
import shutil
import sys
import zipfile
from pathlib import Path

VER = sys.argv[1] if len(sys.argv) > 1 else "1.0.15.5"
ROOT = Path(__file__).resolve().parent
RUNS = ROOT / "obj" / "runs"
REL = RUNS / f"release-{VER}"

PORTABLE_ZIP = RUNS / f"ShinyPilot-{VER}-全世代统一免安装版-win64.zip"
SOURCE_ZIP = RUNS / f"ShinyPilot-{VER}-完整修改源码与补丁.zip"

README_TXT = REL / "使用说明与开源许可.txt"
README_TXT.write_text(
f"""Shiny Pilot {VER}（第三至第七世代全世代统一免安装版 · Windows x64）
=======================================================================

一、使用说明
1. 本免安装压缩包不含任何宝可梦 ROM 或玩家存档，请解压至任意可写目录后双击「三四五六代乱数工具.exe」运行。
2. 首次使用点击右上角「+ 添加 ROM」导入您自行合法持有的本机 GBA / NDS / 3DS 游戏文件，再导入或拖入游戏内保存的存档。
3. 右下角「⚙ 设置」可统一配置性能档位（低占用 / 标准 / 高性能）、六/七代图形渲染接口（自动 / OpenGL / Vulkan）、自动/手动倍速、声音与音量及 F6–F11 快捷键；右上角「★ 闪光记录」可查看正式命中记录、截图与 50 份循环备份。
4. 第六、第七世代统一使用原版 Azahar Qt 独立游戏窗口，默认停靠在工具左侧，可自由拖动、缩放、最小化与全屏；保留原生菜单、图形/音频/键位与触控功能。
5. 切勿修改或覆盖您的原始存档；所有自动操作均通过真实游戏按键/触控完成，不通过修改内存或伪造乱数实现命中。

二、开源许可声明
- Azahar 模拟器及本项目改动（组件\\Azahar\\azahar.exe）遵循 随附的 GNU General Public License 声明（详见 组件\\Azahar\\LICENSE.txt）。
- 对应完整修改源码与构建脚本随「ShinyPilot-{VER}-完整修改源码与补丁.zip」一并提供。
- mGBA、DeSmuME、Lua 5.1、zstd、Qt6 等第三方组件许可文件均保留在对应组件目录及包内。
""",
    encoding="utf-8",
)


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        while True:
            b = f.read(1 << 20)
            if not b:
                break
            h.update(b)
    return h.hexdigest().upper()


# 1. Verify zero ROM/save files in release directory
bad_ext = {".gba", ".nds", ".3ds", ".cci", ".cxi", ".cia", ".sav", ".dsv", ".main", ".srm", ".cst"}
for p in REL.rglob("*"):
    if p.is_file() and (p.suffix.lower() in bad_ext or p.name.lower() == "main"):
        raise RuntimeError(f"Forbidden ROM/save file found in release dir: {p}")

# 2. Build portable no-ROM zip
if PORTABLE_ZIP.exists():
    PORTABLE_ZIP.unlink()
file_count = 0
with zipfile.ZipFile(PORTABLE_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
    for p in sorted(REL.rglob("*")):
        if p.is_file():
            rel = p.relative_to(REL).as_posix()
            zf.write(p, f"ShinyPilot-{VER}/{rel}")
            file_count += 1
print(f"PORTABLE_ZIP: {PORTABLE_ZIP} ({file_count} files, {PORTABLE_ZIP.stat().st_size:,} bytes)")
print(f"PORTABLE_SHA256: {sha256(PORTABLE_ZIP)}")

# 3. Build complete modified source & patch zip
if SOURCE_ZIP.exists():
    SOURCE_ZIP.unlink()
src_count = 0
with zipfile.ZipFile(SOURCE_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
    for sub in ("src", "shared"):
        base = ROOT / sub
        for p in sorted(base.rglob("*")):
            if p.is_file() and "__pycache__" not in p.parts and p.suffix.lower() not in {".pyc", ".pyo"}:
                rel = p.relative_to(ROOT).as_posix()
                zf.write(p, f"ShinyPilot-{VER}-Source/{rel}")
                src_count += 1
    for extra in (
        ROOT / "build_1015_all.py",
        ROOT / "package_10151.py",
        ROOT / "README.md",
        ROOT / "CHANGELOG.md",
        ROOT / "Check-Source.ps1",
    ):
        if extra.exists():
            zf.write(extra, f"ShinyPilot-{VER}-Source/{extra.name}")
            src_count += 1
    # Include modified Azahar C++ source files (citra_qt, renderer_vulkan, pilot_control/step headers)
    az_dir = ROOT / "azahar"
    for p in sorted(az_dir.rglob("*")):
        if p.is_file() and p.suffix.lower() in {".cpp", ".h", ".hpp", ".txt", ".cmake", ".py"}:
            rel = p.relative_to(ROOT).as_posix()
            zf.write(p, f"ShinyPilot-{VER}-Source/{rel}")
            src_count += 1
print(f"SOURCE_ZIP: {SOURCE_ZIP} ({src_count} files, {SOURCE_ZIP.stat().st_size:,} bytes)")
print(f"SOURCE_SHA256: {sha256(SOURCE_ZIP)}")

# 4. Print binary SHA-256 manifest
for b in [
    REL / "三四五六代乱数工具.exe",
    REL / "组件" / "ShinyPilot.Gen3.dll",
    REL / "组件" / "ShinyPilot.Gen4.dll",
    REL / "组件" / "ShinyPilot.Gen5.dll",
    REL / "组件" / "ShinyPilot.Gen6.dll",
    REL / "组件" / "Azahar" / "azahar.exe",
]:
    print(f"BIN {b.name}: {b.stat().st_size:,} bytes SHA256={sha256(b)}")
