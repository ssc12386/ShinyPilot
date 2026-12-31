"""In-process GBA adapter. Windows and Tk have independent event queues."""
import sys


def _install_startup_cache():
    # Only the host's verified module supplies the bundled code. Check every
    # original .py as it is read and use normal compilation on any mismatch.
    blob = vars(sys).pop('_pilot_startup', None)
    external = sys.modules['_frozen_importlib_external']
    if not blob or blob[:4] != external.MAGIC_NUMBER or sys.flags.optimize:
        return
    import _imp, marshal, zlib
    try:
        modules = marshal.loads(zlib.decompress(blob[4:]))
    except (EOFError, ValueError, TypeError, zlib.error):
        return
    loader = external.SourceFileLoader
    original = loader.source_to_code
    prefix = home.replace('\\', '/').lower().rstrip('/') + '/'

    def cached(self, data, path, *, _optimize=-1):
        name = path.replace('\\', '/').lower()
        entry = modules.get(name[len(prefix):]) if name.startswith(prefix) else None
        if entry and _optimize in (-1, 0) and entry[0] == _imp.source_hash(external._RAW_MAGIC_NUMBER, data):
            code = marshal.loads(entry[1])
            _imp._fix_co_filename(code, path)
            return code
        return original(self, data, path, _optimize=_optimize)

    def restore():
        if loader.source_to_code is cached:
            loader.source_to_code = original
        modules.clear()

    loader.source_to_code = cached
    return restore


_finish_imports = _install_startup_cache()

import ctypes as C
from ctypes import wintypes as W
import os
import pathlib
import traceback
import importlib
import gc

base = pathlib.Path(home)
runtime = base / 'runtime'
sys.executable = interpreter
sys.dont_write_bytecode = True
sys.stdout = sys.stderr = open(base / 'desktop.log', 'a', encoding='utf-8', buffering=1)
sys.path[:0] = [str(base), str(runtime/'Lib'/'site-packages')]
os.environ['TCL_LIBRARY'] = str(runtime / 'tcl' / 'tcl8.6')
os.environ['TK_LIBRARY'] = str(runtime / 'tcl' / 'tk8.6')
os.environ['SHINY_PILOT_MANAGED'] = '1'
os.environ['SHINY_PILOT_EXE'] = launcher
for k in ('GBA_AGENT_PATH_ALIAS', 'GBA_AGENT_IPC_BASE', 'SHINY_PILOT_VIEWS'):
    os.environ.pop(k, None)
callback = C.WINFUNCTYPE(C.c_int, C.c_int, C.c_void_p)(endpoint)
buffer = C.create_unicode_buffer(32768)

def send(op, value=''):
    return callback(op, C.cast(C.c_wchar_p(str(value)), C.c_void_p))

user = C.WinDLL('user32', use_last_error=True)
def api(name, result, *args):
    f = getattr(user, name)
    f.argtypes = args
    f.restype = result
    return f
get_parent = api('GetParent', W.HWND, W.HWND)
set_parent = api('SetParent', W.HWND, W.HWND, W.HWND)
get_style = api('GetWindowLongPtrW', C.c_ssize_t, W.HWND, C.c_int)
set_style = api('SetWindowLongPtrW', C.c_ssize_t, W.HWND, C.c_int, C.c_ssize_t)
client = api('GetClientRect', W.BOOL, W.HWND, C.POINTER(W.RECT))
is_window = api('IsWindow', W.BOOL, W.HWND)

def prepare_tk(root):
    # Resolve the requested layout while the root is still withdrawn. Never
    # block the Tk STA on activation after parenting a window across threads.
    rc = W.RECT()
    if client(parent, C.byref(rc)) and rc.right >= 300 and rc.bottom >= 200:
        width, height = rc.right, rc.bottom
    else:
        width, height = 1240, 820
    root.minsize(1, 1)
    root.geometry(f'{width}x{height}-20000-20000')
    root.overrideredirect(True)
    root.update_idletasks()

# Installed only in the embedded Gen 3 interpreter. All actions and save
# handling remain the original controllers' own, including version checks.
def _pilot_stats_table(original, pair):
    """For a two-column ability list, avoid indexing maps and name tables."""
    import os
    from functools import lru_cache

    @lru_cache(maxsize=5)
    def load(path, size, changed):
        from rng.rom_data import RomData
        # Use the same species table locator and ability accessor as the engine.
        # A view of the file eliminates a second full-size bytes allocation.
        import mmap
        with open(path, 'rb') as stream:
            with mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as data:
                view=RomData.__new__(RomData)
                view.rom=data
                view.base_stats=view._find_base_stats()
                return {i:pair(view,i) for i in range(1,412)}

    def table(path):
        try:
            st=os.stat(path)
            return load(path,st.st_size,st.st_mtime_ns)
        except (AttributeError, ImportError, TypeError, IndexError, OSError,
                ValueError, RuntimeError, AssertionError, BufferError):
            return original(path)
    def clear():
        load.cache_clear()
        if hasattr(original,'cache_clear'): original.cache_clear()
    table.cache_clear=clear
    return table


def _pilot_fast_gba():
    import gui
    import gui_starter
    import gui_tidsid
    if getattr(gui,'_shared_boot',False):return
    gui._shared_boot=True

    # Decorative stand-alone glyphs trigger a full Windows font search in Tk.
    # Leave all actions and translated button names intact. The workspace
    # already draws its own icons. Never filter characters on the name keys.
    def labels(module):
        original=module.L
        def translate(*args,**kwargs):
            result=original(*args,**kwargs)
            if isinstance(result,str) and result.startswith(('\U0001F338','\U0001F3A3','\U0001F50D','\U0001F4CB','\u2699  ','\u232b ')):
                return result[1:].lstrip()
            return result
        module.L=translate
    labels(gui)
    labels(gui_starter)
    labels(gui_tidsid)

    if hasattr(gui.abilities,'table') and hasattr(gui.abilities,'pair'):
        gui.abilities.table=_pilot_stats_table(gui.abilities.table,gui.abilities.pair)

    # The naming keyboard was redrawn up to three times before the user had
    # even selected Trainer ID. Defer only its buttons until their real frame
    # is mapped, using the latest region, version and selected keyboard page.
    keyboard=gui_tidsid.NameKeyboard
    draw=keyboard.draw
    def on_map(self):
        if getattr(self,'_pending_keys',False):
            self._pending_keys=False
            draw(self)
    def redraw(self):
        if self.winfo_ismapped():
            self._pending_keys=False
            return draw(self)
        if not hasattr(self,'_pending_keys'):
            self.bind('<Map>',lambda event:on_map(self),add='+')
        self._pending_keys=True
    keyboard.draw=redraw

"""Create hidden notebook pages on first selection, on the Tk thread.

The engine always owns its real controller object. A hidden page initially
participates in selection and shutdown, but has no running job, session, or
timer. A click, keyboard navigation or restored task uses App.current_page,
so the original controls and callbacks exist before any interaction.
"""
def _pilot_lazy_pages():
    import tkinter as tk
    import gui, gui_tidsid, gui_egg, pilot_workspace as ws
    if getattr(gui, '_defer_tabs', False):
        return
    gui._defer_tabs=True

    class AttachLater:
        args=None
        def attach(self, flow, name):
            self.args=(flow,name)

    # The workspace normally wraps all three hunt pages in connect(). Only
    # the hidden egg page can enter without widgets. Preserve its current
    # scale so first selection also works after resizing the host.
    if not getattr(ws.Hunt,'_holds_egg',False):
        build_hunt=ws.Hunt.__init__
        size_hunt=ws.Hunt.fit_shared
        def build(self, desk, owner, index, *areas):
            if index==2 and not areas and getattr(owner,'_open_panel',None):
                self._waiting_for_egg=owner
                return
            build_hunt(self,desk,owner,index,*areas)
        def fit(self, unit):
            pending=getattr(self,'_waiting_for_egg',None)
            if pending is not None:
                pending._panel_scale=unit
                return
            return size_hunt(self,unit)
        ws.Hunt.__init__=build
        ws.Hunt.fit_shared=fit
        ws.Hunt._holds_egg=True

    def defer(controller, egg):
        create=controller.__init__
        change=controller.on_game
        def start(self, app, *args, **kw):
            parent=args[0] if args else kw.get('parent')
            if parent is None or not hasattr(app,'desk'):
                return create(self,app,*args,**kw)
            self.app=app
            self.proc=None
            self.out=AttachLater()
            self.game_list=list(gui.GAMES if egg else gui_tidsid.TID_GAMES)
            label=app.game.get()
            self.game=tk.StringVar(parent,label if label in self.game_list else self.game_list[0])
            if egg:
                self.session=None
                app.desk.panels[self]=()
            def open_panel():
                self._open_panel=None
                selected=self.game.get()
                attached=self.out.args
                create(self,app,*args,**kw)
                if attached:
                    self.out.attach(*attached)
                if self.game.get()!=selected:
                    self.game.set(selected)
                    change(self)
                if egg:
                    desk=app.desk
                    panel=ws.Hunt(desk,self,2,*desk.panels[self])
                    desk.panels[self]=panel
                    if hasattr(self,'_panel_scale'):
                        panel.fit_shared(self._panel_scale)
            self._open_panel=open_panel
        def on_game(self):
            if getattr(self,'_open_panel',None) is None:
                return change(self)
        controller.__init__=start
        controller.on_game=on_game
    defer(gui_tidsid.TidSidWindow,False)
    defer(gui_egg.EggPage,True)
    current=gui.App.current_page
    def selected(self):
        page=current(self)
        initialize=getattr(page,'_open_panel',None)
        if initialize:
            initialize()
        return page
    gui.App.current_page=selected

def _pilot_us_files(discover, gui, root):
    """Retain one original full-file check for an installed file at its exact destination."""
    import ctypes
    from ctypes import wintypes
    import os
    import rom_check

    games = gui.GAMES
    known = {os.path.abspath(row[2]): (label, row[1]) for label, row in games.items()
             if row[1] in ('BPEE', 'BPRE', 'BPGE', 'AXVE', 'AXPE') and
             os.path.abspath(row[2]) == os.path.abspath(rom_check.installed_path(root, row[1]))}
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    hold = kernel.CreateFileW
    hold.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, wintypes.LPVOID,
                     wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE]
    hold.restype = wintypes.HANDLE
    release = kernel.CloseHandle
    release.argtypes = [wintypes.HANDLE]
    release.restype = wintypes.BOOL

    class WorkspaceFiles:
        GAMES = games
        def __getattr__(self, name):
            return getattr(gui, name)

        def import_game_file(self, path):
            # Called only after game_files.import_rom checked the header and
            # revision. The original installer otherwise reads the identical
            # source, then source and destination again for comparison.
            match = known.get(os.path.abspath(path))
            if match:
                label, code = match
                with open(path, "rb") as cartridge:
                    cartridge.seek(0xac)
                    expected = cartridge.read(4) == code.encode("ascii")
                if not expected:
                    return gui.import_game_file(path)
                # Deny writes and renames during verification. Reparse points,
                # conflicts and noncanonical names use the original importer.
                h = hold(path, 0x80000000, 1, None, 3, 0x80, None)
                if h and h != ctypes.c_void_p(-1).value:
                    try:
                        if not (os.stat(path).st_file_attributes & 0x400):
                            info = rom_check.identify(path)
                            if (info['size'] == 16 * 1024 * 1024 and info.get('rev') == 0 and
                                    info.get('verified') and rom_check.problem(info, code) is None):
                                return label
                    finally:
                        release(h)
            return gui.import_game_file(path)

    return discover(WorkspaceFiles(), root)


"""Keep the retail discovery checks, avoid comparing a file to itself."""
def _pilot_jp_files(discover, gui, root):
    import os
    games=gui.GAMES
    def key(path):
        return os.path.normcase(os.path.abspath(path))
    known={key(row[2]):(label,row[1]) for label,row in games.items()
           if row[1] in ('BPEJ','BPRJ','BPGJ','AXVJ','AXPJ')}
    class WorkspaceFiles:
        GAMES=games
        def __getattr__(self,name):
            return getattr(gui,name)
        def import_game_file(self,path):
            # Called by the original import_rom only AFTER checking header,
            # game code, revision, size and checksum. A renamed file must
            # still go through the normal comparison / conflict handling.
            item=known.get(key(path))
            if item:
                label,code=item
                with open(path,'rb') as stream:
                    header=stream.read(192)
                    size=os.fstat(stream.fileno()).st_size
                expected=(8 if code in ('AXVJ','AXPJ') else 16)*1024*1024
                if (size==expected and len(header)==192 and header[172:176]==code.encode('ascii')
                        and header[188]==0 and not (sum(header[160:190])+25)%256):
                    return label
            return gui.import_game_file(path)
    return discover(WorkspaceFiles(), root)


def _pilot_accelerate_jp(home,region):
    if region not in ('jp', 'us'):
        return
    import sys
    # game_files depends on i18n, whose location is region-specific.
    sys.path.insert(0,str(home/region))
    try:
        import game_files
    finally:
        del sys.path[0]
    scan=game_files.discover
    def once(gui,root):
        game_files.discover=scan
        return (_pilot_us_files if region == 'us' else _pilot_jp_files)(scan,gui,root)
    game_files.discover=once

"""The Lite edition has two UI threads but a single in-process catalogue."""

def _pilot_local_keys(surface):
    # A Tk child owns keyboard focus, so the WinForms parent's command key
    # handler does not see Ctrl+Shift+R. Send the same app-local command.
    ancestor=api('GetAncestor',W.HWND,W.HWND,W.UINT)
    post=api('PostMessageW',W.BOOL,W.HWND,W.UINT,W.WPARAM,W.LPARAM)
    pid_for=api('GetWindowThreadProcessId',W.DWORD,W.HWND,C.POINTER(W.DWORD))
    def manage(event=None):
        if surface.shown and is_window(parent):
            host=ancestor(parent,2)
            pid=W.DWORD()
            if host and pid_for(host,C.byref(pid)) and pid.value==os.getpid():
                post(host,0x8000+0x0576,0,0)
        return 'break'
    surface.root.bind('<Control-Shift-KeyPress-R>',manage,add='+')

    # The controller initially discovers all physical working copies. Keep
    # retired copies for their saves, but resolve games against the active
    # selection. Python's os.environ is a snapshot, so read the process-local
    # marker directly. It contains only the selected four-letter game codes.
    kernel=C.WinDLL('kernel32',use_last_error=True)
    get_env=kernel.GetEnvironmentVariableW
    get_env.argtypes=W.LPCWSTR,W.LPWSTR,W.DWORD
    get_env.restype=W.DWORD
    codes=C.create_unicode_buffer(80)
    flow=surface.flow
    ids=flow.ids
    validated=set(flow.library)
    current=None
    def sync(*_):
        nonlocal current
        size=get_env('SHINYPILOT_LOCAL_GBA',codes,len(codes))
        if not 0<size<len(codes) or current==codes.value:
            return
        current=codes.value
        chosen=set(current.split('|'))
        installed=set()
        for label,(_,code,path,_) in flow.gui.GAMES.items():
            if code not in chosen or not os.path.isfile(path):
                continue
            if label not in validated:
                try:
                    from game_files import import_rom
                    if import_rom(flow.gui,path)!=label:
                        continue
                except (OSError,ValueError):
                    continue
                validated.add(label)
            installed.add(label)
        flow.library.clear()
        flow.library.update(installed)
        if hasattr(ids,'kbd'):
            ids.refresh_rom()
    old_rom=flow.rom
    old_save=flow.save_game_label
    old_id=ids.bundled_rom
    def rom(page):
        sync()
        return old_rom(page)
    def save_label(page,path):
        sync()
        return old_save(page,path)
    def id_rom():
        sync()
        return old_id() if ids.game.get() in flow.library else None
    flow.rom=rom
    flow.save_game_label=save_label
    ids.bundled_rom=id_rom
    surface.root.bind('<FocusIn>',sync,add='+')
    sync()

# Embedded only in the unified desktop, before class Surface. All tkinter
# access and all original commands remain on the interpreter's own STA.
import json as _wb3json


