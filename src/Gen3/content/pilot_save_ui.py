"""One save dialog for the desktop toolbar and the mGBA game menu."""
import hashlib
import json
import os
import queue
import threading
import tkinter as tk
import uuid
from pathlib import Path
from tkinter import filedialog, ttk
from types import SimpleNamespace

import save_export
from app_paths import ROOT, canonical_path
from automation.manual_session import SESSION, process_path, file_hash
from emulator.launcher import _main_window, close_for_relaunch, running_vba_pids, u
from emulator.controller import Controller, IPC


PREFERENCE = Path(ROOT).parent / 'quick-save-folder.txt'


def _owned_games():
    player = canonical_path(str(Path(ROOT) / 'emulator/vba-rr/pilot-mgba.exe'))
    windows = {}
    for pid in running_vba_pids():
        path = process_path(pid)
        if path and canonical_path(path) == player:
            windows[pid] = _main_window(pid)
    return player, windows


def _show_game(hwnd):
    if u.IsIconic(hwnd):
        u.ShowWindowAsync(hwnd, 9)  # SW_RESTORE
    u.SetForegroundWindow(hwnd)


def _choose_game_action(flow, title, minimized):
    gui = flow.gui
    dialog = tk.Toplevel(flow.root, bg=gui.PANEL)
    dialog.withdraw()
    dialog.transient(flow.root)
    dialog.title('更换存档')
    dialog.resizable(False, False)
    result = ['cancel']

    def finish(choice):
        result[0] = choice
        dialog.destroy()

    status = '已最小化，仍在后台运行' if minimized else '还在运行'
    tk.Label(dialog, text=f'{title} {status}', font=(gui.FONT, 13, 'bold'),
             bg=gui.PANEL, fg=gui.NAVY_DK).pack(anchor='w', padx=20, pady=(18, 6))
    tk.Label(dialog, text='换档会关闭当前游戏。还没在游戏里保存的进度会丢失。',
             font=(gui.FONT, 10), bg=gui.PANEL, fg=gui.NAVY_DK).pack(anchor='w', padx=20)
    row = tk.Frame(dialog, bg=gui.PANEL)
    row.pack(fill='x', padx=20, pady=18)
    for label, action in [('回到游戏', 'restore'), ('已保存，关闭并导入', 'close'), ('取消', 'cancel')]:
        button = gui.flat_button(row, label, lambda a=action: finish(a),
                                 'primary' if action == 'restore' else 'normal')
        button.pack(side='left', padx=(0, 7))
        if action == 'restore':
            button.focus_set()
    dialog.bind('<Escape>', lambda _: finish('cancel'))
    dialog.update_idletasks()
    x = flow.root.winfo_rootx() + (flow.root.winfo_width() - dialog.winfo_reqwidth()) // 2
    y = flow.root.winfo_rooty() + (flow.root.winfo_height() - dialog.winfo_reqheight()) // 2
    dialog.geometry(f'+{max(0,x)}+{max(0,y)}')
    dialog.deiconify()
    dialog.grab_set()
    flow.root.wait_window(dialog)
    return result[0]


def _confirm_game_change(flow):
    player, windows = _owned_games()
    if not windows:
        return True  # stale metadata alone is not a running game
    if len(windows) != 1 or not all(windows.values()):
        for hwnd in windows.values():
            if hwnd:
                _show_game(hwnd)
        flow.warn('请先保存并关闭仍在运行的 mGBA 游戏，再导入存档。')
        return False
    pid, hwnd = next(iter(windows.items()))
    title = 'mGBA 游戏'
    try:
        previous = json.loads(Path(SESSION).read_text(encoding='utf8'))
        if previous.get('pid') == pid:
            title = next((name for name, item in flow.gui.GAMES.items()
                          if item[1] == previous.get('code')), title)
    except (ValueError, OSError, AttributeError):
        pass
    choice = _choose_game_action(flow, title, bool(u.IsIconic(hwnd)))
    if choice == 'cancel' or flow.app.any_running():
        return False
    _, current = _owned_games()
    if current != windows:
        flow.warn('游戏窗口已变化，请重新选择存档。')
        return False
    if choice == 'restore':
        _show_game(hwnd)
        return False
    if choice != 'close':
        return False
    close_for_relaunch(pid, player)
    return True


