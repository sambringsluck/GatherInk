#!/usr/bin/env python3
"""GatherInk desktop application. Clipboard contents live in process memory only."""
import json
import os
from pathlib import Path
import sys
import tempfile
import time

try:
    import gi
    gi.require_version('Gtk', '3.0')
    gi.require_version('Gdk', '3.0')
    from gi.repository import Gtk, Gdk, GLib
except (ImportError, ValueError):
    sys.exit('缺少 GTK 3。请安装 python3-gi 和 gir1.2-gtk-3.0 后使用系统 Python 运行。')

from bubble import Bubble
from core import Draft, binding, ignore_app, ignore_targets, preferences, valid
from settings import Settings


class GatherInk(Gtk.Application):
    def __init__(self):
        super().__init__(application_id='io.gatherink.Desktop')
        self.window = None
        self.x11 = None
        self.draft = Draft()
        self.generation = 0
        self.writing = False
        self.ours = None
        self.busy = False
        self.handler = None
        self.path = Path(GLib.get_user_config_dir()) / 'gatherink' / 'settings.json'
        try:
            data = json.loads(self.path.read_text(encoding='utf-8'))
        except (OSError, ValueError):
            data = {}
        self.prefs = preferences(data)

    def do_activate(self):
        if self.window is None:
            self.setup()
        self.window.show()
        self.window.deiconify()
        self.window.present()

    def setup(self):
        self.clipboard = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
        self.primary = None
        backend = Gdk.Display.get_default().__gtype__.name
        if 'X11' in backend and os.environ.get('XDG_SESSION_TYPE', '').lower() != 'wayland':
            try:
                from x11 import X11
                self.x11 = X11(lambda: self.read('primary'))
                self.primary = Gtk.Clipboard.get(Gdk.SELECTION_PRIMARY)
            except (ImportError, OSError):
                pass
        self.bubble = Bubble(self)
        warning = False
        if self.prefs['enabled']:
            if not self.x11 or not self.enable(self.prefs['key']):
                self.prefs['enabled'] = False
                warning = bool(self.x11)
        self.window = Settings(self)
        self.note('追加键已被占用，请更改快捷键并重新开启。' if warning else self.mode_text())

    def mode_text(self):
        return 'X11 自动收集已开启' if self.prefs['enabled'] else '手动收集，仅读取你指定的内容'

    def note(self, message):
        self.window.status.set_text(message)
        self.window.refresh()

    def enable(self, key):
        if not self.x11 or not self.x11.bind(key):
            return False
        if self.handler is None:
            self.handler = self.clipboard.connect('owner-change', self.owner_changed)
        return True

    def update(self, key, value):
        if key == 'key':
            if not self.x11 or not binding(value):
                self.note('此快捷键不可用。已保留原设置。')
                return False
            if not self.prefs['enabled']:
                # Also check conflicts in manual mode, then immediately release the test grab.
                if not self.x11.bind(value):
                    self.note('追加键已被占用，已保留原设置。')
                    return False
                self.x11.unbind()
        if (key == 'enabled' and value) or (key == 'key' and self.prefs['enabled']):
            if not self.enable(value if key == 'key' else self.prefs['key']):
                self.note('追加键不可用，已保留原设置。请选择其他快捷键。')
                return False
        if key == 'enabled':
            if not value:
                self.x11.unbind()
                if self.handler is not None:
                    self.clipboard.disconnect(self.handler)
                    self.handler = None
            self.clear()
        elif key in ('mask', 'exclude'):
            self.invalidate()
            self.bubble.dismiss()
        self.prefs[key] = value
        self.note(self.mode_text())
        try:
            self.path.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
            with tempfile.NamedTemporaryFile(mode='w', dir=self.path.parent, delete=False) as temp:
                json.dump(self.prefs, temp)
            os.replace(temp.name, self.path)
        except OSError:
            self.note('设置暂时生效，无法写入配置文件。')
        return True

    def invalidate(self):
        self.generation += 1
        self.busy = False

    def clear(self):
        self.invalidate()
        self.draft.reset()
        self.bubble.dismiss()
        self.note('已清空暂存稿，系统剪贴板保持不变。')

    def clear_confirm(self):
        if not self.draft.text:
            return
        dialog = Gtk.MessageDialog(transient_for=self.window, modal=True,
                                   message_type=Gtk.MessageType.QUESTION,
                                   buttons=Gtk.ButtonsType.NONE, text='清空这次收集的文字？')
        dialog.format_secondary_text('这会删除暂存文字和撤销记录，无法恢复。系统剪贴板和已经粘贴的内容不会改变。')
        dialog.add_button('取消', Gtk.ResponseType.CANCEL)
        dialog.add_button('清空', Gtk.ResponseType.OK)
        dialog.set_default_response(Gtk.ResponseType.CANCEL)
        token = self.generation
        reply = dialog.run()
        dialog.destroy()
        if reply == Gtk.ResponseType.OK and self.generation == token:
            self.clear()

    def owner_changed(self, _clipboard, _event):
        if self.writing or not self.prefs['enabled'] or self.bubble.editing:
            return
        owner = self.x11.owner()
        if owner and owner == self.ours:
            return
        self.ours = None
        # Even an unsupported new copy breaks the old chain. Never merge a stale draft.
        self.invalidate()
        self.bubble.dismiss()
        self.draft.reset()
        self.window.refresh()
        if owner:
            self.read('copy')

    def read(self, operation):
        primary = operation == 'primary'
        if primary and getattr(self.window, 'recording', False) is True:
            return
        automatic = operation in ('copy', 'primary')
        if automatic != self.prefs['enabled'] or self.bubble.editing:
            return
        if self.busy and operation != 'copy':
            self.note('正在读取文字，请稍后再试。')
            return
        source = self.primary if primary else self.clipboard
        owner = self.x11.owner(primary) if self.x11 else None
        original = self.x11.owner() if self.x11 else None
        active = self.x11.active_window() if self.x11 else None
        if self.x11:
            source_apps = self.x11.classes(owner)
            focused_apps = self.x11.classes(active)
            if not owner or ignore_app(source_apps | focused_apps, self.prefs['exclude']):
                self.note('没有可用选文，或来源应用已被排除。')
                return
            if primary and source_apps and focused_apps and not source_apps & focused_apps:
                self.note('主选区来自另一个应用，请重新选取或使用手动收集。')
                return
        if primary and not self.draft.text:
            self.note('先按 Ctrl + C 复制首段，再追加其他选文。')
            return
        self.invalidate()
        token = self.generation
        self.busy = True
        deadline = time.monotonic() + 2.0

        def fail(message):
            if token == self.generation:
                self.invalidate()
                self.note(message)
            return False

        def current():
            if token != self.generation:
                return False
            if time.monotonic() > deadline:
                return fail('读取超时，请重新选取文字。')
            if primary and self.x11.active_window() != active:
                return fail('已切换应用，取消追加。')
            if self.x11 and (self.x11.owner(primary) != owner or self.x11.owner() != original):
                return fail('剪贴板或选区已变动，操作已取消。')
            return True

        def targets_ready(clipboard, atoms, *_):
            if not current():
                return
            if not atoms or ignore_targets(atom.name() or '' for atom in atoms):
                fail('已跳过敏感标记、文件或不可读取的内容。')
                return
            clipboard.request_text(received)

        def received(_clipboard, text, *_):
            if not current():
                return
            self.invalidate()
            if not valid(text):
                self.note('需要非空纯文本，最多 10 万个字符。')
                return
            if operation in ('copy', 'begin'):
                self.draft.reset(text)
                self.note('已开始新稿。复制下一段后点「追加剪贴板」。' if not automatic
                          else '已复制首段，选中下一段按追加键。')
                if automatic and self.prefs['first']:
                    self.bubble.preview_text('已复制')
            else:
                if not self.draft.append(text, self.publish, self.prefs):
                    self.note('追加失败，合稿上限为 10 万个字符。原稿仍保留。')
                    return
                self.note('已写入合稿，按 Ctrl + V 粘贴。')
                if self.x11:
                    self.bubble.preview_text('已追加')

        GLib.timeout_add(2050, fail, '读取超时，请重试。')
        source.request_targets(targets_ready)

    def publish(self, value):
        # set_text claims ownership locally. Verify the value before committing history.
        self.writing = True
        try:
            self.clipboard.set_text(value, -1)
            Gdk.Display.get_default().sync()
            if self.x11:
                self.ours = self.x11.owner()
                if not self.ours:
                    return False
            return self.clipboard.wait_for_text() == value
        finally:
            self.writing = False

    def edited(self, value):
        if not value.strip():
            self.clear_confirm()
            return
        self.invalidate()
        if self.draft.change(value, self.publish):
            self.note('已保存，按 Ctrl + V 粘贴合稿。')
        else:
            self.note('保存失败，请检查长度或剪贴板，原稿仍保留。')

    def undo(self):
        self.invalidate()
        if self.draft.undo(self.publish):
            self.note('已撤销，按 Ctrl + V 粘贴。')
            if self.x11:
                self.bubble.preview_text('已撤销')
        else:
            self.note('无法撤销，原稿仍保留。')

    def reopen(self):
        if self.draft.text:
            self.bubble.preview_text('暂存稿', manual=True)
            if not self.bubble.editing:
                self.bubble.edit()

    def do_shutdown(self):
        self.invalidate()
        if self.window is not None:
            self.bubble.dismiss()
            self.draft.reset()
            if self.handler is not None:
                self.clipboard.disconnect(self.handler)
            if self.x11:
                self.x11.close()
        Gtk.Application.do_shutdown(self)


if __name__ == '__main__':
    GLib.set_application_name('GatherInk 拾文')
    sys.exit(GatherInk().run(sys.argv))