class ThirdExport:
    """The active GBA window owns one save request, from picker to readback."""
    def __init__(self, shared):
        self.surface = shared.surface
        self.flow = shared.surface.flow
        self.app = shared.app
        self.root = shared.root
        # The toolbar, bottom button, Tk menus and the validated mGBA request
        # all dispatch through this instance, including the ID-only copy.
        # The existing 250 ms mGBA poller receives only a window handle.
        # Remember its own private request file, never any save/ROM path.
        import os, re
        from pathlib import Path
        self._signal = None
        signal = Path(os.environ.get('PILOT_SAVE_REQUEST',''))
        if (os.environ.get('PILOT_SAVE_OWNER') == str(os.getpid()) and signal.is_absolute()
                and signal.parent == Path(os.environ.get('GBA_AGENT_IPC_BASE',''))
                and re.fullmatch('export-[a-f0-9]{32}', signal.name)):
            self._signal = signal
        self.flow.export = self.export
        self.flow.save_and_export = self.export

    def _context(self, page, choose):
        import hashlib, json, save_export
        import pilot_save_ui as ui
        from pathlib import Path
        f = self.flow
        if (not self.surface.shown or page is not self.app.current_page() or f.handling
                or any(getattr(p, 'proc', None) for p in (self.app, f.static, f.eggs, f.ids))):
            raise ValueError('任务或页面已变化，请切回要导出的游戏再试。')
        window = ui._game_window(f, page)
        pid = target = token = None
        if page is f.ids:
            panel = page.save_panel
            if not panel.path or not panel.verified:
                raise ValueError('请先完成表里 ID 刷取和存档验证。')
            verified = Path(panel.path)
            if hashlib.sha256(verified.read_bytes()).digest() != panel.verified:
                raise ValueError('表里 ID 存档已变化，请重新验证。')
            code = page.code()
            rom = Path(ui.ROOT)/'work'/'tid'/('newgame_'+code+'.gba')
            token = (verified, panel.verified)
            pid = panel.player_pid if window else None
        elif page is f.eggs:
            s = page.session
            if not s or (not choose and (not s.alive() or not window)):
                raise ValueError('请先在孵蛋页打开游戏。')
            code, rom = s.code, Path(s.rom)
            pid = s.v.proc.pid if window else None
            token = (id(s), s.folder, getattr(s, 'finished', False))
        else:
            rom = f.rom(page)
            if not rom or (not window and not choose):
                raise ValueError('请先打开游戏，回到能保存的地图后再试。')
            code = f.gui.GAMES[page.game.get()][1]
            if window:
                meta = json.loads(Path(ui.SESSION).read_text(encoding='utf8'))
                pid = int(meta['pid'])
                token = ui.file_hash(str(rom.with_suffix('.sav')))
                if (ui.canonical_path(meta['rom']) != ui.canonical_path(str(rom))
                        or meta['code'] != code or token != meta.get('save_hash')):
                    raise ValueError('当前游戏和工作副本不一致，请重新核对。')
        if page is not f.ids and not choose:
            target = save_export.target_for(f, page)
        if window and page is not f.eggs and ui._owned_games()[1].get(pid) != window:
            raise ValueError('游戏窗口已变化，请重新选择。')
        return code, rom, pid, window, token, target

    def _pick(self, page, choose, suggestion):
        from tkinter import filedialog
        from pathlib import Path
        folder = getattr(self.flow, 'export_folder', None)
        options = {'initialdir': str(folder)} if folder and Path(folder).is_dir() else {}
        name = filedialog.asksaveasfilename(parent=self.root, initialfile=suggestion,
                    title='上次存档另存为' if choose else '导出存档 · 选择保存位置',
                    defaultextension='.sav', filetypes=[('GBA 存档','*.sav')],
                    confirmoverwrite=False, **options)
        return Path(name) if name else None

    def _work(self, page, choose, context):
        """Resolve all Tk fields here. Only emulator calls and file I/O run off-thread."""
        import pilot_save_ui as ui
        import save_export
        from pathlib import Path
        from types import SimpleNamespace
        f = self.flow
        code, rom, pid, window, token, target = context
        trainer, eggs = page is f.ids, page is f.eggs
        if trainer and (choose or not window):
            def verified_copy():
                import hashlib
                raw = token[0].read_bytes()
                if hashlib.sha256(raw).digest() != token[1]:
                    raise ValueError('表里 ID 存档已变化，请重新验证。')
                save_export.describe(raw, code, trainer=True)
                return raw
            return verified_copy
        directory = page.session.folder/'vba-rr' if eggs else Path(ui.ROOT)/'emulator/vba-rr'
        battery = directory/'battery'/rom.with_suffix('.sav').name
        if choose:
            from quick_flow import read_progress
            original = page.session.save if eggs else rom.with_suffix('.sav')
            def last_copy():
                if window:
                    from pilot_save_game import flush_window
                    if ui._main_window(pid) != window:
                        raise ValueError('游戏窗口已变化，已取消导出。')
                    flush_window(window)
                raw = read_progress(battery, original, require_change=False)
                save_export.describe(raw, code)
                return raw
            return last_copy
        from pilot_save_game import save_current
        if eggs:
            player, controller = page.session.v, page.session.c
        else:
            from pilot_session import AttachedPlayer
            exe, windows = ui._owned_games()
            if not window or windows.get(pid) != window:
                raise ValueError('游戏窗口已变化，已取消导出。')
            player = AttachedPlayer(exe, str(rom), ui.ROOT)
            player.proc, player.main = SimpleNamespace(pid=pid), window
            controller = ui.Controller(timeout=10, ipc=ui.IPC)
        keep = eggs and not token[2]
        def current():
            raw = save_current(player, controller, code, battery, keep_bridge=keep,
                               received=bool(eggs and target))
            save_export.describe(raw, code, target=target, trainer=trainer)
            return raw
        return current

    @staticmethod
    def _write(path, work):
        import os
        # Reserve exactly the selected leaf before triggering any game input.
        # A collision or denied ACL fails here, never falling back to another file.
        identity = None
        try:
            with path.open('x+b') as out:
                identity = os.fstat(out.fileno())
                raw = work()
                if not raw or out.write(raw) != len(raw):
                    raise OSError('存档写入不完整。')
                out.flush()
                os.fsync(out.fileno())
                out.seek(0)
                if out.read() != raw:
                    raise OSError('导出校验失败。')
            return path
        except Exception:
            if identity is not None:
                try:
                    if os.path.samestat(identity, path.lstat()):
                        path.unlink()
                except OSError:
                    pass
            raise

    def _release(self):
        # A second request may be waiting while Tk is inside the native
        # file picker or while the worker finishes ahead of the next poll.
        if self._signal is not None:
            try:
                self._signal.unlink(missing_ok=True)
            except OSError:
                pass
        self.app.saving_game = False
        self.app.export_button.config(state='normal')
        self.surface.report()

    def export(self, page, *, choose=False):
        import queue, threading, os, save_export
        from pathlib import Path
        if not self.surface.shown or getattr(self.app, 'saving_game', False):
            return
        if self.app.any_running() or self.flow.handling:
            return self.flow.warn('请先停止任务再导出。')
        self.app.saving_game = True
        pending = False
        try:
            self.app.export_button.config(state='disabled')
            self.surface.report()
            start = self._context(page, choose)
            label = '上次存档' if choose else '游戏进度'
            if page is self.flow.ids:
                label = save_export.describe(start[4][0].read_bytes(), start[0], trainer=True)
            selected = self._pick(page, choose, save_export.filename(start[0], label))
            if not selected:
                return
            path = Path(selected)
            if (not path.is_absolute() or path.suffix.lower() != '.sav'
                    or path.is_reserved() or ':' in str(path)[len(path.anchor):]
                    or not path.parent.is_dir()):
                raise ValueError('请选择已有目录并使用有效的 .sav 文件名。')
            if os.path.lexists(path):
                raise ValueError('不会覆盖已有文件，请选择新的文件名。')
            if self._context(page, choose) != start:
                raise ValueError('选择路径时游戏窗口或存档已变化，已取消导出。')
            work = self._work(page, choose, start)
            hint = '正在导出上次存档。' if choose or not start[3] else '正在保存并核对存档，请勿操作游戏。'
            self.flow.gui.append_log(page.out, hint+'\n', 'ok')
            reply = queue.Queue()
            def run():
                try:
                    reply.put(self._write(path, work))
                except Exception as exc:
                    reply.put(exc)
            def finish():
                try:
                    result = reply.get_nowait()
                except queue.Empty:
                    self.root.after(60, finish)
                    return
                self._release()
                if isinstance(result, Exception):
                    self.flow.warn(str(result))
                    return
                self.flow.export_folder = result.parent
                self.flow.gui.append_log(page.out, '已导出存档  '+str(result)+'\n', 'ok')
                self.app.export_notice(result)
            threading.Thread(target=run, daemon=True).start()
            pending = True
            self.root.after(60, finish)
        except (OSError, ValueError, KeyError, TypeError) as exc:
            self.flow.warn(str(exc))
        finally:
            if not pending:
                self._release()


class ThirdBallStopped(ValueError):
    pass


class ThirdBallJob:
    """One explicit request. No automatic change of item or carry-over to a new target."""
    def __init__(self,limit=1,master=False):
        import threading
        if type(limit) is not int or limit not in (1,5) or (master and limit!=1):
            raise ValueError('请重新选择投球次数。')
        self.limit=limit
        self.master=master is True
        self.stop=threading.Event()
        self.used=False
        self.count=0
        self.progress=''
        self.uncertain=False

    def check(self):
        if self.stop.is_set():
            raise ThirdBallStopped('已停止投球。')

    def detail(self):
        note=self.progress+'。' if self.progress else ''
        if self.uncertain:note+='最后一次投球尚未核实，请先检查游戏。'
        return note


class ThirdBall:
    """Check every throw independently. Only ordinary game controls are sent, never a RAM write."""
    types = {4:'精灵球',3:'超级球',2:'高级球',6:'网纹球',7:'潜水球',8:'巢穴球',
             9:'重复球',10:'计时球',11:'豪华球',12:'纪念球',1:'大师球'}
    # flags, battlers count, outcome, action cursor, enemy party, controller,
    # save block, bag, action handler, chosen item, last item.
    profile = {
        'RSE':(0x20239f8,0x2024a68,0x2024d26,0x2024e60,0x30045c0,0x3004330,
               0x2025734,0x3005d10,0x802c099,0x203855e,0x2024c04),
        'RSJ':(0x2023758,0x20247c8,0x2024a86,0x2024bc0,0x30044f0,0x3004260,
               0x2025494,0x3005c30,0x8029321,0x203825c,0x2024964),
        'EME':(0x2022fec,0x202406c,0x202433a,0x20244ac,0x2024744,0x3005d60,
               0x3005d8c,0x203ce58,0x8057589,0x203ce7c,0x2024208),
        'EMJ':(0x2022c90,0x2023d10,0x2023fde,0x2024150,0x20243e8,0x3005ac0,
               0x3005aec,0x203cb24,0x8057199,0x203cb48,0x2023eac),
        'FRE':(0x2022b4c,0x2023bcc,0x2023e8a,0x2023ff8,0x202402c,0x3004fe0,
               0x3005008,0x203acfc,0x802e439,0x203ad30,0x2023d68),
        'FRJ':(0x2022aac,0x2023b2c,0x2023dea,0x2023f58,0x2023f8c,0x3005020,
               0x3005048,0x203ac74,0x802dc15,0x203aca8,0x2023cc8),
    }
    def __init__(self, c, code, kind=4):
        prefix=code[:3]
        family={'AXP':'RS','AXV':'RS','BPE':'EM','BPR':'FR','BPG':'FR'}.get(prefix)
        if len(code)!=4 or not family or family+code[3] not in self.profile:
            raise ValueError('当前版本还未核实捕捉菜单，请手动投球。')
        if type(kind) is not int or kind not in self.types:
            raise ValueError('请重新选择背包中的球种。')
        self.c,self.code,self.kind,self.family=c,code,kind,family
        self.name=self.types[kind]
        (self.flags,self.count,self.outcome,self.cursor,self.enemy,self.controller,
         self.save,self.menu,self.handler,self.chosen,self.last)=self.profile[family+code[3]]
        self.mask={'RS':0x7404,'EM':0x70007404,'FR':0x67404}[family]
        self.reserved='捕捉前请停在野生单打的战斗指令菜单。'
        self.snapshot=None
        self.storage=None

    def _read(self,*points):
        words=self.c._chain(*['READ %08X %d'%(addr,size) for addr,size in points],timeout=3)
        if len(words)!=len(points):
            raise ValueError('没有读到完整的战斗状态。')
        result=[bytes.fromhex(row['_raw']) for row in words]
        if any(len(b)!=n for b,(_,n) in zip(result,points)):
            raise ValueError('没有读到完整的战斗状态。')
        return result

    @staticmethod
    def _num(b):
        return int.from_bytes(b,'little')

    def _buttons(self,steps):
        if steps:
            self.c.call('INPUTS',','.join(key+':2,_:'+str(rest) for key,rest in steps),timeout=4)

    def _sample(self):
        flags,actors,cmd,finish,target,control,cursor=self._read(
            (self.flags,2 if self.family=='RS' else 4),(self.count-4,5),(self.count-0x1008,4),
            (self.outcome,1),(self.enemy,12),(self.controller,4),(self.cursor,1))
        token=(flags,target)
        if finish!=b'\0':return 'end',None,finish[0]
        if self._num(flags)&~self.mask or not any(target):
            raise ValueError(self.reserved)
        if self.snapshot is not None and self.snapshot!=token:
            raise ValueError('战斗对象已经改变，请重新确认。')
        if actors==b'\1\0\0\0\2' and cursor[0]<=3:
            if cmd[0]==0x12 and self.handler and self._num(control)==self.handler:
                self.snapshot=token
                return 'menu',cursor[0],0
            if cmd[0]==0x15:return 'bag',cursor[0],0
            # PRINTSTRING, capture message. Leave the prompt to the player.
            if cmd==b'\x10\x00\x0b\x01':return 'notice',None,0
        return 'wait',None,0

    def _state(self,bag=False):
        mode,cursor,_=self._sample()
        if mode!=('bag' if bag else 'menu'):raise ValueError(self.reserved)
        return cursor

    def _inventory(self):
        if self.family=='RS':
            base,slots,key=self.save+0x600,16,0
        else:
            first,second=map(self._num,self._read((self.save,4),(self.save+4,4)))
            if not (0x02000000<=first<=0x0203f000 and 0x02000000<=second<=0x0203f000):
                raise ValueError('暂时无法核实当前背包。')
            em=self.family=='EM'
            base,slots=first+(0x650 if em else 0x430),16 if em else 13
            key=self._num(self._read((second+(0xac if em else 0xf20),2))[0])
        if self.storage is not None and self.storage!=base:
            raise ValueError('背包已经改变，请重试。')
        self.storage=base
        data=self._read((base,slots*4))[0]
        result={}
        for i in range(slots):
            item=self._num(data[4*i:4*i+2])
            if item==0: continue
            amount=self._num(data[4*i+2:4*i+4])^key
            if item not in self.types or not 1<=amount<=999:
                raise ValueError('无法确认背包球种和数量，未继续投球。')
            if item in result:
                result[item]=(result[item][0],result[item][1]+amount)
            else:
                result[item]=(i,amount)
        return result

    def _position(self):
        if self.family=='RS':
            p=0x2038559 if self.code[-1]=='E' else 0x2038258
            pocket,scroll=self._read((p,1),(self.menu+4,4))
            return pocket[0],scroll[0]+scroll[1]
        state=self._read((self.menu,28))[0]
        if self.family=='EM':
            return state[5],self._num(state[10:12])+self._num(state[20:22])
        return self._num(state[6:8]),self._num(state[12:14])+self._num(state[18:20])

    def _guard(self):
        self.job.check()
        if not self.same() or self.c.call('INFO',timeout=3).get('code')!=self.code:
            raise ValueError('游戏或存档已切换，停止投球。')
        self.job.check()

    def _wait(self,frames):
        # Poll cancellation between short, key-free bursts even during long animations.
        while frames:
            self.job.check()
            step=min(frames,24)
            self.c.call('FRAMES',step,timeout=3)
            frames-=step

    def _tap(self,key,delay,commit=False):
        self._guard()
        if commit:self.job.uncertain=True
        self._buttons([(key,min(delay,6))])
        self._wait(max(0,delay-6))

    def _move(self,key,old,new,read,delay):
        # A slow transition may ignore a direction. Never resend it or confirm
        # an unexpected item. Only give the previous transition time to finish.
        if read()!=old:raise ValueError('光标已经改变，停止投球。')
        self._tap(key,delay)
        for i in range(9):
            self.job.check()
            value=read()
            if value==new:return
            if value!=old or i==8:break
            self._wait(4)
        raise ValueError('无法核实光标位置，停止投球。')

    def _locate(self,slot):
        pocket,index=self._position()
        target=2 if self.family=='FR' else 1
        if pocket>=(3 if self.family=='FR' else 5):
            raise ValueError('没有认出当前背包口袋。')
        def read():
            self._state(True)
            return self._position()
        while pocket!=target:
            step=1 if pocket<target else -1
            self._move('RIGHT' if step==1 else 'LEFT',pocket,pocket+step,
                       lambda:read()[0],40)
            pocket+=step
        pocket,index=read()
        if pocket!=target or index>16:raise ValueError('没有打开精灵球口袋。')
        while index!=slot:
            step=1 if index<slot else -1
            self._move('DOWN' if step==1 else 'UP',(target,index),(target,index+step),read,7)
            index+=step
        return target,slot

    def _open_bag(self,cursor):
        if cursor&2:
            self._move('UP',cursor,cursor-2,self._state,6)
            cursor-=2
        if not cursor:self._move('RIGHT',0,1,self._state,6)
        if self._state()!=1:raise ValueError('没有选中背包。')
        self._tap('A',92)
        for i in range(13):
            mode,_,_=self._sample()
            if mode=='bag':return
            if mode=='end' or i==12:break
            self._wait(6)
        raise ValueError('背包还未打开，停止投球。')

    def _verify_drop(self,original,amount):
        expected={i:q for i,(_,q) in original.items()}
        if amount==1:del expected[self.kind]
        else:expected[self.kind]-=1
        # A final A can have immediate side effects. It is sent only once.
        # Never restore or retry beyond that point, even on a read error.
        for i in range(15):
            after=self._inventory()
            last,enemy=self._read((self.last,2),(self.enemy,12))
            if enemy!=self.snapshot[1]:break
            if {i:q for i,(_,q) in after.items()}==expected:
                if self._num(last)==self.kind:
                    self.job.count+=1
                    self.job.uncertain=False
                    self.job.progress='已投出 %d 个%s，剩余 %d 个'%(self.job.count,self.name,amount-1)
                    return after
            elif after!=original:break
            if i<14:self._wait(8)
        raise ValueError('未能核实投球和背包变化，停止投球。')

    def _bag_handlers(self):
        # The selected-item word can still describe the previous turn. Observe
        # the transition from list input to the item action menu in that case.
        p={'RSE':0x3004b20,'RSJ':0x3004a50,'EME':0x3005e00,'EMJ':0x3005b60,
           'FRE':0x3005090,'FRJ':0x30050d0}[self.family+self.code[-1]]
        tasks=self._read((p,640))[0]
        return {i:tasks[i:i+4] for i in range(0,640,40) if tasks[i+4]==1 and any(tasks[i:i+4])}

    def _one(self,cursor,original):
        slot,amount=original[self.kind]
        self.c.call('MSAVE','thirdBeforeBall',timeout=3)
        try:
            self._open_bag(cursor)
            position=self._locate(slot)
            if self._inventory()!=original:raise ValueError('背包已经改变。')
            stale=self._num(self._read((self.chosen,2))[0])==self.kind
            before=self._bag_handlers() if stale else None
            self._tap('A',14)
            for i in range(9):
                self._state(True)
                if self._position()!=position:raise ValueError('所选球种已改变。')
                chosen=self._num(self._read((self.chosen,2))[0])
                if chosen==self.kind:
                    if not stale:break
                    now=self._bag_handlers()
                    if any(now[i]!=before[i] for i in now.keys() & before.keys()):break
                if i==8:raise ValueError('未能核实所选球种。')
                self._wait(4)
            if self._inventory()!=original:raise ValueError('背包已经改变。')
            self._state(True)
            self._tap('A',128,commit=True)
        except ThirdBallStopped:
            raise
        except Exception as exc:
            if self.job.uncertain:raise
            # Only an uncommitted menu movement in the same verified battle
            # can be unwound. The checkpoint is always for this turn.
            self._guard()
            mode,_,_=self._sample()
            if mode not in ('menu','bag') or self._inventory()!=original:raise
            self.job.check()
            self.c.call('MLOAD','thirdBeforeBall',timeout=3)
            self._state()
            raise ValueError(str(exc)+' 已恢复到本轮投球前。') from exc
        return self._verify_drop(original,amount)

    def _next(self,after):
        # No dialog skipping. Wait for a fresh, stable single-battle command.
        for n in range(60):
            if n%8==0:self._guard()
            self._wait(24)
            mode,cursor,_=self._sample()
            if mode=='end':return '战斗已结束。'
            if mode=='notice':
                self._wait(24)
                if self._sample()[0]=='notice':return '已停在捕捉提示，请手动确认。'
                continue
            if mode!='menu':continue
            self._wait(6)
            if self._state()!=cursor or self._inventory()!=after:
                raise ValueError('战斗指令或背包已改变，停止续投。')
            return None
        raise ValueError('未回到同一只宝可梦的指令菜单，已停止续投。')

    def throw(self,job=None,same=lambda:True):
        self.job=job or ThirdBallJob()
        self.same=same
        if self.job.used:raise ValueError('请重新发起捕捉。')
        self.job.used=True
        self._guard()
        cursor=self._state()
        original=self._inventory()
        if self.kind not in original:
            raise ValueError('背包中没有'+self.name+'，没有改用其他球。')
        # Unified Spec 6.2: Immutable pre-throw base savestate. Every confirmed breakout
        # restores this exact savestate and shifts +1, +2, +3... emulated frames from it.
        self.c.call('MSAVE','thirdCatchBase',timeout=3)
        attempt=0
        while True:
            self.job.check()
            self.job.progress='正在一键捕捉（'+self.name+'）…'
            if attempt>0:
                self.c.call('MLOAD','thirdCatchBase',timeout=3)
                self._guard()
                if self._state()!=cursor or self._inventory()!=original:
                    raise ValueError('回档后未能确认投球前状态一致，已暂停。')
                self._wait(attempt)
                self._guard()
            self.job.count=0
            after=self._one(cursor,original)
            self.job.check()
            reason=self._next(after)
            if reason:
                break
            # Confirmed breakout (returned to battle command menu with same foe):
            # increment offset from the SAME base savestate and retry.
            attempt+=1
        self._guard()
        return '一键捕捉成功！净消耗 1 颗'+self.name+'。'+reason+'请手动确认并保存进度。'