def _game_window(flow, page):
    from quick_flow import open_session
    if page is flow.eggs:
        if not page.active():
            return None
        return _main_window(page.session.v.proc.pid)
    if page is flow.ids:
        pid = getattr(page.save_panel, 'player_pid', None)
        return _owned_games()[1].get(pid) if pid else None
    code, _ = open_session()
    if not code:
        return None
    if flow.gui.GAMES[page.game.get()][1] != code:
        raise ValueError('请先切回当前游戏对应的版本，再导出存档。')
    return _main_window(json.loads(Path(SESSION).read_text(encoding='utf8'))['pid'])


def _flush(flow, page):
    from pilot_save_game import flush_window
    hwnd = _game_window(flow, page)
    if hwnd:
        flush_window(hwnd)


def _directory():
    try:
        value = PREFERENCE.read_text(encoding='utf8').strip()
        if value and Path(value).is_absolute():
            return Path(value)
    except (OSError, UnicodeError):
        pass
    return save_export.EXPORTS


def _choose_directory(flow):
    folder = filedialog.askdirectory(parent=flow.root, title='选择一键导出目录',
                                     initialdir=str(_directory() if _directory().is_dir() else save_export.EXPORTS.parent))
    if folder:
        try:
            PREFERENCE.write_text(folder, encoding='utf8')
            flow.export_folder = Path(folder)
        except OSError as exc:
            flow.warn(str(exc))


def _prepare(flow, page):
    """Resolve Tk selections before handing the live game to the worker."""
    from pilot_session import AttachedPlayer
    from pilot_save_game import save_current
    folder = _directory()
    trainer = page is flow.ids
    target = None if trainer else save_export.target_for(flow, page)
    keep_bridge = False
    if page is flow.eggs:
        s = page.session
        if not s or not s.alive():
            raise ValueError('请先在孵蛋页打开游戏。游戏已关闭时，可右键「一键保存并导出」选择「上次保存的进度另存为」。')
        code, player, controller = s.code, s.v, s.c
        keep_bridge = not getattr(s, 'finished', False)
        battery = s.folder / 'vba-rr' / 'battery' / s.rom.with_suffix('.sav').name
    else:
        if trainer:
            panel = page.save_panel
            if not panel.path or not panel.verified:
                raise ValueError('请先完成表里 ID 刷取和存档验证。')
            code = page.code()
            rom = Path(ROOT)/'work'/'tid'/f'newgame_{code}.gba'
            raw = panel.path.read_bytes()
            if hashlib.sha256(raw).digest() != panel.verified:
                raise ValueError('表里 ID 存档已更改，请重新验证。')
            if not _game_window(flow, page):
                # The ID run already saved and reboot-verified this file.
                name = save_export.filename(code, save_export.describe(raw,code,trainer=True))
                return lambda: save_export.save_new(raw, name, folder)
            pid = panel.player_pid
        else:
            rom = flow.rom(page)
            if not rom or not _game_window(flow, page):
                raise ValueError('请先打开游戏并进入地图。游戏已关闭时，可右键「一键保存并导出」选择「上次保存的进度另存为」。')
            code = flow.gui.GAMES[page.game.get()][1]
            meta = json.loads(Path(SESSION).read_text(encoding='utf8'))
            if (canonical_path(meta['rom']) != canonical_path(str(rom)) or meta['code'] != code or
                    meta.get('save_hash') != file_hash(str(rom.with_suffix('.sav')))):
                raise ValueError('当前窗口与所选游戏不一致，请先切回对应游戏。')
            pid = int(meta['pid'])
        exe, windows = _owned_games()
        if not windows.get(pid):
            raise ValueError('游戏窗口已变化，请重新点击保存。')
        player = AttachedPlayer(exe, str(rom), ROOT)
        player.proc = SimpleNamespace(pid=pid)
        player.main = windows[pid]
        controller = Controller(timeout=10, ipc=IPC)
        battery = Path(ROOT)/'emulator/vba-rr/battery'/rom.with_suffix('.sav').name

    received = bool(page is flow.eggs and target)
    def work():
        folder.mkdir(exist_ok=True)
        data = save_current(player, controller, code, battery, keep_bridge=keep_bridge,
                            received=received)
        label = save_export.describe(data, code, target=target, trainer=trainer)
        return save_export.save_new(data, save_export.filename(code, label), folder)
    return work


def _notice(flow, path):
    flow.export_folder = path.parent
    gui = flow.gui
    win = tk.Toplevel(flow.root, bg=gui.PANEL, padx=14, pady=10)
    win.withdraw()
    win.transient(flow.root)
    win.title('已保存并导出')
    tk.Label(win, text='已保存并导出  ' + path.name, font=(gui.FONT, 11, 'bold'),
             fg=gui.NAVY_DK, bg=gui.PANEL).pack(anchor='w')
    tk.Label(win, text=str(path.parent), wraplength=600, justify='left',
             fg=gui.MUTED, bg=gui.PANEL).pack(anchor='w', pady=5)
    gui.flat_button(win, '打开文件夹', flow.open_folder, 'link').pack(anchor='e')
    win.geometry('+%d+%d' % (flow.root.winfo_rootx()+24, flow.root.winfo_rooty()+70))
    win.deiconify()
    win.after(5500, win.destroy)


