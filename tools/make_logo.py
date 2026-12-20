"""Generates assets/logo.svg and assets/logo-<size>.png from the dinosaur grid in TaskbarWidget.cs.

The grid in the C# file is the single source of truth, so the logo and the in-app stand-in cannot drift.
Usage: python3 tools/make_logo.py
"""
import re
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
COLOR = (120, 200, 120)          # same green as the in-app dinosaur
PNG_SIZES = (64, 128, 256, 512)


def read_grid() -> list[str]:
    source = (ROOT / "src/Peritray.Windows/TaskbarWidget.cs").read_text(encoding="utf-8")
    block = source[source.index("string[] Dino"):]
    rows = re.findall(r'^\s+"([.#]+)",$', block.split("};", 1)[0], re.M)
    if not rows or len({len(r) for r in rows}) != 1:
        sys.exit("could not read a rectangular Dino grid from TaskbarWidget.cs")
    return rows


def runs(row: str):
    """Horizontal runs of '#' as (start, length), so the SVG uses one rect per run."""
    for m in re.finditer(r"#+", row):
        yield m.start(), len(m.group())


def write_svg(grid: list[str]) -> None:
    w, h = len(grid[0]), len(grid)
    rects = "\n".join(
        f'  <rect x="{x}" y="{y}" width="{n}" height="1"/>'
        for y, row in enumerate(grid) for x, n in runs(row))
    hex_color = "#%02x%02x%02x" % COLOR
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w * 32}" height="{h * 32}" '
           f'shape-rendering="crispEdges" fill="{hex_color}">\n  <title>Peritray</title>\n{rects}\n</svg>\n')
    (ROOT / "assets/logo.svg").write_text(svg, encoding="utf-8")


def png(width: int, height: int, rgba_rows: list[bytes]) -> bytes:
    def chunk(kind: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + r for r in rgba_rows)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def write_pngs(grid: list[str]) -> None:
    side = max(len(grid[0]), len(grid))           # square canvas, transparent padding
    top = (side - len(grid)) // 2
    clear, ink = bytes(4), bytes((*COLOR, 255))
    cells = [[clear] * side for _ in range(side)]
    for y, row in enumerate(grid):
        for x, c in enumerate(row):
            if c == "#":
                cells[top + y][x] = ink
    for size in PNG_SIZES:
        k = size // side
        rows = [b"".join(px * k for px in line) for line in cells for _ in range(k)]
        (ROOT / f"assets/logo-{size}.png").write_bytes(png(side * k, side * k, rows))


if __name__ == "__main__":
    grid = read_grid()
    write_svg(grid)
    write_pngs(grid)
    print(f"wrote assets/logo.svg and {len(PNG_SIZES)} PNGs from a {len(grid[0])}x{len(grid)} grid")
