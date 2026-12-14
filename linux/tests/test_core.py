"""Offline regression tests. Never connects to the desktop or real clipboard."""
import itertools
import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from core import (Draft, KEYS, MAX_LENGTH, MODES, binding, key_label, shortcut, gap, ignore_app, ignore_targets, join,
                  position, preferences, touched, valid)


class TextTests(unittest.TestCase):
    def test_examples(self):
        examples = json.loads(Path(__file__).with_name('cases.json').read_text(encoding='utf-8'))
        self.assertEqual(len(examples), 99)
        for a, b, want, *args in examples:
            with self.subTest(a=a, b=b, args=args):
                self.assertEqual(join(a, b, *args), want)

    def test_preservation(self):
        fragments = ['', 'a', 'b', '你好', '测试2', '，', '3.', ' . ', '1', '\t', '\n',
                     '\r\n', '💬', '🍏a', '🧑‍🔬', 'https://a.test', 'e\u0301', '\u00a0', '\u200d', '🙂‍↕️']
        checks = 0
        for mode, mixed, a, b in itertools.product(MODES, (True, False), fragments, fragments):
            sep = gap(a, b, mode, mixed)
            self.assertIn(sep, ('', '\n', '\n\n', ' ', ',', ', '))
            self.assertEqual(join(a, b, mode, mixed), a + sep + b)
            if not a or not b or mode == 'raw' or (mode == 'smart' and (a[-1].isspace() or b[0].isspace())):
                self.assertEqual(sep, '')
            checks += 1
        self.assertEqual(checks, 4800)

    def test_invalid(self):
        for value in ('', ' \n ', None, 'bad\0text', 'a' * (MAX_LENGTH + 1)):
            self.assertFalse(valid(value))
        self.assertTrue(valid('A' * MAX_LENGTH))
        self.assertIsInstance(join('https://[invalid', 'https://b.test'), str)

    def test_multiline_urls(self):
        self.assertEqual(join('https://a.test', 'https://b.test'), 'https://a.test\nhttps://b.test')


class DraftTests(unittest.TestCase):
    def setUp(self):
        self.draft = Draft()
        self.prefs = preferences({})
        self.writes = []

    def write(self, value):
        self.writes.append(value)
        return True

    def test_edit_then_undo(self):
        self.draft.reset('We study')
        self.assertTrue(self.draft.append('how', self.write, self.prefs))
        self.draft.change('We test how', self.write)
        self.draft.append('memory', self.write, self.prefs)
        for _ in range(3):
            self.assertTrue(self.draft.undo(self.write))
        self.assertFalse(self.draft.undo(self.write))
        self.assertEqual(self.writes, ['We study how', 'We test how', 'We test how memory',
                                       'We test how', 'We study how', 'We study'])
        self.assertNotIn('study', repr(self.draft))

    def test_history_and_reset(self):
        self.draft.reset('x')
        for _ in range(29):
            self.draft.append('y', self.write, self.prefs)
        self.assertEqual(len(self.draft.undo_stack), 20)
        self.draft.reset('next')
        self.assertFalse(self.draft.undo(self.write))
        self.draft.reset()
        self.assertFalse(self.draft.text)

    def test_failed_write_preserves_history(self):
        self.draft.reset('copy')
        self.draft.append('again', self.write, self.prefs)
        self.assertFalse(self.draft.undo(lambda _: False))
        self.assertFalse(self.draft.append('secret', lambda _: False, self.prefs))
        self.assertEqual(self.draft.text, 'copy again')
        self.assertEqual(self.draft.undo_stack, ['copy'])
        self.assertFalse(self.draft.append('z' * MAX_LENGTH, self.write, self.prefs))
        self.assertEqual(self.writes, ['copy again'])

    def test_privacy_settings(self):
        self.assertTrue(ignore_targets(['text/plain', 'application/x-kde-passwordManagerHint']))
        self.assertTrue(ignore_targets(['x-special/gnome-copied-files']))
        self.assertFalse(ignore_targets(['UTF8_STRING', 'text/plain']))
        self.assertTrue(ignore_app(['KeePassXC']))
        self.assertTrue(ignore_app(['OpenOffice'], 'Firefox, office'))
        self.assertFalse(ignore_app(['Firefox']))
        settings = preferences({'key': 'bogus', 'enabled': 'true', 'text': 'secret', 'mask': True})
        self.assertFalse(settings['enabled'])
        self.assertTrue(settings['mask'])
        self.assertEqual(settings['key'], 'altc')
        self.assertNotIn('text', settings)

    def test_default_left_hand_shortcut_and_existing_preferences(self):
        self.assertEqual(KEYS[preferences({})['key']], 'Ctrl + Alt + C')
        self.assertEqual(list(KEYS), ['altc', 'insert', 'plus', 'numpad'])
        for binding in KEYS:
            self.assertEqual(preferences({'key': binding})['key'], binding)

    def test_custom_recording_and_labels(self):
        for symbol, held, want in [('1', ['Ctrl'], 'Ctrl+1'), ('D', ['Shift', 'Ctrl'], 'Ctrl+Shift+D'),
                                   ('a', ['Alt', 'Shift'], 'Alt+Shift+A'), ('F10', ['Ctrl'], 'Ctrl+F10'),
                                   ('c', ['Alt', 'Ctrl'], 'altc'), ('Insert', ['Shift', 'Ctrl'], 'insert')]:
            key = shortcut(symbol, held)
            self.assertEqual(key, want)
            self.assertEqual(preferences({'key': key})['key'], key)
            self.assertEqual(shortcut(*binding(key)), key)
        self.assertEqual(key_label('Ctrl+1'), 'Ctrl + 1')
        self.assertEqual(key_label('altc'), 'Ctrl + Alt + C')

    def test_reserved_and_invalid_keys(self):
        for key in ['Ctrl+C', 'Ctrl+V', 'Ctrl+X', 'Ctrl+Z', 'Ctrl+Y', 'Ctrl+A', 'Alt+F4',
                    'Ctrl+Shift+Z', 'Ctrl+Alt+F2', 'Ctrl+Ctrl+D', 'Super+Q', 'Shift+A',
                    'AltGr+1', 'Ctrl+F13', 'Ctrl+Escape', 'q', 'Ctrl+', 'Ctrl+v', None, 123]:
            self.assertIsNone(binding(key))
            self.assertEqual(preferences({'key': key})['key'], 'altc')

    def test_pointer_path_to_both_edges(self):
        for box in [(50, 35, 220, 40), (50, 122, 220, 40)]:
            for dest in [(55, box[1] + 18), (267, box[1] + 18)]:
                for step in range(101):
                    point = tuple(a + (b-a)*step/100 for a, b in zip((250, 100), dest))
                    self.assertTrue(touched(point, (250, 100), box))
            self.assertTrue(touched((80, 100), (250, 100), box))
            self.assertFalse(touched((500, 100), (250, 100), box))

    def test_window_bounds_and_bridge(self):
        screen = (-1280, 0, 1280, 900)
        for anchor, below in itertools.product([(-1278, 20), (-20, 10), (-700, 891)], (True, False)):
            x, y = position(anchor, (416, 144), screen, below)
            self.assertTrue(-1272 <= x <= -424)
            self.assertTrue(8 <= y <= 748)
        box = (100, 40, 200, 40)
        self.assertTrue(touched((150, 88), (200, 100), box))
        self.assertTrue(touched((200, 100), (200, 100), box))
        self.assertTrue(touched((130, 54), (200, 100), box))
        self.assertFalse(touched((12, 170), (200, 100), box))


if __name__ == '__main__':
    unittest.main()