def _save_and_export(flow, page):
    app = flow.app
    if getattr(app, 'saving_game', False):
        return
    if app.any_running():
        return flow.warn('请等当前任务结束再保存。')
    try:
        work = _prepare(flow, page)
    except (ValueError, OSError, KeyError, TypeError) as exc:
        return flow.warn(str(exc))
    app.saving_game = True
    app.export_button.config(state='disabled')
    wait = tk.Toplevel(flow.root, bg=flow.gui.PANEL, padx=22, pady=16)
    wait.transient(flow.root)
    wait.title('一键保存并导出')
    wait.protocol('WM_DELETE_WINDOW', lambda: None)
    tk.Label(wait, text='正在保存并核对存档，请勿操作游戏。', bg=flow.gui.PANEL,
             fg=flow.gui.NAVY_DK, font=(flow.gui.FONT, 11)).pack()
    progress = ttk.Progressbar(wait, mode='indeterminate')
    progress.pack(fill='x',pady=(12,0))
    progress.start()
    wait.update_idletasks()
    wait.geometry('+%d+%d' % (flow.root.winfo_rootx() + (flow.root.winfo_width()-wait.winfo_width())//2,
                             flow.root.winfo_rooty() + (flow.root.winfo_height()-wait.winfo_height())//2))
    wait.grab_set()
    reply = queue.Queue()

    def run():
        try:
            reply.put(work())
        except Exception as exc:
            reply.put(exc)

    def finish():
        try:
            result = reply.get_nowait()
        except queue.Empty:
            return flow.root.after(60, finish)
        progress.stop()
        wait.destroy()
        app.saving_game = False
        app.export_button.config(state='normal')
        if isinstance(result, Exception):
            return flow.warn(str(result))
        flow.gui.append_log(page.out, '已保存并导出  ' + str(result) + '\n', 'ok')
        _notice(flow, result)

    threading.Thread(target=run,daemon=True).start()
    flow.root.after(60, finish)


def install_save_ui(flow):
    app = flow.app
    flow.confirm_game_change = lambda: _confirm_game_change(flow)
    flow.ask_export_path = True
    flow.save_and_export = lambda page: _save_and_export(flow, page)
    flow.export_folder = _directory()
    flow.flush_save = lambda page: _flush(flow, page)
    def settings():
        flow.export_menu.entryconfigure(0, label='上次保存的进度另存为…')
        folders = tk.Menu(flow.root, tearoff=False)
        folders.add_command(label='更改一键导出目录…', command=lambda: _choose_directory(flow))
        folders.add_command(label='打开导出目录', command=flow.open_folder)
        arrow = flow.gui.flat_button(app.export_button.master, '▾', lambda: folders.tk_popup(
            arrow.winfo_rootx(), arrow.winfo_rooty()+arrow.winfo_height()), 'primary')
        app.export_button.pack_configure(padx=(12,1))
        arrow.config(padx=5,pady=5,font=(flow.gui.FONT,10,'bold'))
        arrow.pack(side='left',after=app.export_button,padx=(0,6))
    flow.root.after_idle(settings)
    # A player can request a dialog, but never supplies any file path.
    # Validate its window before using the same export handler as the toolbar.
    request = Path(os.environ['GBA_AGENT_IPC_BASE']) / ('export-' + uuid.uuid4().hex)
    os.environ['PILOT_SAVE_OWNER'] = str(os.getpid())
    os.environ['PILOT_SAVE_REQUEST'] = str(request)

    def poll():
        try:
            if request.is_file():
                sender = int.from_bytes(request.read_bytes(), 'little')
                request.unlink()
                if getattr(app, 'saving_game', False):
                    return
                if flow.root.state() == 'iconic':
                    flow.root.deiconify()
                flow.root.lift()
                if app.any_running():
                    return flow.warn('请等当前任务结束再导出。')
                page = app.current_page()
                if sender != _game_window(flow, page):
                    return flow.warn('请切回该游戏对应的任务页面，点击「一键保存并导出」。')
                flow.export(page)
        except (ValueError, OSError) as exc:
            flow.warn(str(exc))
        finally:
            flow.root.after(250, poll)

    flow.root.after(250, poll)
