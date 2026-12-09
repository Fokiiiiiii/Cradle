import re
import unittest
from pathlib import Path

MODS = Path(__file__).resolve().parents[2] / 'Mods'
FILES = ('arena-forge/XAscNet/XAscNetArenaForge.lua', 'arena-forge/XAscNet/XAscNetArenaForgeBoot.lua')
LANGS = ('en', 'ja', 'ko', 'zh-CN', 'zh-TW')
ENTRY = re.compile(r'(\w+)\s*=\s*\{((?:\s*(?:en|ja|ko|\["zh-CN"\]|\["zh-TW"\])\s*=\s*"(?:[^"\\]|\\.)*"\s*,?)+)\s*\}', re.S)
LANG = re.compile(r'(en|ja|ko|\["zh-CN"\]|\["zh-TW"\])\s*=\s*"((?:[^"\\]|\\.)*)"')
FORMAT = re.compile(r'%[-+ #0]*\d*(?:\.\d+)?[sdfx]')


def source(name):
    return (MODS / name).read_text(encoding='utf-8')


def entries(text):
    for key, body in ENTRY.findall(text):
        yield key, {lang.strip('[]"'): value for lang, value in LANG.findall(body)}


class ModTranslationTest(unittest.TestCase):
    def test_arena_forge_texts_have_every_language_and_the_same_format_arguments(self):
        found = {}
        for name in FILES:
            found.update(entries(source(name)))
        self.assertGreater(len(found), 100)
        for key, values in found.items():
            self.assertEqual(sorted(LANGS), sorted(values), key)
            expected = sorted(FORMAT.findall(values['en']))
            for lang in LANGS:
                self.assertEqual(expected, sorted(FORMAT.findall(values[lang])), f'{key} ({lang})')

    def test_every_translation_key_the_arena_forge_uses_exists(self):
        for name in FILES:
            text = source(name)
            known = {key for key, _ in entries(text)}
            used = set(re.findall(r'\btr\("([a-z0-9_]+)"\s*[,)]', text))
            self.assertEqual([], sorted(used - known), name)
        # Keys built from the random mode id.
        known = {key for key, _ in entries(source(FILES[0]))}
        for mode in ('balanced', 'boss_rush', 'swarm', 'chaos'):
            self.assertIn('rand_' + mode, known)

    def test_arena_forge_has_no_english_ui_text_left_in_calls(self):
        text = '\n'.join(source(name) for name in FILES)
        calls = re.findall(r'\b(?:showToast|showReply|addLog|actionButton|addCard|addDropdown|addInputField)\([^\n]*?"([A-Z][a-z]+[^"]*)"', text)
        self.assertEqual([], [call for call in calls if ' ' in call])
        for literal in ('or "CLEAR"', 't.text = "CLEAR TIME"', 'return "Always Open"', 'or "Arena Forge Clear"'):
            self.assertNotIn(literal, text)


if __name__ == '__main__':
    unittest.main()
