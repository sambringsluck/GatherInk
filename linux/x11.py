"""X11 selection ownership and one passive hotkey grab. No keyboard monitor."""
from Xlib import X, XK, display, error
from gi.repository import GLib
from core import binding


def xid(obj):
    return getattr(obj, 'id', 0)


class X11:
    def __init__(self, on_key):
        try:
            self.dpy = display.Display()
        except error.DisplayError as exc:
            raise OSError('无法打开 X11 显示器') from exc
        self.root = self.dpy.screen().root
        self.clip = self.dpy.intern_atom('CLIPBOARD')
        self.primary = self.dpy.intern_atom('PRIMARY')
        self.active = self.dpy.intern_atom('_NET_ACTIVE_WINDOW')
        self.keys = []
        self.on_key = on_key
        self.held = False
        self.release_at = None
        self.timer = None

    def owner(self, primary=False):
        return xid(self.dpy.get_selection_owner(self.primary if primary else self.clip))

    def active_window(self):
        prop = self.root.get_full_property(self.active, X.AnyPropertyType)
        return int(prop.value[0]) if prop is not None and len(prop.value) else 0

    def classes(self, number):
        if not number:
            return set()
        try:
            window = self.dpy.create_resource_object('window', number)
            return {name.casefold() for name in (window.get_wm_class() or []) if name}
        except (error.BadWindow, UnicodeError):
            return set()

    def application_names(self):
        # Read only class names and only when the user opens the app picker.
        prop = self.root.get_full_property(self.dpy.intern_atom('_NET_CLIENT_LIST'), X.AnyPropertyType)
        if prop is None:
            return []
        names = set()
        for number in prop.value[:512]:
            names.update(self.classes(int(number)))
        return sorted(name for name in names if name.isprintable() and not any(
            ch in name for ch in ',，') and 'gatherink' not in name)

    def bind(self, name):
        parsed = binding(name)
        if not parsed:
            return False
        sym, modifiers = parsed
        masks = {'Ctrl': X.ControlMask, 'Shift': X.ShiftMask, 'Alt': X.Mod1Mask}
        mask = sum(masks[m] for m in modifiers)
        code = self.dpy.keysym_to_keycode(XK.string_to_keysym(sym))
        if not code:
            return False
        num = self.dpy.keysym_to_keycode(XK.string_to_keysym('Num_Lock'))
        num_mask = next((1 << n for n, row in enumerate(self.dpy.get_modifier_mapping())
                         if num and num in row), 0)
        proposed = [(code, mask | mod) for mod in sorted({0, X.LockMask, num_mask, num_mask | X.LockMask})]
        if proposed == self.keys:
            return True
        # Request all combinations first. Leave the old binding intact on a conflict.
        pending = []
        for keycode, modifiers in proposed:
            catcher = error.CatchError(error.BadAccess)
            self.root.grab_key(keycode, modifiers, False, X.GrabModeAsync, X.GrabModeAsync,
                               onerror=catcher)
            pending.append(catcher)
        self.dpy.sync()
        if any(item.get_error() for item in pending):
            for (keycode, mods), catcher in zip(proposed, pending):
                if not catcher.get_error():
                    self.root.ungrab_key(keycode, mods)
            self.dpy.sync()
            return False
        self.unbind()
        self.keys = proposed
        self.timer = GLib.timeout_add(30, self.drain)
        return True

    def drain(self):
        while self.dpy.pending_events():
            event = self.dpy.next_event()
            if not self.keys or event.type not in (X.KeyPress, X.KeyRelease):
                continue
            if event.detail != self.keys[0][0]:
                continue
            if event.type == X.KeyRelease:
                self.held = False
                self.release_at = event.time
            else:
                # X11 auto-repeat sends a synthetic release/press pair with one timestamp.
                fresh = not self.held and event.time != self.release_at
                self.held = True
                if fresh:
                    self.on_key()
        return True

    def unbind(self):
        if self.timer is not None:
            GLib.source_remove(self.timer)
            self.timer = None
        for keycode, mods in self.keys:
            self.root.ungrab_key(keycode, mods)
        self.keys = []
        self.held = False
        self.release_at = None
        self.dpy.sync()

    def close(self):
        self.unbind()
        self.dpy.close()
