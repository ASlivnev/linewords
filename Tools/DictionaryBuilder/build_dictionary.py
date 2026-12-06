#!/usr/bin/env python3
"""
Собирает words.json для игры из выгрузки Викисловаря (wiktextract / kaikki.org).

Источник (русский Викисловарь, ~270 МБ):
  https://kaikki.org/ruwiktionary/raw-wiktextract-data.jsonl.gz
Частотный список (для выбора целевых слов, необязательно):
  https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/ru/ru_50k.txt

Пример:
  python3 -I build_dictionary.py --input ru.jsonl.gz --freq ru_50k.txt \
      --out ../../Assets/Resources/Languages/ru/words.json

Для другого языка (например, английского) нужен свой профиль в PROFILES
(алфавит, пометы для отсева) и соответствующая выгрузка Викисловаря.
"""
import argparse
import gzip
import json
import os
import re
import sys
from collections import Counter

PROFILES = {
    "ru": {
        "lang_code": "ru",
        "alphabet": set("АБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЬЫЭЮЯ"),  # без Ъ и Ё (Ё -> Е)
        "normalize": lambda w: w.upper().replace("Ё", "Е"),
        # Пометы в начале толкования, при которых значение отбрасывается.
        "bad_labels": re.compile(
            r"\b(устар|истор|диал|обл|обсц|вульг|бран|груб|прост|жарг|арго|нецен|"
            r"старин|церк|поэт|книжн|рег|офен|крим|сленг|мол|спец)\.", re.I),
        # Категории значения, при которых оно отбрасывается.
        "bad_categories": re.compile(
            r"(Устаревш|Историзм|Диалектизм|Обсценн|Нецензурн|Вульгаризм|Бранн|Грубые|Жаргонизм|"
            r"Сленг|Просторечн|Аббревиатур|Цензурированные|Оскорбит|Уничижит|Матерн|Эвфемизм|"
            r"Пренебрежительн|Унизительн|Криминальн|Наркоман|Регионализм)", re.I),
        "bad_word_categories": re.compile(
            r"(Аббревиатур|Сокращения|Обсценн|Нецензурн|Вульгаризм|Бранн|Матерн|Оскорбит|"
            r"Pluralia tantum|Имена собственные|Топоним)", re.I),
        "form_of": re.compile(r"^(форма|мн\. ч\.|уменьш\.|увелич\.|ласк\.|то же, что|к\s|от\s)", re.I),
        # Слова, нежелательные как цель раунда, даже если они есть в словаре.
        "target_stoplist": {"МИСТЕР", "МИСС", "МИССИС", "СЭР", "ЧЕРТ", "МОЧА", "ШАНЕЛЬ", "КОСЯК", "ПОДЛЕЦ", "СПЕЦ",
                            "СЕБЯ", "ДЖЕК", "ДРУГОЕ", "ДЕТКА", "УБИЙЦА", "МАДАМ", "ЛЕДИ", "ПРИВЕТ"},
        "blocklist": "ru_blocklist.txt",
    },
}

STRESS = re.compile("[̀́]")
LEADING_LABELS = re.compile(r"^(?:[a-zа-яё\-]{2,12}\.\s*,?\s*)+", re.I)
SPACES = re.compile(r"\s+")


def clean_gloss(gloss: str) -> str:
    g = STRESS.sub("", gloss)
    g = LEADING_LABELS.sub("", g).strip(" ;,")
    g = SPACES.sub(" ", g)
    return g


def shorten(text: str, limit: int) -> str:
    if len(text) <= limit:
        return text
    for sep in ("; ", ". ", ", "):
        i = text.rfind(sep, 0, limit)
        if i > limit // 3:
            return text[:i]
    i = text.rfind(" ", 0, limit)
    return text[: i if i > 0 else limit] + "…"


