import hashlib, os, sys, subprocess, ctypes
from pathlib import Path

w = Path(__file__).resolve().parent
az = Path(os.environ.get("SHINYPILOT_EXTERNAL", w.parent / "external")).resolve() / "NativeAzahar7"
obj = az / 'obj'
out_rel = Path(os.path.relpath(w, obj)).as_posix()
assert (obj / out_rel).resolve() == w, (obj / out_rel).resolve()

s = (obj / 'build.ninja').read_text('utf8')

def extract_rule(target_prefix):
    idx = s.index(f'build {target_prefix}:')
    return s[idx:].split('\n\n')[0]

def rewrite_obj(target_prefix, new_obj, new_src, extra_inc=''):
    blk = extract_rule(target_prefix)
    lines = blk.splitlines()
    head_parts = lines[0].split(': ', 1)[1].split(' ', 1)
    rule_name = head_parts[0]
    new_head = f'build {out_rel}/{new_obj}: {rule_name} {out_rel}/{new_src}'
    out_lines = [new_head]
    for line in lines[1:]:
        if line.startswith('  DEP_FILE = '):
            out_lines.append(f'  DEP_FILE = {out_rel}/{new_obj}.d')
        elif line.startswith('  INCLUDES = '):
            # Prepend our patched azahar header dir so #include "citra_qt/pilot_*.h" resolves to our copy first!
            inc = line[len('  INCLUDES = '):]
            out_lines.append(f'  INCLUDES = -I{out_rel} {extra_inc}{inc}')
        else:
            out_lines.append(line)
    return '\n'.join(out_lines)

c_save = rewrite_obj(
    'src/core/CMakeFiles/citra_core.dir/savestate.cpp.obj',
    'savestate.obj', 'core/savestate.cpp',
    extra_inc='-I../src/externals/zstd/lib '
)
c_boot = rewrite_obj(
    'src/citra_qt/CMakeFiles/citra_qt.dir/bootmanager.cpp.obj',
    'bootmanager.obj', 'citra_qt/bootmanager.cpp'
)
c_qt = rewrite_obj(
    'src/citra_qt/CMakeFiles/citra_qt.dir/citra_qt.cpp.obj',
    'citra_qt.obj', 'citra_qt/citra_qt.cpp'
)
c_vk = rewrite_obj(
    'src/video_core/CMakeFiles/video_core.dir/renderer_vulkan/renderer_vulkan.cpp.obj',
    'renderer_vulkan.obj', 'renderer_vulkan/renderer_vulkan.cpp'
)

l = extract_rule('bin/Release/azahar.exe')
# Put our 4 overridden .obj files BEFORE static libraries so linker resolves symbols from our .obj files!
head, body = l.split('\n', 1)
lhs, rhs = head.split(': ', 1)
rule_and_inputs = rhs.split(' | ', 1)[0]
parts = rule_and_inputs.split(' ', 1)
link_rule = parts[0]
orig_inputs = parts[1]
override_objs = f'{out_rel}/savestate.obj {out_rel}/bootmanager.obj {out_rel}/citra_qt.obj {out_rel}/renderer_vulkan.obj'
new_link_head = f'build {out_rel}/azahar.exe: {link_rule} {override_objs} {orig_inputs}'

def setkey(t, k, v):
    lines = t.splitlines()
    found = False
    for i, line in enumerate(lines):
        if line.startswith('  ' + k + ' = '):
            lines[i] = '  ' + k + ' = ' + v
            found = True
    assert found, k
    return '\n'.join(lines)

body = setkey(body, 'POST_BUILD', 'cd .')
body = setkey(body, 'PRE_LINK', 'cd .')
body = setkey(body, 'TARGET_FILE', f'{out_rel}/azahar.exe')
body = setkey(body, 'TARGET_IMPLIB', f'{out_rel}/libazahar.dll.a')
body = setkey(body, 'RSP_FILE', f'{out_rel}/azahar.rsp')
# Also allow multiple definition fallback? No, in MinGW ld, .obj files listed BEFORE .a archives override archive members cleanly!
# Wait: what if another member in libcitra_qt.a or libvideo_core.a is pulled in from the same object?
# In a static archive (.a), each .cpp is its own archive member; if our .obj provides ALL symbols of that .cpp,
# the linker never extracts the old member from the .a! Let's verify link cleanly (and use --allow-multiple-definition ONLY if needed; test clean first).

ninja_text = (
    f'builddir = {out_rel}\n'
    f'include CMakeFiles/rules.ninja\n\n'
    f'{c_save}\n\n'
    f'{c_boot}\n\n'
    f'{c_qt}\n\n'
    f'{c_vk}\n\n'
    f'{new_link_head}\n{body}\n'
)
(w / 'side.ninja').write_text(ninja_text, encoding='utf8')

env = os.environ.copy()
env['TMP'] = str(w)
env['TEMP'] = str(w)
env['PATH'] = str(az / 'msys64/ucrt64/bin') + ';' + str(az / 'msys64/usr/bin') + ';' + env.get('PATH', '')

cmd = [str(az / 'msys64/ucrt64/bin/ninja.exe'), '-f', f'{out_rel}/side.ninja', '-j2', '-v', f'{out_rel}/azahar.exe']
print('Running:', ' '.join(cmd), flush=True)
log_path = w / 'build_azahar.log'
with log_path.open('wb') as f:
    rc = subprocess.call(cmd, cwd=obj, env=env, stdout=f, stderr=subprocess.STDOUT)
print('Exit code:', rc, flush=True)
if rc != 0:
    print(log_path.read_text('utf8', errors='replace')[-3000:])
    sys.exit(rc)

exe = w / 'azahar.exe'
h = hashlib.sha256(exe.read_bytes()).hexdigest().upper()
print(f'SUCCESS: {exe} size={exe.stat().st_size} sha256={h}')
