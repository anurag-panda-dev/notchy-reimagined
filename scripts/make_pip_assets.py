#!/usr/bin/env python3
"""Generate Pip mascot assets: website/assets/pip.svg + pip-512.png + pip-1024.png.

The SVG below is the single source of truth for Pip (face = app icon artwork).
PNGs are rendered from it with cairosvg/librsvg via rsvg-convert if present.
"""
import pathlib, subprocess, shutil, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "website" / "assets"
OUT.mkdir(parents=True, exist_ok=True)

SVG = """<?xml version="1.0" encoding="UTF-8"?>
<!-- Pip — Notchy Reimagined mascot. Face artwork = app icon (black pill, white capsule, blue bar).
     Brand: accent #0A84FF, surface #121214, text #F5F5F7. Transparent background. -->
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 640 560" width="640" height="560" role="img" aria-label="Pip, the Notchy mascot">
  <title>Pip — Notchy Reimagined mascot</title>
  <defs>
    <linearGradient id="bodyG" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#2B2B33"/><stop offset="1" stop-color="#141419"/>
    </linearGradient>
    <linearGradient id="bellyG" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#FFFFFF" stop-opacity=".16"/><stop offset="1" stop-color="#FFFFFF" stop-opacity=".04"/>
    </linearGradient>
    <linearGradient id="sproutG" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#7CE3A8"/><stop offset="1" stop-color="#2FA866"/>
    </linearGradient>
  </defs>
  <!-- ground shadow -->
  <ellipse cx="320" cy="512" rx="190" ry="26" fill="#000" opacity=".45"/>
  <!-- feet -->
  <ellipse cx="238" cy="492" rx="62" ry="24" fill="#101014" stroke="rgba(255,255,255,.14)"/>
  <ellipse cx="402" cy="492" rx="62" ry="24" fill="#101014" stroke="rgba(255,255,255,.14)"/>
  <!-- arms -->
  <path d="M118 330 q-52 60 -34 118 q6 20 26 14 q16-5 14-28 q-2-44 16-78 Z" fill="url(#bodyG)" stroke="rgba(255,255,255,.16)"/>
  <path d="M512 300 q66-70 52-138 q-4-22-26-18 q-20 4-22 28 q-4 52-38 92 Z" fill="url(#bodyG)" stroke="rgba(255,255,255,.16)"/>
  <!-- body -->
  <rect x="118" y="120" width="404" height="356" rx="128" fill="url(#bodyG)" stroke="rgba(255,255,255,.18)" stroke-width="2"/>
  <rect x="140" y="140" width="360" height="316" rx="108" fill="url(#bellyG)"/>
  <!-- sprout -->
  <path d="M320 122 q-4-38 14-58" fill="none" stroke="#2FA866" stroke-width="9" stroke-linecap="round"/>
  <path d="M334 66 q38-26 66-6 q-4 32-36 38 q-30 4-30-32Z" fill="url(#sproutG)"/>
  <path d="M332 72 q-34-30-64-14 q0 30 30 38 q28 6 34-24Z" fill="url(#sproutG)" opacity=".85"/>
  <!-- cheeks -->
  <ellipse cx="196" cy="330" rx="26" ry="15" fill="#FF7AB8" opacity=".35"/>
  <ellipse cx="444" cy="330" rx="26" ry="15" fill="#FF7AB8" opacity=".35"/>
  <!-- FACE = app icon artwork -->
  <g id="face">
    <rect x="178" y="196" width="284" height="150" rx="58" fill="#000"/>
    <rect x="178" y="196" width="284" height="150" rx="58" fill="none" stroke="#fff" stroke-width="9"/>
    <rect x="218" y="246" width="150" height="50" rx="25" fill="#fff"/>
    <rect x="392" y="222" width="42" height="98" rx="21" fill="#0A84FF"/>
  </g>
</svg>
"""

svg_path = OUT / "pip.svg"
svg_path.write_text(SVG, encoding="utf-8")
print("wrote", svg_path, svg_path.stat().st_size, "bytes")

# PNG renders: prefer rsvg-convert (librsvg), fall back to cairosvg.
def render(size):
    out = OUT / f"pip-{size}.png"
    rsvg = shutil.which("rsvg-convert")
    if rsvg:
        subprocess.run([rsvg, "-w", str(size), "-h", str(int(size * 560 / 640)), str(svg_path), "-o", str(out)], check=True)
    else:
        try:
            import cairosvg
            cairosvg.svg2png(url=str(svg_path), write_to=str(out), output_width=size)
        except Exception as e:
            print(f"WARN: no renderer for {size}px ({e}); install librsvg or cairosvg", file=sys.stderr)
            return
    print("wrote", out, out.stat().st_size, "bytes")

for s in (512, 1024):
    render(s)
