#!/usr/bin/env python3
"""PiPPy SVG brand assets (single logo + wordmarks only) + PNG exports.

Design:
  - The icon (dark pill, white capsule, pale sparkle star) matches the
    final icon in pippy-wordmark-wide.svg, hand-built from measured
    geometry, reused at identical proportions in every lockup.
  - The tile face is rebuilt the same way (capsule + sparkle star) --
    no traced square block over the face.
  - Wordmarks are traced with potrace from the supplied artwork at full
    resolution (single ink layer).
  - Every SVG is also rendered to assets/png/ (transparent) at 2x its
    viewBox width (min 1024px) via make_pngs().
  - No banners, doodles, collages or multi-logo sheets.

Requires: Pillow, potrace, cairosvg. Run: python3 scripts/make_svg_assets.py
"""
import pathlib
import re
import subprocess
import tempfile

from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC = pathlib.Path('/tmp/pippy2/PiPPy')
OUT = ROOT / 'assets' / 'svg'
PNG_OUT = ROOT / 'assets' / 'png'
OUT.mkdir(parents=True, exist_ok=True)
PNG_OUT.mkdir(parents=True, exist_ok=True)
TMP = pathlib.Path(tempfile.mkdtemp(prefix='pippy-svg-'))

BLUE = '#0A84FF'       # legacy strong blue (unused by final icon)
TILE_DARK = '#111317'  # tile body colour (measured avg of opaque pixels in reference)
TILE_BAR = '#C8D6F0'   # sampled pale bar colour in tile face
PILL_FILL = '#101216'  # final icon pill (measured avg in wide artwork)
BAR_FILL = '#D5DBE9'   # final icon sparkle star (measured avg)

_n = [0]
def _tmp(name):
    _n[0] += 1
    return TMP / f'{_n[0]:03d}-{name}'

def load(name):
    return Image.open(SRC / name).convert('RGB')

