#!/usr/bin/env python3
"""
Собирает words.json для игры из выгрузки Викисловаря (wiktextract / kaikki.org).

Источник (русский Викисловарь, ~270 МБ):
  https://kaikki.org/ruwiktionary/raw-wiktextract-data.jsonl.gz
Частотный список (для выбора целевых слов, необязательно):
  https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/ru/ru_full.txt

Пример:
  python3 -I build_dictionary.py --input ru.jsonl.gz --freq ru_full.txt \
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
        # Не засчитываются на поле: местоимения, падежные формы, имена, сленг, аббревиатуры.
        "common_stoplist": {
            "ОНА", "ОНИ", "ЛЕТ", "МЭМ", "БЕТ", "ЕВА", "КЭТ", "СИД", "КЕН", "КАЙ", "БРИ", "ХОН", "СОЛ",
            "ГОР", "КИН", "ГАЙ", "БИЧ", "ИКС", "ФИГ", "ЮГА", "ТОР", "РАШ", "ЧЕТ", "МАН", "ИВИ", "САЙ", "ТАН",
            "СУК", "МАЕ", "АРТ", "ПОП", "МАТ", "СПА",
            "ПОГО", "ХАРД", "МЕХА", "ВЕСТ", "МАСС", "ИНДИ", "ШАРА", "АКИМ", "АУТО", "СВИН", "АМИР", "КОРО",
        },
        # Трёхбуквенные слова на поле срабатывают чаще всего, поэтому для них — ручной список допустимых
        # (из частотных существительных убраны падежные формы, сокращения, сленг, редкие заимствования).
        "common3_allow": {
            "АКТ", "АУТ", "БАК", "БАЛ", "БАР", "БАС", "БЕС", "БОА", "БОБ", "БОГ", "БОЙ", "БОК", "БОР", "БОТ",
            "БРА", "БУЙ", "БУК", "БУМ", "БЫК", "БЫТ", "ВАЛ", "ВЕС", "ВИД", "ВОЗ", "ВОЛ", "ВОР", "ГАД", "ГАЗ",
            "ГЕН", "ГИД", "ГИК", "ГОД", "ГОН", "ГУЛ", "ДАР", "ДЕД", "ДНО", "ДОК", "ДОМ", "ДУБ", "ДУХ", "ДУШ",
            "ДЫМ", "ДЮК", "ЕДА", "ЕЛЬ", "ЖАР", "ЖИР", "ЖУК", "ЗАЛ", "ЗЕВ", "ЗОВ", "ЗУБ", "ЗУД", "ЗУМ", "ИВА",
            "ИМЯ", "ИСК", "ЙОД", "КИЙ", "КИТ", "КОД", "КОЛ", "КОН", "КУБ", "КУМ", "КУШ", "ЛАД", "ЛАЗ", "ЛАК",
            "ЛЕД", "ЛЕН", "ЛЕС", "ЛИС", "ЛОБ", "ЛОГ", "ЛОМ", "ЛОТ", "ЛУГ", "ЛУК", "ЛУЧ", "ЛЮК", "МАГ", "МАК",
            "МЕД", "МЕЛ", "МЕМ", "МЕХ", "МЕЧ", "МИГ", "МИМ", "МИР", "МИФ", "МОХ", "МУЖ", "МУЛ", "МЫС", "МЭР",
            "МЯЧ", "НИЗ", "НОЖ", "НОС", "НЮХ", "ОДА", "ОКО", "ОСА", "ОСЬ", "ПАЖ", "ПАЙ", "ПАН", "ПАР", "ПЕС",
            "ПИК", "ПИР", "ПОТ", "ПУЛ", "ПУП", "ПУФ", "РАБ", "РАЖ", "РАЙ", "РАК", "РЕВ", "РИС", "РИФ", "РОВ",
            "РОГ", "РОД", "РОК", "РОМ", "РОТ", "РЭП", "РЯД", "САД", "СЕТ", "СОК", "СОМ", "СОН", "СОЯ", "СУД",
            "СУП", "СЫН", "ТАЗ", "ТИК", "ТИП", "ТИР", "ТИС", "ТИФ", "ТОК", "ТОН", "ТУЗ", "ТУР", "ТЫЛ", "УХА",
            "УХО", "УЮТ", "ФЕН", "ФЕЯ", "ФУТ", "ХАН", "ХИТ", "ХОД", "ХОР", "ХУК", "ЦЕХ", "ЧАД", "ЧАС", "ЧАТ",
            "ЧЕК", "ЧИН", "ЧИП", "ЧИФ", "ШАГ", "ШАР", "ШАХ", "ШЕФ", "ШЕЯ", "ШИК", "ШИП", "ШОВ", "ШОК", "ШОУ",
            "ШУМ", "ШУТ", "ЩИТ", "ЭГО", "ЭЛЬ", "ЭМУ", "ЭРА", "ЭХО", "ЯМА", "ЯРД", "ЛЕВ", "ЕЖ", "ЛОР", "ДОЛ",
            "КОТ", "ВЕК", "ГОЛ", "ЗЛО", "КОМ", "ЛАЙ", "МАЙ", "МАХ", "МОЛ", "ПАС", "ПАХ", "ПОЛ", "ПУХ", "РОЙ", "СЫР", "ТОМ", "ФОН", "ЧАЙ", "ЧИХ", "БЕГ", "БИТ", "БИЧ", "ГНУ", "АКР", "КЭШ",
        },
        # ЕСТЬ, ЗНАТЬ, ПЕРЕД… — в русском такие омонимы плохие цели.
        "targets_exclude_other_pos": True,
    },
    "en": {
        "lang_code": "en",
        "alphabet": set("ABCDEFGHIJKLMNOPQRSTUVWXYZ"),
        "normalize": lambda w: w.upper(),
        # В английском Викисловаре пометы лежат в tags, а не в тексте толкования.
        "bad_labels": re.compile(r"^\((obsolete|archaic|dialectal|vulgar|slang|offensive|derogatory|rare)\b", re.I),
        "bad_tags": {"obsolete", "archaic", "dialectal", "vulgar", "offensive", "slang", "derogatory", "rare",
                     "form-of", "alt-of", "abbreviation", "initialism", "acronym", "misspelling", "nonstandard",
                     "ethnic", "slur", "pejorative", "historical", "proscribed", "dated"},
        "bad_categories": re.compile(
            r"(vulgarit|swear|slur|offensive|derogatory|obsolete|archaic|dialectal|slang|misspelling|"
            r"abbreviation|initialism|acronym|pejorative)", re.I),
        "bad_word_categories": re.compile(r"(vulgarities|swear words|ethnic slurs|English slurs)", re.I),
        "form_of": re.compile(
            r"^(plural of|alternative (form|spelling) of|obsolete (form|spelling) of|misspelling of|"
            r"abbreviation of|initialism of|acronym of|eye dialect|pronunciation spelling of|clipping of|"
            r"short for|archaic (form|spelling) of|nonstandard|terms? relat)", re.I),
        "target_stoplist": {"SIR", "MISTER", "LADY", "MADAM", "MISS", "HELL", "DAMN", "KILLER", "DRUGS",
                            "MIGHT", "HAVEN", "WHILE", "INSIDE", "FELT", "DUDE",
                            # имена, у которых есть нарицательное значение со строчной буквы
                            "JOHN", "MIKE", "PAUL", "HENRY", "JIMMY", "ADAM", "NICK", "FRANK", "BILLY", "BOBBY",
                            "TOMMY", "JERRY", "HARRY", "JOHNNY", "TEDDY", "PETER", "DICKY", "SALLY", "BETTY",
                            "MAMA", "DADDY", "MOMMY"},
        # -ING в целях — почти всегда герундий (MAKING, DATING); оставляем только настоящие существительные.
        "target_suffix_block": ("ING", {"THING", "KING", "RING", "WING", "STRING", "STING", "SPRING", "SWING"}),
        "blocklist": "en_blocklist.txt",
        # Не засчитываются на поле: имена, междометия, глагольные формы, сокращения.
        "common_stoplist": {
            "DON", "SAW", "USE", "BYE", "RED", "JOE", "TOM", "BEN", "LEE", "DAN", "SAN", "PAL", "LEO", "HEH",
            "TED", "EVE", "FED", "SEC", "JAY", "YUP", "PEE", "RON", "PAT", "JIN", "BUM", "ZOE", "PRO", "MIA",
            "MEL", "REX", "DEL", "TON", "HON", "PAM", "CAM", "CHI", "MIN", "KAY", "ANA", "BRA", "CAL", "MEG",
            "VIA", "RAJ", "GAL", "HAL", "SAL", "RIO", "DOO", "CHA", "MON", "KAT", "DEB", "JUN", "NAN", "DOM",
            "MAM", "NAT", "COM", "GOA", "APP", "ALF", "GUV", "TAI", "DEV", "MAL", "POO", "SOL", "DEX", "TAD",
            "CHE", "REG",
        },
        # В английском многие частые существительные — ещё и глаголы (WORD, PLAY, LOVE): не исключаем.
        "targets_exclude_other_pos": False,
        # Коротких редких слов (NEU, QAT…) слишком много: поле очищалось бы само. Оставляем частотные.
        "short_word_freq_top": {3: 10000, 4: 25000},
    },
}

STRESS = re.compile("[̀́]")
# Части речи, из-за которых слово — плохая цель (ЕСТЬ — глагол, ПЕРЕД — предлог). Имена собственные,
# аббревиатуры, фразы и т.п. сюда не входят: «Нос» (повесть) не должен выбрасывать НОС.
MEANINGFUL_POS = {"noun", "verb", "adj", "adv", "pron", "prep", "conj", "particle", "intj", "interj", "num",
                  "det", "article", "postp", "contraction", "gerund", "participle"}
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


def suffix_blocked(word, profile):
    rule = profile.get("target_suffix_block")
    return bool(rule) and word.endswith(rule[0]) and word not in rule[1]


def category_name(c):
    # В сырых данных категории — строки, в постобработанных kaikki — словари {"name": ...}.
    return c if isinstance(c, str) else (c.get("name") or "")


def pick_definition(entry, profile):
    for sense in entry.get("senses", []):
        if "form_of" in sense or "alt_of" in sense:
            continue
        tags = set(sense.get("tags", []))
        if tags & profile.get("bad_tags", {"obsolete", "dialectal", "vulgar", "offensive", "archaic", "form-of",
                                             "abbreviation"}):
            continue
        if any(profile["bad_categories"].search(category_name(c)) for c in sense.get("categories", [])):
            continue
        glosses = sense.get("glosses") or []
        if not glosses:
            continue
        # Помета на первом (родительском) толковании относится ко всему значению.
        if profile["bad_labels"].search(STRESS.sub("", glosses[0])[:60]):
            continue
        # Толкования идут от общего к частному; заголовки вроде «Terms relating to animals.» пропускаем.
        for raw in glosses:
            gloss = clean_gloss(STRESS.sub("", raw))
            if len(gloss) < 3 or profile["form_of"].search(gloss):
                continue
            if gloss.endswith(":"):
                gloss = gloss[:-1].rstrip() + "."
            return gloss[0].upper() + gloss[1:]
    return None


def pick_definition_relaxed(entry, profile):
    """Запасное толкование: любое значение, кроме ссылок на формы и грубых (для слов из внешнего списка)."""
    for sense in entry.get("senses", []):
        if "form_of" in sense or "alt_of" in sense:
            continue
        tags = set(sense.get("tags", []))
        if tags & {"vulgar", "offensive", "slur", "ethnic", "derogatory"}:
            continue
        for raw in sense.get("glosses") or []:
            gloss = clean_gloss(STRESS.sub("", raw))
            if len(gloss) < 3 or profile["form_of"].search(gloss):
                continue
            if gloss.endswith(":"):
                gloss = gloss[:-1].rstrip() + "."
            return gloss[0].upper() + gloss[1:]
    return None


def load_board_list(path, normalize, min_len, max_len, alphabet):
    """Внешний список существительных (например, Harrix/Russian-Nouns): слова, которые засчитываются на поле."""
    result = set()
    if not path:
        return result
    with open(path, encoding="utf-8") as f:
        for line in f:
            w = line.strip()
            if not w or not w.isalpha():
                continue
            w = normalize(w)
            if min_len <= len(w) <= max_len and all(ch in alphabet for ch in w):
                result.add(w)
    return result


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
    ap.add_argument("--common-top", type=int, default=100000,
                    help="на поле засчитываются только слова из N самых частотных (и цель)")
    ap.add_argument("--board-list", help="внешний список существительных, которые засчитываются на поле "
                                         "(для ru: Harrix/Russian-Nouns, dist/russian_nouns.txt, MIT)")
    ap.add_argument("--prefiltered", action="store_true",
                    help="вход уже отфильтрован по языку (быстрая проверка lang_code по подстроке отключается)")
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

    board_list = load_board_list(args.board_list, normalize, args.min_len, args.max_len, profile["alphabet"]) - blocklist
    relaxed = {}  # запасные толкования для слов из внешнего списка
    words = {}
    raw_of = {}  # нормализованное слово → исходное написание (с «ё»)
    first_pos = {}  # часть речи первой статьи слова — «основная» (DOG — noun, THAT — det)
    plural_forms = set()  # существительные, у которых есть значение «plural of …» (THINGS, YEARS)
    other_pos = set()  # слова, которые бывают и другими частями речи (ЕСТЬ, ЗНАТЬ, ПЕРЕД…)
    stats = Counter()
    opener = gzip.open if args.input.endswith(".gz") else open
    with opener(args.input, "rt", encoding="utf-8") as f:
        for line in f:
            # Быстрый отсев по подстроке (lang_code встречается и во вложенных переводах, поэтому
            # для предфильтрованных файлов без верхнеуровневого lang_code проверка отключается).
            if not args.prefiltered and '"lang_code": "%s"' % profile["lang_code"] not in line:
                continue
            e = json.loads(line)
            if e.get("lang_code", profile["lang_code"]) != profile["lang_code"]:
                continue
            pos = e.get("pos")
            # Части речи сравниваем по исходному написанию (с «ё»): «мёл» (глагол) не должен выбрасывать МЕЛ.
            raw_key = (e.get("word") or "").upper()
            if raw_key and pos in MEANINGFUL_POS:
                first_pos.setdefault(raw_key, pos)
            if pos != "noun":
                if raw_key and pos in MEANINGFUL_POS:
                    other_pos.add(raw_key)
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
            if any(profile["bad_word_categories"].search(category_name(c)) for c in e.get("categories", [])):
                stats["bad_word_category"] += 1
                continue
            if args.require_freq_top and freq_all.get(w, 10**9) >= args.require_freq_top:
                continue
            short_top = profile.get("short_word_freq_top", {}).get(len(w))
            if short_top and freq_all.get(w, 10**9) >= short_top:
                stats["rare_short"] += 1
                continue
            if any("plural" in (sn.get("tags") or []) and ("form_of" in sn or "form-of" in (sn.get("tags") or []))
                   for sn in e.get("senses", [])):
                plural_forms.add(w)
            d = pick_definition(e, profile)
            if not d:
                stats["no_definition"] += 1
                if w in board_list and w not in relaxed:
                    rd = pick_definition_relaxed(e, profile)
                    if rd:
                        relaxed[w] = shorten(rd, args.def_limit)
                continue
            if w not in words:
                words[w] = shorten(d, args.def_limit)
                raw_of[w] = raw.upper()

    rank = lambda w: freq_all.get(w, 10**9)
    ordered = sorted(words, key=lambda w: (rank(w), w))
    def everyday_noun(w):
        """Обычное существительное: основная часть речи — noun, не форма мн. ч., не имя/служебное слово."""
        r = raw_of.get(w, w)
        return (not (profile.get("targets_exclude_other_pos") and r in other_pos)
                and first_pos.get(r, "noun") == "noun" and w not in plural_forms
                and w not in profile["target_stoplist"]
                and not suffix_blocked(w, profile))

    targets = [w for w in ordered if rank(w) < args.target_top and len(w) >= 4 and everyday_noun(w)]
    # «Распространённые» слова — только они засчитываются на поле (кроме цели). Редкие слова остаются в
    # словаре ради толкований, но не срабатывают случайно.
    common_stop = profile.get("common_stoplist", set())
    allow3 = profile.get("common3_allow")
    common = [w for w in ordered
              if rank(w) < args.common_top and everyday_noun(w) and w not in common_stop
              and (len(w) != 3 or allow3 is None or w in allow3)]
    # Слова из ручного списка трёхбуквенных — даже если их нет в частотном списке (ЁЖ и т.п.).
    if allow3:
        common += [w for w in sorted(allow3) if w in words and w not in common]
    # Внешний список существительных: все его слова засчитываются на поле. Толкование — строгое из словаря,
    # иначе запасное (например, с пометой «устар.»), иначе без толкования.
    if board_list:
        common_set = set(common)
        common += sorted(board_list - common_set)
        for w, d in relaxed.items():
            if w not in words:
                words[w] = d
        ordered = sorted(words, key=lambda w: (rank(w), w))
        no_def = sum(1 for w in board_list if w not in words)
        print(f"board list: {len(board_list)} words, relaxed definitions: {len(relaxed)}, without definition: {no_def}",
              file=sys.stderr)

    out = {
        "source": "Wiktionary (CC BY-SA 4.0) via wiktextract / kaikki.org",
        "words": [{"w": w, "d": words[w]} for w in ordered],
        "targets": targets,
        "common": common,
    }
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, separators=(",", ":"))

    by_len = Counter(len(w) for w in words)
    print(f"stats: {dict(stats)}", file=sys.stderr)
    print(f"words: {len(words)} by length {dict(sorted(by_len.items()))}; targets: {len(targets)}; "
          f"common: {len(common)} by length {dict(sorted(Counter(len(w) for w in common).items()))}", file=sys.stderr)


if __name__ == "__main__":
    main()
