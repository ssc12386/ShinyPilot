"""Launch the mGBA player and its built-in Lua bridge."""
import ctypes
import ctypes.wintypes as W
import os
import subprocess
import time

u = ctypes.windll.user32
WM_COMMAND = 0x111
MENU_FRAMESKIP_0 = 40350      # 设置/速度/跳帧/0 … 9 = 40350 … 40359


def running_vba_pids():
    """Find VBA candidates without depending on newer PowerShell cmdlets.

    The caller must still compare full paths. close_for_relaunch also rechecks
    the image on the open handle before sending a normal window close.
    """
    from worker_control import win, close

    class ProcessEntry(ctypes.Structure):
        _fields_ = [
            ("size", W.DWORD), ("usage", W.DWORD), ("pid", W.DWORD),
            ("heap", ctypes.c_size_t), ("module", W.DWORD), ("threads", W.DWORD),
            ("parent", W.DWORD), ("priority", W.LONG), ("flags", W.DWORD),
            ("name", W.WCHAR * 260),
        ]

    from app_paths import short_path
    player = os.path.join(os.path.dirname(__file__), 'vba-rr', 'pilot-mgba.exe')
    names = {'pilot-mgba.exe', os.path.basename(short_path(player)).lower()}
    snapshot = win('CreateToolhelp32Snapshot', W.HANDLE, W.DWORD, W.DWORD)
    # These functions are reused across calls. Use a stable argtype instead of
    # retaining pointers to a previous call's local ProcessEntry class.
    first = win('Process32FirstW', W.BOOL, W.HANDLE, W.LPVOID)
    following = win('Process32NextW', W.BOOL, W.HANDLE, W.LPVOID)
    handle = snapshot(0x2, 0)  # TH32CS_SNAPPROCESS
    if handle == W.HANDLE(-1).value:
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        entry = ProcessEntry()
        entry.size = ctypes.sizeof(entry)
        pids = []
        present = first(handle, ctypes.byref(entry))
        while present:
            if entry.name.lower() in names:
                pids.append(entry.pid)
            present = following(handle, ctypes.byref(entry))
        error = ctypes.get_last_error()
        if error != 18:  # ERROR_NO_MORE_FILES
            raise ctypes.WinError(error)
        return pids
    finally:
        close(handle)


def close_for_relaunch(pid, expected_exe):
    """Only a normal VBA exit saves the keyboard profile accepted in its UI.
    Wait for *this* process to flush vba.ini before the next launcher reads it.
    """
    import _winapi
    from app_paths import canonical_path
    from i18n import L
    from worker_control import win

    try:
        # SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, no terminate rights.
        handle = _winapi.OpenProcess(0x101000, False, pid)
    except OSError as exc:
        if exc.winerror == 87:  # exited between enumeration and OpenProcess
            return
        raise

    def exited(timeout=0):
        return _winapi.WaitForSingleObject(handle, timeout) == _winapi.WAIT_OBJECT_0

    try:
        if exited():
            return
        query = win('QueryFullProcessImageNameW', W.BOOL, W.HANDLE, W.DWORD, W.LPWSTR, W.LPDWORD)
        path = ctypes.create_unicode_buffer(32768)
        length = W.DWORD(len(path))
        if not query(handle, 0, path, ctypes.byref(length)):
            if exited():
                return
            raise OSError(L("无法确认 VBA 的路径，请手动关闭本工具的 VBA 后重试。",
                            "Cannot verify the VBA path. Close this tool's VBA window and retry."))
        if canonical_path(path.value) != expected_exe:
            return  # another executable now owns the enumerated PID

        main = _main_window(pid)
        if main and not u.IsWindowEnabled(main):
            raise OSError(L("请先在 VBA 中确认键位设置或关闭弹窗，再重试。",
                            "Confirm your key settings or close the open VBA dialog, then retry."))
        owner = W.DWORD()
        if main:
            u.GetWindowThreadProcessId(main, ctypes.byref(owner))
            if owner.value == pid and not exited():
                u.PostMessageW(main, 0x0010, 0, 0)  # WM_CLOSE, just like clicking X
        # A user may already have closed the window. Never kill a busy VBA
        # or let a second copy start while the previous one is writing.
        if not exited(6000):
            raise OSError(L("VBA 还没有退出。请正常关闭本工具的 VBA 窗口后重试，以保留键位设置。",
                            "VBA is still open. Close this tool's VBA window normally to save your key settings, then retry."))
    finally:
        _winapi.CloseHandle(handle)


