"""Build the Unity legacy Text table. Install arabic-reshaper and python-bidi."""
from pathlib import Path
import argparse
import json
import re
import subprocess
import arabic_reshaper
from bidi.algorithm import get_display

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Tools/GameLanguages.tsv"
PROJECT = ROOT / "Assets/_Project"
OUTPUT = PROJECT / "Resources/GameLanguages.txt"
CODES = "en id es ar vi fr th pt tr ru ja de it ro ms zh-CN ko uk az zh-TW pl nl el bg my hu he hr sv".split()


def display(value, code):
    if code == "ar":
        return get_display(arabic_reshaper.reshape(value))
    if code == "he":
        return get_display(value)
    return value


def validate(rows):
    if rows[0] != CODES:
        raise ValueError("Language order or count changed")
    keys = set()
    for n, row in enumerate(rows, 1):
        if len(row) != len(CODES) or not all(v.strip() for v in row):
            raise ValueError(f"Row {n} needs 29 nonempty translations")
        if n <= 2:
            continue
        key = row[0].casefold()
        if key in keys:
            raise ValueError(f"Duplicate key {key}")
        keys.add(key)
        for code, value in zip(CODES, row):
            for text in [value, display(value, code)]:
                if re.search(r"[{}]", re.sub(r"\{[012]\}", "", text)):
                    raise ValueError(f"Invalid format string {n} {code}")
                if sorted(re.findall(r"\{\d+\}", text)) != sorted(re.findall(r"\{\d+\}", key)):
                    raise ValueError(f"Placeholder mismatch {n} {code}")
            if row[0] == "Comment add" and not re.search(r"\badd\b", value):
                raise ValueError(f"Missing add command {n} {code}")
    refs = set()
    for source in (PROJECT / "Scripts").rglob("*.cs"):
        text = source.read_text(encoding="utf-8-sig")
        refs.update(re.findall(r'GameLanguage\.T\("([^"]+)"', text))
        if source.name == "SheepHud.Intro.cs":
            refs.update(re.findall(r',\d,"([^"]+)"\)', text.split("};")[0]))
        if source.name == "ToyGiftQueue.cs":
            refs.update(re.findall(r'"([^"]+)"', text.split("string[] Effects = {")[1].split("}")[0]))
    for prefab in [PROJECT / "HunterStartPage/Prefabs/HunterStartPageUI.prefab",
                   PROJECT / "Resources/HunterHUD/HunterGameplayHUD.prefab"]:
        for raw in re.findall(r"^  m_Text: (.+)$", prefab.read_text(encoding="utf-8"), re.M):
            value = raw.strip("' ")
            if value.startswith('"') and '\\u' in value and prefab.name == "HunterGameplayHUD.prefab":
                # The HUD stores a Chinese editor preview. Match its localized caption or countdown.
                preview = json.loads(value)
                if any(re.fullmatch(re.escape(row[15]).replace(r"\{0\}", r"\d+"), preview) for row in rows[2:]):
                    continue
            # Key prompts, names and gift preview data are replaced at runtime.
            if value.startswith("WASD:") or value in {
                "Mia", "sent Bubble x10", "CATCH", "RUN", "QUIT GAME?", "3s"
            }:
                continue
            if any(char.isalpha() for char in value):
                refs.add(value)
    missing = sorted(k for k in refs if k.casefold() not in keys)
    if missing:
        raise ValueError(f"Untranslated keys {missing}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--base", help="Compare source text edits against this Git revision")
    args = parser.parse_args()
    rows = [line.split("\t") for line in SOURCE.read_text(encoding="utf-8-sig").splitlines()]
    validate(rows)
    if args.base:
        old = subprocess.run(["git","show",args.base+":Tools/GameLanguages.tsv"],cwd=ROOT,capture_output=True)
        if old.returncode == 0:
            previous = [line.split("\t") for line in old.stdout.decode().splitlines()][2:]
            for before, after in zip(previous, rows[2:]):
                if before[0] != after[0] and before[1:] == after[1:]:
                    raise ValueError(f"English edited without updating translations: {after[0]}")
    result = "".join("\t".join(display(v,c) for c,v in zip(CODES,row))+"\n" for row in rows)
    if args.write:
        OUTPUT.write_bytes(result.encode())
    if OUTPUT.read_text(encoding="utf-8") != result:
        raise ValueError("Stale Unity resources. Run Tools/localization.py --write")
    print(f"Validated {len(rows)-2} entries in {len(CODES)} languages")


if __name__ == "__main__":
    main()
