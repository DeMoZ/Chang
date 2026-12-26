#!/usr/bin/env python3
import argparse
import csv
import os
import re
import shutil
import struct
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
LANGUAGES_CONFIG = REPO_ROOT / "Assets/Project/Resources/LanguagesConfig.asset"
PROJECT_ENUMS = REPO_ROOT / "Assets/Project/Scripts/ProjectEnums.cs"
LOCALIZATION_DIR = REPO_ROOT / "Assets/Resources/Localization"
OUTPUT_DIR = REPO_ROOT / "Assets/Project/Fonts/Fallback"

EXISTING_TTFS = [
    REPO_ROOT / "Assets/Project/Fonts/Prompt/Static/Prompt-Regular.ttf",
    REPO_ROOT / "Assets/Project/Fonts/NotoSansThaiLooped/NotoSansThaiLooped-Regular.ttf",
    REPO_ROOT / "Assets/TextMesh Pro/Fonts/LiberationSans.ttf",
]

GOOGLE_FONTS_SHA = "d50d12f162efc7bde4ce60f64b03949c56c9f317"
RAW_BASE = f"https://raw.githubusercontent.com/google/fonts/{GOOGLE_FONTS_SHA}"

FONT_SOURCES = {
    "SC": {
        "remote": f"{RAW_BASE}/ofl/notosanssc/NotoSansSC%5Bwght%5D.ttf",
        "cache_name": "NotoSansSC[wght].ttf",
        "output": "NotoSansSC-Regular-Subset.ttf",
        "variations": "wght=400",
        "full": False,
    },
    "TC": {
        "remote": f"{RAW_BASE}/ofl/notosanstc/NotoSansTC%5Bwght%5D.ttf",
        "cache_name": "NotoSansTC[wght].ttf",
        "output": "NotoSansTC-Regular-Subset.ttf",
        "variations": "wght=400",
        "full": False,
    },
    "JP": {
        "remote": f"{RAW_BASE}/ofl/notosansjp/NotoSansJP%5Bwght%5D.ttf",
        "cache_name": "NotoSansJP[wght].ttf",
        "output": "NotoSansJP-Regular-Subset.ttf",
        "variations": "wght=400",
        "full": False,
    },
    "KR": {
        "remote": f"{RAW_BASE}/ofl/notosanskr/NotoSansKR%5Bwght%5D.ttf",
        "cache_name": "NotoSansKR[wght].ttf",
        "output": "NotoSansKR-Regular-Subset.ttf",
        "variations": "wght=400",
        "full": False,
    },
    "Lao": {
        "remote": f"{RAW_BASE}/ofl/notosanslao/NotoSansLao%5Bwdth%2Cwght%5D.ttf",
        "cache_name": "NotoSansLao[wdth,wght].ttf",
        "output": "NotoSansLao-Regular.ttf",
        "variations": "wdth=100,wght=400",
        "full": True,
    },
}

OFL_REMOTE = f"{RAW_BASE}/ofl/notosanssc/OFL.txt"
OFL_CACHE_NAME = "OFL.txt"

LANGUAGE_TO_BUCKET = {
    "ChineseSimplified": "SC",
    "ChineseTraditional": "TC",
    "Japanese": "JP",
    "Korean": "KR",
    "Lao": "Lao",
}

CYRILLIC_RANGE = range(0x0400, 0x0500)
IGNORED_CODEPOINTS = {0xFEFF, 0x200B, 0x200C, 0x200D}


def is_ignored_char(ch: str) -> bool:
    cp = ord(ch)
    return cp < 0x20 or cp in IGNORED_CODEPOINTS or ch.isspace()


def decode_yaml_string(raw: str) -> str:
    raw = raw.strip()
    if len(raw) >= 2 and raw[0] == '"' and raw[-1] == '"':
        inner = raw[1:-1]
        out = []
        i = 0
        while i < len(inner):
            ch = inner[i]
            if ch == "\\" and i + 1 < len(inner):
                nxt = inner[i + 1]
                if nxt == "x" and i + 3 < len(inner):
                    out.append(chr(int(inner[i + 2 : i + 4], 16)))
                    i += 4
                elif nxt == "u" and i + 5 < len(inner):
                    out.append(chr(int(inner[i + 2 : i + 6], 16)))
                    i += 6
                elif nxt == "U" and i + 9 < len(inner):
                    out.append(chr(int(inner[i + 2 : i + 10], 16)))
                    i += 10
                elif nxt == "n":
                    out.append("\n")
                    i += 2
                elif nxt == "r":
                    out.append("\r")
                    i += 2
                elif nxt == "t":
                    out.append("\t")
                    i += 2
                elif nxt in ('"', "\\", "/"):
                    out.append(nxt)
                    i += 2
                else:
                    out.append(nxt)
                    i += 2
            else:
                out.append(ch)
                i += 1
        return "".join(out)
    if len(raw) >= 2 and raw[0] == "'" and raw[-1] == "'":
        return raw[1:-1].replace("''", "'")
    return raw


