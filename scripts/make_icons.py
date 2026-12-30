"""Write simple multi-size ICO files without third-party libraries."""
from __future__ import annotations

import os
import struct


def _pixel(x: int, y: int, size: int, fill: tuple[int, int, int], mark: str) -> tuple[int, int, int, int]:
    nx = (x + 0.5) / size
    ny = (y + 0.5) / size
    margin = 0.08
    radius = 0.18
    inside = margin <= nx <= 1 - margin and margin <= ny <= 1 - margin
    if inside:
        # rounded-rect corners
        cx = margin + radius if nx < margin + radius else (1 - margin - radius if nx > 1 - margin - radius else nx)
        cy = margin + radius if ny < margin + radius else (1 - margin - radius if ny > 1 - margin - radius else ny)
        if (nx - cx) ** 2 + (ny - cy) ** 2 > radius ** 2 and (
            nx < margin + radius or nx > 1 - margin - radius
        ) and (ny < margin + radius or ny > 1 - margin - radius):
            inside = False
    if not inside:
        return (0, 0, 0, 0)

    r, g, b = fill
    # taskbar-like stripe
    if 0.72 <= ny <= 0.86 and 0.18 <= nx <= 0.82:
        return (255, 255, 255, 255)
    if 0.76 <= ny <= 0.82 and 0.22 <= nx <= 0.30:
        return (r, g, b, 255)

    if mark == "grid":
        if 0.22 <= nx <= 0.78 and 0.18 <= ny <= 0.62:
            col = int((nx - 0.22) / 0.19)
            row = int((ny - 0.18) / 0.22)
            if 0 <= col <= 2 and 0 <= row <= 1:
                lx = (nx - 0.22) - col * 0.19
                ly = (ny - 0.18) - row * 0.22
                if 0.02 <= lx <= 0.15 and 0.03 <= ly <= 0.16:
                    return (255, 255, 255, 255)
    elif mark == "play":
        if 0.34 <= nx <= 0.70 and 0.22 <= ny <= 0.62:
            t = (ny - 0.22) / 0.40
            left = 0.38
            right = 0.38 + 0.28 * (1 - abs(t - 0.5) * 2)
            if left <= nx <= right:
                return (255, 255, 255, 255)
    elif mark.isdigit() or mark in {"A", "T", "S"}:
        # block letter / digit in the upper area
        glyph = {
            "1": ["0110", "1110", "0110", "0110", "1111"],
            "2": ["1111", "0001", "1111", "1000", "1111"],
            "3": ["1111", "0001", "0111", "0001", "1111"],
            "4": ["1001", "1001", "1111", "0001", "0001"],
            "A": ["0110", "1001", "1111", "1001", "1001"],
            "T": ["1111", "0110", "0110", "0110", "0110"],
            "S": ["1111", "1000", "1111", "0001", "1111"],
        }.get(mark)
        if glyph and 0.30 <= nx <= 0.70 and 0.18 <= ny <= 0.62:
            gx = int((nx - 0.30) / 0.40 * 4)
            gy = int((ny - 0.18) / 0.44 * 5)
            gx = min(3, max(0, gx))
            gy = min(4, max(0, gy))
            if glyph[gy][gx] == "1":
                return (255, 255, 255, 255)
    return (r, g, b, 255)


def write_ico(path: str, fill: tuple[int, int, int], mark: str) -> None:
    sizes = [16, 32, 48, 256]
    images: list[bytes] = []
    for size in sizes:
        xor = bytearray()
        and_row_bytes = ((size + 31) // 32) * 4
        mask = bytearray()
        for y in range(size - 1, -1, -1):
            mask_bits = 0
            mask_count = 0
            row_mask = bytearray()
            for x in range(size):
                r, g, b, a = _pixel(x, y, size, fill, mark)
                xor += bytes((b, g, r, a))
                bit = 1 if a < 128 else 0
                mask_bits = (mask_bits << 1) | bit
                mask_count += 1
                if mask_count == 8:
                    row_mask.append(mask_bits)
                    mask_bits = 0
                    mask_count = 0
            if mask_count:
                row_mask.append(mask_bits << (8 - mask_count))
            while len(row_mask) < and_row_bytes:
                row_mask.append(0)
            mask += row_mask
        header = struct.pack(
            "<IiiHHIIiiII",
            40,
            size,
            size * 2,
            1,
            32,
            0,
            len(xor) + len(mask),
            0,
            0,
            0,
            0,
        )
        images.append(header + xor + mask)

    offset = 6 + 16 * len(images)
    buf = bytearray(struct.pack("<HHH", 0, 1, len(images)))
    for size, image in zip(sizes, images):
        w = 0 if size >= 256 else size
        h = 0 if size >= 256 else size
        buf += struct.pack("<BBBBHHII", w, h, 0, 0, 1, 32, len(image), offset)
        offset += len(image)
    for image in images:
        buf += image
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(buf)


def main() -> None:
    root = r"C:\agent"
    specs = [
        (os.path.join(root, "assets", "app.ico"), (30, 90, 168), "grid"),
        (os.path.join(root, "src", "TaskleistenStarter", "Assets", "app.ico"), (30, 90, 168), "grid"),
        (os.path.join(root, "assets", "octoplant-1.ico"), (0, 122, 110), "1"),
        (os.path.join(root, "assets", "octoplant-2.ico"), (0, 140, 90), "2"),
        (os.path.join(root, "assets", "octoplant-3.ico"), (20, 110, 150), "3"),
        (os.path.join(root, "assets", "octoplant-4.ico"), (40, 90, 160), "4"),
        (os.path.join(root, "assets", "tia-portal.ico"), (0, 120, 80), "T"),
        (os.path.join(root, "assets", "service.ico"), (160, 70, 40), "S"),
        (os.path.join(root, "assets", "admin.ico"), (170, 40, 40), "A"),
    ]
    for path, fill, mark in specs:
        write_ico(path, fill, mark)
        print(path)


if __name__ == "__main__":
    main()
