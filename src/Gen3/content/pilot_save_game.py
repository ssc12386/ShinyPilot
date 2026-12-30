"""Save on the current mGBA player using game inputs, then verify the flash file."""
import ctypes
import ctypes.wintypes as W
from pathlib import Path
import struct

from app_paths import ROOT
from automation.static_hunt import RAMS
from automation.tid_sid import GAMES
from egg_data import sections
from emulator.launcher import _main_window
import save_export


# Start-menu cursor, number of actions, action IDs. The second address is
# the active menu task. Stale menu bytes alone must never authorize an A press.
MENUS = {
    'BPEJ': (0x020372AE, 0x0809F30D), 'BPEE': (0x0203760E, 0x0809FA35),
    'AXVJ': (0x0202E64C, 0x0806E5F5), 'AXVE': (0x0202E8FC, 0x080712B5),
    'AXPJ': (0x0202E64C, 0x0806E5F9), 'AXPE': (0x0202E8FC, 0x080712B9),
    'BPRJ': (0x02037028, 0x0806E9E5), 'BPRE': (0x020370F4, 0x0806F1F1),
    'BPGJ': (0x02037028, 0x0806E9E5), 'BPGE': (0x020370F4, 0x0806F1F1),
}
NOT_READY = '现在不能保存。请结束战斗或对话，回到能打开保存菜单的地图画面再试。'


def flush_window(hwnd):
    result = ctypes.c_size_t()
    ok = ctypes.windll.user32.SendMessageTimeoutW(
        W.HWND(hwnd), 0x8000 + 69, 0, 0, 2, 2500, ctypes.byref(result))
    if not ok or not result.value:
        raise ValueError('模拟器未能写入存档。请检查磁盘空间和游戏窗口。')


def save_number(raw):
    return struct.unpack_from('<I', sections(raw)[0], 4092)[0]


def menu_steps(code, data):
    cursor, count = data[:2]
    actions = data[2:2+count]
    save = 4 if code.startswith(('BPR','BPG')) else 5
    if (not 3 <= count <= 10 or cursor >= count or len(actions) != count or
            actions[-3:] != bytes((save,save+1,save+2)) or actions.count(save) != 1):
        raise ValueError(NOT_READY)
    return count - 3 - cursor


def _word(c, address):
    return int.from_bytes(c.read(address, 4), 'little')


def _in_menu(c, code):
    tasks = c.read(GAMES[code]['tasks'], 16*40)
    return any(tasks[i+4] == 1 and struct.unpack_from('<I', tasks, i)[0] == MENUS[code][1]
               for i in range(0, len(tasks), 40))


def _select_save(c, code, received):
    game = GAMES[code]
    if _word(c, game['cb2']) != game['cb2_overworld']:
        raise ValueError(NOT_READY)
    # Start from a fresh menu. A menu task can also be a yes/no prompt.
    if _in_menu(c, code):
        c.inputs('B:3,_:45')
        if _in_menu(c, code):
            raise ValueError(NOT_READY)
    c.inputs('START:3,_:65')
    if not _in_menu(c, code) and received:
        # Only an egg we have verified receiving may need the last lines
        # of the Day-Care Man's dialogue dismissed.
        c.inputs('B:3,_:35,' * 11 + 'B:3,_:65,START:3,_:65')
    if not _in_menu(c, code):
        raise ValueError(NOT_READY)
    addr = MENUS[code][0]
    distance = menu_steps(code, c.read(addr, 12))
    if distance:
        c.inputs(('UP:2,_:12,' if distance < 0 else 'DOWN:2,_:12,') * abs(distance) + '_:20')
    if not _in_menu(c, code) or menu_steps(code, c.read(addr, 12)) != 0:
        raise ValueError(NOT_READY)


def _confirm(c, code):
    # No more A presses once the report task has closed. Slow text and
    # overwrite prompts take different amounts of time across the ten ROMs.
    for _ in range(7):
        if not _in_menu(c, code):
            return
        c.inputs('A:3,_:175')
    c.inputs('_:420')
    if _in_menu(c, code):
        raise ValueError('游戏没有完成保存。请查看游戏提示，未导出旧进度。')


def first_save(runner):
    """A new Trainer ID has no previous battery. Flush before its reboot check."""
    runner.phase('正在保存新游戏', 88)
    c, code = runner.c, runner.code
    for attempt in range(5):
        c.inputs('B:3,_:40,B:3,_:40,_:%d' % (runner.g.get('save_wait', 240) + 300*attempt))
        try:
            _select_save(c, code, False)
        except ValueError:
            continue
        _confirm(c, code)
        c.chain('RELEASE', 'PASS 1')
        try:
            flush_window(runner.v.main)
            save_export.save_parts(Path(runner.battery).read_bytes(), code)
        finally:
            c.call('PASS', 0)
        runner.record('saved', round=attempt)
        return
    raise ValueError(NOT_READY)


def save_current(player, c, code, battery, *, keep_bridge=False, received=False):
    """Borrow one live window. Never reload an old game or write save data ourselves."""
    if not player.main or _main_window(player.proc.pid) != player.main:
        raise ValueError('请先打开并进入游戏。')
    battery = Path(battery)
    if not keep_bridge:
        c.reset_ipc()
        (Path(c.ipc)/'vba.pid').write_text(str(player.proc.pid), encoding='ascii')
        player.run_lua(str(Path(ROOT)/'emulator/lua_bridge.lua'))
    restore = False
    try:
        if not keep_bridge:
            c.wait_ready(timeout=5)
        if c.chain('PASS 0','INFO')[-1].get('code') != code:
            raise ValueError('模拟器和工具选择的游戏不一致。')
        before = battery.read_bytes()
        previous = save_number(before)
        c.call('MSAVE','beforeExport')
        restore = True
        _select_save(c, code, received)
        ram = RAMS[code]
        sb2 = ram.get('sb2') or _word(c, ram['sb2_ptr'])
        if not 0x02000000 <= sb2 < 0x02040000:
            raise ValueError(NOT_READY)
        trainer = struct.unpack('<HH', c.read(sb2+10,4))
        if trainer != struct.unpack_from('<HH', sections(before)[0],10):
            raise ValueError('当前训练家与存档不一致，已停止保存。')
        # The game may start writing once confirmed. Never rewind a flash write.
        restore = False
        _confirm(c, code)
        c.chain('RELEASE','PASS 1')
        if _main_window(player.proc.pid) != player.main:
            raise ValueError('游戏窗口已关闭，请检查存档。')
        flush_window(player.main)
        raw = battery.read_bytes()
        if save_number(raw) != ((previous+1) & 0xffffffff):
            raise ValueError('未确认游戏生成了新存档，已取消导出。请回到地图后再试。')
        if save_export.save_parts(raw, code)[0] != trainer:
            raise ValueError('新存档的训练家校验失败，已取消导出。')
        return raw
    finally:
        try:
            if restore:
                c.call('MLOAD','beforeExport',timeout=3)
        finally:
            try:
                c.chain('RELEASE','PASS 1',*(() if keep_bridge else ('QUIT',)),timeout=3)
            except (RuntimeError, OSError):
                player.stop_hunt_bridge()
