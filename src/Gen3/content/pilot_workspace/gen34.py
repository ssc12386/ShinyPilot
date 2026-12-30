"""Handoff between the GBA desktop and the combined Shiny Pilot launcher."""
import os
from pathlib import Path
import struct


def enabled():
    return os.environ.get('SHINYPILOT_GEN34') == '1'


def with_gen5():
    return enabled() and os.environ.get('SHINYPILOT_GEN345') == '1'


def with_gen6():
    return with_gen5() and os.environ.get('SHINYPILOT_GEN3456') == '1'


def six_save(path):
    """Route only a main with matching size, version, and block-table magic."""
    if not with_gen6() or (path.name.lower() != 'main' and path.suffix.lower() not in ('.main', '.sav')):
        return False
    with path.open('rb') as f:
        size = f.seek(0, os.SEEK_END)
        if size not in (0x65600, 0x76000):
            return False
        f.seek(0x14004)
        version = f.read(1)
        if version not in ((b'\x18', b'\x19') if size == 0x65600 else (b'\x1a', b'\x1b')):
            return False
        f.seek(size - 496)
        return f.read(4) == struct.pack('<I', 0x42454546)


def nds_generation(path):
    """Same block markers as the NDS importer. It revalidates the actual save."""
    with path.open('rb') as f:
        size = f.seek(0, os.SEEK_END)
        if size == 524288 + 122:
            f.seek(-36, os.SEEK_END)
            if f.read(4) != struct.pack('<I', 524288):
                return None
            f.seek(-16, os.SEEK_END)
            if f.read(16) != b'|-DESMUME SAVE-|':
                return None
        elif size != 524288:
            return None
        for block in (0xcf2c, 0xf628, 0xc100):
            for slot in (0, 0x40000):
                f.seek(slot + block - 12)
                if f.read(10) == struct.pack('<IIH', block, 0x20060623, 0):
                    return 4
        if with_gen5():
            f.seek(0x1941e)
            lang, version = f.read(2)
            if lang in (1, 2) and 20 <= version <= 23:
                return 5
    return None


def is_gen4(path):
    return nds_generation(path) == 4


class Switch:
    def __init__(self, flow):
        self.flow = flow
        path = os.environ.pop('SHINYPILOT_GEN34_SAVE', '')
        if path:
            flow.root.after(150, flow.receive, [path])

    def restore_view(self, desk):
        # The host only hands over navigation. Saved games and search state
        # continue to belong to the region and engine that produced them.
        view = os.environ.pop('SHINYPILOT_GEN34_VIEW', '').split(':')
        if len(view) != 3 or view[0] != desk.region or view[1] not in ('0', '1', '2', '3'):
            return
        games = list(desk.games)
        if view[2] in ('0','1','2','3','4'):
            desk.game(games[int(view[2])])
        desk.navigate(int(view[1]))

    def receive(self, path):
        """Return False for normal GBA import. Never modify the dropped file."""
        suffix = path.suffix.lower()
        try:
            if with_gen6() and (path.name.lower() == 'main' or suffix in ('.main', '.sav')):
                if six_save(path):
                    self.flow.root.after_idle(self.switch, path, 6)
                    return True
                if suffix != '.sav':
                    self.flow.warn('这个 main 没有完整的六代游戏内存档标记，请先在游戏中保存。')
                    return True
            if suffix not in ('.sav', '.dsv'):
                return False
            if suffix == '.sav' and path.stat().st_size in (65536, 65552, 131072, 131088):
                return False
            gen = nds_generation(path)
            if gen is None:
                self.flow.warn('没有识别到三、四、五代游戏存档，请检查 .sav 或 .dsv 文件。' if with_gen5()
                               else '没有识别到三代或四代存档，请检查 .sav 或 .dsv 文件。')
            else:
                # The TkDND queue finishes draining before the window closes.
                self.flow.root.after_idle(self.switch, path, gen)
        except OSError as exc:
            self.flow.warn(str(exc))
        return True

    def switch(self, path=None, generation=4):
        if generation != 4 and not (generation == 5 and with_gen5()) and not (generation == 6 and with_gen6()):
            return
        from pilot_save_ui import _owned_games
        flow = self.flow
        if flow.handling or flow.app.any_running() or getattr(flow.app, 'saving_game', False):
            return flow.warn('请先停止任务或等待保存完成，再切换世代。')
        if flow.eggs.active() or _owned_games()[1]:
            return flow.warn('切换世代前，请先保存进度并关闭当前游戏。')
        target = os.environ.get('SHINYPILOT_GEN34_DROP')
        if not target:
            return flow.warn('请从整合版入口打开工具后再切换世代。')
        desk = flow.app.desk
        page = flow.app.current_page()
        game = list(desk.games).index(desk.gui.GAMES[page.game.get()][0])
        created = None
        try:
            with Path(target).open('x', encoding='utf-8') as f:
                created = Path(target)
                f.write(f'{desk.region}:{desk.pages.index(page)}:{game}\n')
                if path is not None:
                    f.write(str(path.absolute()))
        except OSError as exc:
            if created:
                created.unlink(missing_ok=True)
            return flow.warn('无法切换，已留在第三世代。\n' + str(exc))
        flow.app.on_close()
        if not flow.root.tk.call('info', 'commands', '.'):
            raise SystemExit(40 + generation)
        # A cancelled close must not leave a file for a later menu switch.
        if created:
            created.unlink(missing_ok=True)