def parse_languages_enum(path: Path) -> dict[int, str]:
    text = path.read_text(encoding="utf-8")
    m = re.search(r"public\s+enum\s+Languages\s*\{([^}]*)\}", text)
    if not m:
        raise RuntimeError(f"Languages enum not found in {path}")
    mapping = {}
    value = 0
    for line in m.group(1).splitlines():
        line = re.sub(r"//.*", "", line).strip().rstrip(",")
        if not line:
            continue
        if "=" in line:
            name, val_str = line.split("=", 1)
            value = int(val_str.strip())
            name = name.strip()
        else:
            name = line
        mapping[value] = name
        value += 1
    return mapping


def parse_enabled_languages(config_path: Path, enum_map: dict[int, str]) -> list[tuple[str, str]]:
    text = config_path.read_text(encoding="utf-8")
    entries = []
    current = {}
    in_languages = False

    for line in text.splitlines():
        if re.match(r"^  languages:\s*$", line):
            in_languages = True
            continue
        if not in_languages:
            continue
        if line and not line.startswith("  "):
            break
        if re.match(r"^  - Language:\s*", line):
            if current:
                entries.append(current)
            val = int(line.split(":", 1)[1].strip())
            current = {"Language": val}
        elif current and re.match(r"^    Enabled:\s*", line):
            current["Enabled"] = int(line.split(":", 1)[1].strip())
        elif current and re.match(r"^    DisplayName:\s*", line):
            current["DisplayName"] = decode_yaml_string(line.split(":", 1)[1])
        elif re.match(r"^  [A-Za-z_][A-Za-z0-9_]*:", line):
            break

    if current:
        entries.append(current)

    result = []
    for entry in entries:
        if entry.get("Enabled", 0) != 1:
            continue
        lang_id = entry["Language"]
        lang_name = enum_map.get(lang_id)
        if not lang_name:
            raise RuntimeError(f"Unknown Languages enum value {lang_id} in {config_path}")
        result.append((lang_name, entry.get("DisplayName", "")))
    return result


def read_ttf_cmap(path: Path) -> set[int]:
    data = path.read_bytes()
    num_tables = struct.unpack_from(">H", data, 4)[0]
    cmap_offset = None
    for i in range(num_tables):
        tag = data[12 + i * 16 : 16 + i * 16]
        if tag == b"cmap":
            cmap_offset = struct.unpack_from(">I", data, 12 + i * 16 + 8)[0]
            break
    if cmap_offset is None:
        raise RuntimeError(f"No cmap table in {path}")

    num_subtables = struct.unpack_from(">H", data, cmap_offset + 2)[0]
    codepoints: set[int] = set()
    for i in range(num_subtables):
        platform_id, encoding_id, sub_offset = struct.unpack_from(">HHI", data, cmap_offset + 4 + i * 8)
        if not (
            (platform_id == 3 and encoding_id in (1, 10))
            or platform_id == 0
        ):
            continue
        table = cmap_offset + sub_offset
        fmt = struct.unpack_from(">H", data, table)[0]
        if fmt == 4:
            seg_count = struct.unpack_from(">H", data, table + 6)[0] // 2
            end_codes_off = table + 14
            start_codes_off = end_codes_off + seg_count * 2 + 2
            id_delta_off = start_codes_off + seg_count * 2
            id_range_off = id_delta_off + seg_count * 2
            for s in range(seg_count):
                end_code = struct.unpack_from(">H", data, end_codes_off + s * 2)[0]
                start_code = struct.unpack_from(">H", data, start_codes_off + s * 2)[0]
                if start_code == 0xFFFF and end_code == 0xFFFF:
                    continue
                id_delta = struct.unpack_from(">h", data, id_delta_off + s * 2)[0]
                range_offset_pos = id_range_off + s * 2
                range_offset = struct.unpack_from(">H", data, range_offset_pos)[0]
                if range_offset == 0:
                    for cp in range(start_code, end_code + 1):
                        if (cp + id_delta) & 0xFFFF != 0:
                            codepoints.add(cp)
                else:
                    for cp in range(start_code, end_code + 1):
                        glyph_pos = range_offset_pos + range_offset + (cp - start_code) * 2
                        if glyph_pos + 2 <= len(data):
                            gid = struct.unpack_from(">H", data, glyph_pos)[0]
                            if gid != 0 and ((gid + id_delta) & 0xFFFF) != 0:
                                codepoints.add(cp)
        elif fmt == 12:
            num_groups = struct.unpack_from(">I", data, table + 12)[0]
            group_off = table + 16
            for g in range(num_groups):
                start_cp, end_cp, _start_gid = struct.unpack_from(">III", data, group_off + g * 12)
                codepoints.update(range(start_cp, end_cp + 1))
    return codepoints


