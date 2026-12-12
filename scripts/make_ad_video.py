import math, pathlib, subprocess, shutil, sys
from PIL import Image, ImageDraw, ImageFont

W, H = 1280, 720
FB = '/usr/share/fonts/dejavu/DejaVuSans-Bold.ttf'
FR = '/usr/share/fonts/dejavu/DejaVuSans.ttf'

def clamp01(x): return max(0.0, min(1.0, x))
def ease(t): t = clamp01(t); return 1 - (1 - t) ** 3
def lerp(a, b, t): return a + (b - a) * t

def rr(d, box, r, **k): d.rounded_rectangle(box, radius=r, **k)

def draw_pip(d, cx, cy, s, mood='happy', blink=0.0, cheek=0.85):
    def X(v): return cx + v * s
    def Y(v): return cy + v * s
    body = (26, 26, 30)
    rr(d, [X(-150), Y(196), X(150), Y(252)], 26, fill=body)
    d.ellipse([X(-150), Y(228), X(-94), Y(284)], fill=body)
    d.ellipse([X(94), Y(228), X(150), Y(284)], fill=body)
    rr(d, [X(-142), Y(150), X(-86), Y(206)], 20, fill=body)
    rr(d, [X(86), Y(150), X(142), Y(206)], 20, fill=body)
    d.ellipse([X(-150), Y(-196), X(150), Y(104)], fill=body)
    d.rectangle([X(-150), Y(60), X(150), Y(104)], fill=body)
    d.ellipse([cx - 14*s, cy - 196*s, cx + 14*s, cy - 150*s], fill=body)
    d.arc([X(-46), Y(-252), X(46), Y(-160)], 180, 360, fill=(74, 222, 128), width=max(2, int(10*s)))
    d.ellipse([X(-58), Y(-262), X(-6), Y(-226)], fill=(74, 222, 128))
    d.ellipse([X(6), Y(-262), X(58), Y(-226)], fill=(74, 222, 128))
    if cheek > 0:
        for sx in (-1, 1):
            d.ellipse([X(sx*118 - 26), Y(96), X(sx*118 + 26), Y(132)], fill=(110, 55, 85))
    fx0, fy0, fw, fh = X(-142), Y(-46), 284*s, 150*s
    rr(d, [fx0, fy0, fx0+fw, fy0+fh], 58*s, fill=(0, 0, 0), outline=(255, 255, 255), width=max(2, int(9*s)))
    wht = (255, 255, 255); blu = (10, 132, 255); lw = max(2, int(9*s))
    if mood == 'happy':
        if blink > 0.5:
            d.line([X(-124), Y(29), X(-70), Y(29)], fill=wht, width=lw)
            d.line([X(70), Y(29), X(124), Y(29)], fill=wht, width=lw)
        else:
            rr(d, [X(-124), Y(4), X(-70), Y(54)], 27, fill=wht)
            rr(d, [X(70), Y(4), X(124), Y(54)], 27, fill=wht)
        rr(d, [X(130), Y(-24), X(172), Y(74)], 21, fill=blu)
    elif mood == 'focus':
        d.line([X(-124), Y(18), X(-70), Y(18)], fill=wht, width=lw)
        d.line([X(70), Y(18), X(124), Y(18)], fill=wht, width=lw)
        rr(d, [X(130), Y(-24), X(172), Y(74)], 21, fill=blu)
    elif mood == 'music':
        rr(d, [X(-124), Y(4), X(-70), Y(54)], 27, fill=wht)
        rr(d, [X(70), Y(4), X(124), Y(54)], 27, fill=wht)
        rr(d, [X(130), Y(-24), X(172), Y(74)], 21, fill=blu)
        d.arc([X(112), Y(-8), X(168), Y(48)], 270, 90, fill=blu, width=max(2, int(7*s)))
    elif mood == 'sleepy':
        d.line([X(-124), Y(33), X(-70), Y(33)], fill=wht, width=lw)
        d.line([X(70), Y(33), X(124), Y(33)], fill=wht, width=lw)
        rr(d, [X(130), Y(-24), X(172), Y(74)], 21, fill=blu)