def subject_bbox(im, bg, thresh=55, pad=8):
    w, h = im.size
    small = im.resize((max(1, w // 2), max(1, h // 2)))
    sw, sh = small.size
    px = small.load()
    minx, miny, maxx, maxy = sw, sh, -1, -1
    for y in range(sh):
        for x in range(sw):
            r, g, b = px[x, y]
            if abs(r - bg[0]) + abs(g - bg[1]) + abs(b - bg[2]) > thresh:
                minx = min(minx, x); maxx = max(maxx, x)
                miny = min(miny, y); maxy = max(maxy, y)
    if maxx < 0:
        return (0, 0, w, h)
    return (max(0, minx * 2 - pad), max(0, miny * 2 - pad),
            min(w, (maxx + 1) * 2 + pad), min(h, (maxy + 1) * 2 + pad))

def trace_mask(mask_img, fill, turdsize=2, alphamax=1.0, opttolerance=0.2):
    w, h = mask_img.size
    pbm = _tmp('mask.pbm')
    bw = mask_img.point(lambda v: 0 if v > 127 else 255).convert('1')
    bw.save(pbm)
    svg = _tmp('trace.svg')
    subprocess.run(['potrace', '-s', '-b', 'svg', '-t', str(turdsize),
                    '-a', str(alphamax), '-O', str(opttolerance),
                    str(pbm), '-o', str(svg)], check=True,
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    text = svg.read_text(encoding='utf-8')
    paths = re.findall(r'<path d="([^"]+)"', text)
    return paths, w, h

def svg_wrap(w, h, body, title, vx=0, vy=0):
    # vx/vy allow the viewBox origin to sit left/above 0 so artwork placed
    # at negative coordinates (rebuilt icons) is not clipped.
    nl = chr(10)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{vx} {vy} {w} {h}" '
            f'width="{w}" height="{h}" role="img" aria-label="{title}">' + nl
            + f'<title>{title}</title>' + nl + body + nl + '</svg>' + nl)

def write_svg(name, w, h, body, title, vx=0, vy=0):
    p = OUT / name
    p.write_text(svg_wrap(w, h, body, title, vx, vy), encoding='utf-8')
    print(f'wrote {p.relative_to(ROOT)}  ({p.stat().st_size} bytes, {w}x{h})')
    return p

def layer_from_mask(mask, fill, **kw):
    paths, w, h = trace_mask(mask, fill, **kw)
    if not paths:
        return ''
    d = ' '.join(paths)
    return (f'<g transform="translate(0,{h}) scale(0.1,-0.1)">'
            f'<path d="{d}" fill="{fill}"/></g>')

def ink_mask(im, pred):
    w, h = im.size
    out = Image.new('L', (w, h), 0)
    px = im.load(); op = out.load()
    for y in range(h):
        for x in range(w):
            if pred(*px[x, y]):
                op[x, y] = 255
    return out

def is_white(r, g, b):
    return r > 170 and g > 170 and b > 170

def is_blue(r, g, b):
    return b > 130 and b > r + 45 and b > g + 8

def is_dark(r, g, b):
    return r < 80 and g < 80 and b < 90

def is_black_ink(r, g, b):
    return r < 140 and g < 140 and b < 150

# ------------------------------------------------------------ shared icon
# FINAL icon geometry, measured from the icon inside pippy-wordmark-wide
# (source Screenshot_2026_1212_180348.png, crop box (34,104)-(1002,398)):
#   pill:    x9..390, y13..173  (382x161, rx 71, fill #101216)
#   capsule: x68..187, y79..107 (120x29, rx 14.5 stadium, white)
#   bar:     pale teardrop, main body x250..347, y86..147, tip spike to
#            y71 at x285..308; widest row y98 (x250..345); avg #D5DBE9.
#            NOT the old app.ico blue square (#0A84FF) — the wide-wordmark
#            icon is the final design, so every asset reuses this group.
# Unit box: 400x186 (pill bbox + 9px margin), origin at crop (0,0).
ICON_W, ICON_H = 400, 186
PILL_FILL = '#101216'
BAR_FILL = '#D5DBE9'
# The "bar" is a 4-point sparkle/star (concave diamond): sharp tips at
# top/bottom/left/right with pinched waists between them. Measured in
# wide-crop coords: tips top (297,62), bottom (298,151), left (250,98),
# right (347,98); waist half-width ~7px at mid-edges. The old teardrop
# Bezier flattened the waists, reading as a blob — fixed with a true
# sparkle outline (concave quadratic edges through the tips).
def sparkle_path(cx, cy, rx, ry, waist=0.07):
    # 4-point sparkle: sharp tips T/R/B/L with concave edges between them.
    # Each edge is TWO quadratic segments meeting at a waist point ON the
    # curve (not a control point): tip -> waist -> tip, where the waist
    # sits `waist` (fraction of radius) from centre on the diagonal.
    # The curve passes through the waist, so the pinch is real — a single
    # Q with the waist as control only reaches halfway to it and reads as
    # a fat diamond (the bug this fixes).
    w = waist
    T = (cx, cy - ry)
    R = (cx + rx, cy)
    B = (cx, cy + ry)
    L = (cx - rx, cy)
    Wur = (cx + rx * w, cy - ry * w)
    Wlr = (cx + rx * w, cy + ry * w)
    Wll = (cx - rx * w, cy + ry * w)
    Wul = (cx - rx * w, cy - ry * w)
    # control points pulled toward centre along each tip->waist segment so
    # the curve hugs the straight tip-waist line then bends at the waist
    def ctrl(a, b, f=0.55):
        return (a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f)
    def edge(a, waist_pt, b):
        c1 = ctrl(a, waist_pt)
        c2 = ctrl(b, waist_pt)
        return (f'Q{c1[0]:.1f} {c1[1]:.1f} {waist_pt[0]:.1f} {waist_pt[1]:.1f} '
                f'Q{c2[0]:.1f} {c2[1]:.1f} {b[0]:.1f} {b[1]:.1f} ')
    d = f'M{T[0]:.1f} {T[1]:.1f} '
    d += edge(T, Wur, R)
    d += edge(R, Wlr, B)
    d += edge(B, Wll, L)
    d += edge(L, Wul, T)
    return d + 'Z'

# Wide-icon star in unit coords: centre (298.5,106.5), rx=48.5, ry=44.5.
BAR_PATH = sparkle_path(298.5, 106.5, 48.5, 44.5, waist=0.07)

def icon_group(x, y, w, h, pill=PILL_FILL):
    # Uniform scale from the 400x186 unit box into (x,y,w,h); the caller
    # passes the slot the icon occupied in the source artwork.
    nl = chr(10)
    s = w / float(ICON_W)
    def X(v): return x + v * s
    def Y(v): return y + v * s
    return (
        f'<rect x="{X(9):.2f}" y="{Y(13):.2f}" '
        f'width="{382 * s:.2f}" height="{161 * s:.2f}" rx="{71 * s:.2f}" fill="{pill}"/>'
        + nl
        + f'<rect x="{X(68):.2f}" y="{Y(79):.2f}" '
        f'width="{120 * s:.2f}" height="{29 * s:.2f}" rx="{14.5 * s:.2f}" fill="#FFFFFF"/>'
        + nl
        + f'<g transform="translate({x:.2f},{y:.2f}) scale({s:.6f})">'
        f'<path d="{BAR_PATH}" fill="{BAR_FILL}"/></g>'
    )

def white_pill_icon(x, y, w, h, star_fill):
    """White pill with transparent capsule hole + filled star (lockup icon).

    Geometry measured from lockup-dark.png icon part (pill 278x114 at
    (6,11), capsule hole (44,53)-(148,82), star centre (223.5,67.5)
    rx39.5 ry40.5), normalised to the pill box, then scaled to (w,h).
    """
    s = w / 278.0
    def X(v): return x + v * s
    def Y(v): return y + v * s
    def R(v): return v * s
    pill_d = (f'M{X(6):.2f} {Y(69):.2f} A{R(58):.2f} {R(58):.2f} 0 0 1 {X(64):.2f} {Y(11):.2f} '
              f'L{X(226):.2f} {Y(11):.2f} A{R(58):.2f} {R(58):.2f} 0 0 1 {X(284):.2f} {Y(69):.2f} '
              f'L{X(284):.2f} {Y(66):.2f} A{R(58):.2f} {R(58):.2f} 0 0 1 {X(226):.2f} {Y(124):.2f} '
              f'L{X(64):.2f} {Y(124):.2f} A{R(58):.2f} {R(58):.2f} 0 0 1 {X(6):.2f} {Y(66):.2f} Z')
    cap_d = (f'M{X(59):.2f} {Y(53):.2f} L{X(133):.2f} {Y(53):.2f} '
             f'A{R(15):.2f} {R(15):.2f} 0 0 1 {X(148):.2f} {Y(68):.2f} '
             f'A{R(15):.2f} {R(15):.2f} 0 0 1 {X(133):.2f} {Y(83):.2f} '
             f'L{X(59):.2f} {Y(83):.2f} '
             f'A{R(15):.2f} {R(15):.2f} 0 0 1 {X(44):.2f} {Y(68):.2f} '
             f'A{R(15):.2f} {R(15):.2f} 0 0 1 {X(59):.2f} {Y(53):.2f} Z')
    star_d = sparkle_path(X(223.5), Y(67.5), R(39.5), R(40.5), waist=0.10)
    return (f'<path fill-rule="evenodd" fill="#FFFFFF" d="{pill_d} {cap_d}"/>'
            f'<path d="{star_d}" fill="{star_fill}"/>')

def make_icon():
    # Standalone icon: unit box itself (400x186), pill inset by its margins.
    body = icon_group(0, 0, ICON_W, ICON_H)
    write_svg('pippy-icon.svg', ICON_W, ICON_H, body, 'PiPPy app icon')

# ------------------------------------------------------------ supplied tile
def make_tile():
    # Reference: website/assets/pippy/icon-tile.png (998x988, RGBA).
    # The tile is a STENCIL: a dark rounded-square body with the face
    # knocked out as transparent holes (alpha==0) — capsule hole (left)
    # and sparkle-star hole (right). On white the holes read white; the
    # old build filled them solid white/pale, which is why it differed
    # from every other asset. Rebuilt as one evenodd path: outer rounded
    # rect minus capsule minus star.
    # Measured (reference coords, alpha<40 holes / opaque body):
    #   body  x8..990 y8..982 (983x975), corner radius ~230 (fit err 2.5)
    #   capsule hole x139..515 y386..620 (377x235), corner r~116 (stadium)
    #   star hole (single component) tips T(737,334) B(704,595)
    #     L(572,502) R(860,519) -> centre (716,465), rx=144, ry=131.
    #     The old build used centre (746,501) rx156 ry167 — wrong on
    #     every axis, which is why the star looked off. Waist wedges
    #     (680..789 wide at y448..472) are fat: waist ~0.38.
    #   body colour avg #111317 (opaque pixels)
    body_d = ('M8 238 A230 230 0 0 1 238 8 L760 8 A230 230 0 0 1 990 238 '
              'L990 752 A230 230 0 0 1 760 982 L238 982 A230 230 0 0 1 8 752 '
              'L8 238 Z')
    cap_d = ('M255 386 L399 386 A117 117 0 0 1 515 503 A117 117 0 0 1 399 620 '
             'L255 620 A117 117 0 0 1 139 503 A117 117 0 0 1 255 386 Z')
    star_d = sparkle_path(716, 465, 144, 131, waist=0.38)
    d = body_d + ' ' + cap_d + ' ' + star_d
    body = (f'<path fill-rule="evenodd" fill="{TILE_DARK}" d="{d}"/>')
    write_svg('pippy-tile.svg', 998, 988, body, 'PiPPy icon tile')

# ------------------------------------------------------------ lockups
def make_lockup(src_name, out_name, title, icon_x, icon_w, icon_y, icon_h,
                exclude=None, word_turd=2, icon_svg=None):
    # The traced white layer would include the original icon's white
    # capsule/pill interior, doubling it under the rebuilt icon. `exclude`
    # (x0, y0, x1, y1 in crop coords) blanks that region from the trace so
    # only the wordmark (and any pill outline) remains.
    im = load(src_name)
    box = subject_bbox(im, (0, 0, 0), thresh=60)
    crop = im.crop(box)
    w, h = crop.size
    white = ink_mask(crop, is_white)
    if exclude is not None:
        ex0, ey0, ex1, ey1 = exclude
        px = white.load()
        for yy in range(max(0, ey0), min(h, ey1)):
            for xx in range(max(0, ex0), min(w, ex1)):
                px[xx, yy] = 0
    nl = chr(10)
    body = nl.join([
        icon_svg if icon_svg is not None else icon_group(icon_x, icon_y, icon_w, icon_h),
        layer_from_mask(white, '#FFFFFF', turdsize=word_turd),
    ])
    # Expand the viewBox to cover any negative-coord artwork.
    vx = min(0, int(icon_x))
    vy = min(0, int(icon_y))
    write_svg(out_name, w - vx, h - vy, body, title, vx=vx, vy=vy)

# ------------------------------------------------------------ wordmarks
def make_wordmark(src_name, out_name, title, turd=2):
    im = load(src_name)
    box = subject_bbox(im, (248, 248, 248))
    crop = im.crop(box)
    w, h = crop.size
    ink = ink_mask(crop, is_black_ink)
    body = layer_from_mask(ink, '#000000', turdsize=turd)
    write_svg(out_name, w, h, body, title)

# ------------------------------------------------------------ PNG exports
def make_pngs():
    """Render every SVG in assets/svg to a transparent PNG in assets/png.
    Longest side is scaled to at least 1024px (never downscaled)."""
    import cairosvg
    for p in sorted(OUT.glob('*.svg')):
        text = p.read_text(encoding='utf-8')
        m = re.search(r'viewBox="([\d.\s-]+)"', text)
        parts = [float(v) for v in m.group(1).split()]
        vw, vh = parts[2], parts[3]
        scale = max(1.0, 1024.0 / max(vw, vh))
        ow, oh = max(1, round(vw * scale)), max(1, round(vh * scale))
        dst = PNG_OUT / (p.stem + '.png')
        cairosvg.svg2png(url=str(p), write_to=str(dst),
                         output_width=ow, output_height=oh)
        print(f'wrote {dst.relative_to(ROOT)}  ({dst.stat().st_size} bytes, {ow}x{oh})')

def main():
    make_icon()
    make_tile()
    # Lockups: reference icon (white pill, transparent capsule hole, blue
    # star) placed on the measured slots; wordmarks traced from the same
    # screenshots with the icon region excluded from the white layer.
    make_lockup('Screenshot_2026_1212_180431.png', 'pippy-lockup-dark.svg',
                'PiPPy lockup (dark)', 6, 278, 11, 114,
                exclude=(0, 0, 290, 152), word_turd=2,
                icon_svg=white_pill_icon(6, 11, 278, 114, '#4F76F2'))
    make_lockup('Screenshot_2026_1212_180444.png', 'pippy-lockup-pill.svg',
                'PiPPy lockup pill', 35, 117, 40, 51,
                exclude=(0, 30, 165, 100), word_turd=2,
                icon_svg=white_pill_icon(35, 40, 117, 51, '#577CF5'))
    make_wordmark('Screenshot_2026_1212_180410.png', 'pippy-wordmark.svg', 'PiPPy wordmark')
    make_wordmark('Screenshot_2026_1212_180255.png', 'pippy-wordmark-stacked.svg', 'PiPPy wordmark with tagline')
    make_wordmark('Screenshot_2026_1212_180348.png', 'pippy-wordmark-wide.svg', 'PiPPy wide wordmark with tagline')
    make_pngs()
    print('Done. Temp dir:', TMP)

if __name__ == '__main__':
    main()