def _main_window(pid):
    cls = ctypes.create_unicode_buffer(128)
    for h in _windows(pid):
        if u.GetClassNameW(h, cls, len(cls)) and cls.value == "ShinyPilotMgba":
            return h


def menu_command(ipc, item):
    """Send one menu command to the running emulator's main window (found
    from <ipc>/vba.pid). Returns False if the emulator was not found."""
    try:
        with open(os.path.join(ipc, "vba.pid")) as f:
            pid = int(f.read().strip())
    except (OSError, ValueError):
        return False
    main = _main_window(pid)
    if not main:
        return False
    if MENU_FRAMESKIP_0 <= item <= MENU_FRAMESKIP_0 + 9:
        # Only wait for the numeric setting to be applied. Posting the same
        # value on timeout is safe. Never retry a toggle (synchronize).
        result = ctypes.c_size_t()
        if u.SendMessageTimeoutW(main, WM_COMMAND, item, 0, 0x2, 300, ctypes.byref(result)):
            return True
    if not u.PostMessageW(main, WM_COMMAND, item, 0):
        return False
    # the emulator handles menu commands only between commands (not inside
    # a frame loop): give it a moment before the wait starts
    time.sleep(0.3)
    return True


def set_frameskip(ipc, n):
    """Switch the running emulator's frame skip through its menu. Skipping
    the drawing of 9 of 10 frames roughly doubles the speed of long waits
    (measured 820 → 1540 frames/s); emulation itself is unchanged."""
    return menu_command(ipc, MENU_FRAMESKIP_0 + max(0, min(9, n)))
ENUMPROC = ctypes.WINFUNCTYPE(W.BOOL, W.HWND, W.LPARAM)
k32 = ctypes.windll.kernel32
u.CreateDesktopW.restype = W.HANDLE
u.OpenDesktopW.restype = W.HANDLE

# Background mode (tests / surveys, GBA_AGENT_BACKGROUND=1): the emulator runs
# on a separate, invisible Windows desktop. Its windows never appear on the
# person's screen and can never take the keyboard focus; it is still driven the
# same way (Lua bridge files + window messages to its own Lua window).
HIDDEN_DESKTOP = "ShinyPilotUSHidden"
_hidden_desk = None


def hidden_desktop():
    global _hidden_desk
    if _hidden_desk is None:
        h = u.OpenDesktopW(HIDDEN_DESKTOP, 0, False, 0x10000000)
        _hidden_desk = h or u.CreateDesktopW(HIDDEN_DESKTOP, None, None, 0, 0x10000000, None)
    return _hidden_desk


def _windows(pid):
    out = []

    def cb(h, _):
        p = W.DWORD()
        u.GetWindowThreadProcessId(h, ctypes.byref(p))
        if p.value == pid and u.IsWindowVisible(h):
            out.append(h)
        return True
    u.EnumWindows(ENUMPROC(cb), 0)
    # a later process (e.g. capture_current) looking for an emulator another
    # process started in background mode must open the hidden desktop itself
    if not out and (_hidden_desk or os.environ.get("GBA_AGENT_BACKGROUND") == "1"):
        u.EnumDesktopWindows(hidden_desktop(), ENUMPROC(cb), 0)
    return out


