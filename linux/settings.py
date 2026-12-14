"""Gtk preferences and the always-available, foreground clipboard controls."""
from gi.repository import Gdk, Gtk
from core import CHOICES, KEYS, join

CSS = b"""
#prefs, #sidebar {background-color: @theme_bg_color;}
#prefs .brand {color:#006D59; background:#DDF3ED; border-radius:9px; padding:9px 13px;
               font-size:15px; font-weight:700;}
#prefs .heading {font-size:19px; font-weight:700;}
#prefs .minor {opacity:0.80; font-size:13px;}
#prefs .sample {border-radius:10px; background:#E5F3EF; color:#16463A;
                padding:15px; font-size:16px;}
#prefs .cta {background:#006D59; color:white; border-color:#006D59; text-shadow:none;}
#prefs .cta:hover {background:#005743;}
#prefs switch:checked {background:#006D59;}
#prefs stackswitcher button:checked {box-shadow:inset 0 -3px #006D59;}
#bubble {background-color:@theme_base_color; border:1px solid #86B1A7;}
#bubble button {border:none; padding:3px 6px; min-height:22px; min-width:16px; font-size:15px;}
#bubble button:hover {background-color:alpha(#40A58B,0.13);}
#bubble textview {font-size:15px;}
"""


def label(text, style=None):
    result = Gtk.Label(label=text, xalign=0, wrap=True, max_width_chars=46)
    if style:
        result.get_style_context().add_class(style)
    return result


def button(title, callback, primary=False):
    widget = Gtk.Button(label=title)
    widget.connect('clicked', lambda *_: callback())
    if primary:
        widget.get_style_context().add_class('cta')
    return widget


def column(spacing=12):
    return Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=spacing)


