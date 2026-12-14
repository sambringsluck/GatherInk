"""Gtk preferences and the always-available, foreground clipboard controls."""
from gi.repository import Gdk, Gtk
from core import CHOICES, DEFAULTS, KEYS, join, key_label, shortcut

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
        self.recording = False
        self.syncing = False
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
        customize = Gtk.Box(spacing=8)
        customize.pack_start(button('录制快捷键', self.record_shortcut, True), False, False, 0)
        customize.pack_start(button('恢复默认', self.reset_shortcut), False, False, 0)
        customize.set_sensitive(bool(controller.x11))
        keys.pack_start(customize, False, False, 0)
        explanation = ('仅在 X11 开启自动收集后生效。可录制 Ctrl + 1 等左手组合。'
                       '快捷键可能与浏览器、AltGr 输入或应用内操作冲突，请在常用应用中试按。'
                       if controller.x11 else
                       '当前无法使用 X11 全局键。Wayland 不支持录制和注册追加键，'
                       '请在下方点击「开始新稿」或「追加剪贴板」。')
        keys.pack_start(label(explanation, 'minor'), False, False, 0)

        mode = page('join', '拼接')
        self.option(mode, 'mode', '分隔方式')
        self.option(mode, 'mixed', '中英文之间补空格')
        mode.pack_start(label('拼接「研究」与「AI models」', 'minor'), False, False, 0)
        self.example = label('', 'sample')
        mode.pack_start(self.example, False, False, 0)
        mode.pack_start(label('设置仅影响下一次追加，原文中的空格和换行全部保留。', 'minor'), False, False, 0)

        privacy = page('privacy', '隐私')
        self.option(privacy, 'mask', '隐藏浮窗中的文字预览')
        privacy.pack_start(label('跳过这些应用中的复制内容'), False, False, 0)
        info = ('从打开的应用中选择，或填写应用的英文名称。多个名称用逗号分隔。'
                if controller.x11 else '当前仅支持手动收集。Wayland 无法识别复制内容来自哪个应用。')
        privacy.pack_start(label(info, 'minor'), False, False, 0)
        exclude = Gtk.Entry(max_length=512, placeholder_text='例如 Firefox, Chromium')
        exclude.set_text(controller.prefs['exclude'])
        exclude.set_sensitive(bool(controller.x11))
        exclude.connect('changed', lambda entry: controller.update('exclude', entry.get_text()))
        exclude_row = Gtk.Box(spacing=8)
        exclude_row.pack_start(exclude, True, True, 0)
        exclude_row.pack_end(button('选择应用…', lambda: self.pick_app(exclude)), False, False, 0)
        exclude_row.set_sensitive(bool(controller.x11))
        privacy.pack_start(exclude_row, False, False, 0)
        privacy.pack_start(label('隐藏预览仍会收集文字。拾文有时无法识别来源，复制密码前请先关闭自动收集。'
                                 '清空后无法撤销，系统剪贴板和已粘贴的内容不变。', 'minor'), False, False, 0)
        self.clear_button = button('清空暂存文字和撤销记录', controller.clear_confirm)
        privacy.pack_start(self.clear_button, False, False, 0)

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

    def pick_app(self, entry):
        names = self.controller.x11.application_names()
        if not names:
            self.controller.note('没有找到应用。请先打开目标应用，或直接填写名称。')
            return
        dialog = Gtk.Dialog(title='选择要跳过的应用', transient_for=self, modal=True)
        dialog.add_button('取消', Gtk.ResponseType.CANCEL)
        dialog.add_button('添加', Gtk.ResponseType.OK)
        box = dialog.get_content_area()
        box.set_border_width(16)
        choices = Gtk.ComboBoxText()
        for name in names:
            choices.append_text(name)
        choices.set_active(0)
        box.pack_start(choices, False, False, 0)
        dialog.show_all()
        if dialog.run() == Gtk.ResponseType.OK:
            name = choices.get_active_text()
            existing = [n.strip() for n in entry.get_text().replace('，', ',').split(',') if n.strip()]
            if name and name not in {n.casefold() for n in existing}:
                value = ', '.join(existing + [name])
                if len(value) <= 512:
                    entry.set_text(value)
                else:
                    self.controller.note('列表已满，请删除不再需要的应用。')
        dialog.destroy()

    def reset_shortcut(self):
        self.set_option('key', DEFAULTS['key'])
        self.sync()

    def record_shortcut(self):
        if not self.controller.x11 or self.recording:
            return
        dialog = Gtk.Dialog(title='录制追加快捷键', transient_for=self, modal=True)
        dialog.add_button('取消', Gtk.ResponseType.CANCEL)
        save = dialog.add_button('保存', Gtk.ResponseType.OK)
        save.set_sensitive(False)
        content = dialog.get_content_area()
        content.set_border_width(18)
        content.set_spacing(12)
        content.pack_start(label('按下新组合键', 'heading'), False, False, 0)
        preview = label('等待按键…', 'sample')
        content.pack_start(preview, False, False, 0)
        hint = label('按住 Ctrl 或 Alt，再按字母、数字或 F1–F12。'
                     '可同时按 Shift。按 Esc 取消，按 Enter 保存。', 'minor')
        content.pack_start(hint, False, False, 0)
        candidate = None

        def capture(_dialog, event):
            nonlocal candidate
            if event.keyval == Gdk.KEY_Escape:
                dialog.response(Gtk.ResponseType.CANCEL)
                return True
            if event.keyval in (Gdk.KEY_Return, Gdk.KEY_KP_Enter):
                if candidate:
                    dialog.response(Gtk.ResponseType.OK)
                return True
            if getattr(event, 'is_modifier', False):
                return True
            flags = Gdk.ModifierType
            mods = [name for name, flag in [('Ctrl', flags.CONTROL_MASK), ('Alt', flags.MOD1_MASK),
                                            ('Shift', flags.SHIFT_MASK)] if event.state & flag]
            # Translate the unshifted base key, so Ctrl+Shift+1 is not stored as '!'.
            keymap = Gdk.Keymap.get_for_display(self.get_display())
            ok, keyval, _, _, _ = keymap.translate_keyboard_state(
                event.hardware_keycode, flags(0), event.group)
            symbol = Gdk.keyval_name(keyval if ok else event.keyval)
            try:
                if event.state & (flags.MOD4_MASK | flags.MOD5_MASK | flags.SUPER_MASK):
                    raise ValueError('请勿使用 Super 或 AltGr。')
                candidate = shortcut(symbol, mods)
                preview.set_text(key_label(candidate))
            except ValueError as exc:
                candidate = None
                preview.set_text(str(exc))
            save.set_sensitive(candidate is not None)
            return True

        def current_key():
            nonlocal candidate
            if dialog.is_active():
                candidate = self.controller.prefs['key']
                preview.set_text(key_label(candidate))
                save.set_sensitive(True)

        dialog.connect('key-press-event', capture)
        previous = self.controller.x11.on_key
        self.controller.x11.on_key = current_key
        self.recording = True
        try:
            dialog.show_all()
            response = dialog.run()
        finally:
            self.controller.x11.on_key = previous
            self.recording = False
            dialog.destroy()
        if response == Gtk.ResponseType.OK and candidate:
            self.set_option('key', candidate)
            self.sync()

    def option(self, parent, key, title):
        value = self.controller.prefs[key]
        row = Gtk.Box(spacing=8)
        row.pack_start(label(title), True, True, 0)
        if key in CHOICES:
            widget = Gtk.ComboBoxText()
            for code, name in CHOICES[key].items():
                widget.append(code, name)
            if key == 'key' and value not in KEYS:
                widget.append(value, '自定义　' + key_label(value))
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
        if self.syncing or value is None or self.controller.prefs[key] == value:
            return
        if not self.controller.update(key, value):
            self.sync()
        self.refresh()

    def sync(self):
        self.syncing = True
        try:
            for key, widget in self.controls.items():
                value = self.controller.prefs[key]
                if key == 'key':
                    widget.remove_all()
                    for code, title in KEYS.items():
                        widget.append(code, title)
                    if value not in KEYS:
                        widget.append(value, '自定义　' + key_label(value))
                if key in CHOICES:
                    widget.set_active_id(value)
                else:
                    widget.set_active(value)
        finally:
            self.syncing = False

    def refresh(self):
        draft, prefs = self.controller.draft, self.controller.prefs
        self.open_button.set_sensitive(bool(draft.text))
        self.clear_button.set_sensitive(bool(draft.text))
        self.undo_button.set_sensitive(bool(draft.undo_stack))
        self.controls['mixed'].set_sensitive(prefs['mode'] == 'smart')
        self.example.set_text(join('研究', 'AI models', prefs['mode'], prefs['mixed']))
        self.hint.set_text(key_label(prefs['key']) + '　追加')
        self.hint.set_visible(prefs['enabled'])
        self.manual.set_visible(not prefs['enabled'])

    def _minimize(self, *_):
        self.iconify()
        return True
