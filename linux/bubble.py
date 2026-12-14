"""A non-activating X11 preview. Only the explicit edit action requests focus."""
from time import monotonic
from gi.repository import Gtk, Gdk, GLib, Pango

from core import position, touched


def pointer():
    display = Gdk.Display.get_default()
    _, x, y = display.get_default_seat().get_pointer().get_position()
    return x, y


class Bubble(Gtk.Window):
    def __init__(self, controller):
        super().__init__(type=Gtk.WindowType.TOPLEVEL, title='编辑暂存文字')
        self.controller = controller
        self.set_name('bubble')
        self.set_decorated(False)
        self.set_resizable(False)
        self.set_skip_taskbar_hint(True)
        self.set_skip_pager_hint(True)
        self.set_focus_on_map(False)
        self.set_keep_above(True)
        self.set_type_hint(Gdk.WindowTypeHint.UTILITY)
        self.editing = self.composing = False
        self.timer = None
        self.anchor = None

        row = Gtk.Box(spacing=3)
        row.set_border_width(5)
        self.add(row)
        self.preview = Gtk.Button()
        self.preview.set_relief(Gtk.ReliefStyle.NONE)
        self.preview.set_tooltip_text('点击编辑暂存文字')
        self.preview.connect('clicked', lambda *_: self.edit())
        self.label = Gtk.Label(xalign=0, single_line_mode=True, ellipsize=Pango.EllipsizeMode.START)
        self.preview.add(self.label)
        row.pack_start(self.preview, True, True, 0)

        self.view = Gtk.TextView(wrap_mode=Gtk.WrapMode.WORD_CHAR, left_margin=6,
                                 right_margin=4, top_margin=4, bottom_margin=4)
        self.view.get_accessible().set_name('编辑暂存文字')
        self.view.connect('preedit-changed', self._preedit)
        self.view.connect('key-press-event', self._key)
        self.scroll = Gtk.ScrolledWindow()
        self.scroll.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        self.scroll.set_min_content_height(30)
        self.scroll.set_max_content_height(144)
        self.scroll.set_propagate_natural_height(True)
        self.scroll.add(self.view)
        row.pack_start(self.scroll, True, True, 0)

        close = Gtk.Button(label='×', relief=Gtk.ReliefStyle.NONE)
        close.set_can_focus(False)
        close.set_size_request(28, 28)
        close.set_valign(Gtk.Align.START)
        close.set_tooltip_text('收起并保留文字')
        close.get_accessible().set_name('收起并保留文字')
        close.connect('clicked', lambda *_: self.finish(True))
        row.pack_end(close, False, False, 0)
        row.show_all()
        self.scroll.hide()
        self.connect('delete-event', self._delete)
        self.connect('focus-out-event', self._blur)
        self.connect('size-allocate', self._place)

    def _preedit(self, _view, text):
        self.composing = bool(text)

    def _key(self, _view, event):
        if self.composing:
            return False
        if event.keyval == Gdk.KEY_Escape:
            self.finish(False)
            return True
        if event.keyval in (Gdk.KEY_Return, Gdk.KEY_KP_Enter):
            if event.state & Gdk.ModifierType.SHIFT_MASK:
                return False
            self.finish(True)
            return True
        return False

    def _blur(self, *_):
        if self.editing:
            self.finish(True)
        return False

    def _delete(self, *_):
        self.finish(True)
        return True

    def _place(self, _window, alloc):
        if not self.anchor or alloc.width <= 1:
            return
        display = Gdk.Display.get_default()
        area = display.get_monitor_at_point(*self.anchor).get_workarea()
        xy = position(self.anchor, (alloc.width, alloc.height),
                      (area.x, area.y, area.width, area.height),
                      self.controller.prefs['position'] == 'down')
        if xy != self.last_location:
            self.move(*xy)
            self.last_location = xy

    def preview_text(self, action, manual=False):
        self.dismiss()
        if not self.controller.draft.text:
            return
        prefs = self.controller.prefs
        text = action if prefs['mask'] else self.controller.draft.text[-512:]
        self.label.set_text(text.replace('\n', ' ↵ ').replace('\r', ''))
        width = self.label.create_pango_layout(self.label.get_text()).get_pixel_size()[0]
        self.preview.set_size_request(min(370, max(138, width + 16)), -1)
        self.preview.show()
        self.set_accept_focus(False)
        self.last_location = None
        self.anchor = pointer() if self.controller.x11 else None
        if self.anchor:
            self.move(*self.anchor)
        else:
            self.set_transient_for(self.controller.window)
            self.set_position(Gtk.WindowPosition.CENTER_ON_PARENT)
        self.show()
        self.leave_at = None
        self.last_hover = monotonic()
        self.source = self.controller.x11.active_window() if self.anchor else None
        if self.anchor:
            self.timer = GLib.timeout_add(30, self._track)
        if manual and not self.anchor:
            self.edit()

    def _track(self):
        if self.editing or not self.get_visible():
            self.timer = None
            return False
        now = monotonic()
        mode = self.controller.prefs['dismiss']
        where = pointer()
        bounds = tuple(self.get_position()) + tuple(self.get_size())
        if mode == 'move':
            if touched(where, self.anchor, bounds):
                self.leave_at = None
            elif self.leave_at is None:
                self.leave_at = now
        elif mode == 'time':
            x, y, w, h = bounds
            hovering = x <= where[0] <= x + w and y <= where[1] <= y + h
            if hovering or (where != self.anchor and touched(where, self.anchor, bounds)):
                self.last_hover = now
        source_changed = self.source and self.controller.x11.active_window() != self.source
        if (source_changed or (self.leave_at is not None and now - self.leave_at >= .130)
                or (mode == 'time' and now - self.last_hover >= 5)):
            self.timer = None
            self.dismiss()
            return False
        return True

    def edit(self):
        if self.editing or not self.controller.draft.text:
            return
        self.stop_timer()
        self.editing = True
        self.set_accept_focus(True)
        self.preview.hide()
        self.scroll.set_size_request(362, -1)
        self.scroll.show()
        buf = self.view.get_buffer()
        buf.set_text(self.controller.draft.text)
        buf.place_cursor(buf.get_end_iter())
        self.present()
        self.view.grab_focus()
        self.view.scroll_mark_onscreen(buf.get_insert())

    def finish(self, save):
        value = None
        if self.editing and save:
            buf = self.view.get_buffer()
            value = buf.get_text(*buf.get_bounds(), True)
        self.dismiss()
        if value is not None and value != self.controller.draft.text:
            self.controller.edited(value)

    def stop_timer(self):
        if self.timer is not None:
            GLib.source_remove(self.timer)
            self.timer = None

    def dismiss(self):
        self.stop_timer()
        self.editing = self.composing = False
        self.anchor = None
        self.hide()
        self.label.set_text('')
        self.view.get_buffer().set_text('')
        self.scroll.hide()
