#!/usr/bin/env python3
"""Render the Gallery masthead backdrop, source/horizon-1920.jpg.

The masthead of gallery.html shows an orbital horizon. The photograph first
proposed for it carried no record of its photographer, source or licence, and
VISUAL_CREDITS.txt credits every visual the Gallery ships, so the backdrop is
drawn here instead: a planet limb, its atmosphere glow, an ocean with a sun
glint and a sparse star field, all computed from the numbers below. No
photograph, no third-party artwork and no generative AI goes into it, and the
same Pillow/numpy produce the same bytes, so the file is its own provenance.

    python3 integration/gallery/make_masthead.py      # rewrites source/horizon-1920.jpg
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).resolve().parent
OUT = HERE / "source" / "horizon-1920.jpg"
W, H = 1920, 1078
RADIUS = 5200.0             # planet radius in pixels: a gentle curve across the frame
HORIZON_Y = 610.0           # limb height at the centre column
SEED = 1982


def render():
    y, x = np.mgrid[0:H, 0:W].astype(np.float64)
    cx, cy = W / 2.0, HORIZON_Y + RADIUS
    d = np.hypot(x - cx, y - cy) - RADIUS        # <0 inside the planet, >0 in space

    img = np.zeros((H, W, 3))
    # space: near-black, a touch of navy towards the limb
    space = np.clip(1.0 - d / 420.0, 0, 1) ** 3
    img[...] = np.stack([2 + 6 * space, 4 + 12 * space, 10 + 30 * space], -1)

    # stars, deterministic
    rng = np.random.default_rng(SEED)
    sx, sy = rng.integers(0, W, 900), rng.integers(0, H, 900)
    keep = d[sy, sx] > 60
    level = rng.uniform(60, 200, keep.sum())
    img[sy[keep], sx[keep]] = np.stack([level, level, level * 1.05], -1)

    # ocean: deep navy at the limb, lighter steel blue towards the viewer
    depth = np.clip(-d / (H - HORIZON_Y + 200), 0, 1)
    ocean = np.stack([18 + 40 * depth, 38 + 70 * depth, 62 + 92 * depth], -1)
    # sun glint: a warm ellipse below the limb, right of centre
    gx, gy = (x - W * 0.58) / 520.0, (y - (HORIZON_Y + 250)) / 170.0
    glint = np.exp(-(gx ** 2 + gy ** 2)) * np.clip(-d / 40.0, 0, 1)
    ocean += np.stack([150 * glint, 128 * glint, 85 * glint], -1)
    # haze towards the limb
    haze = np.exp(d / 60.0) * (d < 0)
    ocean += np.stack([40 * haze, 70 * haze, 110 * haze], -1)
    inside = (d < 0)[..., None]
    img = np.where(inside, ocean, img)

    # atmosphere: a thin bright line on the limb fading outwards into space
    glow = np.exp(-np.abs(d) / 5.0) * 1.0 + np.exp(-np.clip(d, 0, None) / 28.0) * (d >= 0) * 0.55
    img += np.stack([60 * glow, 140 * glow, 255 * glow], -1)

    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGB")
    return im.filter(ImageFilter.GaussianBlur(0.6))


def main():
    render().save(OUT, "JPEG", quality=88, optimize=True, progressive=True)
    print(f"wrote {OUT.relative_to(HERE.parents[1])} ({OUT.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