def read_ttf_num_glyphs(path: Path) -> int:
    data = path.read_bytes()
    num_tables = struct.unpack_from(">H", data, 4)[0]
    for i in range(num_tables):
        tag = data[12 + i * 16 : 16 + i * 16]
        if tag == b"maxp":
            offset = struct.unpack_from(">I", data, 12 + i * 16 + 8)[0]
            return struct.unpack_from(">H", data, offset + 4)[0]
    return 0


def collect_required_by_language(enabled_langs: list[tuple[str, str]], names_only: bool) -> dict[str, set[int]]:
    required: dict[str, set[int]] = {name: set() for name, _ in enabled_langs}
    for name, display in enabled_langs:
        for ch in display:
            if not is_ignored_char(ch):
                required[name].add(ord(ch))

    if names_only:
        return required

    enabled_names = set(required.keys())
    for csv_path in sorted(LOCALIZATION_DIR.glob("*.csv")):
        with csv_path.open("r", encoding="utf-8-sig", newline="") as f:
            reader = csv.reader(f)
            try:
                header = next(reader)
            except StopIteration:
                continue
            col_indices = [(idx, col.strip()) for idx, col in enumerate(header) if col.strip() in enabled_names]
            for row in reader:
                for idx, lang_name in col_indices:
                    if idx >= len(row):
                        continue
                    cell = row[idx]
                    for ch in cell:
                        if not is_ignored_char(ch):
                            required[lang_name].add(ord(ch))
    return required


def download_file(url: str, dest: Path) -> None:
    if dest.exists() and dest.stat().st_size > 0:
        return
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(dest.suffix + ".part")
    subprocess.run(["curl", "-fsSL", url, "-o", str(tmp)], check=True)
    if not tmp.exists() or tmp.stat().st_size == 0:
        raise RuntimeError(f"Downloaded empty file from {url}")
    tmp.replace(dest)


def find_tool(name: str) -> str:
    hb_path = f"/opt/homebrew/bin/{name}"
    if os.path.isfile(hb_path) and os.access(hb_path, os.X_OK):
        return hb_path
    found = shutil.which(name)
    if found:
        return found
    raise RuntimeError(f"Required tool '{name}' not found")


def brotli_size(path: Path, brotli_bin: str | None) -> int | None:
    if not brotli_bin:
        return None
    out = subprocess.check_output([brotli_bin, "-q", "11", "-c", str(path)])
    return len(out)


def format_missing(cps: set[int]) -> str:
    items = sorted(cps)
    preview = " ".join(f"U+{cp:04X}({chr(cp)})" for cp in items[:20])
    if len(items) > 20:
        preview += f" ... (+{len(items) - 20} more)"
    return preview


def compute_buckets(required: dict[str, set[int]], already_covered: set[int]) -> dict[str, set[int]]:
    uncovered_by_bucket: dict[str, set[int]] = {k: set() for k in ("SC", "TC", "JP", "KR", "Lao")}
    for lang_name, cps in required.items():
        missing = cps - already_covered
        if not missing:
            continue
        bucket = LANGUAGE_TO_BUCKET.get(lang_name)
        if bucket is None:
            raise RuntimeError(f"Enabled language '{lang_name}' has uncovered chars not covered by project fonts: {format_missing(missing)}")
        uncovered_by_bucket[bucket].update(missing)

    sc = uncovered_by_bucket["SC"]
    tc = uncovered_by_bucket["TC"] - sc
    jp = uncovered_by_bucket["JP"] - sc - tc
    kr = uncovered_by_bucket["KR"] - sc - tc - jp
    lao = uncovered_by_bucket["Lao"]
    return {"SC": sc, "TC": tc, "JP": jp, "KR": kr, "Lao": lao}


