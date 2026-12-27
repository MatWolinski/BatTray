"""Generates assets/logo.svg, assets/logo.ico and assets/logo-<size>.png from the bat grid below.

The logo is a bat (BatTray). The in-app stand-in when no device is shown stays the dinosaur in
TaskbarWidget.cs; the two are deliberately different pictures.
Usage: python3 tools/make_logo.py
"""
import re
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
COLOR = (120, 200, 120)          # same green as the in-app stand-in
PNG_SIZES = (64, 128, 256, 512)
ICO_SIZES = (16, 32, 48, 64, 128, 256)     # the program's icon in Explorer and the Start menu


# One character per pixel ('#' = filled; the two holes in the head are its eyes). 16 wide so every PNG size is
# a whole multiple of a pixel.
BAT = [
    ".....#....#.....",
    "..#..######..#..",
    ".###.#.##.#.###.",
    "#####.####.#####",
    "######.##.######",
    "#######..#######",
    "#.##.##..##.##.#",
]


def read_grid() -> list[str]:
    assert len({len(r) for r in BAT}) == 1 and all(r == r[::-1] for r in BAT), "bat must be rectangular and symmetric"
    return BAT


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
           f'shape-rendering="crispEdges" fill="{hex_color}">\n  <title>BatTray</title>\n{rects}\n</svg>\n')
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
    def scaled(size: int) -> bytes:
        k = size // side
        rows = [b"".join(px * k for px in line) for line in cells for _ in range(k)]
        return png(side * k, side * k, rows)

    for size in PNG_SIZES:
        (ROOT / f"assets/logo-{size}.png").write_bytes(scaled(size))
    write_ico([(size, scaled(size)) for size in ICO_SIZES])


def write_ico(images: list[tuple[int, bytes]]) -> None:
    """An ICO holding PNG images: a header, one directory entry per image, then the images."""
    offset = 6 + 16 * len(images)
    entries = b""
    for size, data in images:
        entries += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(data), offset)   # 0 means 256
        offset += len(data)
    header = struct.pack("<HHH", 0, 1, len(images))
    (ROOT / "assets/logo.ico").write_bytes(header + entries + b"".join(data for _, data in images))


if __name__ == "__main__":
    grid = read_grid()
    write_svg(grid)
    write_pngs(grid)
    print(f"wrote assets/logo.svg and {len(PNG_SIZES)} PNGs and logo.ico from a {len(grid[0])}x{len(grid)} grid")