def draw_face(d, x, y, w, h, mood='happy', blink=0.0):
    rr(d, [x, y, x+w, y+h], h*0.39, fill=(0, 0, 0), outline=(255, 255, 255), width=max(2, int(h*0.06)))
    wht = (255, 255, 255); blu = (10, 132, 255); lw = max(2, int(h*0.07))
    def eye(x0):
        if mood == 'happy':
            if blink > 0.5:
                d.line([x + w*x0, y + h*0.5, x + w*(x0+0.14), y + h*0.5], fill=wht, width=lw)
            else:
                rr(d, [x + w*x0, y + h*0.34, x + w*(x0+0.14), y + h*0.67], h*0.17, fill=wht)
        elif mood == 'focus':
            d.line([x + w*x0, y + h*0.44, x + w*(x0+0.14), y + h*0.44], fill=wht, width=lw)
        elif mood == 'sleepy':
            d.line([x + w*x0, y + h*0.55, x + w*(x0+0.14), y + h*0.55], fill=wht, width=lw)
        else:
            rr(d, [x + w*x0, y + h*0.34, x + w*(x0+0.14), y + h*0.67], h*0.17, fill=wht)
    eye(0.13); eye(0.73)
    rr(d, [x + w*0.82, y + h*0.17, x + w*0.95, y + h*0.83], h*0.14, fill=blu)
    if mood == 'music':
        d.arc([x + w*0.78, y + h*0.42, x + w*0.99, y + h*0.79], 270, 90, fill=blu, width=max(2, int(h*0.05)))

def text_c(d, s, cy, size, fill, bold=True):
    f = ImageFont.truetype(FB if bold else FR, size)
    bb = d.textbbox((0, 0), s, font=f); w = bb[2] - bb[0]
    d.text(((W - w) / 2 - bb[0], cy - bb[1]), s, font=f, fill=fill)

def draw_island(d, t):
    cx, cy = W // 2, 150
    card = (8, 8, 10); line = (60, 60, 66)
    pri = (245, 245, 247); sec = (174, 174, 178); blu = (10, 132, 255)
    if t < 2.2:
        p = ease(t / 0.9); w = lerp(150, 560, p); h = lerp(46, 150, p)
        x, y = cx - w/2, cy - h/2
        rr(d, [x, y, x+w, y+h], h/2, fill=card, outline=line, width=2)
        if p > 0.55:
            a = int(255 * min(1, (p - 0.55) / 0.45))
            d.ellipse([x+36, y+30, x+96, y+90], fill=(10, 132, 255))
            d.text((x+112, y+34), 'Now playing', font=ImageFont.truetype(FB, 26), fill=(245, 245, 247))
            d.text((x+112, y+66), 'Midnight City - M83', font=ImageFont.truetype(FB, 22), fill=sec)
            draw_face(d, x+36, y+100, 120, 64, 'music')
    elif t < 4.2:
        p = ease((t - 2.2) / 0.8); w = lerp(560, 520, p); h = lerp(150, 190, p)
        x, y = cx - w/2, cy - h/2
        rr(d, [x, y, x+w, y+h], 46, fill=card, outline=line, width=2)
        d.ellipse([x+34, y+28, x+86, y+80], fill=blu)
        d.text((x+104, y+30), 'GitHub', font=ImageFont.truetype(FB, 26), fill=pri)
        d.text((x+104, y+62), 'You have a new mention', font=ImageFont.truetype(FB, 22), fill=sec)
        draw_face(d, x+34, y+104, 110, 58, 'happy')
        d.text((x+162, y+112), 'CI passed on main', font=ImageFont.truetype(FB, 22), fill=pri)
    elif t < 6.2:
        p = ease((t - 4.2) / 0.8); w = lerp(520, 480, p); h = lerp(190, 170, p)
        x, y = cx - w/2, cy - h/2
        rr(d, [x, y, x+w, y+h], 46, fill=card, outline=line, width=2)
        draw_face(d, x+30, y+28, 120, 64, 'focus')
        d.text((x+170, y+34), 'Focus', font=ImageFont.truetype(FB, 26), fill=pri)
        d.text((x+170, y+66), '24:59 remaining', font=ImageFont.truetype(FB, 22), fill=sec)
        rr(d, [x+30, y+120, x+w-30, y+134], 7, fill=(42, 42, 46))
        rr(d, [x+30, y+120, x+30+(w-60)*0.62, y+134], 7, fill=blu)
    elif t < 8.2:
        p = ease((t - 6.2) / 0.8); w = lerp(480, 520, p); h = lerp(170, 180, p)
        x, y = cx - w/2, cy - h/2
        rr(d, [x, y, x+w, y+h], 46, fill=card, outline=line, width=2)
        d.ellipse([x+34, y+30, x+84, y+80], fill=(255, 214, 64))
        d.text((x+104, y+32), 'Weather', font=ImageFont.truetype(FB, 26), fill=pri)
        d.text((x+104, y+64), '21C Sunny - Feels 22C', font=ImageFont.truetype(FB, 22), fill=sec)
        draw_face(d, x+34, y+104, 110, 58, 'happy')
        d.text((x+162, y+112), 'High 24C - Low 16C', font=ImageFont.truetype(FB, 22), fill=pri)
    else:
        p = ease((t - 8.2) / 0.9); w = lerp(520, 220, p); h = lerp(180, 64, p)
        x, y = cx - w/2, cy - h/2
        rr(d, [x, y, x+w, y+h], h/2, fill=card, outline=line, width=2)
        if p < 0.85:
            draw_face(d, cx-70, cy-26, 140, 52, 'happy')