class ThirdBorrow:
    """Borrow the single existing player only for this explicit button press."""
    @staticmethod
    def play(player,c,script,code,kind,validate,job=None):
        job=job or ThirdBallJob()
        job.check()
        from pathlib import Path
        from emulator.launcher import _main_window
        def same():
            return player.main and _main_window(player.proc.pid)==player.main and validate()
        if not same():
            raise ValueError('游戏窗口已改变，请确认当前游戏。')
        c.reset_ipc()
        (Path(c.ipc)/'vba.pid').write_text(str(player.proc.pid),encoding='ascii')
        ok=False
        job.check()
        player.run_lua(str(script))
        try:
            c.wait_ready(timeout=4)
            if not same():
                raise ValueError('游戏已切换。')
            c.chain('PASS 0','RELEASE',timeout=3)
            result=ThirdBall(c,code,kind).throw(job,same)
            job.check()
            ok=True
            return result
        finally:
            if _main_window(player.proc.pid)==player.main:
                try:
                    if ok and not job.stop.is_set():
                        c.chain('RELEASE','PASS 1','QUIT',timeout=3)
                    else:
                        c.chain('RELEASE','PASS 1','PAUSE','QUIT',timeout=3)
                except Exception as exc:
                    player.stop_hunt_bridge()
                    raise ValueError('捕捉控制已经中断，请先在游戏里核对背包和战斗画面。') from exc


class ThirdCatch:
    """Use the shared footer, separate from Read Position and Export."""
    def __init__(self, shared):
        self.host=shared
        self.kind=4
        self.repeat=None
        self.job=None
        self.anchor=None
        self.pending=False

    def describe(self,owner,panel,buttons,unit):
        h=self.host
        self.anchor=None
        if self.repeat!=h._context or self.kind==1:self.repeat=None
        if self.job is not None and owner is h.desk.pages[0]:
            # In the manual empty-results view, Tk unmaps its normal Stop.
            # Borrow an already visible action rectangle until the job ends.
            mapped={item['key']:item for item in buttons}
            for item in buttons:item['enabled']=False
            for key in ('stop','run','capture'):
                if key in mapped:
                    stopping=self.job.stop.is_set()
                    mapped[key].update(key='stop',label='停止中' if stopping else '停止',
                                       enabled=not stopping,color=0xb93838)
                    break
        if owner is not h.desk.pages[0] or not panel or panel.egg:
            return
        footer=h.desk.bottom
        if not footer.winfo_ismapped():
            return
        # Do not mask the native footer, the status on its left or the key guide.
        bottom=footer.winfo_rooty()-h._y
        tall=min(footer.winfo_height(),h._height-bottom)
        width=h._width
        gap=max(6,round(10*unit))
        right=width-147
        w=max(96,round(122*unit))
        z=max(112,round(137*unit))
        height=min(33,tall-4)
        position=right-z-gap-w
        top=bottom+(tall-height)//2
        if top<0 or position<185 or height<20:return
        active=not self.pending and not h._busy() and h.surface.shown
        self.anchor=(position,top)
        def add(key,label,x,size,color,enabled):
            buttons.append(dict(key=key,label=label,box=[x,top,size,height],
                                color=color,enabled=bool(enabled)))
        add('ballKind',ThirdBall.types[self.kind]+'  ▾',position,w,0xffffff,active)
        label='正在捕捉…' if self.pending else '一键捕捉'
        add('oneClickCatch',label,right-z,z,0xffcf42,active and panel.ready())

    def _available(self,owner,panel,version=None):
        h=self.host
        return (owner is h.desk.pages[0] and panel is not None and not panel.egg
                and h.surface.shown and self.anchor is not None and not self.pending
                and not h._busy() and h.app.current_page() is owner
                and h.desk.panels.get(owner) is panel and h.desk.bottom.winfo_ismapped()
                and (version is None or h._version()==version)
                and h._context_key(owner,0)==h._context)

    def choose(self,owner,panel):
        import tkinter as tk
        from pilot_workspace import font
        h=self.host
        if h.desk.menu is not None:h.desk.menu.destroy()
        h.desk.menu=menu=tk.Menu(h.root,tearoff=False,font=font(14))
        version=h._version()
        def selected(k):
            if h.desk.menu is menu and self._available(owner,panel,version):
                self.kind=k
                if k==1:self.repeat=None
                # Expire queued clicks for the old ball without resetting the result list.
                h._rev+=1
                h.report()
        self.choice=tk.IntVar(h.root,value=self.kind)
        for k,label in ThirdBall.types.items():
            menu.add_radiobutton(label=label,variable=self.choice,value=k,
                                 command=lambda k=k:selected(k))
        menu.update_idletasks()
        if h.desk.menu is not menu or not self._available(owner,panel,version):return
        x,y=self.anchor
        menu.tk_popup(h._x+x,h._y+y-menu.winfo_reqheight())

    @staticmethod
    def _work(code,rom,kind,record,job=None):
        import json
        from pathlib import Path
        from types import SimpleNamespace
        import pilot_save_ui as ui
        from pilot_session import AttachedPlayer, process_path
        msg='游戏窗口、版本或存档不一致，请先重新读取当前位置。'
        session=Path(ui.SESSION)
        info=json.loads(record)
        if (info.get('phase') not in ('manual','ready') or not info.get('save_hash') or
                session.read_bytes()!=record):raise ValueError(msg)
        pid=int(info['pid'])
        exe,windows=ui._owned_games()
        if not (set(windows)=={pid} and windows[pid] and
                info.get('code')==code and
                ui.canonical_path(info.get('rom') or '.')==ui.canonical_path(str(rom))):
            raise ValueError(msg)
        win=windows[pid]
        original=str(rom.with_suffix('.sav'))
        def matches():
            return (session.read_bytes()==record and
                    ui.canonical_path(process_path(pid) or '.')==ui.canonical_path(exe) and
                    ui.file_hash(original)==info.get('save_hash') and
                    ui._main_window(pid)==win)
        if not matches():
            raise ValueError(msg)
        player=AttachedPlayer(exe,str(rom),ui.ROOT)
        player.proc,player.main=SimpleNamespace(pid=pid),win
        c=ui.Controller(timeout=4,ipc=ui.IPC)
        return ThirdBorrow.play(player,c,Path(ui.ROOT)/'emulator/lua_bridge.lua',code,kind,matches,job)

    def action(self,owner,panel,key):
        import queue,threading
        from tkinter import messagebox
        h=self.host
        if not self._available(owner,panel):return
        if key=='ballKind':
            self.choose(owner,panel)
            return
        if key!='oneClickCatch' or not panel.ready():return
        f=h.surface.flow
        kind=self.kind
        rom=f.rom(owner)
        if not rom:return f.warn('请先打开要捕捉的游戏。')
        code=f.gui.GAMES[owner.game.get()][1]
        from pathlib import Path
        try:
            import pilot_save_ui as ui
            record=Path(ui.SESSION).read_bytes()
        except (OSError,ValueError):
            return f.warn('游戏窗口已变化，请重新读取当前位置。')
        self.repeat=None
        job=self.job=ThirdBallJob(1,master=kind==1)
        reply=queue.Queue()
        def work():
            try:reply.put(self._work(code,rom,kind,record,job))
            except Exception as exc:reply.put(exc)
        def release():
            self.job=None
            self.pending=False
            h._rev+=1
            h.exports._release()
        def finish():
            if self.job is not job:return
            try:note=reply.get_nowait()
            except queue.Empty:
                if not h.surface.shown or h.app.current_page() is not owner or h._context_key(owner,0)!=h._context:
                    job.stop.set()
                owner.status.configure(text='正在停止…' if job.stop.is_set() else
                                      (job.progress or '核对战斗和背包…'))
                h.root.after(50,finish)
                return
            release()
            failed=isinstance(note,Exception)
            stopped=isinstance(note,ThirdBallStopped)
            text=(job.detail() if failed else '')+str(note)
            label='已停止投球' if stopped else '投球中断' if failed else '投球完成'
            owner.status.configure(text=label+(' · '+job.progress if job.progress else ''))
            f.gui.append_log(owner.out,text+'\n','warn' if failed else 'ok')
            if failed and (not stopped or job.uncertain):f.warn(text)
        h._rev+=1  # A completed shot must not re-arm an earlier double click.
        self.pending=h.app.saving_game=True
        try:
            h.app.export_button.config(state='disabled')
            h.surface.report()
            threading.Thread(target=work,daemon=True).start()
        except Exception:
            release()
            raise
        h.root.after(50,finish)


class ThirdFinder:
    notice='FeebasFinder\nhttps://github.com/yuhasem/FeebasFinder/tree/1b1e222814bba7d3a8f28d65ac84b1c2be104d42\nMIT License\n\nCopyright (c) 2023 yuhasem\n\nPermission is hereby granted, free of charge, to any person obtaining a copy\nof this software and associated documentation files (the "Software"), to deal\nin the Software without restriction, including without limitation the rights\nto use, copy, modify, merge, publish, distribute, sublicense, and/or sell\ncopies of the Software, and to permit persons to whom the Software is\nfurnished to do so, subject to the following conditions:\n\nThe above copyright notice and this permission notice shall be included in all\ncopies or substantial portions of the Software.\n\nTHE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR\nIMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,\nFITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE\nAUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER\nLIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,\nOUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE\nSOFTWARE.\n\n\nEmerald Feebas Seed Finder (section reader adapted for RS, both save banks and checksum checks)\nhttps://github.com/R3A1Y/emerald-feebas-seed-finder/tree/312eb7975204995da9c0651017474bf475747408\nMIT License\n\nCopyright (c) 2026 Ray Y. Alvarez\n\nPermission is hereby granted, free of charge, to any person obtaining a copy\nof this software and associated documentation files (the "Software"), to deal\nin the Software without restriction, including without limitation the rights\nto use, copy, modify, merge, publish, distribute, sublicense, and/or sell\ncopies of the Software, and to permit persons to whom the Software is\nfurnished to do so, subject to the following conditions:\n\nThe above copyright notice and this permission notice shall be included in all\ncopies or substantial portions of the Software.\n\nTHE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR\nIMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,\nFITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE\nAUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER\nLIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,\nOUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE\nSOFTWARE.\n'
    js="function mult32(a, b) {\n\t// Step 1, coerce a and b to unsigend 32 bit integers.\n\t// This ensures the top bits are set and interpreted correctly.\n\ta = a>>>0;\n\tb = b>>>0;\n\t// Step 2, extract 16-bit pieces of a and b.  If we try to multiply a and\n\t// b as is, JS will coerce back to a floating point Number to fit the\n\t// bigger value and end up dropping information in the lower bits.\n\tvar c = (a & 0xFFFF0000) >> 16;\n\tvar d = a & 0xFFFF;\n\tvar e = (b & 0xFFFF0000) >> 16;\n\tvar f = b & 0xFFFF;\n\t// Step 3, multiply the smaller bits together.  They're now small enough\n\t// that the intermediate results now fit in 32 bits so JS doesn't lose\n\t// information even if tries to coerce back to Number.\n\t// Remember grade school long multiplication?\n\t//       c   d\n\t// *     e   f\n\t// -----------\n\t//     c*f d*f\n\t// c*e e*d   0\n\t// -----------\n\t// c*f+e*d d*f\n\t// We can drop c*e because all of it's info is outside the 32-bt bound.\n\tvar g = (c*f + d*e) & 0xFFFF;\n\tvar h = d*f;\n\treturn (g << 16) + h;\n}\n// These are tiles that the game can generate but which cannot be fished in\n// without the use of glitches to surf on land.\nconst UNFISHABLE = new Set([105,119,132,144,296,297,298]);\n\n// This uses a different addend than the game's normal RNG function.\nfunction tileRng(seed) {\n\treturn (mult32(0x41C64E6D, seed) + 0x3039) & 0xFFFFFFFF;\n}\n\nfunction getTilesFromSeed(seed) {\n\t// I'm using a set here, because I don't want to deal with removing\n\t// duplicates later.\n\tvar tiles = new Set();\n\tvar i = 0;\n\t// The game will generate 6 tiles, but they can be duplicate or\n\t// unfishable.\n\twhile (i < 6) {\n\t\tseed = tileRng(seed)>>>0;\n\t\tvar tile = ((seed >> 16) & 0xFFFF) % 0x1BF;\n\t\tif (tile == 0) {\n\t\t\ttile = 447;\n\t\t}\n\t\t// If the tile is 1, 2, or 3, the game generates a new tile\n\t\t// instead of using it.\n\t\tif (tile >= 4) {\n\t\t\ti++;\n\t\t\ttiles.add(tile);\n\t\t}\n\t}\n\treturn tiles;\n}"
    SECTION_SIZE       = 0x1000
    SECTIONS_PER_BLOCK = 14
    BLOCK_SIZE         = SECTION_SIZE * SECTIONS_PER_BLOCK
    SECTION_ID_OFFSET  = 0xFF4
    SIGNATURE_OFFSET   = 0xFF8
    SAVE_INDEX_OFFSET  = 0xFFC
    SIGNATURE          = 0x08012025
    FEEBAS_SECTION_ID  = 3
    FEEBAS_OFFSET      = 0xF6A

    @classmethod
    def run_js(cls,suffix):
        # Only the pinned prediction source and validated integers reach the isolated JS runtime.
        import ctypes as C
        d=C.WinDLL('Chakra.dll',winmode=0x800)
        ptr=C.c_void_p;out=C.POINTER(ptr);size=C.c_size_t
        def call(name,types,*args):
            fn=getattr(d,name)
            fn.argtypes=types
            fn.restype=C.c_uint32
            err=fn(*args)
            if err:raise RuntimeError('JsRT %s %x'%(name,err))
        rt=ptr();ctx=ptr();old=ptr();value=ptr();text=ptr();length=size()
        call('JsGetCurrentContext',[out],C.byref(old))
        call('JsCreateRuntime',[C.c_uint32,ptr,out],1|8|16,None,C.byref(rt))
        try:
            call('JsCreateContext',[ptr,out],rt,C.byref(ctx))
            call('JsSetCurrentContext',[ptr],ctx)
            try:
                call('JsRunScript',[C.c_wchar_p,size,C.c_wchar_p,out],cls.js+'\n'+suffix,1,'FeebasFinder/tiles.js',C.byref(value))
                refs=C.c_uint()
                call('JsAddRef',[ptr,C.POINTER(C.c_uint)],value,C.byref(refs))
                try:
                    call('JsStringToPointer',[ptr,out,C.POINTER(size)],value,C.byref(text),C.byref(length))
                    if not text.value or length.value>4000000:raise RuntimeError('JsRT result')
                    return C.wstring_at(text.value,length.value)
                finally:
                    call('JsRelease',[ptr,C.POINTER(C.c_uint)],value,C.byref(refs))
            finally:
                call('JsSetCurrentContext',[ptr],old)
        finally:
            call('JsDisposeRuntime',[ptr],rt)

    @classmethod
    def predict(cls,trend):
        import json
        raw=ThirdWater.numbers(trend)
        try:
            result=cls.run_js('JSON.stringify([Array.from(getTilesFromSeed(%d)),Array.from(UNFISHABLE)])'%trend)
            numbers,unreachable=json.loads(result)
            engine='FeebasFinder'
        except (OSError,AttributeError,RuntimeError):
            # Match the same upstream algorithm on Windows editions without JsRT.
            numbers=list(dict.fromkeys(raw))
            unreachable=(105,119,132,144,296,297,298)
            engine='FeebasFinder · 兼容模式'
        if tuple(numbers)!=tuple(dict.fromkeys(raw)) or tuple(unreachable)!=(105,119,132,144,296,297,298):
            raise ValueError('开源计算器与本地地图复核结果不同，已停止标记。')
        return tuple(sorted(numbers)),tuple(unreachable),engine

    @classmethod
    def from_section(cls,sector,emerald):
        import struct
        sec_id=struct.unpack_from('<H',sector,cls.SECTION_ID_OFFSET)[0]
        if sec_id!=cls.FEEBAS_SECTION_ID:raise ValueError('存档分段不完整。')
        return struct.unpack_from('<H',sector,cls.FEEBAS_OFFSET if emerald else 0xed6)[0]


