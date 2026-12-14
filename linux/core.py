"""GatherInk's local text rules and draft. No desktop or third-party dependencies."""
from dataclasses import dataclass, field
import re
import unicodedata
from urllib.parse import urlsplit

VERSION = '0.1.1'
MAX_LENGTH = 100_000
MODES = {'smart': '智能间距', 'space': '空格', 'raw': '直接相连',
         'line': '换行', 'blank': '空一行', 'comma': '英文逗号'}
KEYS = {'altc': 'Ctrl + Alt + C', 'insert': 'Ctrl + Shift + Insert',
        'plus': 'Ctrl + Shift + =', 'numpad': 'Ctrl + 小键盘 +'}
POSITIONS = {'up': '选区上方', 'down': '选区下方'}
DISMISS = {'move': '鼠标移开', 'time': '5 秒后', 'manual': '手动收起'}
DEFAULTS = {'enabled': False, 'key': 'altc', 'position': 'up', 'dismiss': 'move',
            'first': True, 'mixed': True, 'mask': False, 'mode': 'smart', 'exclude': ''}
CHOICES = {'key': KEYS, 'mode': MODES, 'position': POSITIONS, 'dismiss': DISMISS}
PRIVATE_APPS = ('keepass', '1password', 'bitwarden', 'protonpass', 'seahorse', 'dashlane',
                'lastpass', 'enpass', 'passwordsafe', 'gnome-passwordsafe', 'passbolt')
PRIVATE_TARGETS = ('x-kde-passwordmanagerhint', 'password', 'concealed', 'sensitive',
                   'x-special/gnome-copied-files', 'text/uri-list', 'x-kde-cutselection')
BREAKS = re.compile(r'\r\n|[\r\n\u2028\u2029]')
URL = re.compile(r'https?://[^\s/\\?#]\S*', re.I)
SUFFIX = re.compile(r"(?:s|t|ll|d|m|ve|re)\b", re.I | re.ASCII)


# Persist symbolic keys rather than device-specific X11 keycodes.
PRESET_KEYS = {'altc': ('c', 'Ctrl+Alt'), 'insert': ('Insert', 'Ctrl+Shift'),
               'plus': ('equal', 'Ctrl+Shift'), 'numpad': ('KP_Add', 'Ctrl')}
MODIFIERS = ('Ctrl', 'Alt', 'Shift')
PROTECTED = {'Ctrl+' + c for c in 'ACVXYZ'} | {'Ctrl+Shift+Z'}


def shortcut(symbol, modifiers):
    """Convert an unshifted symbol and held modifiers to a validated settings key."""
    mods = set(modifiers)
    if not mods.issubset(MODIFIERS) or not mods.intersection(('Ctrl', 'Alt')):
        raise ValueError('请同时按 Ctrl 或 Alt 和一个字母或数字。')
    prefix = '+'.join(key for key in MODIFIERS if key in mods)
    if isinstance(symbol, str) and re.fullmatch('[a-zA-Z0-9]', symbol):
        symbol = symbol.lower()
    for preset, pair in PRESET_KEYS.items():
        if (symbol, prefix) == pair:
            return preset
    if not isinstance(symbol, str) or not re.fullmatch(r'[a-z0-9]|F(?:[1-9]|1[0-2])', symbol):
        raise ValueError('请选择字母、主键盘数字或 F1 到 F12。')
    combo = prefix + '+' + symbol.upper()
    if combo in PROTECTED or combo == 'Alt+F4' or ('Ctrl' in mods and 'Alt' in mods and symbol.startswith('F')):
        raise ValueError('请保留系统编辑和窗口快捷键，换一个组合。')
    return combo


def binding(value):
    """Decode the saved name, refusing malformed or reserved bindings."""
    if not isinstance(value, str):
        return None
    if value in PRESET_KEYS:
        symbol, prefix = PRESET_KEYS[value]
        return symbol, prefix.split('+')
    parts = value.split('+')
    try:
        if shortcut(parts[-1], parts[:-1]) != value:
            return None
    except ValueError:
        return None
    symbol = parts[-1] if len(parts[-1]) > 1 else parts[-1].lower()
    return symbol, parts[:-1]


def key_label(value):
    return KEYS.get(value, value.replace('+', ' + '))


def preferences(values):
    output = dict(DEFAULTS)
    if isinstance(values, dict):
        for key, value in values.items():
            if key not in DEFAULTS or type(value) is not type(DEFAULTS[key]):
                continue
            if key == 'key':
                if not binding(value):
                    continue
            elif key in CHOICES and value not in CHOICES[key]:
                continue
            if isinstance(value, str) and len(value) > 512:
                continue
            output[key] = value
    return output


def ignore_app(classes, extra=''):
    patterns = PRIVATE_APPS + tuple(p.strip().casefold() for p in re.split('[，,]', extra) if p.strip())
    return any(pattern in name.casefold() for name in classes for pattern in patterns)


def ignore_targets(targets):
    return any(pattern in name.casefold() for name in targets for pattern in PRIVATE_TARGETS)


def _url(value):
    try:
        if not URL.fullmatch(value):
            return False
        link = urlsplit(value)
        return bool(link.hostname) and (link.port is None or 0 <= link.port <= 65535)
    except ValueError:
        return False


