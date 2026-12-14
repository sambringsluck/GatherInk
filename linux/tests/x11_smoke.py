"""Integration test. Writes only to the CI job's isolated virtual X server."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time

if os.environ.get('GATHERINK_XVFB_TEST') != '1' or os.environ.get('GITHUB_ACTIONS') != 'true':
    sys.exit('This test is only intended for a dedicated GitHub Actions Xvfb display.')

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
temp = tempfile.TemporaryDirectory()
os.environ['XDG_CONFIG_HOME'] = temp.name
os.environ['XDG_SESSION_TYPE'] = 'x11'
os.environ['GDK_BACKEND'] = 'x11'

from gatherink import GatherInk, GLib, Gtk
from x11 import X11

failures = []


def fail_callback(_, exc, tb):
    sys.__excepthook__(type(exc), exc, tb)
    failures.append(exc)


def wait(condition, seconds=4):
    stop = time.monotonic() + seconds
    ctx = GLib.MainContext.default()
    while time.monotonic() < stop:
        while ctx.pending():
            ctx.iteration(False)
        if failures:
            raise failures[0]
        if condition():
            return
        time.sleep(.01)
    raise AssertionError('Timeout during GTK clipboard integration')


def delay(seconds=.12):
    stop = time.monotonic() + seconds
    wait(lambda: time.monotonic() >= stop)


def copy(text, selection='clipboard'):
    subprocess.run(['xclip', '-in', '-selection', selection], check=True, input=text.encode(),
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=3)
    delay()


def record(combo, confirm=True):
    # Drive the actual GTK key recorder, including cancellation and its modal event loop.
    def press():
        dialog = next(w for w in Gtk.Window.list_toplevels()
                      if w.get_visible() and w.get_title() == '录制追加快捷键')
        dialog.get_window().focus(0)
        dialog.get_display().sync()
        subprocess.run(['xdotool', 'key', combo, 'Return' if confirm else 'Escape'], check=True)
        return False

    def abort():
        for window in Gtk.Window.list_toplevels():
            if window.get_visible() and window.get_title() == '录制追加快捷键':
                window.response(Gtk.ResponseType.CANCEL)
        return False

    GLib.timeout_add(150, press)
    timeout = GLib.timeout_add_seconds(4, abort)
    app.window.record_shortcut()
    if GLib.MainContext.default().find_source_by_id(timeout):
        GLib.source_remove(timeout)
    delay()


sys.excepthook = fail_callback
app = GatherInk()
assert app.register(None)
app.activate()
wait(lambda: app.window is not None)
assert app.x11 and not app.prefs['enabled']
copy('We study')
assert not app.draft.text
app.read('begin')
wait(lambda: app.draft.text == 'We study')
copy('how')
app.read('manual')
wait(lambda: app.draft.text == 'We study how')
assert app.clipboard.wait_for_text() == 'We study how'
app.undo()
assert app.draft.text == 'We study'
assert app.update('enabled', True)
delay()
assert app.x11.keys
other = X11(lambda: None)
assert not other.bind('altc'), 'two grabs of the same key must conflict'
assert other.bind('insert')
assert not app.update('key', 'insert')
assert app.prefs['key'] == 'altc'
other.close()
copy('We study')
wait(lambda: app.draft.text == 'We study')
wait(lambda: app.bubble.get_visible())
assert not app.bubble.get_accept_focus()
copy('how memory', 'primary')
subprocess.run(['xdotool', 'key', 'Control_L+Alt_L+c'], check=True)
wait(lambda: app.draft.text == 'We study how memory')
delay()
assert app.draft.undo_stack == ['We study']
assert app.clipboard.wait_for_text() == 'We study how memory'
app.bubble.edit()
app.bubble.view.get_buffer().set_text('Discard this')
app.bubble.finish(False)
assert app.draft.text == 'We study how memory'
app.reopen()
app.bubble.view.get_buffer().set_text('We study memory')
app.bubble.finish(True)
delay()
assert app.clipboard.wait_for_text() == 'We study memory'
app.undo()
assert app.clipboard.wait_for_text() == 'We study how memory'
copy('New draft')
wait(lambda: app.draft.text == 'New draft')
assert not app.draft.undo_stack
record('Control_L+1')
assert app.prefs['key'] == 'Ctrl+1'
assert 'Ctrl+1' in app.path.read_text()
copy('custom', 'primary')
subprocess.run(['xdotool', 'key', 'Control_L+1'], check=True)
wait(lambda: app.draft.text == 'New draft custom')
record('Control_L+Shift_L+d', False)
assert app.prefs['key'] == 'Ctrl+1'
record('Control_L+Shift_L+d')
assert app.prefs['key'] == 'Ctrl+Shift+D'
other = X11(lambda: None)
assert other.bind('Ctrl+1')
assert not app.update('key', 'Ctrl+1')
assert app.prefs['key'] == 'Ctrl+Shift+D'
other.close()
copy('retained', 'primary')
subprocess.run(['xdotool', 'key', 'Control_L+Shift_L+d'], check=True)
wait(lambda: app.draft.text == 'New draft custom retained')
app.window.reset_shortcut()
assert app.prefs['key'] == 'altc'
assert app.update('enabled', False)
assert not app.draft.text
assert not app.x11.keys
assert 'New draft' not in app.path.read_text()
app.quit()
print('GTK, clipboard, X11 shortcut, edit, cancel, undo and privacy smoke test passed.')
