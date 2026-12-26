#!/usr/bin/env python3
"""Draws backdrop.svg and backdrop.png, the job site behind the app window. Needs rsvg-convert.
Everything is drawn here from simple shapes. Nothing comes from the game."""
import math, pathlib, random, subprocess

HERE = pathlib.Path(__file__).resolve().parent
W, H, GROUND = 680, 690, 124
R = random.Random(7)
out = []


def add(s):
    out.append(s)


def poly(points, fill, extra=""):
    add(f'<polygon points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in points)}" fill="{fill}" {extra}/>')


def pebble(x, y, r, fill, light):
    n = R.randint(5, 7)
    a0 = R.random() * 6.28
    pts = [(x + math.cos(a0 + i * 6.283 / n) * r * R.uniform(.75, 1.1), y + math.sin(a0 + i * 6.283 / n) * r * .7 * R.uniform(.75, 1.1)) for i in range(n)]
    poly(pts, fill)
    poly([pts[0], pts[1], pts[2], (x, y)], light)


def tyre(cx, cy, r):
    """A big off-road wheel: lugs, tyre, rim, hub."""
    for i in range(18):
        a = i * 20
        add(f'<rect x="{cx - 3.2:.1f}" y="{cy - r - 2.6:.1f}" width="6.4" height="7" rx="1" fill="#1c1a19" transform="rotate({a} {cx} {cy})"/>')
    add(f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="#2b2826"/><circle cx="{cx}" cy="{cy}" r="{r * .72:.1f}" fill="#1c1a19"/>')
    add(f'<circle cx="{cx}" cy="{cy}" r="{r * .56:.1f}" fill="#f2ae1c"/><circle cx="{cx}" cy="{cy}" r="{r * .40:.1f}" fill="#c98608"/>')
    for i in range(6):
        a = math.radians(i * 60 + 12)
        add(f'<circle cx="{cx + math.cos(a) * r * .29:.1f}" cy="{cy + math.sin(a) * r * .29:.1f}" r="1.5" fill="#5e3f06"/>')
    add(f'<circle cx="{cx}" cy="{cy}" r="{r * .15:.1f}" fill="#f2ae1c"/>')


def tread(x0, x1, y, h, dark, light):
    """A tyre print pressed into the dirt: two rows of slanted lugs."""
    add(f'<rect x="{x0}" y="{y - 2}" width="{x1 - x0}" height="{h + 4}" fill="{dark}" opacity=".35"/>')
    x = x0 - 14
    while x < x1:
        for top, lean in ((y, 9), (y + h * .54, -9)):
            hh = h * .46
            a, b = (lean, 0) if lean > 0 else (0, -lean)
            poly([(x + b, top), (x + 11 + b, top), (x + 11 + a, top + hh), (x + a, top + hh)], dark)
            poly([(x + b, top), (x + 11 + b, top), (x + 11 + b, top + 1.6), (x + b, top + 1.6)], light, 'opacity=".55"')
        x += 19


add(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}">')
add('<defs><linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8fc4e0"/><stop offset="1" stop-color="#dceef2"/></linearGradient>'
    '<linearGradient id="soil" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a4552b"/><stop offset=".45" stop-color="#7d3f22"/><stop offset="1" stop-color="#55291a"/></linearGradient></defs>')
add(f'<rect width="{W}" height="{GROUND + 10}" fill="url(#sky)"/>')
# far hills, pines, near hill
poly([(0, 86), (70, 62), (150, 80), (240, 50), (330, 78), (430, 58), (520, 80), (610, 56), (680, 72), (680, 140), (0, 140)], "#8fb36a")
poly([(240, 50), (330, 78), (300, 140), (210, 140)], "#7fa35c")
poly([(610, 56), (680, 72), (680, 140), (570, 140)], "#7fa35c")
for x, s in ((296, 1.0), (318, 1.25), (338, .9), (622, 1.15), (645, .95), (664, 1.3)):
    b = 100
    for k in range(3):
        w, t = (15 - k * 3.4) * s, b - (10 + k * 11) * s
        poly([(x - w, t), (x + w, t), (x, t - 17 * s)], "#2f6b3a" if k % 2 else "#285d33")
    add(f'<rect x="{x - 1.6 * s:.1f}" y="{b - 11 * s:.1f}" width="{3.2 * s:.1f}" height="{13 * s:.1f}" fill="#5b3a22"/>')
poly([(0, 100), (120, 92), (280, 101), (430, 94), (560, 102), (680, 95), (680, 140), (0, 140)], "#6f9f45")

# soil, with a jagged grass edge
add(f'<rect y="{GROUND}" width="{W}" height="{H - GROUND}" fill="url(#soil)"/>')
edge = [(0, GROUND - 12)]
x = 0
while x < W:
    x += R.uniform(12, 26)
    edge.append((min(x, W), GROUND - 12 + R.uniform(-2, 2)))
low = [(W, GROUND + 4)]
x = W
while x > 0:
    x -= R.uniform(9, 20)
    low.append((max(x, 0), GROUND + R.uniform(0, 9)))
poly(edge + low, "#5c9037")
for i in range(150):
    x, h = R.uniform(0, W), R.uniform(5, 12)
    poly([(x - 1.7, GROUND - 9), (x + 1.7, GROUND - 9), (x + R.uniform(-2, 3), GROUND - 9 - h)], R.choice(("#7fb84c", "#8cc653", "#6aa540")))

# facets and pebbles give the dirt its low-poly look
for i in range(70):
    x, y, s = R.uniform(-20, W), R.uniform(GROUND + 16, H), R.uniform(24, 70)
    poly([(x, y), (x + s, y + R.uniform(-12, 12)), (x + s * R.uniform(.3, .8), y + s * R.uniform(.25, .5))], R.choice(("#c06a38", "#3c1b10")), 'opacity=".045"')
for i in range(170):
    x, y = R.uniform(0, W), R.uniform(GROUND + 14, H)
    t = (y - GROUND) / (H - GROUND)
    pebble(x, y, R.uniform(1.8, 7.0), "#8a4a2a" if t < .4 else "#6d3820", "#b56a42" if t < .4 else "#8f5233")

# prints across the dirt, behind the belt and at the foot of the window
tread(0, W, 139, 30, "#67321b", "#c27a4e")
tread(0, W, 657, 26, "#3f1d12", "#84492d")

# the backhoe, carrying the block from the logo. Its digging arm is at the back, on the left
add('<g transform="translate(424 8)">')
add('<path d="M6 58 L16 58 L16 80 L4 80 Z" fill="#7c5206"/>')                                                  # the post it swings on
add('<path d="M14 66 L-8 34 Q-14 24 -26 21 L-24 11 Q-6 13 2 27 L22 58 Z" fill="#f2ae1c"/>')                   # boom
add('<path d="M14 66 L-8 34 Q-14 24 -26 21 L-25.4 17.5 Q-12 20 -4 32 L18 62 Z" fill="#c98608"/>')
add('<path d="M8 44 L-10 22 L-7 20 L11 42 Z" fill="#8d8f8e"/>')                                                # ram
add('<path d="M-31 10 L-21 14 L-41 66 L-49 63 Z" fill="#f2ae1c"/><path d="M-31 10 L-28 11.2 L-46 64 L-49 63 Z" fill="#c98608"/>')   # stick
add('<path d="M-52 60 L-36 66 Q-32 84 -44 92 L-62 86 L-59 82 L-50 82 Q-46 76 -52 60 Z" fill="#3a3634"/>')      # bucket
add('<path d="M-62 86 L-68 90 L-58 88 Z M-56 88 L-61 93 L-51 90 Z M-50 90 L-54 95 L-45 92 Z" fill="#d9dad8"/>')  # teeth
add('<circle cx="-26" cy="16" r="4" fill="#3a3634"/><circle cx="-44" cy="63" r="3.4" fill="#7c5206"/><circle cx="12" cy="62" r="4" fill="#3a3634"/>')   # pins
add('<path d="M96 60 L150 78 L148 87 L92 70 Z" fill="#c98608"/>')                                            # lift arm
add('<path d="M116 60 L143 76 L140 80 L113 64 Z" fill="#8d8f8e"/>')                                          # ram
poly([(158, 34), (183, 43), (183, 66), (158, 76), (134, 66), (134, 43)], "#fff1cf")                          # block
poly([(158, 53), (183, 43), (183, 66), (158, 76)], "#dcc48d")
poly([(158, 53), (134, 43), (158, 34), (183, 43)], "#ffffff")
add('<path d="M128 48 L137 48 L143 68 L196 68 L190 88 Q187 94 178 94 L148 94 Q138 94 135 86 Z" fill="#f2ae1c"/>')   # bucket
add('<path d="M135 84 L191 84 L190 88 Q187 94 178 94 L148 94 Q138 94 135 86 Z" fill="#c98608"/><path d="M190 66 L206 66 L204 72 L194 74 Z" fill="#d9dad8"/>')
add('<path d="M4 46 L52 42 L52 82 L8 82 Q2 82 2 74 Z" fill="#f2ae1c"/><path d="M2 68 L52 68 L52 82 L8 82 Q2 82 2 74 Z" fill="#c98608"/>')   # engine
for k in range(4):
    add(f'<rect x="9" y="{51 + k * 4}" width="17" height="2" fill="#7c5206"/>')
add('<rect x="34" y="24" width="5" height="19" rx="1.5" fill="#3a3634"/>')                                    # exhaust
add('<path d="M50 12 L94 12 L102 60 L102 78 L50 78 Z" fill="#f2ae1c"/><path d="M56 18 L74 18 L74 46 L56 46 Z M78 18 L90 18 L95 46 L78 46 Z" fill="#33505c"/>')   # cab
add('<path d="M56 18 L66 18 L56 34 Z M78 18 L84 18 L78 28 Z" fill="#6f97a5"/><rect x="46" y="8" width="52" height="6" rx="2" fill="#3a3634"/>')
add('<path d="M50 64 L102 64 L102 78 L50 78 Z" fill="#c98608"/>')
tyre(30, 83, 24)
tyre(103, 83, 24)
add('</g>')
add('</svg>')

(HERE / "backdrop.svg").write_text("\n".join(out) + "\n")
subprocess.run(["rsvg-convert", "-w", str(W * 2), "-h", str(H * 2), str(HERE / "backdrop.svg"), "-o", str(HERE / "backdrop.png")], check=True)