class ThirdRoute119:
    """Render the loaded game's local map in memory. No external tiles, saved images or network requests."""

    @staticmethod
    def render(rom, blocks, ts, pointer):
        import struct
        invalid = '当前游戏的 119 号道路画面数据不完整，请重新选择对应版本。'

        def pixels(head):
            ptr = pointer(head + 4, 4)
            if rom[head] == 0:
                if ptr + 16384 > len(rom):
                    raise ValueError(invalid)
                return rom[ptr:ptr + 16384]
            if rom[head] != 1 or rom[ptr] != 16:
                raise ValueError(invalid)
            size = struct.unpack_from('<I', rom, ptr)[0] >> 8
            if size % 32 or not 32 <= size <= 16384:
                raise ValueError(invalid)
            p = ptr + 4
            result = bytearray()
            while len(result) < size:
                flag = rom[p]
                p += 1
                for bit in range(7, -1, -1):
                    if len(result) >= size:
                        break
                    if flag & (1 << bit):
                        a, b = rom[p], rom[p + 1]
                        p += 2
                        distance = 1 + ((a & 15) << 8) + b
                        if distance > len(result):
                            raise ValueError(invalid)
                        for _ in range(min(3 + (a >> 4), size - len(result))):
                            result.append(result[-distance])
                    else:
                        result.append(rom[p])
                        p += 1
            return bytes(result)

        texture = [pixels(head) for head in ts]
        pals = [pointer(head + 8, 32) for head in ts]
        table = [pointer(head + 12, 16) for head in ts]

        def rgb(c):
            return bytes((((c >> i) & 31) * 255 + 15) // 31 for i in (0, 5, 10))

        colors = [tuple(rgb(c) for c in struct.unpack_from('<16H', rom, pals[int(i >= 6)] + 32 * i)) for i in range(13)]
        tiles = {}

        def tile(word):
            if word in tiles:
                return tiles[word]
            k = word & 1023
            buf = texture[k // 512]
            start = 32 * (k % 512)
            pal = word >> 12
            if pal >= len(colors) or start + 32 > len(buf):
                raise ValueError(invalid)
            data = []
            for y in range(8):
                row = start + 4 * (7 - y if word & 2048 else y)
                for x in range(8):
                    u = 7 - x if word & 1024 else x
                    c = (buf[row + (u >> 1)] >> (4 * (u & 1))) & 15
                    data.append(colors[pal][c] if c else None)
            tiles[word] = data
            return data

        def block(k):
            words = struct.unpack_from('<8H', rom, table[k // 512] + 16 * (k % 512))
            layer = [tile(w) for w in words]
            strip = []
            for y in range(16):
                j = 2 * (y // 8)
                i = 8 * (y % 8)
                strip.append(b''.join(layer[q + 4][p] or layer[q][p] or colors[0][0] for q in (j, j + 1) for p in range(i, i + 8)))
            return tuple(strip)

        table16 = {k: block(k) for k in set(v & 1023 for v in blocks)}
        bands = []
        for i in range(0, 5600, 40):
            group = [table16[v & 1023] for v in blocks[i:i + 40]]
            bands.append(b''.join(rec[j] for j in range(16) for rec in group))
        return b''.join(bands)

    @staticmethod
    def surface(image, grid, water=None):
        """Build 640x2240 PPM. When grid & water are supplied, draw a clean subtle grid ONLY over fishable water tiles."""
        if len(image) != 640 * 2240 * 3:
            raise ValueError('道路图尺寸错误，请重新读取。')
        if grid:
            if water:
                buf = bytearray(image)
                wset = set(water)
                # Subtle translucent white grid inside fishable river tiles (keeps land/trees/buildings 100% pristine!)
                blend = bytes((v * 5 + 255) // 6 for v in range(256))
                shore = bytes((v * 4 + 255) // 5 for v in range(256))
                stride = 1920  # 640 * 3
                for tx, ty in water:
                    px = tx * 48
                    py = ty * 16
                    top_off = py * stride + px
                    top_tbl = shore if (tx, ty - 1) not in wset else blend
                    buf[top_off:top_off + 48] = buf[top_off:top_off + 48].translate(top_tbl)
                    if (tx, ty + 1) not in wset:
                        bot_off = (py + 15) * stride + px
                        buf[bot_off:bot_off + 48] = buf[bot_off:bot_off + 48].translate(shore)
                    left_tbl = shore if (tx - 1, ty) not in wset else blend
                    right_shore = (tx + 1, ty) not in wset
                    for dy in range(1, 16):
                        row = (py + dy) * stride + px
                        buf[row:row + 3] = buf[row:row + 3].translate(left_tbl)
                        if right_shore:
                            buf[row + 45:row + 48] = buf[row + 45:row + 48].translate(shore)
                image = bytes(buf)
            else:
                blend = bytes((v * 7 + 255) // 8 for v in range(256))
                lines = []
                for y in range(2240):
                    line = bytearray(image[y * 1920:y * 1920 + 1920])
                    if y % 16:
                        for channel in range(3):
                            line[channel::48] = line[channel::48].translate(blend)
                    else:
                        line = line.translate(blend)
                    lines.append(line)
                image = b''.join(lines)
        return b'P6\n640 2240\n255\n' + image

    @staticmethod
    def minimap_ppm(image, scale):
        """Fast 2x2-averaged anti-aliased overview PPM from raw un-gridded 640x2240 scene bytes."""
        if len(image) != 640 * 2240 * 3:
            raise ValueError('道路图尺寸错误，请重新读取。')
        scale = max(2, int(scale))
        mw = 640 // scale
        mh = 2240 // scale
        stride = 1920
        half = scale // 2
        out = bytearray(mw * mh * 3)
        idx = 0
        for my in range(mh):
            r0 = (my * scale) * stride
            r1 = (my * scale + half) * stride
            for mx in range(mw):
                c0 = mx * scale * 3
                c1 = (mx * scale + half) * 3
                p0 = r0 + c0
                p1 = r0 + c1
                p2 = r1 + c0
                p3 = r1 + c1
                out[idx] = (image[p0] + image[p1] + image[p2] + image[p3]) >> 2
                out[idx + 1] = (image[p0 + 1] + image[p1 + 1] + image[p2 + 1] + image[p3 + 1]) >> 2
                out[idx + 2] = (image[p0 + 2] + image[p1 + 2] + image[p2 + 2] + image[p3 + 2]) >> 2
                idx += 3
        return ('P6\n%d %d\n255\n' % (mw, mh)).encode('ascii') + bytes(out)

    @staticmethod
    def save_seed(data, code):
        import struct
        invalid = '没有读到完整存档，请在游戏里保存后重新选择 .sav 文件。'
        if len(data) not in (65536, 131072, 65552, 131088):
            raise ValueError(invalid)
        best = None
        for offset in (0, 0xe000):
            if offset + 0xe000 > len(data):
                continue
            slot = {}
            stamp = None
            for j in range(14):
                a = offset + 4096 * j
                sector = data[a:a + 4096]
                i, check, magic, n = struct.unpack_from('<HHII', sector, 0xff4)
                if magic != 0x08012025 or i >= 14 or i in slot or (stamp is not None and stamp != n):
                    break
                stamp = n
                slot[i] = (sector, check)
            if len(slot) == 14 and (best is None or 0 < (stamp - best[0]) % 0x100000000 < 0x80000000):
                best = stamp, slot
        if best is None:
            raise ValueError(invalid)
        _, parts = best
        emerald = code[:3] == 'BPE'
        marker = struct.unpack_from('<I', parts[0][0], 172)[0]
        if marker == 1 or (marker > 1) != emerald:
            raise ValueError('存档与游戏版本不符。请切换到对应的绿宝石或红／蓝宝石。')
        sizes = (0xf2c if emerald else 0x890, 3968, 3968, 3968, 0xf08 if emerald else 0xc40)
        for i, n in enumerate(sizes):
            sector, check = parts[i]
            total = sum(struct.unpack_from('<%dI' % (n // 4), sector)) & 0xffffffff
            if ((total >> 16) + total) & 0xffff != check:
                raise ValueError('存档数据校验失败，请选择完整的游戏内存档。')
        return ThirdFinder.from_section(parts[ThirdFinder.FEEBAS_SECTION_ID][0], emerald)

    @classmethod
    def from_file(cls, code, rom, source):
        def read(p, save):
            st = p.stat()
            if save:
                if p.suffix.lower() != '.sav' or st.st_size not in (65536, 131072, 65552, 131088):
                    raise ValueError('请选择 64 KB 或 128 KB 的 .sav 游戏存档。')
            elif not 1024 * 1024 <= st.st_size <= 32 * 1024 * 1024:
                raise ValueError('请先为当前版本选择游戏文件。')
            with p.open('rb') as f:
                raw = f.read(st.st_size + 1)
            after = p.stat()
            if (st.st_ino, st.st_size, st.st_mtime_ns) != (after.st_ino, len(raw), after.st_mtime_ns) or len(raw) != after.st_size:
                raise ValueError('文件正在变化，请保存完成后再选择。')
            return raw

        trend = cls.save_seed(read(source, True), code)
        water, scene = ThirdWater.layout(read(rom, False), code, True)
        nums = ThirdWater.numbers(trend)
        numbers, unreachable, engine = ThirdFinder.predict(trend)
        return dict(
            code=code, water=water, scene=scene,
            points=tuple((n, water[n - 1], nums.count(n)) for n in numbers),
            unreachable=unreachable, engine=engine,
            player=None, front=None, spot=None, state='file',
            frame=None, direction='', rod=None, source=source.name,
        )


class ThirdWater:
    """Hoenn Route 119. Reading the cursor must not start a fishing trial."""
    region={'AXV':'红宝石','AXP':'蓝宝石','BPE':'绿宝石'}
    face={1:(0,1,'南'),2:(0,-1,'北'),3:(-1,0,'西'),4:(1,0,'东')}
    # These six releases share the behavior of the 447 water squares.
    water_fingerprint='06eee30b935ffe3f88ebc6c0f967440109220efa873863aaa94b5c3603e0623a'

    @classmethod
    def supported(cls,code):
        return isinstance(code,str) and len(code)==4 and code[:3] in cls.region and code[3] in ('J','E')

    @staticmethod
    def numbers(trend):
        if type(trend) is not int or not 0<=trend<=65535:
            raise ValueError('无法核对流行语数据，请回到大地图再确认。')
        result=[]
        for _ in range(128):
            trend=(trend*1103515245+12345)&0xffffffff
            number=(trend>>16)%447 or 447
            if number>3:
                result.append(number)
                if len(result)==6:return tuple(result)
        raise ValueError('钓点数据不完整，请重新读取。')

    @classmethod
    def layout(cls,rom,code,scene=False):
        import hashlib,struct
        from automation.navigator import find_map_groups
        error='这份游戏的 119 号道路与已核对的地图不同，暂时无法判断。'
        if not cls.supported(code) or rom[0xac:0xb0]!=code.encode('ascii'):
            raise ValueError('请选择红宝石、蓝宝石或绿宝石对应的当前游戏。')
        def addr(p,length):
            offset=p-0x08000000
            if not 0<=offset<=len(rom)-length:raise ValueError(error)
            return offset
        def pointer(offset,n):
            return addr(struct.unpack_from('<I',rom,offset)[0],n)
        try:
            table=find_map_groups(rom)
            if table is None:raise ValueError(error)
            header=pointer(pointer(table,4*35)+4*34,4)
            layout=pointer(header,24)
            width,height,_,cells,primary,secondary=struct.unpack_from('<iiIIII',rom,layout)
            if (width,height)!=(40,140):raise ValueError(error)
            attr=[pointer(addr(ts,20)+16,2) for ts in (primary,secondary)]
            rows=struct.unpack_from('<5600H',rom,addr(cells,11200))
            water=[]
            for i,tile in enumerate(rows):
                block=tile&1023
                behavior=rom[attr[block//512]+2*(block%512)]
                if behavior==0x15:water.append((i%40,i//40))
                elif behavior in (0x10,0x11,0x12,0x14,0x19,0x1a,0x1b,0x22,0x2a):
                    raise ValueError(error)
            if len(water)!=447 or hashlib.sha256(bytes(c for pt in water for c in pt)).hexdigest()!=cls.water_fingerprint:
                raise ValueError(error)
            if scene:
                return tuple(water),ThirdRoute119.render(rom,rows,[addr(ts,20) for ts in (primary,secondary)],pointer)
            return tuple(water)
        except (IndexError,struct.error,OverflowError) as exc:
            raise ValueError(error) from exc

    @classmethod
    def inspect(cls,code,water,sample):
        if not cls.supported(code) or len(sample)!=9 or not all(type(n) is int for n in sample):
            raise ValueError('当前游戏或读数无效，请重新打开钓点确认。')
        group,area,x,y,facing,trend,rod,matched,frame=sample
        if matched!=1 or facing not in cls.face or min(x,y,frame)<0 or max(x,y)>511 or not (0<=group<=255 and 0<=area<=255 and 0<=rod<=65535):
            raise ValueError('请回到游戏大地图，站稳并朝向水面后再确认。')
        counts={}
        for n in cls.numbers(trend):counts[n]=counts.get(n,0)+1
        # Duplicate draws never create additional locations.
        numbers,unreachable,engine=ThirdFinder.predict(trend)
        result={'code':code,'water':water,'points':tuple((n,water[n-1],counts[n]) for n in numbers),
                'unreachable':unreachable,'engine':engine,
                'player':None,'front':None,'spot':None,'state':'away','frame':frame,
                'direction':cls.face[facing][2],'rod':rod in (262,263,264)}
        if (group,area)!=(0,34):return result
        if x>=40 or y>=140:raise ValueError('人物坐标与 119 号道路不符，请站稳后再确认。')
        dx,dy,_=cls.face[facing]
        front=(x+dx,y+dy)
        result.update(player=(x,y),front=front,state='land')
        if front in water:
            n=water.index(front)+1
            result.update(spot=n,state='yes' if n in counts else 'no')
        return result

    @classmethod
    def script(cls,code,filekey):
        """One read at one emulator instant. No key, frame, save or clock calls."""
        import re
        from automation.fishing import ram
        if not cls.supported(code) or not re.fullmatch(r'fish-[a-f0-9]{32}',filekey):
            raise ValueError('钓点读取参数不正确。')
        profile=ram(code)
        save=ThirdBall(None,code).save
        # The loaded region supplies the same symbol table as normal fishing.
        return r"""
local path=os.getenv('GBA_AGENT_IPC_BASE')..'\\ipc\\%s'
local function r(p) return memory.readbyte(p) %% 256 end
local function w(p) return r(p)+r(p+1)*256 end
local function d(p) return w(p)+w(p+2)*65536 end
local function output(...)
 local f=assert(io.open(path..'.part','wb'))
 f:write(table.concat({...},' '));f:close()
 assert(os.rename(path..'.part',path..'.out'))
end
local id=string.char(r(0x080000ac),r(0x080000ad),r(0x080000ae),r(0x080000af))
if id~='%s' then output('game');return end
if d(%d)~=%d then output('field');return end
local sb=%s
if sb<0x02000000 or sb>0x0203c000 or sb%%4~=0 then output('unready');return end
local found,face,x,y=0,0,0,0
for i=0,15 do
 local p=%d+i*36
 if r(p)%%2==1 and r(p+8)==255 then
  found=found+1
  face=r(p+24)%%16
  x=w(p+16)-7;y=w(p+18)-7
  if w(p+16)~=w(p+20) or w(p+18)~=w(p+22) then output('moving');return end
 end
end
if found~=1 or x~=w(sb) or y~=w(sb+2) then output('moving');return end
output(id,r(sb+4),r(sb+5),x,y,face,w(sb+%d),w(sb+0x496),found,emu.framecount())
"""%(filekey,code,profile['cb2'],profile['cb2_overworld'],
     'd(%d)'%save if code[:3]=='BPE' else str(save),profile['objects'],
     0x2e6a if code[:3]=='BPE' else 0x2dd6)

    @classmethod
    def parse(cls,code,reply):
        import re
        items=reply.split()
        if items==['field']:raise ValueError('请退出战斗、背包或对话，回到大地图后再确认。')
        if items==['moving']:raise ValueError('人物正在移动或切换地图。请站稳后再次确认。')
        if len(items)!=10 or items[0]!=code or not all(re.fullmatch('[0-9]{1,10}',n) for n in items[1:]):
            raise ValueError('没有读到完整的游戏现场，请回到大地图后再确认。')
        return tuple(map(int,items[1:]))

    @classmethod
    def read(cls,code,rom,record,cancel):
        import ctypes,os,time,uuid,json
        from pathlib import Path
        from types import SimpleNamespace
        import pilot_save_ui as ui
        from pilot_session import AttachedPlayer,process_path
        from emulator.launcher import _main_window
        change='当前游戏、版本或存档已变化，请关闭此窗并重新选择。'
        session=Path(ui.SESSION)
        info=json.loads(record)
        if (not cls.supported(code) or info.get('phase') not in ('manual','ready') or
                info.get('code')!=code or not info.get('save_hash') or
                ui.canonical_path(info.get('rom') or '.')!=ui.canonical_path(str(rom))):
            raise ValueError(change)
        playerpath,players=ui._owned_games()
        pid=int(info['pid'])
        if set(players)!={pid} or not players.get(pid):
            raise ValueError('请只打开当前版本的一个游戏窗口，进入大地图后再确认。')
        handle=players[pid]
        stat=rom.stat()
        if not 1024*1024<=stat.st_size<=32*1024*1024:raise ValueError(change)
        signature=(stat.st_ino,stat.st_size,stat.st_mtime_ns)
        def ensure(check_title=False):
            st=rom.stat()
            if (cancel.is_set() or session.read_bytes()!=record or
                    _main_window(pid)!=handle or ui.canonical_path(process_path(pid) or '.')!=playerpath or
                    (st.st_ino,st.st_size,st.st_mtime_ns)!=signature or
                    ui.file_hash(str(rom.with_suffix('.sav')))!=info['save_hash']):
                raise ValueError(change)
            if check_title:
                title=ctypes.create_unicode_buffer(256)
                ctypes.windll.user32.GetWindowTextW(ctypes.c_void_p(handle),title,256)
                if not title.value.endswith('游戏中') or code not in title.value:
                    raise ValueError('请先结束自动操作，按 P 解除暂停，再回到游戏大地图。')
        ensure(True)
        water,scene=cls.layout(rom.read_bytes(),code,True)
        player=AttachedPlayer(playerpath,str(rom),ui.ROOT)
        player.proc,player.main=SimpleNamespace(pid=pid),handle
        key='fish-'+uuid.uuid4().hex
        directory=Path(ui.IPC)
        if directory.parent!=Path(os.environ.get('GBA_AGENT_IPC_BASE','')):
            raise ValueError('请从整合版打开当前游戏后再确认。')
        script,partial,answer=(directory/(key+s) for s in ('.lua','.part','.out'))
        try:
            with script.open('x',encoding='ascii') as f:f.write(cls.script(code,key))
            ensure(True)
            player.run_lua(str(script))
            until=time.monotonic()+3
            while not answer.is_file():
                if cancel.is_set() or time.monotonic()>=until or _main_window(pid)!=handle:
                    raise ValueError('钓点读取未完成，请检查游戏窗口后再确认。')
                time.sleep(.025)
            reply=answer.read_text('ascii')
            ensure()
            value=cls.inspect(code,water,cls.parse(code,reply))
            value['scene']=scene
            return value
        finally:
            for name in (script,partial,answer):
                try:name.unlink(missing_ok=True)
                except OSError:pass

class ThirdSpotPanel:
    """One modeless reader per workbench. Explicit refresh only. Shiny Pilot light workbench design."""

    _VER_STYLE = {
        'BPE': ('#1b4d3e', '#6ee7b7', '#279b75'),  # Emerald
        'AXV': ('#5c2329', '#fca5a5', '#dc4c4c'),  # Ruby
        'AXP': ('#1d3b66', '#93c5fd', '#3b82f6'),  # Sapphire
    }

    def __init__(self, host):
        self.h = host
        self.window = self.pending = self.identity = self.record = None
        self.serial = 0
        self._face_name = None
        desk = host.desk
        original = desk.popup

        def with_spots(button, entries):
            if button is desk.options:
                page = host.app.current_page()
                items = list(entries)
                if self.version(page):
                    key = host._context_key(page, desk.pages.index(page))

                    def open_here():
                        if self.same(page, key) and not host._busy():
                            self.open(page, key)

                    items.insert(1, ('丑丑鱼钓点确认', None if host._busy() else open_here))
                entries = items
            return original(button, entries)

        desk.popup = with_spots

    def _font(self, px=14, bold=False):
        from pilot_workspace import font as ws_font
        return ws_font(px, bold)

    @staticmethod
    def _rrect(c, x0, y0, x1, y1, r=8, **kw):
        r = max(1, min(r, (x1 - x0) / 2, (y1 - y0) / 2))
        pts = [
            x0 + r, y0, x1 - r, y0, x1, y0, x1, y0 + r,
            x1, y1 - r, x1, y1, x1 - r, y1, x0 + r, y1,
            x0, y1, x0, y1 - r, x0, y0 + r, x0, y0,
        ]
        return c.create_polygon(pts, smooth=True, splinesteps=12, **kw)

    @staticmethod
    def _river_zone(y):
        if y <= 25:
            return '瀑布北段'
        if y <= 46:
            return '研究所段'
        if y <= 92:
            return '中游河段'
        return '下游宽水'

    def version(self, page):
        if page not in self.h.desk.pages[:3]:
            return None
        row = self.h.desk.gui.GAMES.get(page.game.get())
        return row[1] if row and ThirdWater.supported(row[1]) else None

    def same(self, page, key):
        h = self.h
        return (
            h.surface.shown and h.app.current_page() is page and self.version(page)
            and key == h._context_key(page, h.desk.pages.index(page))
        )

    def close(self):
        self.serial += 1
        if self.pending is not None:
            self.pending.set()
        if self.window is not None:
            w = self.window
            self.window = None
            w.destroy()
            self.photo = self.scene = self.value = None
        self.identity = self.record = None

    def open(self, page, key):
        import tkinter as tk
        from tkinter import ttk
        h = self.h
        if self.pending is not None or not self.same(page, key) or h._busy():
            return
        if self.window is not None:
            self.close()
        self.serial += 1
        ticket = self.serial
        self.identity = (page, key)
        self.code = self.version(page)
        root = h.root
        w = self.window = tk.Toplevel(root)
        w.withdraw()
        w.title('丑丑鱼钓点 · 119 号道路')
        w.configure(bg='#f6f6f5')
        w.protocol('WM_DELETE_WINDOW', self.close)
        w.bind('<Escape>', lambda _e: self.close())
        w.bind('<F5>', lambda _e: self.refresh())

        # Palette aligned 1:1 with Shiny Pilot workbench
        self.headBg = '#24262b'
        self.paper = '#f6f6f5'
        self.cardBg = '#ffffff'
        self.border = '#e5e5e2'
        self.ink = '#20252e'
        self.muted = '#657082'
        self.subtle = '#8b95a5'
        self.yellow = '#ffcf42'
        self.amber = '#ffb900'
        self.goldInk = '#8f5b00'
        self.emerald = '#158059'

        self.grid = tk.BooleanVar(w, value=True)
        self.photo = self.scene = self.value = self.selected = self.cursor = None
        self.hover_spot = None
        self.hits = []
        self.mapW = 640
        sw, sh = root.winfo_screenwidth(), root.winfo_screenheight()
        self.leftW = 296
        self.miniW = 192
        self.hasMini = sw >= 1120 and sh >= 640
        pad_total = 44 + (12 if self.hasMini else 0)
        width = min(self.leftW + self.mapW + 18 + (self.miniW if self.hasMini else 0) + pad_total, max(680, sw - 28))
        height = min(784, max(520, sh - 96))
        self.panelH = height - 56 - 28
        w.minsize(min(width, 960 if self.hasMini else 700), min(height, 540))
        w.maxsize(width, max(height, sh - 60))

        # --- Top Brand Header (#24262b, matches main Shiny Pilot window) ---
        top = tk.Frame(w, bg=self.headBg, height=56)
        top.pack(side='top', fill='x')
        top.pack_propagate(False)

        # Crisp inline golden-water radar emblem
        badge = tk.Canvas(top, width=28, height=28, bg=self.headBg, highlightthickness=0, bd=0)
        badge.pack(side='left', padx=(20, 10))
        badge.create_oval(2, 2, 26, 26, fill='#323640', outline='#4b5160', width=1)
        badge.create_oval(7, 7, 21, 21, outline='#3b82f6', width=2)
        badge.create_oval(10, 10, 18, 18, fill=self.yellow, outline='')

        tk.Label(top, text='丑丑鱼钓点', font=self._font(18, True), bg=self.headBg, fg='#ffffff', bd=0).pack(side='left')
        tk.Label(top, text='119 号道路', font=self._font(13, True), bg='#323640', fg=self.yellow, bd=0, padx=9, pady=3).pack(side='left', padx=(12, 8))

        ver_name = ThirdWater.region[self.code[:3]]
        ver_reg = '日版' if self.code[3] == 'J' else '美版'
        vbg, vfg, _ = self._VER_STYLE.get(self.code[:3], ('#323640', '#e5e7eb', self.amber))
        tk.Label(top, text='%s · %s' % (ver_name, ver_reg), font=self._font(12, True), bg=vbg, fg=vfg, bd=0, padx=9, pady=3).pack(side='left', padx=(0, 6))

        self.credit = tk.Button(
            top, text='FeebasFinder ⓘ', font=self._font(12), command=self.licence,
            bg=self.headBg, fg='#9ca3af', activeforeground='#ffffff', activebackground=self.headBg,
            relief='flat', bd=0, padx=10, pady=4, cursor='hand2',
        )
        self.credit.pack(side='right', padx=(4, 16))

        self.center = tk.Button(
            top, text='回到人物', command=self.locate, font=self._font(13, True),
            bg='#353944', fg='#ffffff', activebackground='#454b59', activeforeground='#ffffff',
            disabledforeground='#6b7280', relief='flat', bd=0, padx=12, pady=5, cursor='hand2', state='disabled',
        )
        self.center.pack(side='right', padx=(8, 4))

        tk.Checkbutton(
            top, text='显示网格', command=self.toggle, variable=self.grid,
            font=self._font(13), fg='#e5e7eb', bg=self.headBg, selectcolor='#353944',
            activebackground=self.headBg, activeforeground='#ffffff', cursor='hand2', bd=0, padx=6,
        ).pack(side='right', padx=(0, 4))

        # --- Warm Light Workbench Body ---
        body = tk.Frame(w, bg=self.paper)
        body.pack(fill='both', expand=True, padx=14, pady=14)

        # Left Control Card (clean white card surface)
        left_wrap = tk.Frame(body, width=self.leftW, bg=self.paper)
        left_wrap.pack(side='left', fill='y', padx=(0, 12))
        left_wrap.pack_propagate(False)

        self.canvas = tk.Canvas(left_wrap, width=self.leftW, height=self.panelH, bg=self.paper, highlightthickness=0, bd=0)
        self.canvas.pack(fill='both', expand=True)
        self.canvas.bind('<Button-1>', self.select)
        self.canvas.bind('<Motion>', self.hover)
        self.canvas.bind('<Leave>', self._leave_side)
        self.canvas.bind('<Configure>', self.redraw_side)

        def make_btn(label_txt, bg, fg, abg, cb):
            return tk.Button(
                left_wrap, text=label_txt, command=cb, bg=bg, fg=fg,
                activebackground=abg, activeforeground=fg, disabledforeground='#9aa3b2',
                font=self._font(13, True), relief='flat', bd=0, highlightthickness=1,
                highlightbackground='#e2e2de', padx=6, pady=6, cursor='hand2',
            )

        self.again = make_btn('读取游戏  F5', self.yellow, self.ink, '#ffc41f', self.refresh)
        self.file = make_btn('打开 .sav', '#f1f1ef', self.ink, '#e5e5e1', self.choose)
        self.again.place(x=16, y=16, width=130, height=36)
        self.file.place(x=154, y=16, width=126, height=36)

        # Right Overview Minimap Card
        self.mini = self.miniImage = self.miniKey = None
        if self.hasMini:
            mini_wrap = tk.Frame(body, width=self.miniW, bg=self.paper)
            mini_wrap.pack(side='right', fill='y', padx=(12, 0))
            mini_wrap.pack_propagate(False)
            mini = self.mini = tk.Canvas(mini_wrap, width=self.miniW, highlightthickness=0, bg=self.paper, bd=0)
            mini.pack(fill='both', expand=True)
            mini.bind('<Configure>', self.draw_mini)
            mini.bind('<Button-1>', self.jump)
            mini.bind('<B1-Motion>', self.jump)
            mini.bind('<MouseWheel>', self.scroll)

        # Center Full-Resolution Real Map Card
        map_outer = tk.Frame(body, bg=self.border, padx=1, pady=1)
        map_outer.pack(side='right', fill='both', expand=True)
        right = tk.Frame(map_outer, bg=self.cardBg)
        right.pack(fill='both', expand=True)

        style = ttk.Style(w)
        try:
            style.configure('Pilot.Vertical.TScrollbar', troughcolor='#f4f4f2', background='#d4d6db', arrowcolor='#657082', borderwidth=0)
            style.configure('Pilot.Horizontal.TScrollbar', troughcolor='#f4f4f2', background='#d4d6db', arrowcolor='#657082', borderwidth=0)
        except Exception:
            pass

        self.map = tk.Canvas(
            right, bg='#eef2f6', bd=0, highlightthickness=0, takefocus=True,
            scrollregion=(0, 0, 640, 2240), yscrollincrement=1, xscrollincrement=1,
        )
        self.scroller = v = ttk.Scrollbar(right, orient='vertical', command=self.map.yview, style='Pilot.Vertical.TScrollbar')
        v.pack(side='right', fill='y')
        self.horizontal = ttk.Scrollbar(right, orient='horizontal', command=self.map.xview, style='Pilot.Horizontal.TScrollbar')
        self.map.configure(yscrollcommand=self.view_changed, xscrollcommand=self.horizontal.set)
        self.map.pack(side='top', fill='both', expand=True)
        self.map.bind('<MouseWheel>', self.scroll)
        self.map.bind('<Shift-MouseWheel>', lambda e: self.scroll(e, True))
        self.map.bind('<Button-1>', self.click_map)
        self.map.bind('<Motion>', self.move_map)
        self.map.bind('<Configure>', self.resize_map)
        self.map.bind('<Prior>', lambda e: self.map.yview_scroll(-1, 'pages'))
        self.map.bind('<Next>', lambda e: self.map.yview_scroll(1, 'pages'))
        self.map.bind('<Home>', lambda e: self.map.yview_moveto(0))
        self.map.bind('<End>', lambda e: self.map.yview_moveto(1))

        self.paint(None, '正在读取游戏…')
        w.update_idletasks()
        x = max(0, min(sw - width - 12, root.winfo_rootx() + (root.winfo_width() - width) // 2))
        y = max(0, min(sh - height - 60, root.winfo_rooty() + (root.winfo_height() - height) // 2))
        w.geometry('%dx%d+%d+%d' % (width, height, x, y))
        w.deiconify()
        w.lift()

        def active():
            if self.window is not w or self.serial != ticket:
                return
            if not self.same(page, key) or (self.pending is None and h._busy()):
                self.close()
                return
            if self.record is not None and self.pending is None:
                try:
                    import pilot_save_ui as ui
                    from pathlib import Path
                    info = _wb3json.loads(self.record)
                    if Path(ui.SESSION).read_bytes() != self.record or not ui._main_window(int(info['pid'])):
                        raise ValueError()
                except (OSError, ValueError, KeyError, TypeError):
                    self.record = None
                    self.paint(None, '游戏已关闭或切换，回到大地图后按 F5 重新读取。')
            w.after(550, active)

        w.after(550, active)
        w.after_idle(lambda: self.refresh() if self.window is w else None)

    def choose(self):
        from tkinter import filedialog
        from pathlib import Path
        w = self.window
        if w is None or self.pending is not None:
            return
        source = filedialog.askopenfilename(parent=w, title='选择游戏存档', filetypes=[('游戏存档', '*.sav')])
        if source and self.window is w:
            self.refresh(Path(source))

    def refresh(self, source=None):
        import threading
        import queue
        from pathlib import Path
        h = self.h
        if self.window is None or self.pending is not None:
            return
        if not self.same(*self.identity) or h._busy():
            self.close()
            return
        page = self.identity[0]
        self.record = None
        self.paint(None, '正在读取存档…' if source else '正在读取游戏…')
        try:
            rom = h.surface.flow.rom(page)
            if not rom or not Path(rom).is_file():
                raise ValueError()
            rom = Path(rom)
        except (ValueError, OSError):
            self.paint(None, '请先为当前版本选择游戏文件，再打开钓点地图。')
            return
        record = None
        if source is None:
            import pilot_save_ui as ui
            try:
                record = Path(ui.SESSION).read_bytes()
            except OSError:
                pass
        code = self.code
        ticket = self.serial
        cancel = threading.Event()
        self.pending = cancel
        self.again.config(state='disabled')
        self.file.config(state='disabled')
        result = queue.Queue()

        def worker():
            try:
                if source:
                    value = ThirdRoute119.from_file(code, rom, source)
                elif record:
                    value = ThirdWater.read(code, rom, record, cancel)
                else:
                    if not 1024 * 1024 <= rom.stat().st_size <= 32 * 1024 * 1024:
                        raise ValueError('游戏文件大小有误。')
                    water, scene = ThirdWater.layout(rom.read_bytes(), code, True)
                    value = {'scene': scene, 'water': water, 'state': 'blank', 'player': None, 'front': None, 'points': (), 'spot': None}
                result.put(value)
            except Exception as exc:
                result.put(exc)

        def done():
            if self.pending is not cancel:
                return
            try:
                value = result.get_nowait()
            except queue.Empty:
                if self.window is None or self.serial != ticket or not self.same(*self.identity):
                    cancel.set()
                h.root.after(40, done)
                return
            self.pending = None
            h.app.saving_game = False
            h.app.export_button.config(state=previous)
            h.surface.report()
            if self.window is None or self.serial != ticket:
                return
            if not self.same(*self.identity) or h._busy():
                self.close()
                return
            self.again.config(state='normal')
            self.file.config(state='normal')
            if isinstance(value, Exception):
                self.paint(None, str(value) if type(value) is ValueError else '暂时无法读取，请检查游戏或选择完整的 .sav 存档。')
                return
            self.record = record or None
            self.paint(value)

        previous = h.app.export_button.cget('state')
        h.app.saving_game = True
        try:
            h.app.export_button.config(state='disabled')
            h.surface.report()
            threading.Thread(target=worker, daemon=True).start()
        except Exception as exc:
            result.put(exc)
        h.root.after(40, done)

    def resize_map(self, e):
        if e.width < 640:
            if not self.horizontal.winfo_manager():
                self.horizontal.pack(side='bottom', fill='x', before=self.map)
        elif self.horizontal.winfo_manager():
            self.horizontal.pack_forget()

    def scroll(self, e, horizontal=False):
        delta = max(1, abs(e.delta) // 120) * 80 * (-1 if e.delta > 0 else 1)
        (self.map.xview_scroll if horizontal else self.map.yview_scroll)(delta, 'units')
        return 'break'

    def select(self, event):
        for a, b, c, d, number in self.hits:
            if a <= event.x < c and b <= event.y < d:
                self.go(number)
                return

    def hover(self, event):
        found = None
        for a, b, c, d, n in self.hits:
            if a <= event.x < c and b <= event.y < d:
                found = n
                break
        self.canvas.configure(cursor='hand2' if found is not None else '')
        if found != self.hover_spot:
            self.hover_spot = found
            self.redraw_side()

    def _leave_side(self, _event=None):
        if self.hover_spot is not None:
            self.hover_spot = None
            self.redraw_side()

    def at(self, e):
        if not self.value or not self.value['points']:
            return None
        xy = (int(self.map.canvasx(e.x) // 16), int(self.map.canvasy(e.y) // 16))
        water = self.value['water']
        return water.index(xy) + 1 if xy in water else None

    def move_map(self, e):
        self.map.configure(cursor='hand2' if self.at(e) else '')

    def click_map(self, e):
        self.map.focus_set()
        target = self.at(e)
        if target:
            self.go(target, False)

    def locate(self):
        if self.value and self.value['player']:
            self.go(self.value['spot'], True, self.value['player'])

    def go(self, n, center=True, xy=None):
        self.selected = n
        if center:
            x, y = xy if xy is not None else self.value['water'][n - 1]
            self.map.update_idletasks()
            mw = self.map.winfo_width()
            mh = self.map.winfo_height()
            if mw < 50:
                mw = min(640, self.mapW)
            if mh < 50:
                mh = max(240, self.panelH - 2)
            self.map.xview_moveto(max(0.0, (x * 16 + 8 - mw / 2) / 640))
            self.map.yview_moveto(max(0.0, (y * 16 + 8 - mh / 2) / 2240))
        self.redraw_side()
        self.mark()
        self.draw_mini()

    def toggle(self):
        import tkinter as tk
        if self.scene is None:
            return
        self.map.delete('all')
        water = self.value.get('water') if self.value else None
        self.photo = tk.PhotoImage(master=self.map, format='PPM', data=ThirdRoute119.surface(self.scene, self.grid.get(), water))
        self.map.create_image(0, 0, image=self.photo, anchor='nw')
        self.mark()
        self.draw_mini()

    def mark(self):
        c = self.map
        c.delete('pins')
        if not self.value:
            return
        game = self.value
        blocked = set(game.get('unreachable') or ())
        points = set()

        def draw_spot_tile(xy, is_blocked):
            x, y = xy[0] * 16, xy[1] * 16
            if is_blocked:
                # Cool slate-gray restricted marker with crisp diagonal cross
                c.create_rectangle(x + 1, y + 1, x + 15, y + 15, fill='#94a3b8', outline='#334155', width=1, tags='pins')
                c.create_rectangle(x + 2, y + 2, x + 14, y + 14, outline='#f1f5f9', width=1, tags='pins')
                c.create_line(x + 4, y + 4, x + 12, y + 12, fill='#1e293b', width=1, tags='pins')
                c.create_line(x + 12, y + 4, x + 4, y + 12, fill='#1e293b', width=1, tags='pins')
            else:
                # Luminous gold Feebas marker with crisp amber rim & white highlight
                c.create_rectangle(x, y, x + 16, y + 16, outline='#7c4a00', width=1, tags='pins')
                c.create_rectangle(x + 1, y + 1, x + 15, y + 15, fill='#ffcf42', outline='#ffffff', width=2, tags='pins')
                c.create_rectangle(x + 5, y + 5, x + 11, y + 11, fill='#ffb300', outline='', tags='pins')

        for n, xy, _ in game['points']:
            points.add(n)
            draw_spot_tile(xy, n in blocked)

        # Facing target reticle (clean corner brackets so tile inside stays vivid!)
        dx = dy = 0
        if game['player']:
            dx, dy, _ = next(v for v in ThirdWater.face.values() if v[2] == game['direction'])
            if game['front'] in game.get('water', ()):
                fx, fy = game['front'][0] * 16, game['front'][1] * 16
                # Subtle dark outline behind bright white corner brackets
                for col, w in (('#1e293b', 3), ('#ffffff', 1)):
                    for cx, cy, sx, sy in (
                        (fx, fy, 1, 1), (fx + 16, fy, -1, 1),
                        (fx, fy + 16, 1, -1), (fx + 16, fy + 16, -1, -1),
                    ):
                        c.create_line(cx, cy, cx + 5 * sx, cy, fill=col, width=w, tags='pins')
                        c.create_line(cx, cy, cx, cy + 5 * sy, fill=col, width=w, tags='pins')

        # Selected tile focus ring + sleek floating white pill callout
        if self.selected:
            n = self.selected
            tx, ty = game['water'][n - 1]
            cx, cy = tx * 16 + 8, ty * 16 + 8
            is_point = n in points
            is_blk = n in blocked
            ring = '#ffb900' if (is_point and not is_blk) else '#64748b' if is_blk else '#38bdf8'
            c.create_rectangle(cx - 11, cy - 11, cx + 11, cy + 11, outline='#1e293b', width=3, tags='pins')
            c.create_rectangle(cx - 11, cy - 11, cx + 11, cy + 11, outline='#ffffff', width=2, tags='pins')
            c.create_rectangle(cx - 13, cy - 13, cx + 13, cy + 13, outline=ring, width=1, tags='pins')

            pill_w, pill_h = 104, 26
            u = cx - 16 - pill_w if cx > 505 else cx + 16
            title = ('#%03d · ' % n) + ('受限' if is_blk else '钓点' if is_point else '水格')
            dot_col = '#94a3b8' if is_blk else '#f59e0b' if is_point else '#38bdf8'
            border_col = '#94a3b8' if is_blk else '#ffb900' if is_point else '#cbd5e1'
            avoid = [xy for m, xy, _ in game['points'] if m != n] + [game['player']]
            v = cy
            for delta in (0, -30, 30, -58, 58):
                if not 16 <= cy + delta < 2224:
                    continue
                if not any(pt and abs(pt[0] * 16 + 8 - (u + pill_w / 2)) < 62 and abs(pt[1] * 16 + 8 - (cy + delta)) < 24 for pt in avoid):
                    v = cy + delta
                    break
            py0, py1 = v - pill_h // 2, v + pill_h // 2
            # Soft shadow + crisp rounded white pill
            self._rrect(c, u + 1, py0 + 2, u + pill_w + 1, py1 + 2, 7, fill='#1e293b', outline='', tags='pins')
            self._rrect(c, u, py0, u + pill_w, py1, 7, fill='#ffffff', outline=border_col, width=2, tags='pins')
            c.create_oval(u + 10, v - 4, u + 18, v + 4, fill=dot_col, outline='', tags='pins')
            c.create_text(u + 24, v, text=title, font=self._font(12, True), fill=self.ink, anchor='w', tags='pins')

        # Crisp directional player beacon
        if game['player']:
            px, py = game['player'][0] * 16 + 8, game['player'][1] * 16 + 8
            c.create_oval(px - 8, py - 8, px + 8, py + 8, fill='#1e293b', outline='', tags='pins')
            c.create_oval(px - 7, py - 7, px + 7, py + 7, fill='#ef4444', outline='#ffffff', width=2, tags='pins')
            c.create_polygon(
                px + 5 * dx, py + 5 * dy,
                px - 3 * dx + 4 * dy, py - 3 * dy - 4 * dx,
                px - 3 * dx - 4 * dy, py - 3 * dy + 4 * dx,
                fill='#ffffff', outline='', tags='pins',
            )

    def paint(self, value, message=''):
        self.value = value
        self.message = message
        self.selected = None
        self.hover_spot = None
        self.center.config(state='normal' if value and value.get('player') else 'disabled')
        self.map.delete('all')
        self.photo = self.scene = self.miniKey = self.miniImage = None
        if self.mini:
            self.mini.delete('all')
        self.redraw_side()
        if value is None:
            self.map.configure(cursor='')
            return
        self.scene = value['scene']
        self.toggle()
        if value['player']:
            self.locate()
        elif value['points']:
            self.go(value['points'][0][0])
        else:
            self.map.yview_moveto(0)
            self.map.xview_moveto(0)

    def licence(self):
        import tkinter as tk
        if self.window is None:
            return
        top = tk.Toplevel(self.window)
        top.title('丑丑鱼钓点 · 开源许可')
        top.transient(self.window)
        top.geometry('640x480')
        top.bind('<Escape>', lambda e: top.destroy())
        top.configure(bg=self.cardBg)
        v = tk.Scrollbar(top)
        v.pack(side='right', fill='y')
        t = tk.Text(top, bd=0, padx=24, pady=20, wrap='word', font=self._font(13), fg=self.ink, bg=self.cardBg, yscrollcommand=v.set)
        t.pack(fill='both', expand=True)
        v.configure(command=t.yview)
        t.insert('end', '钓点计算与存档读取\n\n地图实时解自本机所选游戏，所有游戏与存档仅在本地只读解析。\n\n' + ThirdFinder.notice)
        t.configure(state='disabled')

    def view_changed(self, low, high):
        self.scroller.set(low, high)
        if self.mini and self.miniKey:
            self.viewport()

    def viewport(self):
        c = self.mini
        c.delete('focus')
        if not self.scene or not self.miniImage:
            return
        x, y, scale = self.geometry_mini
        mw, mh = self.miniImage.width(), self.miniImage.height()
        left = max(0, self.map.canvasx(0)) / scale
        right = min(640, self.map.canvasx(self.map.winfo_width())) / scale
        lo, hi = self.map.yview()
        y1 = y + lo * mh
        y2 = y + hi * mh
        # Crisp high-contrast viewport lens (amber + white inner rim)
        c.create_rectangle(x + left, y1, x + right, y2, outline='#20252e', width=3, tags='focus')
        c.create_rectangle(x + left, y1, x + right, y2, outline=self.yellow, width=2, tags='focus')
        c.tag_raise('dot')

    def jump(self, event):
        if not self.miniImage:
            return
        x, y, scale = self.geometry_mini
        if not x - 6 <= event.x <= x + self.miniImage.width() + 6:
            return
        self.map.xview_moveto(((event.x - x) * scale - self.map.winfo_width() / 2) / 640)
        self.map.yview_moveto(((event.y - y) * scale - self.map.winfo_height() / 2) / 2240)

    def draw_mini(self, event=None):
        import tkinter as tk
        if self.mini is None:
            return
        c = self.mini
        c.delete('all')
        w = max(self.miniW, event.width if event else c.winfo_width())
        height = max(240, event.height if event else c.winfo_height())
        # Crisp white rounded card frame
        self._rrect(c, 0, 0, w - 1, height - 1, 11, fill=self.cardBg, outline=self.border, width=1)
        c.create_text(w // 2, 24, text='全图导航', fill=self.ink, font=self._font(14, True))
        if not self.scene or not self.value:
            return
        scale = max(4, (2239 + max(1, height - 92)) // max(1, height - 92))
        if self.miniKey != scale:
            self.miniImage = tk.PhotoImage(master=c, format='PPM', data=ThirdRoute119.minimap_ppm(self.scene, scale))
            self.miniKey = scale
        mw, mh = self.miniImage.width(), self.miniImage.height()
        x = (w - mw) // 2
        y = max(44, (height - 26 - mh + 44) // 2)
        self.geometry_mini = x, y, scale
        c.configure(cursor='hand2')
        c.create_rectangle(x - 1, y - 1, x + mw, y + mh, outline='#d5d7dc', width=1)
        c.create_image(x, y, image=self.miniImage, anchor='nw')

        v = self.value
        blocked = set(v.get('unreachable') or ())
        for n, (tx, ty), _count in v['points']:
            xx = x + (tx * 16 + 8) / scale
            yy = y + (ty * 16 + 8) / scale
            is_sel = n == self.selected
            r = 4.5 if is_sel else 3.2
            color = '#94a3b8' if n in blocked else self.amber
            if is_sel:
                c.create_oval(xx - 7, yy - 7, xx + 7, yy + 7, outline='#ffffff', width=2, tags='dot')
                c.create_oval(xx - 8, yy - 8, xx + 8, yy + 8, outline='#20252e', width=1, tags='dot')
            c.create_oval(xx - r, yy - r, xx + r, yy + r, fill=color, outline='#20252e', width=1.5, tags='dot')
        if v['player']:
            tx, ty = v['player']
            xx = x + (tx * 16 + 8) / scale
            yy = y + (ty * 16 + 8) / scale
            c.create_oval(xx - 4, yy - 4, xx + 4, yy + 4, fill='#ef4444', outline='#ffffff', width=1.5, tags='dot')
        c.create_text(w // 2, height - 18, text='点击或拖动跳转河段', fill=self.subtle, font=self._font(11))
        self.viewport()

    def redraw_side(self, event=None):
        c = self.canvas
        c.delete('all')
        self.hits = []
        w = self.leftW
        height = event.height if event else c.winfo_height()
        if height < 200:
            height = self.panelH

        # Outer crisp white rounded card
        self._rrect(c, 0, 0, w - 1, height - 1, 11, fill=self.cardBg, outline=self.border, width=1)

        def text(x, y, s, size=13, bold=False, color=self.ink, anchor='w', wrap=0):
            return c.create_text(x, y, text=s, font=self._font(size, bold), fill=color, anchor=anchor, width=wrap)

        def circle(x, y, r, fill_col, edge_col=''):
            c.create_oval(x - r, y - r, x + r, y + r, fill=fill_col, outline=edge_col or fill_col, width=1.5)

        v = self.value
        current = 'file' if v and v['state'] == 'file' else 'game'
        if current == 'game':
            self.again.configure(bg=self.yellow, fg=self.ink, activebackground='#ffc41f', highlightbackground='#efb71a')
            self.file.configure(bg='#f4f4f2', fg=self.ink, activebackground='#e7e7e3', highlightbackground='#e2e2de')
        else:
            self.again.configure(bg='#f4f4f2', fg=self.ink, activebackground='#e7e7e3', highlightbackground='#e2e2de')
            self.file.configure(bg=self.yellow, fg=self.ink, activebackground='#ffc41f', highlightbackground='#efb71a')

        if v is None or v['state'] == 'blank':
            self._rrect(c, 16, 68, w - 16, 164, 9, fill='#fafaf9', outline='#ecece9', width=1)
            text(30, 92, '钓点确认', 15, True, self.ink)
            text(30, 114, self.message or '打开本地 .sav 存档，或进入游戏大地图后按 F5。', 13, False, self.muted, 'nw', w - 60)
            return

        state = v['state']
        front = v['spot']
        points = v['points']
        blocked = set(v['unreachable'])
        locked = sum(n in blocked for n, _, _ in points)
        labels = {
            'yes': '面前是丑丑鱼钓点',
            'no': '面前是普通水格',
            'away': '人物不在 119 号道路',
            'land': '面前没有可钓水格',
            'file': '已读取存档钓点',
        }

        # --- Soft-tinted Live Status Banner ---
        if front in blocked:
            sbg, sedge, sdot, stitle, sfg = '#fff5eb', '#f5c798', '#ea580c', '面前水格受限', '#9a3412'
        elif state == 'yes':
            sbg, sedge, sdot, stitle, sfg = '#ecfaf3', '#a3e2c7', '#16a34a', labels[state], '#116346'
        elif state == 'file':
            sbg, sedge, sdot, stitle, sfg = '#fff9e6', '#f2d680', '#d97706', labels[state], '#855200'
        else:
            sbg, sedge, sdot, stitle, sfg = '#f6f6f5', '#e4e4e0', '#8b95a5', labels[state], self.ink

        self._rrect(c, 16, 66, w - 16, 130, 9, fill=sbg, outline=sedge, width=1)
        circle(31, 88, 4, sdot)
        text(43, 88, stitle, 15, True, sfg)

        if v['player']:
            mid = '面朝' + v['direction'] + ('  ·  水格 #%03d' % front if front else '  ·  未面向水面')
        elif state == 'file':
            mid = v['source']
            import tkinter.font as tf
            face = tf.Font(root=c, font=self._font(12))
            while face.measure(mid) > w - 66 and len(mid) > 7:
                mid = '…' + mid[2:]
        else:
            mid = '可先点击下方钓点查看河段'
        text(30, 112, mid, 12, False, self.muted)

        # --- Section Header ---
        text(18, 154, '钓点位置', 14, True, self.ink)
        summary = ('可钓 %d 格' % (len(points) - locked)) + (' · %d 格受限' % locked if locked else '')
        text(w - 18, 154, summary, 12, False, self.muted, 'e')

        # --- Spot Pill List (clean, spacious, constant text item count) ---
        footer_h = 74 if height >= 520 else 38
        avail = max(180, height - 172 - footer_h)
        spacing = max(34, min(56, avail // max(1, len(points))))
        row_h = spacing - 6

        for i, (n, (x, y), _cnt) in enumerate(points):
            y0 = 172 + i * spacing
            y1 = y0 + row_h
            ym = (y0 + y1) // 2
            focus = (n == self.selected)
            is_hov = (n == self.hover_spot) and not focus
            is_blk = (n in blocked)

            if focus:
                rbg, redge, rw = '#fff6d4', self.amber, 1.5
            elif is_hov:
                rbg, redge, rw = '#f5f5f2', '#d6d6d0', 1
            else:
                rbg, redge, rw = '#fafaf9', '#ecece8', 1

            self._rrect(c, 16, y0, w - 16, y1, 8, fill=rbg, outline=redge, width=rw)
            if is_blk:
                circle(31, ym, 4, '#ffffff', '#94a3b8')
            else:
                circle(31, ym, 4, '#f59e0b' if focus else self.amber)

            num_col = '#64748b' if is_blk else (self.goldInk if focus else self.ink)
            text(44, ym, '#%03d' % n, 14, True, num_col)

            zone = self._river_zone(y)
            sub_txt = '%s · X%02d Y%03d' % (zone, x, y)
            text(94, ym, sub_txt, 11, False, self.muted)

            if is_blk:
                self._rrect(c, w - 62, ym - 10, w - 24, ym + 10, 5, fill='#eceef2', outline='')
                text(w - 43, ym, '受限', 11, True, '#64748b', 'center')
            elif n == front:
                self._rrect(c, w - 62, ym - 10, w - 24, ym + 10, 5, fill='#dcf6ea', outline='')
                text(w - 43, ym, '面前', 11, True, '#116b4d', 'center')
            else:
                tag_col = self.goldInk if focus else '#9aa3b2'
                text(w - 26, ym, '跳转', 11, focus, tag_col, 'e')

            self.hits.append((16, y0, w - 16, y1, n))

        # --- Minimal Clean Footer (zero noisy tutorial walls) ---
        if height >= 520:
            c.create_line(16, height - 66, w - 16, height - 66, fill='#efefe9', width=1)
            ly = height - 48
            lx = 24
            circle(lx, ly, 4, self.amber)
            text(lx + 10, ly, '可钓', 12, False, self.muted)
            lx += 58
            if locked:
                circle(lx, ly, 4, '#ffffff', '#94a3b8')
                text(lx + 10, ly, '受限', 12, False, self.muted)
                lx += 58
            if v['player']:
                circle(lx, ly, 4, '#ef4444', '#ef4444')
                text(lx + 10, ly, '人物', 12, False, self.muted)

        hint = (
            '移动或转向后按 F5 刷新' if v['player']
            else '进入 119 号道路后按 F5 确认朝向' if state == 'away'
            else '只读本地存档 · F5 切回游戏'
        )
        text(18, height - 22, hint, 11, False, self.subtle)


class SharedThird:
    def __init__(self, surface):
        self.surface = surface
        self.root, self.desk, self.app = surface.root, surface.desk, surface.app
        self._prefix = os.urandom(8).hex()
        self._context = self._owner = None
        self._page = self._rev = self._ack = 0
        self._observed = set()
        self._masked = {}
        self._edits = {}
        self._shiny = {}
        self._tabs = {'tab'+str(i):button for i,button in enumerate(self.desk.nav)}
        self._tabs.update(saves=self.desk.saves, settings=self.desk.options)
        self._header = self.desk.nav[0].master
        self._last = self._cached = None
        self._first, self._limit = 0, 64
        self._initial = True
        self._reporting = self._acting = False
        self._make_region = C.WinDLL('gdi32').CreateRectRgn
        self._make_region.argtypes = [C.c_int] * 4
        self._make_region.restype = W.HANDLE
        self._free_region = C.WinDLL('gdi32').DeleteObject
        self._free_region.argtypes = [W.HANDLE]
        self._free_region.restype = W.BOOL
        self._set_region = api('SetWindowRgn', C.c_int, W.HWND, W.HANDLE, W.BOOL)
        self._enable = api('EnableWindow', W.BOOL, W.HWND, W.BOOL)
        self.exports = ThirdExport(self)
        self.catch = ThirdCatch(self)
        self.spots = ThirdSpotPanel(self)

    def _hide(self, widget):
        # A zero native region keeps the exact Tk layout, including the
        # scrollable form. Neither hit-testing nor tab navigation may expose a
        # duplicate editor. The internal Treeview is only a selection model.
        if widget in self._masked:
            return
        hwnd = widget.winfo_id()
        region = self._make_region(0, 0, 0, 0)
        if not region:
            raise OSError('Cannot create Tk display region')
        if not self._set_region(hwnd, region, True):
            self._free_region(region)
            raise OSError('Cannot transfer Tk display region')
        self._enable(hwnd, False)
        if 'takefocus' in widget.keys():
            widget.configure(takefocus=False)
        self._masked[widget] = hwnd

    def _box(self, widget):
        if widget is None or not widget.winfo_ismapped():
            return None
        x = widget.winfo_rootx() - self._x
        y = widget.winfo_rooty() - self._y
        w, h = widget.winfo_width(), widget.winfo_height()
        if w < 2 or h < 2:
            return None
        # Clip to the actual scrolling viewport. A field scrolled behind the
        # dock must not cover the original import button or navigation.
        left, top, right, bottom = max(0,x), max(0,y), min(self._width,x+w), min(self._height,y+h)
        ancestor = widget.master
        while ancestor is not None and ancestor is not self.root:
            if ancestor.winfo_class() == 'Canvas':
                ax, ay = ancestor.winfo_rootx()-self._x, ancestor.winfo_rooty()-self._y
                left, top = max(left,ax), max(top,ay)
                right = min(right,ax+ancestor.winfo_width())
                bottom = min(bottom,ay+ancestor.winfo_height())
            ancestor = ancestor.master
        if right-left < 3 or bottom-top < 3:
            return None
        self._hide(widget)
        return [left, top, right-left, bottom-top]

    def _watch(self, view):
        tree = view.tree
        if tree in self._observed:
            return
        self._observed.add(tree)
        tree.configure(takefocus=False)
        view.vert.configure(takefocus=False)
        # Leave selection bindings, data and original sorting intact, but
        # stop the old canvas from drawing a second table on each insert.
        if view.pending is not None:
            view.body.after_cancel(view.pending)
            view.pending = None
        view.paint = lambda: setattr(view, 'pending', None)
        view.redraw = lambda *args: None
        def observing(original, op):
            def changed(*args, **kw):
                if (op == 'item' and not kw) or (op in ('delete', 'detach') and not args):
                    return original(*args)
                if op == 'set' and (len(args) < 3 or args[1] == 'status'):
                    return original(*args, **kw)
                before = None
                if op == 'item' and args and 'values' not in kw:
                    before = 'unavailable' in original(args[0], 'tags')
                result = original(*args, **kw)
                if before is not None and before == ('unavailable' in original(args[0], 'tags')):
                    return result
                if tree is getattr(self._owner, 'tree', None):
                    self._invalidate()
                return result
            return changed
        for op in ('insert', 'delete', 'detach', 'set_children', 'move', 'reattach', 'item', 'set'):
            setattr(tree, op, observing(getattr(tree, op), op))

    def _invalidate(self):
        self._rev += 1
        self._cached = None
        self._initial = True

    def _context_key(self, owner, page):
        target = getattr(owner, 'target_key', None)
        choice = owner.prize_box.current() if page == 1 and target in ('hoenn_starter', 'prize') else None
        return (owner, self.desk.region, owner.game.get(), target, choice,
                owner.method.get() if page == 0 else None, getattr(owner, 'phase', None))

    def _sync(self):
        owner = self.app.current_page()
        page = self.desk.pages.index(owner)
        key = self._context_key(owner, page)
        if key != self._context:
            self._context, self._owner = key, owner
            self._page += 1
            self._first, self._limit = 0, 64
            self._invalidate()
        ids = page == 3
        panel = None if ids else self.desk.panels[owner]
        view = None if ids else panel.forecast
        if view is not None:
            self._watch(view)
        return owner, panel, view

    def _version(self):
        return '%s.%d.%d' % (self._prefix, self._page, self._rev)

    def _entries(self, owner, ids):
        if owner not in self._edits:
            if ids:
                fields = [('tid', owner.tid, owner.sid_box.master, 5),
                          ('sid', owner.sid, owner.sid_box.master, 5)]
            else:
                fields = [('range', owner.max_wait, owner.filter_grid, 7)]
            entries = {}
            for key, var, group, maximum in fields:
                widget = next(w for w in group.winfo_children()
                              if w.winfo_class() in ('TEntry', 'Entry', 'TSpinbox', 'Spinbox')
                              and str(w.cget('textvariable')) == str(var))
                entries[key] = (var, widget, maximum)
            self._edits[owner] = entries
        return self._edits[owner]

    @staticmethod
    def _available(widget):
        if hasattr(widget, 'blocked'):
            return not widget.blocked
        return str(widget.cget('state')) != 'disabled'

    def _buttons(self, owner, panel):
        if panel is None:
            return {'run':owner.b_start, 'stop':owner.b_stop, 'export':self.desk.tid_export}
        if owner not in self._shiny:
            self._shiny[owner] = next(w for w in owner.filter_grid.winfo_children()
                                      if w.winfo_class() in ('Checkbutton','TCheckbutton') and
                                      str(w.cget('variable')) == str(owner.shiny))
        actions = {'shiny':self._shiny[owner], 'filter':panel.filters, 'capture':panel.capture, 'find':panel.find,
                   'refresh':owner.b_refresh, 'export':panel.export,
                   'run':owner.b_run, 'stop':owner.b_stop}
        if not panel.egg:
            actions.update(restore=panel.restore, research=panel.research, reset=panel.reset)
        return actions

    def _button(self, key, widget, box):
        if hasattr(widget, 'blocked'):
            label = widget.title
            color = {'primary':0xffcd42, 'capture':0x25272d}.get(widget.style, 0xffffff)
        else:
            label = str(widget.cget('text')).lstrip('→■◎ ').strip()
            bg = str(widget.cget('background'))
            color = int(bg[1:],16) if len(bg)==7 and bg.startswith('#') else 0xffffff
        result = dict(key=key, label=label, box=box, enabled=self._available(widget), color=color)
        if key == 'shiny':
            result.update(kind='check', on=bool(self._owner.shiny.get()), color=0xffffff)
        elif key == 'refresh' and widget.winfo_class() == 'Checkbutton' and hasattr(self._owner, 'tools'):
            result.update(kind='check', on=bool(self._owner.tools.auto.get()), color=0xffffff)
        return result

    def _status_box(self, owner):
        box = self._box(owner.status)
        if not box:
            return None
        # A Tk label is measured to its text, whereas WinForms reserves
        # padding and an ellipsis. Use only the free part of its footer.
        x, y, w, h = box
        parent = owner.status.master
        end = parent.winfo_rootx() - self._x + parent.winfo_width() - 6
        for sibling in parent.pack_slaves():
            if sibling is not owner.status and sibling.winfo_ismapped():
                start = sibling.winfo_rootx()-self._x
                if start >= x+w-1:
                    end = min(end, start-4)
        box[2] = max(w, min(end-x, max(60,w+22)))
        return box

    @staticmethod
    def _selected(tree):
        ids = tree.selection()
        if not ids or not tree.exists(ids[0]):
            return -1
        return tree.index(ids[0])

    @staticmethod
    def _slice(tree, start, limit):
        # Tcl slices the actual sorted/filtered ids. No Python tuple of a
        # million rows is copied to the host. Arguments never become Tcl code.
        script = ('t a b', 'set all [$t children {}]; return [list [llength $all] [lrange $all $a $b]]')
        count, ids = tree.tk.call('apply', script, str(tree), start, start+limit-1)
        return int(count), tree.tk.splitlist(ids)

    def _rows(self, view, selected):
        from pilot_workspace.target_table import stat_groups
        if self._cached is not None:
            return self._cached
        initial = self._initial
        if initial:
            self._first = max(0, selected - self._limit//2)
            self._initial = False
        count, ids = self._slice(view.tree, self._first, self._limit)
        start = max(0, min(self._first, count-self._limit if initial else count))
        if start != self._first:
            self._first = start
            count, ids = self._slice(view.tree, start, self._limit)
        rows, disabled = [], []
        for ordinal, iid in enumerate(ids, self._first):
            values = list(map(str, view.values(iid)))
            if not view.egg:
                groups = stat_groups(view.owner.rows[int(iid)])
                if len(groups) > 1:
                    values[6:12] = ['\n'.join(col) for col in zip(*groups)]
            rows.append(values)
            if 'unavailable' in view.tree.item(iid, 'tags'):
                disabled.append(ordinal)
        self._cached = (count, rows, disabled)
        return self._cached

    def _busy(self):
        return bool(self.app.any_running() or self.surface.flow.handling or
                    getattr(self.app, 'saving_game', False))

    def _picking_locked(self, owner):
        if not self._busy():
            return False
        # The original wild/static controller can hand off a running search
        # to a row already shown. Never extend that to a save, an import, a
        # cancellation, or a different controller's task.
        return not (owner in self.desk.pages[:2] and owner.rows and owner.searching() and
                    not self.surface.flow.handling and not getattr(self.app, 'saving_game', False) and
                    not getattr(owner.proc, 'cancelled', False) and not getattr(owner, 'pending_run', None)
                    and not any(getattr(p, 'proc', None) for p in self.desk.pages if p is not owner))

    @staticmethod
    def _starter(panel):
        if panel and panel.is_static and panel.cards.winfo_ismapped():
            return next((i for i, card in enumerate(panel.card_buttons) if card.on), -1)
        return -1

    @staticmethod
    def _card_sprite(key, src, height):
        # Match the native card renderer. Read the silhouette once, never on hover.
        import tkinter as tk
        if getattr(key, '_icon_source', None) is not src:
            points = [(x,y) for y in range(src.height()) for x in range(src.width())
                      if not src.transparency_get(x,y)]
            if not points:
                return src
            xs,ys = zip(*points)
            l,t = min(xs),min(ys)
            w,h = max(xs)-l+1,max(ys)-t+1
            key._icon_source = src
            key._icon_data = l,t,w,h,min((760.0/len(points))**.5,46.0/w,40.0/h)
            key._icon_fit = None
        l,t,w,h,factor = key._icon_data
        s = factor*height/40.0
        dw,dh = max(1,round(w*s)),max(1,round(h*s))
        if key._icon_fit == (dw,dh):
            return key._desk_icon
        # Nearest-neighbour sampling at pixel centres, one column/row per Tk call.
        tmp = tk.PhotoImage(master=key,width=dw,height=h)
        out = tk.PhotoImage(master=key,width=dw,height=dh)
        for x in range(dw):
            u = l+(2*x+1)*w//(2*dw)
            key.tk.call(str(tmp),'copy',str(src),'-from',u,t,u+1,t+h,'-to',x,0)
        for y in range(dh):
            v = (2*y+1)*h//(2*dh)
            key.tk.call(str(out),'copy',str(tmp),'-from',0,v,dw,v+1,'-to',0,y)
        key._icon_fit = dw,dh
        return out

    def _game_cards(self, unit):
        # Keep the original game buttons (including the guarded commands and
        # keyboard bindings). Only their layout and drawing are replaced.
        from pilot_workspace import rounded, GBA
        if not hasattr(self, '_version_face'):
            from tkinter.font import families
            self._version_face = 'Noto Sans SC' if 'Noto Sans SC' in families(self.root) else 'Microsoft YaHei'
        scale = lambda n: round(n*unit)
        row = self.desk.gen.master
        fits = (self._width, self._height, row.winfo_rooty()-self._y)
        if getattr(self, '_game_size', None) == fits and all(
                b.winfo_manager() == 'place' for b in self.desk.games.values()):
            return
        self._game_size = fits
        for i,item in enumerate(GBA.games):
            b = self.desk.games[item.key]
            if not hasattr(b,'_desk_icon'):
                def draw(event=None, key=b):
                    w, h = key.winfo_width(), key.winfo_height()
                    if w<2 or h<2:
                        return
                    s=key._desk_scale
                    key.delete('all')
                    focused=key.tk.call('focus')==str(key)
                    hot=key.hover and not key.blocked
                    bg='#fff4d3' if key.on else '#f6f6f5' if hot else '#ffffff'
                    line='#ffb900' if key.on or focused else '#e5e5e2' if hot else bg
                    rounded(key,w,h,round(7*s),bg,line)
                    icon=key._desk_icon
                    top=round(74*s)-round(71*s)+(round(114*s)-round(74*s)-icon.height())//2
                    key.create_image((w-icon.width())//2,top,image=icon,anchor='nw')
                    key.create_text(w//2,round(55.5*s),text=key.title,
                        fill='#999fa8' if key.blocked else '#20252e',
                        font=(self._version_face,-max(10,min(16,round((round(139*s)-round(114*s))*.65))),
                              'bold' if key.on else 'normal'))
                b.draw=draw
                for event in ('<Configure>','<FocusIn>','<FocusOut>'):
                    b.bind(event,b.draw)
            b._desk_scale=unit
            b._desk_icon=self._card_sprite(b,self.desk.image('p'+str(item.icon)),scale(114)-scale(74))
            x=196+131*i
            b.place(x=scale(x),y=scale(71)-fits[2],width=scale(x+121)-scale(x),
                    height=scale(143)-scale(71),bordermode='ignore')
            b.draw()

    def _id_profile(self, owner):
        from gui_tidsid import L
        key=self.desk.gui.GAMES[owner.game.get()][0]
        return [self.desk.region,str(list(self.desk.games).index(key)),
                '1' if owner.gender.get()==L('女孩','Girl') else '0',
                owner.name.get(),owner.rival.get() if owner.has_rival() else '']

    def _name_settings(self, owner, data):
        if (self._busy() or owner.proc is not None or not isinstance(data,list)
                or len(data)!=5 or not all(isinstance(s,str) for s in data)):
            return False
        if data[:2]!=self._id_profile(owner)[:2] or data[2] not in ('0','1'):
            return False
        from gui_tidsid import L
        from automation.tid_sid import name_keys
        _,_,girl,name,rival=data
        if name!=name.strip() or rival!=rival.strip() or (rival and not owner.has_rival()):
            return False
        try:
            name_keys(name,owner.code())
            if rival:
                name_keys(rival,owner.code())
        except (ValueError,KeyError,OSError) as exc:
            owner.status.configure(text=str(exc))
            return False
        # Let the original controller compute its gender/version default.
        # A custom name survives game changes. The default follows them.
        owner.name.set('')
        owner.gender.set(L('女孩','Girl') if girl=='1' else L('男孩','Boy'))
        owner.name.set(name)
        if owner.has_rival():
            owner.rival.set(rival)
        return self._id_profile(owner)==data

    def _mount_ids(self, owner):
        import tkinter as tk
        page=owner.win
        # Retain the original scrolling RunLog, its tags, the business
        # controller, all saved-game guards, and all start/stop callbacks.
        view=owner.out.view
        leaf=view.master
        while leaf.master is not page:
            parent=leaf.master
            for child in parent.pack_slaves():
                if child is not leaf:
                    child.pack_forget()
            parent.configure(padx=0,pady=0,highlightthickness=0)
            leaf.pack_configure(fill='both',expand=True,padx=0,pady=0)
            leaf=parent
        for child in page.pack_slaves():
            child.pack_forget()
        self._id_log=leaf
        self._id_bg=tk.Canvas(page,bg='#f6f6f5',bd=0,highlightthickness=0,takefocus=False)
        self._id_bg.place(x=0,y=0,relwidth=1,relheight=1,bordermode='ignore')
        self._id_log.lift()
        self._id_marker=None

    def _describe_ids(self, owner, unit, head):
        from pilot_workspace import font
        from gui_tidsid import RS_CODES
        if not hasattr(self,'_id_bg'):
            self._mount_ids(owner)
        bg=self._id_bg
        scale=lambda n: round(n*unit)
        width,height=round(self._width/unit),round(self._height/unit)
        def rect(x,y,w,h):
            return [scale(x),scale(y),scale(x+w)-scale(x),scale(y+h)-scale(y)]
        dx=owner.win.winfo_rootx()-self._x
        dy=owner.win.winfo_rooty()-self._y
        busy=self._busy()
        profile=self._id_profile(owner)
        area,game,girl,hero,rival=profile
        rs=owner.code() in RS_CODES
        auto=bool(owner.random_sid.get())
        title=list(self.desk.games.values())[int(game)].title+' · '+('日版' if area=='jp' else '美版')
        warning=str(owner.rom_lbl.cget('text')).strip()
        status=warning or str(owner.status.cget('text'))
        fields=[dict(key=k,box=rect(221,y,148,40),enabled=not busy and not(k=='sid' and auto),
                     text=str(v.get()),max=5) for k,v,y in (('tid',owner.tid,246),('sid',owner.sid,303))]
        actions=[]
        def button(key,label,box,color,enabled=True,kind='button',on=False):
            actions.append(dict(key=key,label=label,box=box,enabled=enabled,on=on,color=color,kind=kind))
        button('randomSid','不限',rect(148,305,71,36),0xffffff,not rs and not busy,'check',auto)
        button('nameOptions','主角起名',rect(53,351,151,38),0xffcf42,not busy)
        button('run','开始刷取',rect(width-183,height-106,132,39),0x24262b,not busy and self._available(owner.b_start))
        button('stop','停止',rect(width-276,height-106,81,39),0xb93838 if busy else 0xffffff,self._available(owner.b_stop))
        export=self._box(self.desk.tid_export)
        if export:
            action=self._button('export',self.desk.tid_export,export)
            action.update(label='一键导出',enabled=action['enabled'] and not busy)
            actions.append(action)
        metrics=tuple(str(owner.vals[k].cget('text')) for k in ('phase','tries','seed','ids','elapsed','result'))
        percent=max(0,min(1,float(owner.bar['value'])/max(1,float(owner.bar['maximum']))))
        info=(self._width,self._height,dx,dy,profile,auto,busy,metrics,percent)
        if info!=self._id_marker:
            self._id_marker=info
            ink,muted,line,pale='#20252e','#657082','#e5e5e2','#f6f6f5'
            bg.delete('all')
            def label(x,y,w,h,text,size=14,tone=ink,bold=False,where='w'):
                pos=x+w if where=='e' else x+w/2 if where=='center' else x
                cap=max(1,int((w-2)/size))
                if len(text)>cap and sum(1 if ord(c)>255 else .56 for c in text)>cap:
                    text=text[:cap-1]+'…'
                bg.create_text(scale(pos)-dx,scale(y+h/2)-dy,anchor=where,text=text,
                               font=font(max(10,scale(size)),bold),fill=tone)
            def box(x,y,w,h,fill,stroke,r=10):
                a,b,c,d=scale(x)-dx,scale(y)-dy,scale(x+w)-dx-1,scale(y+h)-dy-1
                z=scale(r)
                bg.create_polygon(a,b+z,a,b,a+z,b,c-z,b,c,b,c,b+z,c,d-z,c,d,c-z,d,
                                  a+z,d,a,d,a,d-z,smooth=True,splinesteps=16,fill=fill,outline=stroke)
            box(29,173,364,height-228,'white',line)
            box(413,173,width-442,height-228,'white',line)
            label(52,190,123,35,'目标 ID',18,ink,True)
            label(53,246,100,40,'表 ID (TID)')
            label(53,303,100,40,'里 ID (SID)')
            label(212,351,157,38,('女' if girl=='1' else '男')+'   ·   '+hero,14,muted,False,'center')
            box(53,395,316,59,pale,pale,7)
            bg.create_image(scale(73)-dx,scale(416)-dy,image=self.desk.image('MapPinmuted'))
            label(91,402,266,21,'红宝石、蓝宝石只能指定表 ID。' if rs else '表 ID、里 ID 可填 0 到 65535。',13,muted)
            label(91,424,266,21,'里 ID 由游戏随机生成。' if auto else '勾选「不限」可随机生成里 ID。',13,muted)
            label(53,468,165,40,'表 ID 搜索上限')
            label(221,468,148,40,'3,000,000 帧' if rs else '90 分钟',14,muted,False,'e')
            if not auto:
                label(53,510,165,40,'里 ID 搜索上限')
                label(221,510,148,40,'600,000 帧' if area=='us' and int(game)>=3 else '4,000,000 帧',14,muted,False,'e')
            if owner.has_rival():
                label(53,552,165,40,'劲敌名字')
                label(221,552,148,40,rival or '游戏默认',14,muted,False,'e')
            label(435,190,118,35,'刷取进度',18,ink,True)
            label(width-308,190,257,35,title,14,muted,False,'e')
            box(435,237,width-486,132,pale,pale,7)
            col=(width-498)//2
            for i,caption in enumerate(('当前阶段','已尝试次数','乱数种子','表 / 里 ID','运行时间','最终结果')):
                x,y=450+(i%2)*col,247+(i//2)*36
                label(x,y,85,32,caption,13,muted)
                label(x+90,y,col-105,32,metrics[i],14,ink,True)
            if busy or percent:
                bg.create_rectangle(scale(447)-dx,scale(359)-dy,scale(width-63)-dx,scale(362)-dy,fill=line,outline='')
                bg.create_rectangle(scale(447)-dx,scale(359)-dy,scale(447+(width-510)*percent)-dx,
                                    scale(362)-dy,fill='#ffbc19',outline='')
            self._id_log.place_forget()
            label(435,height-155,88,38,'运行状态',13,muted)
            bg.create_line(scale(435)-dx,scale(height-112)-dy,scale(width-51)-dx,scale(height-112)-dy,fill=line)
            label(435,height-106,width-735,39,'独立新游戏',13,muted)
        return dict(version=self._version(),ack=self._ack,ids=True,longSeed=False,
                    idReceipt=getattr(self,'_draft_receipt',''),idProfile=profile,
                    task=3,starter=-1,commonHeader=bool(head),headerHeight=head[3] if head else 0,
                    labels=[],widths=[],sortIndex=-1,descending=False,locked=busy,busy=busy,
                    count=0,selected=-1,first=0,rows=[],disabledRows=[],unit=unit,
                    genBox=self._box(self.desk.gen),grid=None,headHeight=0,
                    statusBox=rect(525,height-155,width-576,38),status=status,
                    statusColor=0xb23329 if warning else 0x657082,inputs=fields,buttons=actions,empty='')

    def _describe(self):
        from pilot_workspace.target_table import LABELS
        owner, panel, view = self._sync()
        ids = panel is None
        self._x, self._y = self.root.winfo_rootx(), self.root.winfo_rooty()
        self._width, self._height = self.root.winfo_width(), self.root.winfo_height()
        unit = max(.75, min(1, self._width/1108, self._height/766))
        head = self._box(self._header)
        if head:
            for tab in self._tabs.values():
                if str(tab.cget('takefocus')) != '0':
                    tab.configure(takefocus=False)
        self._game_cards(unit)
        if ids:
            self.catch.anchor=None
            return self._describe_ids(owner,unit,head)
        grid = self._box(panel.table) if view else None
        selected = self._selected(view.tree) if view else -1
        count, rows, disabled = self._rows(view, selected) if view else (0, [], [])
        buttons, inputs = [], []
        for key, (var, widget, maximum) in self._entries(owner, ids).items():
            box = self._box(widget)
            if box is None:
                continue
            field = dict(key=key, box=box, text=str(var.get()), enabled=self._available(widget), max=maximum)
            inputs.append(field)
        for key, widget in self._buttons(owner, panel).items():
            if key in ('options', 'log', 'runlog'):
                continue
            box = self._box(widget)
            if box is not None:
                buttons.append(self._button(key,widget,box))
        self.catch.describe(owner,panel,buttons,unit)
        empty = ''
        if not count and panel is not None:
            hint = panel.idle_tip if panel.idle_tip.winfo_manager() else panel.context
            empty = str(hint.cget('text'))
        return dict(version=self._version(), ack=self._ack, ids=ids, longSeed=False,
                    idReceipt=getattr(self,'_draft_receipt',''),
                    task=self.desk.pages.index(owner), starter=self._starter(panel), commonHeader=bool(head),
                    headerHeight=head[3] if head else 0,
                    labels=list(LABELS) if view else [], widths=list(view.sizes) if view else [],
                    groups=int(getattr(view, "group_count", 1)) if view else 1,
                    sortIndex=view.sort_by if view else -1,
                    descending=bool(view and view.sort_by>=0 and view.reverse),
                    locked=self._picking_locked(owner), busy=self._busy(), count=count, selected=selected,
                    first=self._first, rows=rows, disabledRows=disabled,
                    unit=unit, genBox=self._box(self.desk.gen), grid=grid,
                    headHeight=view.head.winfo_height() if view else 0,
                    statusBox=self._status_box(owner), status=str(owner.status.cget('text')),
                    inputs=inputs, buttons=buttons, empty=empty)

    def report(self):
        if self._reporting or self._acting or not self.surface.shown:
            return
        self._reporting = True
        try:
            state = self._describe()
            if state != self._last:
                if send(12, _wb3json.dumps(state, ensure_ascii=False, separators=(',',':'))):
                    self._last = state
        finally:
            self._reporting = False

    def _edit(self, owner, ids, value):
        if not isinstance(value, list) or len(value)!=2 or not all(isinstance(k,str) for k in value):
            return
        key, text = value
        if key == 'starter':
            if (self.desk.pages[1] is not owner or text not in ('0', '1', '2') or
                    self._busy() or owner.rows):
                return
            panel = self.desk.panels[owner]
            card = panel.card_buttons[int(text)]
            if not card.winfo_ismapped() or not self._available(card) or card.on:
                return
            pending = not panel.ready()
            card.invoke()
            # The unloaded page hands over its three fields and first action
            # in a single batch. Only this empty page may retain the version.
            # A live selection, data change or manual target change never does.
            if pending and card.on and not owner.rows and not panel.ready():
                self._context = self._context_key(owner, 1)
            return
        if key == 'shiny':
            # Restoring an already-current setting must not clear the filter
            # or refresh predictions a second time. Preserve the egg callback.
            if ids or text not in ('0', '1') or self._busy():
                return
            checkbox = self._buttons(owner, self.desk.panels[owner])['shiny']
            if (checkbox.winfo_ismapped() and self._available(checkbox) and
                    bool(owner.shiny.get()) != (text == '1')):
                checkbox.invoke()
            return
        field = self._entries(owner, ids).get(key)
        if not field:
            return
        var, widget, limit = field
        if ids and self._busy():
            return
        if not self._available(widget) or (not ids and not widget.winfo_ismapped()) or len(text)>limit:
            return
        if text and (not text.isascii() or not text.isdecimal()):
            return
        if text and key in ('tid','sid') and int(text)>65535:
            return
        if var.get() != text:
            var.set(text)

    @staticmethod
    def _sort(view, column):
        # Use the original typed ordering and re-sort direction, including
        # special egg stages, hidden columns and all correlated IV groups.
        if type(column) is not int or not 0 <= column < len(view.sizes):
            return
        from types import SimpleNamespace
        offset = view.offset
        try:
            view.offset = sum(view.sizes[1:column]) if column else 0
            x = view.sizes[0] + 1 if column else 1
            if view.column(x) == column:
                view.sort(SimpleNamespace(x=x))
        finally:
            view.offset = offset

    def _target(self, owner, view, ordinal, activate):
        if type(ordinal) is not int:
            return
        tree = view.tree
        if ordinal == -1 and not activate:
            tree.selection_remove(*tree.selection())
            tree.focus('')
            return
        if ordinal < 0:
            return
        total, ids = self._slice(tree, ordinal, 1)
        if not ids or ordinal >= total:
            return
        iid = ids[0]
        if not tree.exists(iid) or 'unavailable' in tree.item(iid,'tags'):
            return
        if not view.egg and owner.row_unavailable(owner.rows[int(iid)]):
            return
        if activate:
            # Never change the target at activation. Its original confirmation
            # and post-confirmation snapshot checks remain authoritative.
            if tree.selection() == (iid,) and self._available(owner.b_run):
                owner.b_run.invoke()
        elif tree.selection() != (iid,):
            tree.selection_set(iid)
            tree.focus(iid)
            tree.see(iid)

    def _apply_draft_ids(self, owner, data):
        # Only the first explicit connection can transfer this draft. Keep
        # any active session and the game's own Start handler out of it.
        if (hasattr(self, '_draft_receipt') or self._busy() or
                not isinstance(data, list) or len(data) != 8 or
                not all(isinstance(x, str) for x in data)):
            return
        region, game, tid, sid, random, girl, name, rival = data
        if (region != self.desk.region or game not in ('0','1','2','3','4') or
                random not in ('0','1') or girl not in ('0','1') or
                any(value and (not value.isascii() or not value.isdecimal() or
                               len(value)>5 or int(value)>65535) for value in (tid,sid))):
            return
        panel = self.desk.pages[3]
        slug = list(self.desk.games)[int(game)]
        expected = self.desk.codes[slug]
        if (panel is owner or owner.game.get()!=expected or panel.game.get()!=expected or
                panel.proc is not None or self.app.any_running()):
            return
        initialize = getattr(panel, '_open_panel', None)
        if initialize:
            initialize()
        from gui_tidsid import RS_CODES
        if panel.game.get()!=expected or (panel.code() in RS_CODES)!=(int(game)<2):
            return
        if not self._name_settings(panel,[region,game,girl,name,rival]):
            return
        panel.tid.set(tid)
        panel.sid.set(sid)
        if panel.code() in RS_CODES:
            panel._sid_user = random == '1'
        else:
            panel.random_sid.set(random == '1')
        panel.toggle_sid()
        profile=self._id_profile(panel)
        self._draft_receipt = ':'.join((profile[0],profile[1],panel.tid.get(),panel.sid.get(),
              '1' if panel.random_sid.get() else '0',profile[2],profile[3],profile[4]))

    def _execute(self, msg):
        owner, panel, view = self._sync()
        op, value = msg.get('op'), msg.get('value')
        version = msg.get('version')
        if not isinstance(version, str):
            return
        # The page/session must still match even for a delayed text edit.
        # A results refresh alone must not eat the user's next keystroke.
        if version != self._version() and not (
                version.rpartition('.')[0] == self._version().rpartition('.')[0] and
                (op in ('edit', 'focus', 'inputFocus') or (op=='action' and isinstance(value,str)
                 and (value=='stop' or value in self._tabs)))):
            return
        if self.spots.pending is not None:return
        if self.catch.job is not None:
            if op=='action' and value=='stop' and owner is self.desk.pages[0]:
                self.catch.job.stop.set()
            return
        if op == 'draftIds':
            self._apply_draft_ids(owner, value)
        elif op == 'nameSettings' and panel is None:
            if self._name_settings(owner,value):
                owner.status.configure(text='已保存起名设置')
        elif op == 'edit':
            self._edit(owner, panel is None, value)
        elif op in ('focus','inputFocus'):
            # Keep the native editor focused. There is no second Tk input.
            return
        elif op == 'rows' and view:
            if (isinstance(value, list) and len(value)==2 and
                    all(type(n) is int for n in value) and 0<=value[0]<2147483000 and value[1]>0):
                self._first, self._limit = value[0], min(value[1],128)
                self._initial = False
                self._cached = None
        elif op in ('select','activate','sort') and view and not self._picking_locked(owner):
            if op == 'sort':
                self._sort(view, value)
            else:
                self._target(owner, view, value, op=='activate')
        elif op in ('enterRange','empty','action'):
            if op == 'enterRange':
                if not panel or self._busy():
                    return
                try:
                    self.desk.gui.parse_frames(owner.max_wait.get())
                except ValueError as exc:
                    owner.status.configure(text=str(exc))
                    return
                value = 'find'
            elif op == 'empty':
                if not view or self._busy() or not panel.idle_tip.winfo_manager() or self._slice(view.tree, 0, 1)[0]:
                    return
                value = 'capture'
            if not isinstance(value, str):
                return
            if value in ('ballKind','oneClickCatch'):
                self.catch.action(owner,panel,value)
                return
            if value == 'keys':
                self.desk.keys()
                return
            if value == 'options':
                # Match the original settings menu, including egg-specific
                # limits, the guarded restore action, and manual control.
                getattr(owner, 'options', self.app.options)()
                return
            if value in ('guide', 'catalog'):
                if panel and (value == 'guide' or panel.is_static):
                    button = panel.help if value == 'guide' else panel.all_button
                    if button.winfo_ismapped() and self._available(button):
                        button.invoke()
                return
            if value == 'target':
                # Wild uses the current map's species, static uses the full
                # story list. Egg and ID have no target selector.
                if not panel or panel.egg or self._busy():
                    return
                selector = owner.guide_box if panel.is_static else owner.sp_box
                if (selector.winfo_ismapped() and self._available(selector) and
                        not selector.instate(('pressed',))):
                    selector.focus_set()
                    selector.tk.call('ttk::combobox::Post', str(selector))
                return
            if value in self._tabs:
                # These are the original guarded callbacks, including the
                # current page's own import/export restrictions and settings.
                item = self._tabs[value]
                if item.winfo_ismapped() and self._available(item):
                    item.invoke()
                return
            if panel is None:
                if value=='randomSid':
                    if not self._busy() and self._available(owner.sid_check):
                        owner.sid_check.invoke()
                    return
                # The compact page deliberately unmaps the legacy footer.
                # Use its real button and all original validation/stop paths.
                if value in ('run','stop'):
                    command=owner.b_start if value=='run' else owner.b_stop
                    if self._available(command) and (value=='stop' or not self._busy()):
                        command.invoke()
                    return
            widget = self._buttons(owner,panel).get(value)
            if widget is None or not widget.winfo_ismapped() or not self._available(widget):
                return
            if value == 'run' and view:
                if not self._picking_locked(owner):
                    self._target(owner, view, self._selected(view.tree), True)
            else:
                widget.invoke()

    def command(self, text):
        if not self.surface.shown or self._acting or not isinstance(text, str) or len(text)>32760:
            return
        try:
            msg = _wb3json.loads(text)
        except (ValueError, RecursionError):
            return
        if not isinstance(msg, dict) or type(msg.get('seq')) is not int:
            return
        seq = msg['seq']
        if not self._ack < seq <= 2147483647:
            return
        self._ack = seq
        self._acting = True
        try:
            self._execute(msg)
        finally:
            self._acting = False

class Surface:
    def __init__(self, app, desk, gen):
        self.app, self.desk, self.gen = app, desk, gen
        self.root, self.flow = app.root, desk.flow
        self.shown = False
        self.hwnd = None
        self.prev = None
        self.state = None
        self.size = None
        self.first_paint = True
        self.hwnd = get_parent(self.root.winfo_id())
        if not self.hwnd:
            raise RuntimeError('未创建第三世代工作区。')
        self.root.protocol('WM_DELETE_WINDOW', self.app.on_close)
        send(7, 'controller ready offscreen')
        self.root.after_idle(self.map_when_ready)
    def map_when_ready(self):
        allowed = callback(14, None)
        if not allowed or not is_window(parent):
            self.root.destroy()
            return
        if allowed == 2:
            self.root.after(16, self.map_when_ready)
            return
        try:
            # Moving a withdrawn Tk window into the WinForms hierarchy may
            # activate its wrapper. Keep it withdrawn through the idle warmup.
            global redirect
            if not activated:
                buffer.value = self.gen
                answer = callback(10, buffer)
                if not answer:
                    self.root.destroy()
                    return
                if answer == 2:
                    self.root.after(20, self.map_when_ready)
                    return
                actual = buffer.value.partition(':')[0]
                if actual != self.gen:
                    redirect = 5102 if actual == 'us' else 5100
                    self.root.destroy()
                    return
            self.map_surface()
        except Exception:
            send(9, traceback.format_exc())
            self.root.destroy()
    def map_surface(self):
        self.attach()
        self.root.deiconify()
        self.root.update_idletasks()
        self.attach()
        self.resize()
        send(7, 'attached')
        self.flow.gen34.switch = self.switch
        self.shared = SharedThird(self)
        self.primed = False
        self.root.after_idle(self.await_request)
    def await_request(self):
        # Stay in the Tk event loop after SetParent. Blocking this STA could
        # deadlock the host on WM_SIZE or WM_CLOSE while the controls are idle.
        global activated, redirect
        try:
            if not is_window(parent):
                self.root.destroy()
                return
            if not activated:
                buffer.value = self.gen
                answer = callback(10, buffer)
                if not answer:
                    self.root.destroy()
                    return
                if answer == 2:
                    if not self.primed:
                        self.root.update_idletasks()
                        self.shared._describe()
                        self.root.update_idletasks()
                        self.primed = True
                        send(7, 'controls primed')
                    self.root.after(20, self.await_request)
                    return
                actual, page, game = buffer.value.split(':')
                if actual != self.gen:
                    redirect = 5102 if actual == 'us' else 5100
                    self.root.destroy()
                    return
                if game in ('0','1','2','3','4'):
                    self.desk.game(list(self.desk.games)[int(game)])
                if page in ('0','1','2','3'):
                    self.desk.navigate(int(page))
                self.root.update_idletasks()
                activated = True
            self.connect()
        except Exception:
            send(9, traceback.format_exc())
            try: self.root.destroy()
            except tk.TclError: pass
    def connect(self):
        # A prebuilt desktop can still be replaced by the other language.
        global _finish_imports
        if _finish_imports is not None:
            _finish_imports()
            _finish_imports = None
        if callback(13, buffer):
            # A single activation packet for an unplayed task. The host checks
            # the model's reply field by field before dispatching anything.
            slot, upper, only = buffer.value.split(':')
            owner, panel, _ = self.shared._sync()
            if panel and not self.app.any_running():
                if slot in ('0', '1', '2'):
                    self.shared._edit(owner, False, ['starter', slot])
                self.shared._edit(owner, False, ['range', upper])
                self.shared._edit(owner, False, ['shiny', only])
        self.report()
        _pilot_local_keys(self)
        send(1, self.prev)
        self.root.after(1, self.tick)
    def attach(self):
        h = self.hwnd
        if get_parent(h) != parent:
            set_style(h, -16, (get_style(h,-16) & ~0x80cf0000) | 0x46000000)
            set_style(h, -20, get_style(h,-20) & ~0x40000)
            set_parent(h, parent)
        if get_parent(h) != parent:
            raise RuntimeError('第三世代不能连接到工作区。')
    def _embedded(self):
        return bool(is_window(parent) and is_window(self.hwnd)
                    and get_parent(self.hwnd) == parent
                    and get_style(self.hwnd, -16) & 0x40000000)

    def resize(self):
        rc = W.RECT()
        if client(parent, C.byref(rc)):
            if rc.right < 300 or rc.bottom < 200:
                return
            width, height = rc.right, rc.bottom
            if self.size != (width, height):
                self.size = width, height
                hidden = not self.shown and self.root.state() == 'withdrawn'
                # A withdrawn Tk window defers geometry events until it is
                # mapped. Finish that reflow while its WinForms parent is hidden.
                if hidden:
                    self.root.deiconify()
                self.root.geometry(f'{width}x{height}+0+0')
                self.root.update_idletasks()
                if hidden:
                    self.root.withdraw()
    def painted(self):
        if not self.shown or not is_window(self.hwnd):
            return
        if self.first_paint:
            self.first_paint = False
            self.root.update_idletasks()
            if self.desk.gen.winfo_ismapped() and self.desk.gen.winfo_width() > 50:
                self.shared.report()
                send(11)
                return
        # A WinForms parent can hide Tk without delivering Expose events
        # to nested Tk canvases. Repaint mapped children in Tcl, in order.
        self.root.tk.eval("""
            apply {{} {
                set stack [list .]
                while {[llength $stack]} {
                    set w [lindex $stack end]
                    set stack [lrange $stack 0 end-1]
                    if {![winfo ismapped $w]} {continue}
                    event generate $w <Expose> -width [winfo width $w] -height [winfo height $w]
                    lappend stack {*}[winfo children $w]
                }
            }}
        """)
        self.root.update_idletasks()
        self.shared.report()
        send(11)
    def report(self):
        page = self.app.current_page()
        index = list(self.desk.games).index(self.desk.gui.GAMES[page.game.get()][0])
        nav = f'{self.desk.region}:{self.desk.pages.index(page)}:{index}'
        if nav != self.prev:
            self.prev = nav
            send(2, nav)
        state = 'b' if self.flow.handling or self.app.any_running() or getattr(self.app, 'saving_game', False) else ''
        if self.flow.eggs.active(): state += 'g'
        if state != self.state:
            self.state = state
            send(3, state)
        self.shared.report()
    def switch(self, path=None, generation=4):
        if generation not in (4,5,6): return
        self.report()
        if 'b' in self.state:
            return self.flow.warn('请先停止任务或等待保存完成。')
        # Keep the GBA workbench, its own game, and all filters in memory.
        send(generation, '' if path is None else str(path.absolute()))
    def tick(self):
        try:
            while callback(0, buffer):
                op = buffer.value
                if op == 'show':
                    self.shown = True
                    self.attach()
                    self.resize()
                    # Let Tcl deliver map and unmap notifications in its own
                    # event loop. Native ShowWindow here would reenter Python
                    # before _tkinter restores its thread state.
                    if self.root.state() == 'withdrawn':
                        self.root.deiconify()
                    self.root.focus_set()
                    self.root.after_idle(self.painted)
                elif op == 'hide':
                    self.shown = False
                    if self.desk.menu is not None:
                        try: self.desk.menu.unpost()
                        except Exception: pass
                    # The parent panel owns visibility for an attached WS_CHILD.
                    # Withdrawing it as a separate Tk toplevel at this point
                    # destroys the mapping of its children on a later return.
                    if not self._embedded():
                        self.root.withdraw()
                elif op == 'size':
                    self.resize()
                elif op == 'focus' and self.shown:
                    self.root.focus_set()
                elif op.startswith('work '):
                    self.shared.command(op[5:])
                elif op.startswith('save '):
                    self.flow.receive([op[5:]])
                elif op == 'close':
                    self.app.on_close()
                    # Tk can keep the Win32 wrapper until this callback returns.
                    # Only a live Tcl window can have cancelled a close prompt.
                    try:
                        if not self.root.winfo_exists():
                            return
                    except Exception:
                        return
                    if is_window(self.hwnd):
                        send(8)
                    else:
                        return
            if not is_window(parent):
                self.root.destroy()
                return
            if self.shown:
                self.report()
        except Exception:
            send(7, traceback.format_exc())
        if is_window(self.hwnd): self.root.after(14 if self.shown else 20, self.tick)

# Standalone run.main changes the working directory to its local ROM folder.
# Desktop paths are absolute. Keep the other generations' working directory
# stable even while the third-generation controls are being prepared.
class RunEnvironment:
    def __getattr__(self, name):
        return getattr(os, name)
    @staticmethod
    def chdir(directory):
        if not pathlib.Path(directory).is_dir():
            raise FileNotFoundError(str(directory))

activated = False
def run_region(region):
    import tkinter as tk
    import run
    run.os = RunEnvironment()
    send(7, 'loading '+region)
    factory = tk.Tk
    class WorkbenchTk(factory):
        def destroy(self):
            # Each language has its own Tk interpreter. Cancel its queued
            # timers before Tk drops the Python commands that they invoke.
            try:
                for timer in self.tk.splitlist(self.tk.call('after', 'info')):
                    self.tk.call('after', 'cancel', timer)
            except tk.TclError:
                pass
            super().destroy()
    startup = None
    def create(*args, **kw):
        nonlocal startup
        # No Tk instance or game exists at this point. Re-check a language
        # preference that may have arrived while the engine was importing.
        # Callback 10 only reads the preference; activation is still checked
        # by await_request and the settings are delivered by connect.
        if not activated:
            buffer.value = region
            answer = callback(10, buffer)
            if not answer:
                raise SystemExit(0)
            if answer == 1:
                preferred = buffer.value.partition(':')[0]
                if preferred in ('jp', 'us') and preferred != region:
                    raise SystemExit(5102 if preferred == 'us' else 5100)
        # run.main has selected the proper region and initialized its paths.
        import quick_flow
        # This desktop gets its page and save exclusively via the host
        # callback. Consuming the process-wide handoff here can race a
        # WinForms page being constructed while the Tk STA starts.
        from pilot_workspace import gen34
        isolated = RunEnvironment()
        isolated.environ = dict(os.environ)
        for name in ('SHINYPILOT_GEN34_VIEW', 'SHINYPILOT_GEN34_SAVE', 'SHINYPILOT_GEN34_DROP'):
            isolated.environ.pop(name, None)
        gen34.os = isolated
        _pilot_fast_gba()
        _pilot_lazy_pages()
        startup = quick_flow.QuickFlow.__init__
        quick_flow.QuickFlow.__init__ = init
        send(7, "imports ready")
        root = WorkbenchTk(*args, **kw)
        root.withdraw()
        send(7, "root ready")
        return root
    def init(obj, *args, **kw):
        send(7, "controls ready")
        startup(obj, *args, **kw)
        desk = obj.app.desk
        prepare_tk(obj.root)
        obj.surface = Surface(obj.app, desk, region)
    tk.Tk = create
    sys.argv = [str(base/'run.py'), region]
    try:
        _pilot_accelerate_jp(base,region)
        return run.main()
    except SystemExit as ex:
        return ex.code
    finally:
        tk.Tk = factory
        if startup is not None:
            sys.modules['quick_flow'].QuickFlow.__init__ = startup

try:
    oldpath = sys.path[:]
    region = initial
    while True:
        redirect = None
        result = run_region(region)
        if redirect is not None:
            result = redirect
        if result not in (5100, 5102): break
        region = 'us' if result == 5102 else 'jp'
        sys.path[:] = oldpath
        for k,m in list(sys.modules.items()):
            s = getattr(m, '__file__', '') or ''
            if str(s).startswith(str(base) + os.sep) and not str(s).startswith(str(runtime)):
                sys.modules.pop(k, None)
        for var in ('GBA_AGENT_PATH_ALIAS','GBA_AGENT_IPC_BASE'):
            os.environ.pop(var, None)
        gc.collect()
except BaseException:
    text = traceback.format_exc()
    print(text)
    send(9, text)