def draw_scene(t):
    im = Image.new('RGB', (W, H), (10, 10, 14))
    for yy in range(H):
        f = yy / H
        im.paste((int(10 + 12*f), int(10 + 10*f), int(16 + 8*f)), (0, yy, W, yy+1))
    d = ImageDraw.Draw(im)
    for i in range(26):
        sx = (i * 197) % W; sy = (i * 89) % (H // 2); r = 1 + (i % 3)
        d.ellipse([sx, sy, sx+r, sy+r], fill=(255, 255, 255))
    draw_island(d, t)
    pri = (245, 245, 247); sec = (174, 174, 178)
    if t < 2.2:
        a = int(255 * ease(t / 0.7))
        text_c(d, 'Meet Pip.', 470, 64, (245, 245, 247))
        text_c(d, 'Your Windows island, alive.', 540, 30, sec, bold=False)
        draw_pip(d, W//2, 560, 0.42, 'happy', blink=1.0 if (t % 3.2) > 2.9 else 0.0)
    elif t < 4.2:
        text_c(d, 'Notifications, beautifully.', 470, 54, pri)
        text_c(d, 'Click to open - X to dismiss', 540, 28, sec, bold=False)
    elif t < 6.2:
        text_c(d, 'Focus mode.', 470, 54, pri)
        text_c(d, 'Pomodoro timer - streaks - quiet mode', 540, 28, sec, bold=False)
    elif t < 8.2:
        text_c(d, 'Weather at a glance.', 470, 54, pri)
        text_c(d, 'No API key - Open-Meteo', 540, 28, sec, bold=False)
    else:
        p = ease((t - 8.2) / 0.8)
        s = lerp(0.55, 0.95, p)
        bob = math.sin(t * 2.2) * 6
        draw_pip(d, W//2, 300 + bob, s, 'happy', blink=1.0 if (t % 3.4) > 3.1 else 0.0)
        text_c(d, 'Notchy Reimagined', 560, 58, pri)
        text_c(d, 'Free - Open source - Windows 10 & 11', 628, 26, sec, bold=False)
    return im

def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else 'check'
    if mode == 'check':
        for t in [0.5, 1.5, 3.0, 5.0, 7.0, 9.5]:
            draw_scene(t).save(f'/tmp/frame_{t}.png')
        print('frames ok')
    elif mode == 'render':
        tmp = pathlib.Path('/tmp/adframes'); tmp.mkdir(exist_ok=True)
        fps = 24; dur = 11.0; n = int(fps * dur)
        for i in range(n):
            draw_scene(i / fps).save(tmp / f'frame_{i:04d}.png')
        out = pathlib.Path('website/assets/notchy-ad.mp4')
        subprocess.run(['ffmpeg', '-y', '-framerate', str(fps), '-i', str(tmp / 'frame_%04d.png'),
                        '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '20', str(out)], check=True)
        print('wrote', out, out.stat().st_size)
        shutil.rmtree(tmp, ignore_errors=True)

if __name__ == '__main__':
    main()

