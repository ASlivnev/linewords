#!/usr/bin/env python3
"""
Готовит данные для HTML5-версии из словарей Unity-версии (Assets/Resources/Languages/<lang>/):

  src/data/<lang>.json       — маленький файл для старта: тексты UI, частоты букв, обучение,
                               слова для поля (board) и цели (targets);
  src/data/<lang>.defs.json  — толкования слов поля и целей; грузится в фоне после старта.

Запуск из корня репозитория:  python3 -I WordBuilderHTML5/tools/make_data.py
"""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Assets", "Resources", "Languages")
OUT = os.path.join(ROOT, "WordBuilderHTML5", "src", "data")
STOPLIST = os.path.join(os.path.dirname(os.path.abspath(__file__)), "target_stoplist.json")


def main():
    os.makedirs(OUT, exist_ok=True)
    manifest = json.load(open(os.path.join(SRC, "languages.json"), encoding="utf-8"))
    stoplist = json.load(open(STOPLIST, encoding="utf-8"))
    for lang in manifest["languages"]:
        language = json.load(open(os.path.join(SRC, lang, "language.json"), encoding="utf-8"))
        words = json.load(open(os.path.join(SRC, lang, "words.json"), encoding="utf-8"))

        defs = {e["w"]: e["d"] for e in words["words"]}
        board = words.get("common") or [e["w"] for e in words["words"]]
        # Цели — только частотные (список упорядочен по частоте) и без стоп-слов: имён, сленга, не начальных форм.
        rule = stoplist.get(lang, {})
        targets = words["targets"][: rule.get("max_targets") or None]
        stop = set(rule.get("words", []))
        targets = [w for w in targets if w not in stop]

        small = {
            "code": language["code"],
            "name": language["name"],
            "letters": {e["l"]: e["w"] for e in language["letters"]},
            "ui": {e["k"]: e["v"] for e in language["ui"]},
            "tutorial": language.get("tutorial"),
            "board": board,
            "targets": targets,
            "maxWordLength": max(len(w) for w in defs),
        }
        needed = set(board) | set(targets)
        definitions = {w: defs[w] for w in sorted(needed) if w in defs}

        with open(os.path.join(OUT, f"{lang}.json"), "w", encoding="utf-8") as f:
            json.dump(small, f, ensure_ascii=False, separators=(",", ":"))
        with open(os.path.join(OUT, f"{lang}.defs.json"), "w", encoding="utf-8") as f:
            json.dump(definitions, f, ensure_ascii=False, separators=(",", ":"))
        print(f"{lang}: board {len(board)}, targets {len(targets)}, definitions {len(definitions)}")

    with open(os.path.join(OUT, "languages.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, separators=(",", ":"))


if __name__ == "__main__":
    main()
