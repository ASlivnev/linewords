#!/usr/bin/env python3
"""
Урезает шрифт Nunito Black (OFL) до символов, которые встречаются в игре (латиница, кириллица, знаки
из толкований), и сохраняет в WOFF — так шрифт весит в несколько раз меньше и грузится быстрее.

Запуск из корня репозитория:  python3 -I WordBuilderHTML5/tools/make_font.py
Нужен fontTools (pip install fonttools).
"""
import glob
import os

from fontTools import subset

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Assets", "Resources", "Fonts", "Nunito-Black.ttf")
DATA = os.path.join(ROOT, "WordBuilderHTML5", "src", "data")
OUT = os.path.join(ROOT, "WordBuilderHTML5", "src", "fonts", "nunito-black.woff")


def main():
    chars = set(range(0x20, 0x7F)) | set(range(0xA0, 0x100)) | set(range(0x400, 0x460))
    chars |= {ord(c) for c in "«»—–…№×·•‘’“”−€₽"}
    for f in glob.glob(os.path.join(DATA, "*.json")):
        chars |= {ord(c) for c in open(f, encoding="utf-8").read() if ord(c) >= 0x20}

    options = subset.Options()
    options.flavor = "woff"  # woff2 требует brotli; woff (zlib) поддерживают все браузеры
    options.layout_features = ["kern", "liga"]
    options.name_IDs = ["*"]  # сохраняем имена и лицензию OFL
    options.notdef_outline = True
    font = subset.load_font(SRC, options)
    sub = subset.Subsetter(options)
    sub.populate(unicodes=sorted(chars))
    sub.subset(font)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    subset.save_font(font, OUT, options)
    print(f"{OUT}: {os.path.getsize(OUT)} bytes (source {os.path.getsize(SRC)})")


if __name__ == "__main__":
    main()
