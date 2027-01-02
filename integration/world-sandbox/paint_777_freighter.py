#!/usr/bin/env python3
"""Paints the 777-300ERSF's texture, liveries/b777_300ersf_kalitta.png.

MayaVT's 777-300ER (Workshop 3858093696) takes its paint from one picture onto
which both sides of the aircraft are laid flat. This draws a new one from
nothing, in Kalitta Air's colours after photographs of N778CK and N779CK on
Wikimedia Commons (read 2 January 2027); no pixel of the author's goes into it.
Run it by hand after a change; the picture is committed, and own_aircraft.py puts
it into the pack's gco_liveries.

Where things lie, measured on the author's b777_300er_liveries.obj, lengths in
the model's units of 68.05 m, z forward and y up:
  sides   u = 0.4995 - 0.866 z, v = 0.457 + 0.87 y on the right, 0.754 + 0.87 y
          on the left. So the nose is at the left of the picture on both, and
          lettering on the right side is drawn mirrored.
  wings   u = 0.5 + 0.96 x, v = 0.5 + 0.84 z: plain grey here.
  engines two boxes at the lower left.

    python3 integration/world-sandbox/paint_777_freighter.py [FILE]
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parent / "liveries/b777_300ersf_kalitta.png"
FONT = "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf"   # SIL Open Font License
SIZE, METRES, NOSE = 4096, 68.05, 0.5431
WHITE, GREY, RED, GOLD, BLACK, LINE = (246, 247, 248), (212, 215, 218), (190, 24, 40), (222, 164, 66), (28, 28, 34), (168, 172, 176)
RIGHT, LEFT = 0.457, 0.754
# The box of each side in the picture (v from below), and of the engines.
BAND = {RIGHT: (0.36, 0.64), LEFT: (0.657, 0.938)}
ENGINES = ((0.03, 0.225, 0.156, 0.29), (0.187, 0.225, 0.313, 0.29), (0.038, 0.976, 0.056, 0.992))


def spot(side, back, up):
    """The pixel of a place so many metres behind the nose and above the middle of the hull."""
    u = 0.4995 - 0.866 * (NOSE - back / METRES)
    return u * SIZE, (1 - (side + 0.87 * up / METRES)) * SIZE


def shape(draw, side, places, colour):
    draw.polygon([spot(side, *p) for p in places], fill=colour)


def words(picture, side, text, front, rear, middle, height, wide=True):
    """Lettering between two distances from the nose, reading the right way on its side."""
    (x0, y0), (x1, y1) = spot(side, front, middle + height / 2), spot(side, rear, middle - height / 2)
    font = ImageFont.truetype(FONT, 400)
    gap = 90 if wide else 20
    sizes = [font.getbbox(c) if c != " " else (0, 0, 190, 0) for c in text]
    drawn = Image.new("L", (sum(b[2] - b[0] + gap for b in sizes) - gap, 400), 0)
    pen, x = ImageDraw.Draw(drawn), 0
    for c, b in zip(text, sizes):
        pen.text((x - b[0], 0), c, 255, font)
        x += b[2] - b[0] + gap
    drawn = drawn.crop(drawn.getbbox()).resize((round(x1 - x0), round(y1 - y0)), Image.LANCZOS)
    if side == RIGHT:
        drawn = drawn.transpose(Image.FLIP_LEFT_RIGHT)
    picture.paste(BLACK, (round(x0), round(y0)), drawn)


def emblem(draw, side, front, rear, middle, height):
    """Kalitta's winged bars: four black bars edged in gold, the lower the shorter."""
    step = height / 4
    for n in range(4):
        top, cut = middle + height / 2 - n * step, n * 0.16 * (rear - front)
        for colour, edge in ((GOLD, 0), (BLACK, 0.06)):
            shape(draw, side, [(front + cut + edge, top - edge), (rear - edge, top - edge),
                               (rear - edge, top - step * 0.78 + edge), (front + cut + 0.1 + edge, top - step * 0.78 + edge)], colour)


def paint():
    big = Image.new("RGB", (SIZE, SIZE), GREY)
    draw = ImageDraw.Draw(big)
    for left, low, right, high in ENGINES:
        draw.rectangle([left * SIZE, (1 - high) * SIZE, right * SIZE, (1 - low) * SIZE], fill=WHITE)
    for side, (low, high) in BAND.items():
        box = (0, round((1 - high) * SIZE), SIZE, round((1 - low) * SIZE))
        draw.rectangle([box[0], box[1], box[2] - 1, box[3] - 1], fill=WHITE)
        # The tail: a red sash, a gold one and a red one, from the fin down to the belly.
        front = [(73.2, 13.2), (64.0, 3.0), (60.2, -0.4), (55.3, -3.9)]
        middle = [(73.2, 8.9), (66.1, 1.6), (63.4, -1.0), (60.0, -3.9)]
        back = [(71.8, 5.0), (66.9, 0.1), (65.2, -1.5), (62.6, -3.9)]
        end = [(74.4, 5.0), (70.3, 2.2), (69.4, 0.9), (67.2, -1.2), (64.2, -2.5), (62.9, -3.9)]
        shape(draw, side, front + middle[::-1], RED)
        shape(draw, side, middle + back[::-1] + [(74.6, 8.0)], GOLD)
        shape(draw, side, back + end[::-1] + [(74.6, 7.6)], RED)
        words(big, side, "KALITTA AIR", 13.2, 31.4, 1.5, 1.45)
        emblem(draw, side, 9.6, 12.2, 1.5, 1.25)
        emblem(draw, side, 32.4, 34.9, 1.5, 1.25)
        words(big, side, "N779CK", 55.4, 57.3, 0.6, 0.4, wide=False)
    # The main deck's cargo door, 3.7 by 3.1 m, on the left behind the wing.
    corners = [spot(LEFT, d, h) for d, h in ((49.4, 2.45), (53.1, 2.45), (53.1, -0.6), (49.4, -0.6), (49.4, 2.45))]
    draw.line(corners, fill=LINE, width=4, joint="curve")
    return big


if __name__ == "__main__":
    target = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    target.parent.mkdir(parents=True, exist_ok=True)
    paint().save(target, optimize=True)
    print(target, target.stat().st_size)
