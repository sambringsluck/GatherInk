"""Exercise the clipboard state machine without importing GTK or touching a clipboard."""
from pathlib import Path
import json
import tempfile
from types import SimpleNamespace
from unittest import TestCase, mock
import importlib.util
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from core import Draft, preferences

fake_gi = SimpleNamespace(require_version=lambda *_: None)
gtk = SimpleNamespace(Application=object)
gdk = SimpleNamespace(Display=SimpleNamespace(get_default=lambda: SimpleNamespace(sync=lambda: None)))
glib = SimpleNamespace(timeout_add=lambda *_: None)
spec = importlib.util.spec_from_file_location('offline_controller', ROOT / 'gatherink.py')
module = importlib.util.module_from_spec(spec)
with mock.patch.dict(sys.modules, {
    'gi': fake_gi,
    'gi.repository': SimpleNamespace(Gtk=gtk, Gdk=gdk, GLib=glib),
    'settings': SimpleNamespace(Settings=object), 'bubble': SimpleNamespace(Bubble=object)
}):
    spec.loader.exec_module(module)


class Clipboard:
    def __init__(self):
        self.text = ''
        self.target = 'UTF8_STRING'
        self.pending = []
        self.writes = []

    def request_targets(self, callback):
        callback(self, [SimpleNamespace(name=lambda: self.target)])

    def request_text(self, callback):
        self.pending.append(callback)

    def deliver(self, text):
        self.text = text
        self.pending.pop(0)(self, text)

    def set_text(self, value, length):
        self.text = value
        self.writes.append(value)

    def wait_for_text(self):
        return self.text


class ControllerTests(TestCase):
    def setUp(self):
        app = self.app = object.__new__(module.GatherInk)
        app.prefs = preferences({'enabled': True})
        app.generation = 0
        app.writing = app.busy = False
        app.ours = None
        app.note = mock.Mock()
        app.window = mock.Mock()
        app.bubble = mock.Mock(editing=False)
        app.clipboard = Clipboard()
        app.primary = Clipboard()
        app.draft = Draft()
        app.x11 = mock.Mock()
        app.x11.owner.side_effect = lambda primary=False: 22 if primary else 11
        app.x11.active_window.return_value = 33
        app.x11.classes.return_value = {'browser'}

    def test_first_copy_is_read_only_and_own_write_not_recaptured(self):
        app = self.app
        app.owner_changed(None, None)
        app.clipboard.deliver('First')
        self.assertEqual(app.clipboard.writes, [])
        app.read('primary')
        app.primary.deliver('second')
        self.assertEqual(app.clipboard.writes, ['First second'])
        app.owner_changed(None, None)
        self.assertEqual(app.draft.undo_stack, ['First'])
        app.undo()
        self.assertEqual(app.clipboard.writes, ['First second', 'First'])

    def test_new_copy_wins_race(self):
        app = self.app
        app.draft.reset('First')
        app.read('primary')
        app.owner_changed(None, None)
        app.clipboard.deliver('Latest')
        app.primary.deliver('Stale')
        self.assertEqual(app.draft.text, 'Latest')
        self.assertFalse(app.clipboard.writes)

    def test_skips_sensitive_without_requesting_text(self):
        app = self.app
        app.draft.reset('Old draft')
        app.clipboard.target = 'application/x-kde-passwordManagerHint'
        app.owner_changed(None, None)
        self.assertFalse(app.draft.text)
        self.assertFalse(app.clipboard.pending)
        app.x11.classes.return_value = {'keepassxc'}
        app.clipboard.target = 'UTF8_STRING'
        app.owner_changed(None, None)
        self.assertFalse(app.clipboard.pending)

    def test_mismatched_or_changed_source_stops_append(self):
        app = self.app
        app.draft.reset('First')
        app.x11.classes.side_effect = lambda owner: {'writer'} if owner == 22 else {'browser'}
        app.read('primary')
        self.assertFalse(app.primary.pending)
        app.x11.classes.side_effect = None
        app.read('primary')
        app.x11.active_window.return_value = 99
        app.primary.deliver('Stale')
        self.assertFalse(app.clipboard.writes)
        self.assertEqual(app.draft.text, 'First')

    def test_editing_and_recording_protect_draft(self):
        app = self.app
        app.draft.reset('Editing')
        app.bubble.editing = True
        app.owner_changed(None, None)
        self.assertEqual(app.draft.text, 'Editing')
        app.bubble.editing = False
        app.window.recording = True
        app.read('primary')
        self.assertFalse(app.primary.pending)

    def test_custom_key_persistence_and_conflict(self):
        app = self.app
        app.handler = 1
        with tempfile.TemporaryDirectory() as folder:
            app.path = Path(folder) / 'prefs.json'
            app.x11.bind.return_value = True
            self.assertTrue(app.update('key', 'Ctrl+1'))
            self.assertEqual(preferences(json.loads(app.path.read_text()))['key'], 'Ctrl+1')
            app.x11.bind.return_value = False
            self.assertFalse(app.update('key', 'Ctrl+Shift+D'))
            self.assertFalse(app.update('key', 'Ctrl+C'))
            self.assertEqual(app.prefs['key'], 'Ctrl+1')
            self.assertEqual(preferences(json.loads(app.path.read_text()))['key'], 'Ctrl+1')
            app.prefs['enabled'] = False
            app.x11.bind.return_value = True
            self.assertTrue(app.update('key', 'altc'))
            app.x11.unbind.assert_called_once()
            app.x11 = None
            self.assertFalse(app.update('key', 'Ctrl+1'))

    def test_manual_mode_reads_only_on_direct_actions(self):
        app = self.app
        app.x11 = None
        app.prefs['enabled'] = False
        app.owner_changed(None, None)
        self.assertFalse(app.clipboard.pending)
        app.read('begin')
        app.clipboard.deliver('Hello')
        app.read('manual')
        app.clipboard.deliver('world')
        self.assertEqual(app.clipboard.writes, ['Hello world'])
        app.clear()
        self.assertFalse(app.draft.text)
        self.assertEqual(app.clipboard.text, 'Hello world')
