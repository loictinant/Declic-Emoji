"""Rebuild the offline catalog from pinned Unicode CLDR and Twemoji data."""
import argparse
import gzip
import json
import re
import unicodedata
import urllib.request
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LANGUAGES = "fr en es de it pt nl pl ru uk ar ja ko zh".split()
SPRITES = "https://raw.githubusercontent.com/iamcal/emoji-data/e77759c296ed37beb0dbd63908b43d8619509c6d"
CLDR = "https://raw.githubusercontent.com/unicode-org/cldr/release-48/common"
EMOJI = "https://www.unicode.org/Public/17.0.0/emoji/emoji-test.txt"
GROUPS = ["Smileys & Emotion", "People & Body", "Animals & Nature", "Food & Drink",
          "Travel & Places", "Activities", "Objects", "Symbols", "Flags"]
# Familiar search terms that should bring up the obvious emoji first.
FAMILIAR = {
    "❤️": "cœur|heart|corazón|Herz|cuore|coração|hart|serce|сердце|серце|قلب|ハート|心|하트|love|amour",
    "🐱": "chat|cat|gato|Katze|gatto|kat|kot|кошка|кіт|قط|猫|고양이",
    "🐶": "chien|dog|perro|Hund|cane|cachorro|hond|pies|собака|كلب|犬|狗|개",
    "😂": "mdr|lol|ptdr|lmao|jajaja|rire|laugh|lachen",
    "😀": "sourire|smile|sonrisa|sorriso|Lächeln|笑顔",
    "👍": "pouce|thumbs up|pouce en l’air|like|j’aime|pulgar arriba|Daumen hoch",
    "🙏": "merci|thanks|gracias|danke|grazie|obrigado|شكرا|ありがとう|谢谢|감사",
    "🔥": "feu|fire|fuego|Feuer|fuoco|fogo|vuur|ogień|огонь|вогонь|نار|火|불",
    "🎉": "fête|party|fiesta|festa|feest|impreza",
    "🎂": "anniversaire|birthday|cumpleaños|Geburtstag|compleanno|aniversário",
}

def glyph(identifier):
    return "".join(chr(int(part, 16)) for part in identifier.split("-"))

def key(value):
    return value.replace("\ufe0f", "")

def normalize(value):
    source = unicodedata.normalize("NFKD", value).lower().translate(
        str.maketrans({"œ": "oe", "æ": "ae", "ß": "ss", "ł": "l", "đ": "d"}))
    result = []
    latin = False
    for c in source:
        mark = unicodedata.category(c) in ("Mn", "Mc")
        if mark and (latin or "\u064b" <= c <= "\u065f"):
            continue
        if c.isalnum() or mark:
            result.append(c)
            if not mark:
                latin = "a" <= c <= "z" or "\u00c0" <= c <= "\u024f"
        else:
            result.append(" ")
            latin = False
    return unicodedata.normalize("NFC", " ".join("".join(result).split()))

def index(values):
    terms = (normalize(v) for v in values if v.strip() and "↑↑↑" not in v)
    return "|" + "|".join(dict.fromkeys(term for term in terms if term)) + "|"

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--cache", type=Path, required=True)
    args = parser.parse_args()
    args.cache.mkdir(parents=True, exist_ok=True)

    def cached(name, url):
        path = args.cache / name
        if not path.exists():
            with urllib.request.urlopen(url, timeout=90) as response:
                path.write_bytes(response.read())
        return path

    languages = []
    for lang in LANGUAGES:
        records = {}
        for folder in ("annotations", "annotationsDerived"):
            path = cached(f"{folder}-{lang}.xml", f"{CLDR}/{folder}/{lang}.xml")
            for elem in ET.parse(path).iter("annotation"):
                value = (elem.text or "").strip()
                if not value or value == "↑↑↑":
                    continue
                record = records.setdefault(key(elem.attrib["cp"]), {})
                record[elem.get("type", "keywords")] = value
        languages.append(records)

    sprites = {}
    for base in json.loads(cached("emoji.json", SPRITES + "/emoji.json").read_text("utf8")):
        if base["category"] not in GROUPS:
            continue
        for entry in [base, *base.get("skin_variations", {}).values()]:
            if entry.get("has_img_twitter"):
                sprites[key(glyph(entry["unified"]))] = (base, entry)
    atlas = ROOT / "App/Art/Twemoji.png"
    if not atlas.exists():
        atlas.write_bytes(cached("twitter20.png", SPRITES + "/sheets-indexed-256/sheet_twitter_20_indexed_256.png").read_bytes())
    lines = []
    versions = []
    for line in cached("emoji-test.txt", EMOJI).read_text("utf8").splitlines():
        match = re.match(r"^([\dA-F ]+)\s*;\s*fully-qualified\s*#\s*\S+ E([\d.]+) (.+)$", line)
        if not match:
            continue
        char = glyph("-".join(match[1].split()))
        base, entry = sprites[key(char)]
        base_char = glyph(base["unified"])
        localized = [locale.get(key(char), {}) for locale in languages]
        titles = [row.get("tts", "") for row in localized]
        title = titles[0] or titles[1] or match[3]
        keywords = [word for row in localized for word in row.get("keywords", "").split("|")]
        keywords.extend(base["short_names"])
        if char != base_char:
            keywords.extend(FAMILIAR.get(base_char, "").split("|"))
        fields = [char, base_char, str(GROUPS.index(base["category"])), str(entry["sheet_x"]),
                  str(entry["sheet_y"]), title, index([*titles, match[3]]),
                  index(keywords), index(FAMILIAR.get(char, "").split("|"))]
        assert all("\t" not in field and "\n" not in field for field in fields)
        lines.append("\t".join(fields))
        versions.append(char + "\t" + match[2])
    catalog = ROOT / "App/Data/catalog.tsv.gz"
    catalog.write_bytes(gzip.compress(("\n".join(lines) + "\n").encode("utf8"), compresslevel=9, mtime=0))
    (ROOT / "App/Data/versions.tsv.gz").write_bytes(
        gzip.compress(("\n".join(versions) + "\n").encode("utf8"), compresslevel=9, mtime=0))
    base_count = sum(row.split("\t")[0] == row.split("\t")[1] for row in lines)
    print(f"{len(lines)} emoji, {base_count} base entries, {len(languages)} search languages")

if __name__ == "__main__":
    main()
