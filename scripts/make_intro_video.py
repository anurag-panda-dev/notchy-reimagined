import math, pathlib, subprocess, shutil, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H = 1920, 1080
FPS = 30
DUR = 26.0
ROOT = pathlib.Path(__file__).resolve().parent.parent
PIP_SRC = ROOT / 'website/assets/pip-1024.png'
FONT_DIR = '/usr/share/fonts/inter'

def clamp01(x):
    return max(0.0, min(1.0, x))

def ease_out(t):
    t = clamp01(t)
    return 1 - (1 - t) ** 3

def ease_io(t):
    t = clamp01(t)
    return t * t * (3 - 2 * t)

def lerp(a, b, t):
    return a + (b - a) * t

def rr(d, box, r, **k):
    d.rounded_rectangle(box, radius=r, **k)

class Fonts:
    def __init__(self):
        self._c = {}
    def get(self, name, size):
        k = (name, size)
        if k not in self._c:
            self._c[k] = ImageFont.truetype(str(pathlib.Path(FONT_DIR) / name), size)
        return self._c[k]

F = Fonts()
def fbold(s): return F.get('Inter-Bold.otf', s)
def fmed(s): return F.get('Inter-Medium.otf', s)
def fsemi(s): return F.get('Inter-SemiBold.otf', s)
def freg(s): return F.get('Inter-Regular.otf', s)

_pip_cache = {}
def pip_img(w, mood='happy'):
    k = (w, mood)
    if k in _pip_cache:
        return _pip_cache[k]
    src = Image.open(PIP_SRC).convert('RGBA')
    h = int(w * src.height / src.width)
    im = src.resize((w, h), Image.LANCZOS)
    if mood != 'happy':
        d = ImageDraw.Draw(im)
        s = w / 640.0
        def X(v): return (v + 320) * s
        def Y(v): return (v + 280) * s
        d.rectangle([X(-142), Y(-46), X(142), Y(104)], fill=(0, 0, 0))
        d.rounded_rectangle([X(-142), Y(-46), X(142), Y(104)], radius=58 * s, outline=(255, 255, 255), width=max(2, int(9 * s)))
        wht = (255, 255, 255); blu = (10, 132, 255); lw = max(2, int(9 * s))
        if mood == 'focus':
            d.line([X(-124), Y(18), X(-70), Y(18)], fill=wht, width=lw)
            d.line([X(70), Y(18), X(124), Y(18)], fill=wht, width=lw)
        elif mood == 'sleepy':
            d.line([X(-124), Y(33), X(-70), Y(33)], fill=wht, width=lw)
            d.line([X(70), Y(33), X(124), Y(33)], fill=wht, width=lw)
        elif mood == 'music':
            d.rounded_rectangle([X(-124), Y(4), X(-70), Y(54)], radius=27 * s, fill=wht)
            d.rounded_rectangle([X(70), Y(4), X(124), Y(54)], radius=27 * s, fill=wht)
            d.arc([X(112), Y(-8), X(168), Y(48)], 270, 90, fill=blu, width=max(2, int(7 * s)))
        d.rounded_rectangle([X(130), Y(-24), X(172), Y(74)], radius=21 * s, fill=blu)
    _pip_cache[k] = im
    return im

def paste_pip(base, cx, cy, w, mood='happy', alpha=255):
    im = pip_img(w, mood)
    if alpha < 255:
        im = im.copy()
        a = im.split()[3].point(lambda v: int(v * alpha / 255))
        im.putalpha(a)
    base.alpha_composite(im, (int(cx - im.width / 2), int(cy - im.height / 2)))

def glow(base, cx, cy, rad, color, peak):
    layer = Image.new('RGBA', base.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse([cx - rad, cy - rad, cx + rad, cy + rad], fill=color + (peak,))
    layer = layer.filter(ImageFilter.GaussianBlur(rad * 0.55))
    base.alpha_composite(layer)

def text_c(d, s, cy, size, fill, font):
    bb = d.textbbox((0, 0), s, font=font)
    w = bb[2] - bb[0]
    d.text(((W - w) / 2 - bb[0], cy - bb[1]), s, font=font, fill=fill)

def text_l(d, s, x, y, size, fill, font):
    d.text((x, y), s, font=font, fill=fill)

def glass_card(base, box, radius=44):
    x0, y0, x1, y1 = [int(v) for v in box]
    w, h = x1 - x0, y1 - y0
    layer = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=radius, fill=(16, 16, 20, 235), outline=(255, 255, 255, 46), width=2)
    d.line([(radius + 8, 3), (w - radius - 8, 3)], fill=(255, 255, 255, 60), width=2)
    base.alpha_composite(layer, (x0, y0))
    return ImageDraw.Draw(base)

