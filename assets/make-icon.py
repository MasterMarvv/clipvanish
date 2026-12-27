#!/usr/bin/env python3
"""Draws clipvanish.ico and clipvanish.png. Needs nothing but Python."""
import math
import pathlib
import struct
import zlib

HERE = pathlib.Path(__file__).parent
SAMPLES = 4


def rounded_box(x, y, half, radius):
    dx, dy = max(abs(x) - half + radius, 0), max(abs(y) - half + radius, 0)
    return math.hypot(dx, dy) <= radius


def color_at(x, y, small):
    """Coordinates from -1 to 1. Returns r, g, b, a from 0 to 1."""
    if not rounded_box(x, y, 0.98, 0.42):
        return 0, 0, 0, 0
    t = (x + y + 2) / 4
    back = (0.00 + 0.05 * t, 0.62 - 0.27 * t, 0.96 - 0.16 * t)
    outer, thick, arm = (0.70, 0.22, 0.42) if small else (0.66, 0.13, 0.36)
    ax, ay = abs(x), abs(y)
    corner = (max(ax, ay) <= outer and max(ax, ay) >= outer - thick and min(ax, ay) >= outer - arm)
    if corner:
        return 1, 1, 1, 1
    # Countdown ring: full at the top right, fading out clockwise.
    r = math.hypot(x, y)
    if small:
        return (1, 1, 1, 1) if r <= 0.24 else (*back, 1)
    if 0.23 <= r <= 0.36:
        angle = (math.atan2(x, -y) / (2 * math.pi)) % 1
        k = max(0.12, 1 - angle)
        return tuple(b + (1 - b) * k for b in back) + (1,)
    return (*back, 1)


def render(size):
    rows = []
    for py in range(size):
        row = bytearray()
        for px in range(size):
            r = g = b = a = 0.0
            for sy in range(SAMPLES):
                for sx in range(SAMPLES):
                    x = (px + (sx + 0.5) / SAMPLES) / size * 2 - 1
                    y = (py + (sy + 0.5) / SAMPLES) / size * 2 - 1
                    cr, cg, cb, ca = color_at(x, y, size <= 24)
                    r, g, b, a = r + cr * ca, g + cg * ca, b + cb * ca, a + ca
            scale = 1 / a if a else 0
            row += bytes(round(v * 255) for v in (r * scale, g * scale, b * scale, a / SAMPLES**2))
        rows.append(bytes(row))
    return rows


def png(size, rows):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    head = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", head)
            + chunk(b"IDAT", zlib.compress(b"".join(b"\0" + r for r in rows), 9)) + chunk(b"IEND", b""))


def bmp(size, rows):
    pixels = b"".join(bytes(v for i in range(0, len(r), 4) for v in (r[i + 2], r[i + 1], r[i], r[i + 3]))
                      for r in reversed(rows))
    mask = bytes((size + 31) // 32 * 4 * size)
    return struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, len(pixels), 0, 0, 0, 0) + pixels + mask


images = []
for size in (16, 20, 24, 32, 40, 48, 64, 256):
    rows = render(size)
    images.append((size, png(size, rows) if size == 256 else bmp(size, rows)))
    if size == 256:
        (HERE / "clipvanish.png").write_bytes(images[-1][1])

offset = 6 + 16 * len(images)
ico = struct.pack("<HHH", 0, 1, len(images))
for size, data in images:
    ico += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
(HERE / "clipvanish.ico").write_bytes(ico + b"".join(data for _, data in images))
