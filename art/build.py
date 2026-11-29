"""Render item artwork: art/items/<key>.svg  ->  game/art/items/<key>.png (1024x1024, transparent).

Each item file is an SVG fragment drawn in a 1024x1024 box; it may use the shared painting kit in
art/defs.svg (filters `ink`, `edge`, `gouache`, `dry-v` ...). Rendering goes through a headless
Chromium browser (Edge or Chrome) so SVG filters look exactly the same on every machine.

    python art/build.py                      # every item
    python art/build.py bakir-pusula okul-zili
    python art/build.py --sheet sirada-1 a b c   # also a contact sheet of those items on the stall
    python art/build.py --ui                     # stall background, price tag, tape (art/ui)

Set SANALMEZAT_BROWSER to a chrome/msedge executable if neither default path exists.
"""

from __future__ import annotations

import argparse
import html
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "art"
ITEMS = ART / "items"
OUT = ROOT / "game" / "art" / "items"
BUILD = ART / ".build"
UI = ART / "ui"
UI_OUT = ROOT / "game" / "art" / "ui"
CATALOG = ROOT / "src" / "SanalMezat.Core" / "Items" / "ItemCatalog.cs"
SIZE = 1024

BROWSERS = [
    os.environ.get("SANALMEZAT_BROWSER", ""),
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
]


def browser() -> str:
    for path in BROWSERS:
        if path and Path(path).exists():
            return path
    sys.exit(
        "Chromium tabanlı tarayıcı bulunamadı; SANALMEZAT_BROWSER ortam değişkenini ayarla."
    )


def catalog_names() -> dict[str, tuple[str, str]]:
    """key -> (name, rarity) read from ItemCatalog.cs, so the sheet shows real names."""
    text = CATALOG.read_text(encoding="utf-8")
    pattern = re.compile(r'new\("([a-z0-9-]+)",\s*"((?:[^"\\]|\\.)*)",\s*Rarity\.(\w+)')
    return {k: (n.replace('\\"', '"'), r) for k, n, r in pattern.findall(text)}


def screenshot(page: Path, png: Path, width: int, height: int) -> None:
    png.parent.mkdir(parents=True, exist_ok=True)
    if png.exists():
        png.unlink()
    subprocess.run(
        [
            browser(),
            "--headless=new",
            "--disable-gpu",
            "--hide-scrollbars",
            "--default-background-color=00000000",
            f"--window-size={width},{height}",
            "--virtual-time-budget=4000",
            f"--screenshot={png}",
            page.as_uri(),
        ],
        check=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )
    if not png.exists():
        sys.exit(f"Render başarısız: {page}")


def render_svg(source: Path, png: Path, defs: str, width: int, height: int) -> Path:
    fragment = source.read_text(encoding="utf-8")
    page = BUILD / f"{source.parent.name}-{source.stem}.html"
    page.parent.mkdir(parents=True, exist_ok=True)
    page.write_text(
        "<!doctype html><html><head><meta charset='utf-8'>"
        "<style>html,body{margin:0;background:transparent}svg{display:block}</style></head><body>"
        f"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}' viewBox='0 0 {width} {height}'>"
        f"{defs}{fragment}</svg></body></html>",
        encoding="utf-8",
    )
    screenshot(page, png, width, height)
    return png


def render_item(key: str, defs: str) -> Path:
    return render_svg(ITEMS / f"{key}.svg", OUT / f"{key}.png", defs, SIZE, SIZE)


def render_ui(defs: str) -> list[Path]:
    """Stall, tags, tape: art/ui/<name>.svg -> game/art/ui/<name>.png. Each file starts with <!-- size: WxH -->."""
    pngs = []
    for source in sorted(UI.glob("*.svg")):
        match = re.search(r"size:\s*(\d+)x(\d+)", source.read_text(encoding="utf-8")[:200])
        if not match:
            sys.exit(f"{source.name}: ilk satırda <!-- size: WxH --> yok")
        width, height = int(match.group(1)), int(match.group(2))
        pngs.append(render_svg(source, UI_OUT / f"{source.stem}.png", defs, width, height))
    return pngs


def render_sheet(name: str, keys: list[str]) -> Path:
    names = catalog_names()
    columns = 4
    cell = 320
    rows = (len(keys) + columns - 1) // columns
    width, height = columns * cell + 40, rows * (cell + 56) + 40
    cells = "".join(
        f"<figure><img src='{(OUT / f'{k}.png').as_uri()}'>"
        f"<figcaption>{html.escape(names.get(k, (k, ''))[0])}<small>{names.get(k, ('', '?'))[1]}</small></figcaption></figure>"
        for k in keys
    )
    page = BUILD / f"sheet-{name}.html"
    page.write_text(
        "<!doctype html><html><head><meta charset='utf-8'><style>"
        "html,body{margin:0;background:#2B1D14}"
        "body{padding:20px;display:grid;grid-template-columns:repeat(4,320px);font:18px sans-serif;color:#F1E6D0}"
        "figure{margin:0 0 16px;text-align:center}img{width:300px;height:300px;display:block;margin:0 auto 6px;"
        "background:radial-gradient(#3A2719,#2B1D14)}small{display:block;color:#BCA98A;font-size:14px}"
        f"</style></head><body>{cells}</body></html>",
        encoding="utf-8",
    )
    png = BUILD / f"sheet-{name}.png"
    screenshot(page, png, width, height)
    return png


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("keys", nargs="*")
    parser.add_argument("--sheet")
    parser.add_argument("--no-render", action="store_true", help="only rebuild the contact sheet from existing PNGs")
    parser.add_argument("--ui", action="store_true", help="render the stall/tag/tape textures in art/ui instead of items")
    args = parser.parse_args()

    defs_text = (ART / "defs.svg").read_text(encoding="utf-8")
    defs = defs_text[
        defs_text.index("<defs>") : defs_text.index("</defs>") + len("</defs>")
    ]
    if args.ui:
        for png in render_ui(defs):
            print(png.relative_to(ROOT))
        return
    keys = args.keys or sorted(p.stem for p in ITEMS.glob("*.svg"))
    for key in [] if args.no_render else keys:
        print(render_item(key, defs).relative_to(ROOT))
    if args.sheet:
        print(render_sheet(args.sheet, keys))


if __name__ == "__main__":
    main()