def pick_definition(entry, profile):
    for sense in entry.get("senses", []):
        if "form_of" in sense or "alt_of" in sense:
            continue
        tags = set(sense.get("tags", []))
        if tags & {"obsolete", "dialectal", "vulgar", "offensive", "archaic", "form-of", "abbreviation"}:
            continue
        if any(profile["bad_categories"].search(c) for c in sense.get("categories", [])):
            continue
        glosses = sense.get("glosses") or []
        if not glosses:
            continue
        raw = STRESS.sub("", glosses[0])
        if profile["bad_labels"].search(raw[:60]):
            continue
        gloss = clean_gloss(raw)
        if len(gloss) < 3 or profile["form_of"].search(gloss):
            continue
        return gloss[0].upper() + gloss[1:]
    return None


def load_freq(path, normalize, top):
    ranks = {}
    if not path:
        return ranks
    with open(path, encoding="utf-8") as f:
        for i, line in enumerate(f):
            if i >= top:
                break
            parts = line.split()
            if parts:
                ranks.setdefault(normalize(parts[0]), i)
    return ranks


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--input", required=True, help="raw-wiktextract-data.jsonl(.gz)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--lang", default="ru")
    ap.add_argument("--freq", help="частотный список 'слово count'")
    ap.add_argument("--min-len", type=int, default=3)
    ap.add_argument("--max-len", type=int, default=6)
    ap.add_argument("--def-limit", type=int, default=180)
    ap.add_argument("--target-top", type=int, default=15000, help="цели — только из N самых частотных слов")
    ap.add_argument("--require-freq-top", type=int, default=0,
                    help="если > 0, в словарь попадают только слова из N самых частотных")
    args = ap.parse_args()

    profile = PROFILES[args.lang]
    normalize = profile["normalize"]
    freq_all = load_freq(args.freq, normalize, 10**9)
    blocklist = set()
    if profile.get("blocklist"):
        path = os.path.join(os.path.dirname(os.path.abspath(__file__)), profile["blocklist"])
        with open(path, encoding="utf-8") as f:
            blocklist = {normalize(l.strip()) for l in f if l.strip() and not l.startswith("#")}

    words = {}
    other_pos = set()  # слова, которые бывают и другими частями речи (ЕСТЬ, ЗНАТЬ, ПЕРЕД…)
    stats = Counter()
    opener = gzip.open if args.input.endswith(".gz") else open
    with opener(args.input, "rt", encoding="utf-8") as f:
        for line in f:
            if '"lang_code": "%s"' % profile["lang_code"] not in line:
                continue
            e = json.loads(line)
            if e.get("lang_code") != profile["lang_code"]:
                continue
            if e.get("pos") != "noun":
                if e.get("word"):
                    other_pos.add(normalize(e["word"]))
                continue
            stats["nouns"] += 1
            raw = e.get("word", "")
            if not raw or raw[0].isupper() or not raw.isalpha():
                continue
            w = normalize(raw)
            if not (args.min_len <= len(w) <= args.max_len) or any(ch not in profile["alphabet"] for ch in w):
                continue
            stats["length_ok"] += 1
            if w in blocklist:
                stats["blocklist"] += 1
                continue
            if any(profile["bad_word_categories"].search(c) for c in e.get("categories", [])):
                stats["bad_word_category"] += 1
                continue
            if args.require_freq_top and freq_all.get(w, 10**9) >= args.require_freq_top:
                continue
            d = pick_definition(e, profile)
            if not d:
                stats["no_definition"] += 1
                continue
            if w not in words:
                words[w] = shorten(d, args.def_limit)

    rank = lambda w: freq_all.get(w, 10**9)
    ordered = sorted(words, key=lambda w: (rank(w), w))
    targets = [w for w in ordered
               if rank(w) < args.target_top and len(w) >= 4
               and w not in other_pos and w not in profile["target_stoplist"]]

    out = {
        "source": "Wiktionary (CC BY-SA 4.0) via wiktextract / kaikki.org",
        "words": [{"w": w, "d": words[w]} for w in ordered],
        "targets": targets,
    }
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, separators=(",", ":"))

    by_len = Counter(len(w) for w in words)
    print(f"stats: {dict(stats)}", file=sys.stderr)
    print(f"words: {len(words)} by length {dict(sorted(by_len.items()))}; targets: {len(targets)}", file=sys.stderr)


if __name__ == "__main__":
    main()