def app_icon(d, x, y, s, color, label):
    d.ellipse([x, y, x + s, y + s], fill=color)
    f = fsemi(max(10, int(s * 0.42)))
    bb = d.textbbox((0, 0), label, font=f)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    d.text((x + (s - tw) / 2 - bb[0], y + (s - th) / 2 - bb[1]), label, font=f, fill=(255, 255, 255))

def face_mini(d, x, y, w, h, mood='happy'):
    rr(d, [x, y, x + w, y + h], h * 0.39, fill=(0, 0, 0), outline=(255, 255, 255), width=max(2, int(h * 0.06)))
    wht = (255, 255, 255); blu = (10, 132, 255); lw = max(2, int(h * 0.07))
    def eye(x0):
        if mood == 'focus':
            d.line([x + w * x0, y + h * 0.44, x + w * (x0 + 0.14), y + h * 0.44], fill=wht, width=lw)
        elif mood == 'sleepy':
            d.line([x + w * x0, y + h * 0.55, x + w * (x0 + 0.14), y + h * 0.55], fill=wht, width=lw)
        else:
            rr(d, [x + w * x0, y + h * 0.34, x + w * (x0 + 0.14), y + h * 0.67], h * 0.17, fill=wht)
    eye(0.13); eye(0.73)
    rr(d, [x + w * 0.82, y + h * 0.17, x + w * 0.95, y + h * 0.83], h * 0.14, fill=blu)
    if mood == 'music':
        d.arc([x + w * 0.78, y + h * 0.42, x + w * 0.99, y + h * 0.79], 270, 90, fill=blu, width=max(2, int(h * 0.05)))