class Settings(Gtk.ApplicationWindow):
    def __init__(self, controller):
        super().__init__(application=controller, title='GatherInk 拾文设置')
        self.set_name('prefs')
        self.set_default_size(640, 485)
        self.set_position(Gtk.WindowPosition.CENTER)
        self.controller = controller
        self.controls = {}
        self.set_border_width(20)
        self.connect('delete-event', self._minimize)

        provider = Gtk.CssProvider()
        provider.load_from_data(CSS)
        Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(), provider,
                                                Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        layout = column(14)
        self.add(layout)
        header = Gtk.Box(spacing=10)
        header.pack_start(label('GatherInk　拾文', 'brand'), False, False, 0)
        self.status = label('', 'minor')
        header.pack_start(self.status, True, True, 4)
        header.pack_end(button('退出', controller.quit), False, False, 0)
        layout.pack_start(header, False, False, 0)

        stack = Gtk.Stack(transition_type=Gtk.StackTransitionType.CROSSFADE)
        tabs = Gtk.StackSwitcher(stack=stack)
        tabs.set_homogeneous(True)
        layout.pack_start(tabs, False, False, 0)
        layout.pack_start(stack, True, True, 0)

        def page(name, title):
            box = column()
            stack.add_titled(box, name, title)
            return box

        view = page('view', '浮窗')
        enable = self.option(view, 'enabled', '启用自动收集和全局追加键')
        enable.set_sensitive(bool(controller.x11))
        if controller.x11:
            text = ('开启后读取新复制的文本。Ctrl + C 开新稿，选下一处文字按追加键，'
                    'Ctrl + V 粘贴合稿。关闭自动收集会清除内存草稿。')
        else:
            text = ('当前桌面仅支持手动收集。先复制首段并点击下方「开始新稿」，'
                    '再复制下一段并点击「追加剪贴板」。用 Ctrl + V 粘贴合稿。')
        view.pack_start(label(text, 'minor'), False, False, 0)
        for key, title in [('first', '首段复制后显示浮窗'), ('dismiss', '收起方式'), ('position', '优先位置')]:
            self.option(view, key, title).set_sensitive(bool(controller.x11))
        view.pack_start(label('点击浮窗编辑。Enter 保存，Shift + Enter 换行，Esc 取消。'
                              '关闭设置窗口会最小化到任务栏。', 'minor'), False, False, 0)

        keys = page('keys', '快捷键')
        keys.pack_start(label('系统复制和粘贴', 'heading'), False, False, 2)
        keys.pack_start(label('Ctrl + C　复制首段　　　　Ctrl + V　粘贴整稿', 'sample'), False, False, 0)
        self.option(keys, 'key', '追加选中文字').set_sensitive(bool(controller.x11))
        keys.pack_start(label('仅在 X11 下注册追加键。部分应用不提供主选区。'
                              'Ctrl + Shift + = 和小键盘加号可能与页面缩放冲突。'
                              '默认用左手按 Ctrl + Alt + C。若与 AltGr 输入或应用内快捷键冲突，请改用其他组合。', 'minor'), False, False, 0)

        mode = page('join', '拼接')
        self.option(mode, 'mode', '分隔方式')
        self.option(mode, 'mixed', '中英文之间补空格')
        mode.pack_start(label('拼接「研究」与「AI models」', 'minor'), False, False, 0)
        self.example = label('', 'sample')
        mode.pack_start(self.example, False, False, 0)
        mode.pack_start(label('设置仅影响下一次追加，原文中的空格和换行全部保留。', 'minor'), False, False, 0)

        privacy = page('privacy', '隐私')
        self.option(privacy, 'mask', '隐藏浮窗中的文字预览')
        privacy.pack_start(label('额外排除的 X11 应用类名，用逗号分隔', 'minor'), False, False, 0)
        exclude = Gtk.Entry(max_length=512, placeholder_text='例如 Firefox, Chromium')
        exclude.set_text(controller.prefs['exclude'])
        exclude.set_sensitive(bool(controller.x11))
        exclude.connect('changed', lambda entry: controller.update('exclude', entry.get_text()))
        privacy.pack_start(exclude, False, False, 0)
        privacy.pack_start(label('不联网，只保存偏好。敏感内容识别并不完整，处理密码前请关闭自动收集。'
                                 '清空草稿不会删除系统剪贴板或第三方历史。', 'minor'), False, False, 0)
        privacy.pack_start(button('清空草稿和撤销记录', controller.clear_confirm), False, False, 0)

        layout.pack_start(Gtk.Separator(), False, False, 0)
        actions = Gtk.Box(spacing=8)
        self.open_button = button('查看暂存', controller.reopen)
        self.undo_button = button('撤销', controller.undo)
        actions.pack_start(self.open_button, False, False, 0)
        actions.pack_start(self.undo_button, False, False, 0)
        self.manual = Gtk.Box(spacing=8)
        self.manual.pack_start(button('开始新稿', lambda: controller.read('begin')), False, False, 0)
        self.manual.pack_start(button('追加剪贴板', lambda: controller.read('manual'), True), False, False, 0)
        actions.pack_end(self.manual, False, False, 0)
        self.hint = label('', 'minor')
        actions.pack_end(self.hint, False, False, 0)
        layout.pack_end(actions, False, False, 0)
        layout.show_all()
        self.refresh()

    def option(self, parent, key, title):
        value = self.controller.prefs[key]
        row = Gtk.Box(spacing=8)
        row.pack_start(label(title), True, True, 0)
        if key in CHOICES:
            widget = Gtk.ComboBoxText()
            for code, name in CHOICES[key].items():
                widget.append(code, name)
            widget.set_active_id(value)
            widget.connect('changed', lambda w: self.set_option(key, w.get_active_id()))
        else:
            widget = Gtk.Switch(active=value, valign=Gtk.Align.CENTER)
            widget.connect('notify::active', lambda w, _: self.set_option(key, w.get_active()))
        widget.get_accessible().set_name(title)
        row.pack_end(widget, False, False, 0)
        self.controls[key] = widget
        parent.pack_start(row, False, False, 0)
        return widget

    def set_option(self, key, value):
        if self.controller.prefs[key] == value:
            return
        if not self.controller.update(key, value):
            self.sync()
        self.refresh()

    def sync(self):
        for key, widget in self.controls.items():
            if key in CHOICES:
                widget.set_active_id(self.controller.prefs[key])
            else:
                widget.set_active(self.controller.prefs[key])

    def refresh(self):
        draft, prefs = self.controller.draft, self.controller.prefs
        self.open_button.set_sensitive(bool(draft.text))
        self.undo_button.set_sensitive(bool(draft.undo_stack))
        self.controls['mixed'].set_sensitive(prefs['mode'] == 'smart')
        self.example.set_text(join('研究', 'AI models', prefs['mode'], prefs['mixed']))
        self.hint.set_text(KEYS[prefs['key']] + '　追加')
        self.hint.set_visible(prefs['enabled'])
        self.manual.set_visible(not prefs['enabled'])

    def _minimize(self, *_):
        self.iconify()
        return True