class _STARTUPINFO(ctypes.Structure):
    _fields_ = [("cb", W.DWORD), ("lpReserved", W.LPWSTR), ("lpDesktop", W.LPWSTR), ("lpTitle", W.LPWSTR),
                ("dwX", W.DWORD), ("dwY", W.DWORD), ("dwXSize", W.DWORD), ("dwYSize", W.DWORD),
                ("dwXCountChars", W.DWORD), ("dwYCountChars", W.DWORD), ("dwFillAttribute", W.DWORD),
                ("dwFlags", W.DWORD), ("wShowWindow", W.WORD), ("cbReserved2", W.WORD),
                ("lpReserved2", ctypes.c_void_p), ("hStdInput", W.HANDLE), ("hStdOutput", W.HANDLE),
                ("hStdError", W.HANDLE)]


class _PROCINFO(ctypes.Structure):
    _fields_ = [("hProcess", W.HANDLE), ("hThread", W.HANDLE), ("dwProcessId", W.DWORD), ("dwThreadId", W.DWORD)]


class HiddenProcess:
    """A process started on the hidden desktop, with the parts of the
    subprocess.Popen interface this project uses (pid, poll, wait, kill)."""

    def __init__(self, args, cwd, env=None):
        si = _STARTUPINFO()
        si.cb = ctypes.sizeof(si)
        si.lpDesktop = HIDDEN_DESKTOP
        hidden_desktop()
        pi = _PROCINFO()
        cmd = ctypes.create_unicode_buffer(subprocess.list2cmdline(args))
        block = None
        if env is not None:
            block = ctypes.create_unicode_buffer("".join(f"{k}={v}\0" for k, v in env.items()) + "\0")
        if not k32.CreateProcessW(None, cmd, None, None, False, 0x400 if block else 0,
                                  block, cwd, ctypes.byref(si), ctypes.byref(pi)):
            raise OSError(ctypes.GetLastError(), "CreateProcess on the hidden desktop failed")
        k32.CloseHandle(pi.hThread)
        self._h, self.pid, self.returncode = pi.hProcess, pi.dwProcessId, None

    def poll(self):
        if self.returncode is None:
            code = W.DWORD()
            k32.GetExitCodeProcess(self._h, ctypes.byref(code))
            if code.value != 259:               # STILL_ACTIVE
                self.returncode = code.value
        return self.returncode

    def wait(self, timeout=None):
        k32.WaitForSingleObject(self._h, 0xFFFFFFFF if timeout is None else int(timeout * 1000))
        return self.poll()

    def kill(self):
        if self.poll() is None:
            k32.TerminateProcess(self._h, 1)


