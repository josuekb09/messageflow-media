"""Draws the MessageFlow logo (assets/logo/messageflow.svg) at every size, and the .ico.

Usage: py -I tools/Brand/make_logo.py [output folder, default assets/logo]
Same geometry as the SVG: blue rounded square 120x120 (radius 26), white M, stroke 12, round ends.
"""
import os
import struct
import sys
from io import BytesIO

from PIL import Image, ImageDraw

BLUE, WHITE = (0x25, 0x63, 0xEB, 255), (255, 255, 255, 255)
POINTS = [(34, 86), (34, 42), (60, 70), (86, 42), (86, 86)]
ICO_SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
PNG_SIZES = [16, 32, 48, 64, 128, 180, 192, 256, 512, 1024]


def draw(size):
    factor = 16 if size <= 64 else 4
    side = size * factor
    k = side / 120
    # The square and the M are two masks, so no dark fringe appears on the edges.
    square, mark = Image.new("L", (side, side), 0), Image.new("L", (side, side), 0)
    ImageDraw.Draw(square).rounded_rectangle((0, 0, side - 1, side - 1), 26 * k, fill=255)
    pen, half = ImageDraw.Draw(mark), 6 * k
    points = [(x * k, y * k) for x, y in POINTS]
    pen.line(points, fill=255, width=round(12 * k))
    for x, y in points:
        pen.ellipse((x - half, y - half, x + half, y + half), fill=255)
    square, mark = (mask.resize((size, size), Image.BOX) for mask in (square, mark))
    image = Image.new("RGBA", (size, size), BLUE)
    image.paste(WHITE, (0, 0), mark)
    image.putalpha(square)
    return image


def png(image):
    data = BytesIO()
    image.save(data, "PNG", optimize=True)
    return data.getvalue()


def write_ico(path, sizes):
    frames = [png(draw(size)) for size in sizes]
    offset = 6 + 16 * len(frames)
    with open(path, "wb") as file:
        file.write(struct.pack("<HHH", 0, 1, len(frames)))
        for size, frame in zip(sizes, frames):
            file.write(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(frame), offset))
            offset += len(frame)
        for frame in frames:
            file.write(frame)


def wizard(path, width, height, logo):
    """Pictures of the installer pages (Inno Setup wants BMP, and draws them on white)."""
    page = Image.new("RGB", (width, height), (255, 255, 255))
    mark = draw(logo)
    page.paste(mark, ((width - logo) // 2, (height - logo) // 2), mark)
    page.save(path)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "assets", "logo")
    os.makedirs(out, exist_ok=True)
    for size in PNG_SIZES:
        with open(os.path.join(out, f"messageflow-{size}.png"), "wb") as file:
            file.write(png(draw(size)))
    write_ico(os.path.join(out, "MessageFlow.ico"), ICO_SIZES)
    for scale in (100, 150, 200):
        wizard(os.path.join(out, f"wizard-small-{scale}.bmp"), 55 * scale // 100, 55 * scale // 100, 46 * scale // 100)
        wizard(os.path.join(out, f"wizard-large-{scale}.bmp"), 164 * scale // 100, 314 * scale // 100, 110 * scale // 100)
