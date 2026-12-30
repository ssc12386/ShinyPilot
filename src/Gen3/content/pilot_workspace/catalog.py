"""Platform descriptors do not import any GBA code. Register a provider to enable a generation."""
from dataclasses import dataclass
from typing import Callable, Optional, Tuple


@dataclass(frozen=True)
class Game:
    key: str
    title: str
    icon: int


@dataclass(frozen=True)
class Generation:
    title: str
    platform: str
    games: Tuple[Game, ...]
    extensions: Tuple[str, ...]
    engines: Tuple[str, ...]
    # Called from the generation menu only after the current session is idle.
    # The provider owns its game library, task views and save/session handling.
    activate: Optional[Callable] = None


GBA = Generation('第三世代', 'GBA', (
    Game('ruby', '红宝石', 383), Game('sapphire', '蓝宝石', 382),
    Game('emerald', '绿宝石', 384), Game('firered', '火红', 6),
    Game('leafgreen', '叶绿', 3)), ('.gba',), ('mGBA',), lambda desk: desk.sync())
SINNOH = Generation('第四世代', 'NDS', (
    Game('diamond', '钻石', 483), Game('pearl', '珍珠', 484),
    Game('platinum', '白金', 487), Game('heartgold', '心金', 250),
    Game('soulsilver', '魂银', 249)), ('.nds',), ())
UNOVA = Generation('第五世代', 'NDS', (
    Game('black', '黑', 643), Game('white', '白', 644),
    Game('black2', '黑 2', 10022), Game('white2', '白 2', 10023)), ('.nds',), ())
GENERATIONS = {3: GBA, 4: SINNOH, 5: UNOVA}


def register(number, spec):
    if not spec.engines or not callable(spec.activate):
        raise ValueError('An emulator and an activation handler are required')
    GENERATIONS[number] = spec