class VbaProcess:
    def __init__(self, exe, rom, cwd, ipc_base=None):
        self.exe, self.rom, self.cwd = exe, rom, cwd
        # helper emulators get their own IPC folder (the Lua bridge reads it
        # from GBA_AGENT_IPC_BASE in its environment)
        self.ipc_base = ipc_base
        self.helper = bool(ipc_base and os.path.basename(ipc_base).startswith("helper"))
        self.env = dict(os.environ, GBA_AGENT_IPC_BASE=ipc_base) if ipc_base else None
        self.proc = None
        self.main = None
        # background mode (tests / surveys): the emulator runs on the hidden
        # desktop, so it never shows up or takes the focus
        self.background = os.environ.get("GBA_AGENT_BACKGROUND") == "1"

    def _spawn(self, args):
        # mGBA stores unnamed Lua snapshots as snluaNN in the OS temp
        # folder. Isolate them just like IPC so two running ROMs cannot
        # load one another's snapshots. Only this child inherits the change.
        runtime = self.ipc_base or os.environ.get('GBA_AGENT_IPC_BASE')
        if runtime:
            scratch = os.path.join(runtime, 'vba-tmp')
            os.makedirs(scratch, exist_ok=True)
            self.env = dict(self.env or os.environ, TEMP=scratch, TMP=scratch)
        if self.helper:
            # Parallel ID probes may read the same save but must never write it.
            self.env = dict(self.env or os.environ, PILOT_MGBA_READ_ONLY="1")
        if self.background:
            return HiddenProcess(args, self.cwd, self.env)
        return subprocess.Popen(args, cwd=self.cwd, env=self.env)

    def start(self, timeout=10):
        from app_paths import rebase_emulator, short_path
        rebase_emulator(self.exe)
        kernel = ctypes.windll.kernel32
        previous = ctypes.create_unicode_buffer(32768)
        kernel.GetDllDirectoryW(len(previous), previous)
        kernel.SetDllDirectoryW(None)
        try:
            self.proc = self._spawn([os.path.abspath(self.exe), os.path.abspath(self.rom)])
        finally:
            kernel.SetDllDirectoryW(previous.value or None)
        t0 = time.time()
        while time.time() - t0 < timeout:
            self.main = _main_window(self.proc.pid)
            if self.main:
                if not self.background:
                    _place_mgba_window(self.main)
                return self
            if self.proc.poll() is not None:
                break
            time.sleep(0.2)
        if self.proc.poll() == 10:
            raise RuntimeError("存档正在被另一个 mGBA 窗口使用。请先在原窗口中保存并关闭，再重试。")
        raise RuntimeError("mGBA main window did not appear")

    def run_lua(self, script, timeout=10):
        import shutil
        runtime = self.ipc_base or os.environ.get('GBA_AGENT_IPC_BASE')
        if runtime:
            target = os.path.join(runtime, 'lua_bridge.lua')
            shutil.copy2(script, target)
        if not runtime or _main_window(self.proc.pid) != self.main:
            raise RuntimeError("找不到 mGBA 游戏窗口或连接目录。")
        if not u.PostMessageW(self.main, WM_COMMAND, 40467, 0):
            raise ctypes.WinError()

    def stop_hunt_bridge(self):
        return bool(self.proc and _main_window(self.proc.pid) == self.main and
                    u.PostMessageW(self.main, WM_COMMAND, 40468, 0))

    stop_wild_bridge = stop_hunt_bridge  # callers built against 0.0.5

    def alive(self):
        return self.proc is not None and self.proc.poll() is None

    def kill(self):
        if self.alive():
            self.proc.kill()


def _place_mgba_window(hwnd):
    """Restore saved Gen3 mGBA bounds or default to the LEFT of Shiny Pilot."""
    try:
        root = os.environ.get("SHINYPILOT_QA_ROOT") or os.environ.get("LOCALAPPDATA") or ""
        cfg = os.path.join(root, "ShinyPilotCombined", "Suite", "unified-settings-v1.ini")
        rect = W.RECT()
        if not u.GetWindowRect(hwnd, ctypes.byref(rect)):
            return
        w = max(320, rect.right - rect.left)
        h = max(240, rect.bottom - rect.top)
        saved = None
        if os.path.isfile(cfg):
            with open(cfg, "r", encoding="utf-8", errors="ignore") as f:
                for line in f:
                    if line.startswith("Win.Gen3="):
                        parts = [int(p) for p in line.split("=", 1)[1].strip().split(",")]
                        if len(parts) == 4 and parts[2] >= 240 and parts[3] >= 180:
                            saved = parts
                            break
        if saved:
            x, y, w, h = saved
        else:
            wa = W.RECT()
            u.SystemParametersInfoW(0x0030, 0, ctypes.byref(wa), 0)  # SPI_GETWORKAREA
            x = wa.left + 12
            y = wa.top + max(0, (wa.bottom - wa.top - h) // 2)
        u.SetWindowPos(hwnd, 0, x, y, w, h, 0x0004 | 0x0010)  # SWP_NOZORDER | SWP_NOACTIVATE
    except Exception:
        pass


def return_to_game(pid, hwnd):
    """Focus only the still-current VBA main window, on explicit user action."""
    from emulator.controller import IPC
    try:
        with open(os.path.join(IPC, 'vba.pid')) as f:
            if int(f.read().strip()) != pid:
                return False
        owner = W.DWORD()
        u.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if not pid or owner.value != pid or not u.IsWindowVisible(hwnd):
            return False
        if _main_window(pid) != hwnd:
            return False
        if u.IsIconic(hwnd):
            u.ShowWindowAsync(hwnd, 9)  # SW_RESTORE
        return bool(u.SetForegroundWindow(hwnd))
    except (OSError, ValueError, OverflowError):
        return False