def draw_island(base, t):
    cx, cy = W // 2, 270
    d = ImageDraw.Draw(base)
    if t < 7.0:
        p = ease_out(t / 1.1)
        w = lerp(240, 980, p); h = lerp(76, 300, p)
        x, y = cx - w / 2, cy - h / 2
        d = glass_card(base, [x, y, x + w, y + h], radius=int(h / 2) if p < 0.5 else 52)
        if p > 0.45:
            a = int(255 * clamp01((p - 0.45) / 0.55))
            app_icon(d, x + 52, y + 44, 92, (10, 132, 255), 'N')
            text_l(d, 'Now playing', x + 168, y + 52, 40, (245, 245, 247, a), fsemi(40))
            text_l(d, 'Midnight City - M83', x + 168, y + 104, 34, (174, 174, 178, a), freg(34))
            face_mini(d, x + 52, y + 176, 200, 104, 'music')
            text_l(d, 'Midnight City', x + 276, y + 196, 34, (245, 245, 247, a), fsemi(34))
            text_l(d, 'Nothing lasts forever', x + 276, y + 240, 30, (174, 174, 178, a), freg(30))
    elif t < 11.0:
        p = ease_io((t - 7.0) / 0.9)
        w = lerp(980, 900, p); h = lerp(300, 360, p)
        x, y = cx - w / 2, cy - h / 2
        d = glass_card(base, [x, y, x + w, y + h], radius=52)
        app_icon(d, x + 52, y + 44, 92, (88, 101, 242), 'G')
        text_l(d, 'GitHub', x + 168, y + 52, 40, (245, 245, 247), fsemi(40))
        text_l(d, 'You have a new mention', x + 168, y + 104, 34, (174, 174, 178), freg(34))
        face_mini(d, x + 52, y + 196, 200, 104, 'happy')
        text_l(d, 'CI passed on main', x + 276, y + 216, 34, (245, 245, 247), fsemi(34))
        text_l(d, '2m ago', x + 276, y + 260, 30, (174, 174, 178), freg(30))
    elif t < 15.0:
        p = ease_io((t - 11.0) / 0.9)
        w = lerp(900, 860, p); h = lerp(360, 330, p)
        x, y = cx - w / 2, cy - h / 2
        d = glass_card(base, [x, y, x + w, y + h], radius=52)
        face_mini(d, x + 52, y + 52, 210, 110, 'focus')
        text_l(d, 'Focus', x + 286, y + 60, 40, (245, 245, 247), fsemi(40))
        text_l(d, '24:59 remaining', x + 286, y + 112, 34, (174, 174, 178), freg(34))
        rr(d, [x + 52, y + 210, x + w - 52, y + 234], 12, fill=(42, 42, 46))
        rr(d, [x + 52, y + 210, x + 52 + (w - 104) * 0.62, y + 234], 12, fill=(10, 132, 255))
        text_l(d, '3 sessions today - 4 day streak', x + 52, y + 256, 30, (174, 174, 178), freg(30))
    elif t < 19.0:
        p = ease_io((t - 15.0) / 0.9)
        w = lerp(860, 900, p); h = lerp(330, 350, p)
        x, y = cx - w / 2, cy - h / 2
        d = glass_card(base, [x, y, x + w, y + h], radius=52)
        app_icon(d, x + 52, y + 44, 92, (255, 204, 0), 'W')
        text_l(d, 'Weather', x + 168, y + 52, 40, (245, 245, 247), fsemi(40))
        text_l(d, '21 deg Sunny - Feels 22 deg', x + 168, y + 104, 34, (174, 174, 178), freg(34))
        face_mini(d, x + 52, y + 196, 200, 104, 'happy')
        text_l(d, 'High 24 deg - Low 16 deg', x + 276, y + 216, 34, (245, 245, 247), fsemi(34))
        text_l(d, 'Next 3 days: sun, sun, clouds', x + 276, y + 260, 30, (174, 174, 178), freg(30))
    elif t < 22.0:
        p = ease_io((t - 19.0) / 0.9)
        w = lerp(900, 880, p); h = lerp(350, 340, p)
        x, y = cx - w / 2, cy - h / 2
        d = glass_card(base, [x, y, x + w, y + h], radius=52)
        app_icon(d, x + 52, y + 44, 92, (255, 159, 10), 'C')
        text_l(d, 'Copied to clipboard', x + 168, y + 52, 40, (245, 245, 247), fsemi(40))
        text_l(d, 'Meeting notes - Q3 planning.docx', x + 168, y + 104, 34, (174, 174, 178), freg(34))
        face_mini(d, x + 52, y + 196, 200, 104, 'happy')
        text_l(d, 'Recent copies', x + 276, y + 216, 34, (245, 245, 247), fsemi(34))
        text_l(d, 'Click any item to re-copy it', x + 276, y + 260, 30, (174, 174, 178), freg(30))
    else:
        p = ease_io((t - 22.0) / 1.0)
        w = lerp(880, 300, p); h = lerp(340, 92, p)
        x, y = cx - w / 2, cy - h / 2
        d = glass_card(base, [x, y, x + w, y + h], radius=int(h / 2))
        if p < 0.8:
            face_mini(d, cx - 90, cy - 32, 180, 64, 'happy')

def bg_grad():
    im = Image.new('RGB', (W, H), (8, 8, 12))
    px = im.load()
    for yy in range(H):
        f = yy / H
        row = (int(8 + 10 * f), int(8 + 8 * f), int(13 + 8 * f))
        for xx in range(0, W, 4):
            px[xx, yy] = row
    return im.convert('RGBA')