def _cjk(c):
    return unicodedata.name(c, '').startswith(('CJK UNIFIED IDEOGRAPH', 'CJK COMPATIBILITY',
                                               'HIRAGANA', 'KATAKANA', 'HALFWIDTH KATAKANA')) or c in '々〇'


def _word(c):
    return 'LATIN' in unicodedata.name(c, '') or unicodedata.category(c).startswith('N')


def _mark(c):
    return unicodedata.category(c).startswith('M')


def gap(a, b, mode='smart', mixed=True):
    """Return only the extra separator. Never trim or normalize either fragment."""
    if not a or not b or mode == 'raw':
        return ''
    spaced = a[-1].isspace() or b[0].isspace()
    if mode == 'space':
        return '' if spaced else ' '
    if mode == 'comma':
        return ',' if b[0].isspace() else ', '
    if mode in ('line', 'blank'):
        need = 2 if mode == 'blank' else 1
        tail = re.search(r'[\r\n\u2028\u2029]{0,4}\Z', a[-4:])[0]
        head = re.match(r'[\r\n\u2028\u2029]{0,4}', b[:4])[0]
        sep = ''
        while len(BREAKS.findall(tail + sep + head)) < need:
            sep += '\n'
        return sep
    if spaced:
        return ''
    if _url(a) and _url(b):
        return '\n'
    left, right = a[-64:], b[:64]
    l = next((c for c in reversed(left) if not _mark(c)), left[-1])
    r = right[0]
    wide = '。，、：；？！…—～《》〈〉【】〔〕（）「」『』“”‘’·'
    if l in wide or r in wide or r in ',.;:!?%)}]' or l in '({[':
        return ''
    if _mark(r) or '\u200d' in (l, r):
        return ''
    if re.search(r'[0-9][.:]$', left) and r in '0123456789':
        return ''
    if re.search(r'[0-9],$', left) and re.match(r'[0-9]{3}(?:[^0-9]|$)', right):
        return ''
    if re.search(r'(?:^|[^a-z])[a-z]\.$', left, re.I) and re.match(r'[a-z]\.', right, re.I):
        return ''
    if re.search(r'(?:https?|ftp):$', left, re.I) and right.startswith('//'):
        return ''
    if re.fullmatch(r'https?://\S*[?&#=/:]', a, re.I):
        return ''
    if r in '/#&=' and re.fullmatch(r'https?://\S+', a, re.I):
        return ''
    if l in "'\"" and (len(left) == 1 or left[-2].isspace() or left[-2] in '([{'):
        return ''
    if (r == "'" and SUFFIX.match(right[1:])) or (l == "'" and SUFFIX.match(right)):
        return ''
    if (_word(l) and _cjk(r)) or (_cjk(l) and _word(r)):
        return ' ' if mixed else ''
    if l in '.,:;!?' and (_word(r) or _cjk(r) or r in "([{'\"$"):
        return ' '
    if (_word(l) or l in ")}]%\"'") and (_word(r) or r in '([{'):
        return ' '
    if _word(l) and r in "'\"" and len(right) > 1 and _word(right[1]):
        return ' '
    return ''


def join(a, b, mode='smart', mixed=True):
    return a + gap(a, b, mode, mixed) + b


def valid(value):
    return bool(value) and len(value) <= MAX_LENGTH and bool(value.strip()) and '\0' not in value


@dataclass
class Draft:
    text: str = field(default='', repr=False)
    undo_stack: list = field(default_factory=list, repr=False)

    def reset(self, value=''):
        self.text = value if valid(value) else ''
        self.undo_stack.clear()

    def change(self, value, publish, undo=False):
        if not valid(value) or not publish(value):
            return False
        if undo:
            self.undo_stack.pop()
        elif self.text and self.text != value:
            self.undo_stack.append(self.text)
            del self.undo_stack[:-20]
        self.text = value
        return True

    def append(self, value, publish, prefs):
        if not valid(value):
            return False
        return self.change(join(self.text, value, prefs['mode'], prefs['mixed']), publish)

    def undo(self, publish):
        return bool(self.undo_stack) and self.change(self.undo_stack[-1], publish, undo=True)


def position(anchor, size, workarea, below=False):
    x, y = anchor
    w, h = size
    left, top, width, height = workarea
    right, bottom = left + width - 8, top + height - 8
    x = max(left + 8, min(x - w // 2, right - w))
    if (below or y - h - 22 < top + 8) and y + h + 22 <= bottom:
        y += 22
    else:
        y -= h + 22
    return x, max(top + 8, min(y, bottom - h))


def touched(pointer, anchor, box):
    x, y = pointer
    ax, ay = anchor
    bx, by, w, h = box
    on_text = abs(x - ax) <= 42 and abs(y - ay) <= 19
    on_input = bx - 8 <= x <= bx + w + 8 and by - 8 <= y <= by + h + 8
    # Cover the full travel corridor, including movement parallel to the selection
    # before the pointer starts moving vertically towards an edge of the bubble.
    bridge = (min(ax - 42, bx) - 10 <= x <= max(ax + 42, bx + w) + 10
              and min(ay - 14, by + h) - 8 <= y <= max(ay + 14, by) + 8)
    return on_text or on_input or bridge
