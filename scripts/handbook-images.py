"""Handbook pictures for AnimBrowser (SFW captures in hb/), written to the repo's Help/img."""
import json, os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = r'H:\Dateien\Dokumente\Repos\AnimBrowser\src\AnimBrowser\Help\img'
FONT = r'C:\Windows\Fonts\bahnschrift.ttf'
WIN = (360, 45, 1860, 1322)


def load(p):
    return Image.open(os.path.join(HERE, p)).convert('RGB')


def crop(p, box):
    return load(p).crop(box)


def mark(im, markers, size=40):
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype(FONT, int(size * 0.62))
    for n, (x, y) in enumerate(markers, 1):
        r = size / 2
        d.ellipse((x - r - 3, y - r - 3, x + r + 3, y + r + 3), fill=(255, 255, 255))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(214, 30, 40))
        t = str(n); w = d.textlength(t, font=f)
        d.text((x - w / 2, y - size * 0.36), t, font=f, fill=(255, 255, 255))
    return im


def save(im, name, maxw=1400):
    if im.width > maxw:
        im = im.resize((maxw, round(im.height * maxw / im.width)), Image.LANCZOS)
    im.save(os.path.join(OUT, name), 'JPEG', quality=82, optimize=True)
    print(name, im.size, os.path.getsize(os.path.join(OUT, name)) // 1024, 'KB')


def W(x, y):  # client -> window-crop coords
    return (x - WIN[0], y - WIN[1])


# window: header, left column, gallery, inspector
save(mark(crop('hb/overview.png', WIN), [W(1000, 67), W(560, 600), W(1180, 960), W(1670, 700)]), 'overview.jpg')
save(crop('hb/multi.png', (690, 90, 1860, 820)), 'gallery.jpg')
# tree: Library next to Original
lib = crop('hb/overview.png', (368, 90, 690, 1300)); org = crop('hb/original.png', (368, 90, 690, 1300))
c = Image.new('RGB', (lib.width * 2 + 24, lib.height), (12, 18, 42)); c.paste(lib, (0, 0)); c.paste(org, (lib.width + 24, 0))
save(c, 'library.jpg', 900)
save(crop('hb/organize_lesbian.png', WIN), 'organize.jpg')
save(crop('hb/card.png', (1480, 120, 1860, 770)), 'card.jpg', 760)
save(crop('hb/overview.png', (690, 88, 1480, 120)), 'sorting.jpg', 1000)
sg = load('hb/suggestions.png')
head = sg.crop((690, 88, 1480, 310)); foot = sg.crop((690, 1255, 1480, 1310))
c = Image.new('RGB', (head.width, head.height + foot.height)); c.paste(head, (0, 0)); c.paste(foot, (0, head.height))
save(c, 'suggestions.jpg', 1000)
for n in ('controls', 'chars', 'plugins'):
    save(crop(f'hb/tab_{n}.png', (1480, 90, 1860, {'controls': 920, 'chars': 330, 'plugins': 300}[n])), f'{n}.jpg', 760)
save(crop('hb/tab_history.png', (1480, 90, 1860, 760)), 'history.jpg', 760)
save(crop('hb/capture.png', (550, 333, 1673, 1037)), 'capture.jpg')
ix = json.load(open(os.path.join(HERE, 'takes', 'v2_sfw', 'index.json')))
t = (ix['marks']['started'] + ix['marks']['captured']) / 2
fn = min(ix['frames'], key=lambda f: abs(f[0] - t))[1]
save(crop(os.path.join('takes', 'v2_sfw', fn), (1530, 6, 1915, 120)), 'capture_progress.jpg', 770)
save(load('crops-sfw/hover_tile.png'), 'hover.jpg', 1000)
save(load('crops-sfw/radial_scene.png'), 'radial.jpg', 1000)
save(crop('hb/main_menu.png', (1600, 86, 1860, 292)), 'main_menu.jpg', 520)
save(crop('hb/settings1.png', (836, 290, 1385, 1082)), 'settings1.jpg', 1100)
save(crop('hb/settings2.png', (836, 290, 1385, 1082)), 'settings2.jpg', 1100)