def draw_scene(t):
    base = bg_grad()
    d = ImageDraw.Draw(base)
    for i in range(70):
        sx = (i * 613) % W
        sy = (i * 271) % (H * 2 // 3)
        r = 1 + (i % 3)
        tw = 120 + 100 * math.sin(t * 1.7 + i)
        d.ellipse([sx, sy, sx + r, sy + r], fill=(255, 255, 255, int(max(30, tw))))
    glow(base, W // 2, 270, 520, (10, 132, 255), 46)
    glow(base, 300, 860, 420, (88, 101, 242), 30)
    glow(base, 1620, 860, 420, (255, 69, 158), 24)
    d = ImageDraw.Draw(base)
    if t < 22.0:
        draw_island(base, t)
        d = ImageDraw.Draw(base)
        if t < 7.0:
            a = int(255 * ease_out(t / 0.8))
            text_c(d, 'Meet Pip.', 560, 110, (245, 245, 247, a), fbold(110))
            text_c(d, 'Your Windows island, alive.', 700, 44, (174, 174, 178, a), freg(44))
            bob = math.sin(t * 2.0) * 8
            paste_pip(base, W // 2, 950 + bob, 300, 'happy')
        elif t < 11.0:
            a = int(255 * ease_out((t - 7.0) / 0.7))
            text_c(d, 'Notifications, beautifully.', 560, 84, (245, 245, 247, a), fbold(84))
            text_c(d, 'Click to open - dismiss with a tap', 680, 40, (174, 174, 178, a), freg(40))
        elif t < 15.0:
            a = int(255 * ease_out((t - 11.0) / 0.7))
            text_c(d, 'Focus, on your terms.', 560, 84, (245, 245, 247, a), fbold(84))
            text_c(d, 'Pomodoro timer - streaks - quiet mode', 680, 40, (174, 174, 178, a), freg(40))
        elif t < 19.0:
            a = int(255 * ease_out((t - 15.0) / 0.7))
            text_c(d, 'Weather at a glance.', 560, 84, (245, 245, 247, a), fbold(84))
            text_c(d, 'No API key - Open-Meteo', 680, 40, (174, 174, 178, a), freg(40))
        else:
            a = int(255 * ease_out((t - 19.0) / 0.7))
            text_c(d, 'Everything, in one pill.', 560, 84, (245, 245, 247, a), fbold(84))
            text_c(d, 'Clipboard history - lyrics - calendar - hotkeys', 680, 40, (174, 174, 178, a), freg(40))
    else:
        draw_island(base, t)
        p = ease_out((t - 22.0) / 1.2)
        s = lerp(520, 640, p)
        bob = math.sin(t * 2.2) * 10
        paste_pip(base, W // 2, 430 + bob, int(s), 'happy')
        a = int(255 * ease_out((t - 22.8) / 0.9))
        text_c(d, 'Notchy Reimagined', 740, 92, (245, 245, 247, a), fbold(92))
        text_c(d, 'Free - Open source - Windows 10 & 11', 852, 40, (174, 174, 178, a), freg(40))
        text_c(d, 'github.com/anurag-panda-dev/notchy-reimagined', 916, 34, (10, 132, 255, a), fmed(34))
    return base.convert('RGB')

def make_music(path):
    sr = 44100
    n = int(DUR * sr)
    import array
    buf = array.array('h', bytes(2 * n))
    chords = [[261.63, 329.63, 392.00], [220.00, 261.63, 329.63], [174.61, 220.00, 261.63], [196.00, 246.94, 293.66]]
    for i in range(n):
        t = i / sr
        seg = int(t // 3.25) % 4
        ch = chords[seg]
        env = 0.55 + 0.45 * math.sin(2 * math.pi * t / 3.25) ** 2
        v = 0.0
        for f in ch:
            v += math.sin(2 * math.pi * f * t) + 0.35 * math.sin(2 * math.pi * f * 2 * t)
        v *= 0.055 * env
        v *= min(1.0, t / 1.5) * min(1.0, max(0.0, (DUR - t) / 2.0))
        buf[i] = int(max(-32767, min(32767, v * 32767)))
    import wave
    with wave.open(str(path), 'wb') as wf:
        wf.setnchannels(1); wf.setsampwidth(2); wf.setframerate(sr)
        wf.writeframes(buf.tobytes())

def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else 'check'
    if mode == 'check':
        for t in [0.8, 3.0, 9.0, 13.0, 17.0, 20.5, 24.5]:
            draw_scene(t).save(f'/tmp/intro_{t}.png')
        print('frames ok')
        return
    tmp = pathlib.Path('/tmp/introframes')
    tmp.mkdir(exist_ok=True)
    n = int(FPS * DUR)
    for i in range(n):
        draw_scene(i / FPS).save(tmp / f'frame_{i:04d}.png')
        if i % 120 == 0:
            print('frame', i, flush=True)
    silent = pathlib.Path('/tmp/intro_silent.mp4')
    out = ROOT / 'website/assets/notchy-intro.mp4'
    subprocess.run(['ffmpeg', '-y', '-framerate', str(FPS), '-i', str(tmp / 'frame_%04d.png'),
                    '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '18', '-preset', 'medium', str(silent)], check=True)
    mus = pathlib.Path('/tmp/intro_music.wav')
    make_music(mus)
    subprocess.run(['ffmpeg', '-y', '-i', str(silent), '-i', str(mus), '-c:v', 'copy',
                    '-c:a', 'aac', '-b:a', '128k', '-shortest', str(out)], check=True)
    print('wrote', out, out.stat().st_size)
    shutil.rmtree(tmp, ignore_errors=True)

if __name__ == '__main__':
    main()
