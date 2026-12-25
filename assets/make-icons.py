#!/usr/bin/env python3
"""Remakes logo.png, logo.ico and setup.bmp from logo.svg. Needs rsvg-convert and Pillow. Only after changing the logo."""
import io, pathlib, subprocess
from PIL import Image

HERE = pathlib.Path(__file__).resolve().parent


def draw(size):
    png = subprocess.run(["rsvg-convert", "-w", str(size), "-h", str(size), str(HERE / "logo.svg")], check=True, capture_output=True).stdout
    return Image.open(io.BytesIO(png)).convert("RGBA")


sizes = [256, 128, 64, 48, 40, 32, 24, 20, 16]
images = [draw(s) for s in sizes]
images[0].save(HERE / "logo.png", optimize=True)
images[0].save(HERE / "logo.ico", sizes=[(s, s) for s in sizes], append_images=images[1:])
small = Image.new("RGB", (138, 138), "white")   # the corner picture in setup
logo = draw(130)
small.paste(logo, (4, 4), logo)
small.save(HERE / "setup.bmp")