def verify_outputs(
    required: dict[str, set[int]],
    already_covered: set[int],
    buckets: dict[str, set[int]],
    brotli_bin: str | None,
) -> int:
    errors = []
    combined_fallback: set[int] = set()
    cjk_cmaps: dict[str, set[int]] = {}

    print(f"{'File':<32} {'Codepts':>8} {'Glyphs':>8} {'Raw B':>10} {'Brotli B':>10}")
    print("-" * 72)
    total_raw = 0
    total_br = 0
    have_all_br = True

    for key, spec in FONT_SOURCES.items():
        out_path = OUTPUT_DIR / spec["output"]
        if not out_path.exists():
            errors.append(f"Missing output font: {out_path}")
            continue
        cmap = read_ttf_cmap(out_path)
        num_glyphs = read_ttf_num_glyphs(out_path)
        raw_sz = out_path.stat().st_size
        br_sz = brotli_size(out_path, brotli_bin)
        total_raw += raw_sz
        if br_sz is not None:
            total_br += br_sz
        else:
            have_all_br = False
        br_str = str(br_sz) if br_sz is not None else "n/a"
        print(f"{spec['output']:<32} {len(cmap):>8} {num_glyphs:>8} {raw_sz:>10} {br_str:>10}")

        cyrillic = cmap.intersection(CYRILLIC_RANGE)
        if cyrillic:
            errors.append(f"{spec['output']} contains Cyrillic codepoints: {format_missing(cyrillic)}")

        if not spec["full"]:
            overlap_existing = cmap.intersection(already_covered)
            if overlap_existing:
                errors.append(f"{spec['output']} overlaps existing fonts: {format_missing(overlap_existing)}")
            cjk_cmaps[key] = cmap

        combined_fallback.update(cmap)

    print("-" * 72)
    print(f"{'TOTAL':<32} {'':>8} {'':>8} {total_raw:>10} {str(total_br) if have_all_br else 'n/a':>10}")

    cjk_keys = list(cjk_cmaps.keys())
    for i in range(len(cjk_keys)):
        for j in range(i + 1, len(cjk_keys)):
            k1, k2 = cjk_keys[i], cjk_keys[j]
            overlap = cjk_cmaps[k1].intersection(cjk_cmaps[k2])
            if overlap:
                errors.append(f"Overlap between {k1} and {k2}: {format_missing(overlap)}")

    total_covered = already_covered | combined_fallback
    missing_all: set[int] = set()
    for lang_name, cps in required.items():
        miss = cps - total_covered
        if miss:
            errors.append(f"Language {lang_name} has {len(miss)} uncovered chars: {format_missing(miss)}")
            missing_all.update(miss)

    for key, cps in buckets.items():
        out_path = OUTPUT_DIR / FONT_SOURCES[key]["output"]
        if out_path.exists():
            cmap = read_ttf_cmap(out_path)
            miss_bucket = cps - cmap
            if miss_bucket:
                errors.append(f"Bucket {key} ({FONT_SOURCES[key]['output']}) missing: {format_missing(miss_bucket)}")

    if not (OUTPUT_DIR / "OFL.txt").exists():
        errors.append(f"Missing license file: {OUTPUT_DIR / 'OFL.txt'}")

    if errors:
        print("\nVerification FAILED:", file=sys.stderr)
        for e in errors:
            print(f"  - {e}", file=sys.stderr)
        return 1

    print("\nVerification PASSED: 0 missing chars, 0 Cyrillic overlap, CJK subsets disjoint.")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate or verify subsetted CJK/Lao fallback TTFs.")
    parser.add_argument("--cache-dir", type=Path, default=Path("/tmp/chang-noto-sources"))
    parser.add_argument("--check", action="store_true", help="Verify existing fallback TTFs without rewriting them.")
    parser.add_argument("--names-only", action="store_true", help="Only include LanguagesConfig.asset enabled display names.")
    args = parser.parse_args()

    brotli_bin = shutil.which("brotli") or ("/opt/homebrew/bin/brotli" if os.path.isfile("/opt/homebrew/bin/brotli") else None)

    enum_map = parse_languages_enum(PROJECT_ENUMS)
    enabled_langs = parse_enabled_languages(LANGUAGES_CONFIG, enum_map)
    required = collect_required_by_language(enabled_langs, args.names_only)

    already_covered: set[int] = set()
    for ttf in EXISTING_TTFS:
        already_covered.update(read_ttf_cmap(ttf))

    buckets = compute_buckets(required, already_covered)

    if args.check:
        return verify_outputs(required, already_covered, buckets, brotli_bin)

    hb_subset = find_tool("hb-subset")
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

    ofl_cache = args.cache_dir / OFL_CACHE_NAME
    download_file(OFL_REMOTE, ofl_cache)
    shutil.copyfile(ofl_cache, OUTPUT_DIR / "OFL.txt")

    for key, spec in FONT_SOURCES.items():
        src_path = args.cache_dir / spec["cache_name"]
        download_file(spec["remote"], src_path)
        out_path = OUTPUT_DIR / spec["output"]
        cmd = [
            hb_subset,
            str(src_path),
            f"--output-file={out_path}",
            f"--variations={spec['variations']}",
            "--layout-features=*",
        ]
        if spec["full"]:
            cmd.append("--unicodes=*")
        else:
            cps = sorted(buckets[key])
            if not cps:
                raise RuntimeError(f"Bucket {key} is unexpectedly empty")
            unicodes = ",".join(f"U+{cp:04X}" for cp in cps)
            cmd.append(f"--unicodes={unicodes}")
        subprocess.run(cmd, check=True)

    return verify_outputs(required, already_covered, buckets, brotli_bin)


if __name__ == "__main__":
    raise SystemExit(main())
