"""Cuts Pufulet's frames out of tools/sheets/*.png -> src/atlas.png + src/atlas.txt + src/pufulet.ico
atlas.txt line: clip index x y w h anchorX anchorY   (anchor = ground point between the paws)
Needs Pillow, NumPy, SciPy.  An optional argument is a folder for contact sheets (to check by eye)."""
from PIL import Image, ImageDraw
import numpy as np, os, sys
from scipy import ndimage as nd

os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
FUR = np.array([174., 150., 151.])              # every sheet is toned to this fur colour

def load(name):
    a = np.array(Image.open('tools/sheets/%s.png' % name).convert('RGBA')).astype(np.float32)
    rgb, al = a[..., :3], np.clip((a[..., 3] - 25) / 205, 0, 1)
    L, sat = rgb.mean(2), rgb.max(2) - rgb.min(2)
    fur = (al > .95) & (L > 125) & (L < 225) & (sat < 40)
    gain = np.clip(FUR / np.median(rgb[fur], 0), .84, 1.08)
    w = np.clip((L - 60) / 60, 0, 1) * np.clip((75 - sat) / 30, 0, 1)      # greys only: eyes, bowls and yarn keep their colour
    return rgb * (1 + w[..., None] * (gain - 1)), al

def raw(name): return np.array(Image.open('tools/sheets/%s.png' % name).convert('RGB')).astype(np.float32)      # before toning

def pieces(al, big=8000, small=60):
    """One mask per cat, left to right; loose bits (yarn, sparks, stars) join the cat on their left."""
    l, n = nd.label(al > .5); sl = nd.find_objects(l); size = np.bincount(l.ravel(), minlength=n + 1)
    cats = sorted((sl[k - 1][1].start, k) for k in range(1, n + 1) if size[k] > big)
    groups = [[k] for _, k in cats]
    for k in range(1, n + 1):
        if small < size[k] <= big:
            left = [i for i, (x, _) in enumerate(cats) if x < sl[k - 1][1].start]
            if left: groups[left[-1]].append(k)
    every = np.isin(l, [k for g in groups for k in g])
    out = []
    for g in groups:
        m = np.isin(l, g); out.append(nd.binary_dilation(m, iterations=2) & ~(every & ~m))
    return out, [l == k for _, k in cats]

def biggest(f, t=.4):
    l, _ = nd.label(f > t); s = np.bincount(l.ravel()); s[0] = 0
    return l == s.argmax()

frames = []
def add(clip, rgb, al, scale, base, ax=None, shadow=True, sharpen=.3):
    ys, xs = np.where(al > .05); X0, X1, Y0, Y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    rgb, al = rgb[Y0:Y1, X0:X1], al[Y0:Y1, X0:X1]; w, h = int(round((X1 - X0) * scale)), int(round((Y1 - Y0) * scale))
    pm = np.dstack([rgb / 255 * al[..., None], al])
    pm = np.dstack([np.array(Image.fromarray(pm[..., i].astype(np.float32)).resize((w, h), Image.LANCZOS)) for i in range(4)])
    pm = np.pad(pm, ((2, 10), (24, 24), (0, 0)))
    pm += sharpen * (pm - nd.gaussian_filter(pm, (1.2, 1.2, 0)))
    a = np.clip(pm[..., 3], 0, 1); c = np.clip(pm[..., :3], 0, a[..., None]); ay = (base - Y0) * scale + 2
    if shadow:
        g = int(round(ay)); pad = max(0, g + 10 - a.shape[0])
        a = np.pad(a, ((0, pad), (0, 0))); c = np.pad(c, ((0, pad), (0, 0), (0, 0)))
        near = (a[max(0, g - 34):g] > .5).any(0); foot = np.where(near if near.any() else (a > .5).any(0))[0]
        cx, rx = (foot.min() + foot.max()) / 2, (foot.max() - foot.min()) / 2 + 1
        Y, X = np.mgrid[0:a.shape[0], 0:a.shape[1]]
        e = .36 * np.exp(-(((X - cx) / rx) ** 2 + ((Y - g) / 4.5) ** 2) ** 1.4)
        c = c + np.array([38, 30, 44]) / 255 * (e * (1 - a))[..., None]; a = a + e * (1 - a)
    rgb = np.where(a[..., None] > .01, c / np.maximum(a, .01)[..., None], 0)
    frames.append([clip, (np.dstack([np.clip(rgb, 0, 1), a]) * 255 + .5).astype(np.uint8), a.shape[1] / 2. if ax is None else 24 + (a.shape[1] - 48) * ax, ay])

def sheet(name, clip, scale, base=None, ax=None, air=()):
    rgb, al = load(name)
    for i, m in enumerate(pieces(al)[0]):
        f = al * m
        add(clip, rgb, f, scale, np.where((f > .5).any(1))[0].max() - 1 if base is None else base, ax, i not in air)

def single(name, clip, scale, only_cat=False):
    rgb, al = load(name); g, cats = pieces(al)
    f = al * (nd.binary_dilation(cats[0], iterations=2) if only_cat else g[0])
    add(clip, rgb, f, scale, np.where((f > .5).any(1))[0].max() - 1)

# ---- sitting: the drawn frames 0-7, then mixtures of one frame's head with another's body:
#      8-11 tail moving with eyes open, 12-13 blinking with the tail still
rgb, al = load('sitting'); cells = []
for m in pieces(al)[0]:
    f = al * m; r = np.where((f > .5).any(0))[0].max() + 4
    cells.append((rgb[200:520, r - 250:r].copy(), f[200:520, r - 250:r].copy()))
for head, body in [(i, i) for i in range(8)] + [(0, 2), (0, 3), (0, 4), (0, 5), (2, 0), (3, 0)]:
    c, a = cells[body][0].copy(), cells[body][1].copy(); k = 365 - 200
    if head != body: c[:k], a[:k] = cells[head][0][:k], cells[head][1][:k]
    add('sit', c, a, .53, 506 - 200)

# ---- walking: the drawn shadow goes away and the still tail gets a sway
rgb, al = load('walk'); GROUND = 510; al[:262] = 0; al[524:] = 0
yy = np.arange(al.shape[0])[:, None]; o = raw('walk'); L = o.mean(2); cool = o[..., 2] - o[..., 0]
for i, m in enumerate(pieces(al, 20000)[1]):
    x0 = max(0, np.where(m.any(0))[0].min() - 6)
    near = nd.binary_dilation(m, iterations=2); near[330:440, x0 + 230:] = True          # whiskers are loose pixels
    near[:, :x0] = False; near[:, x0 + 266:] = False
    f = al * near
    sh = nd.binary_opening((yy > 490) & (cool > 2) & (L > 85) & (f > .2), iterations=2)
    sh = nd.binary_dilation(sh, iterations=4) & (yy > 490) & (((cool > -4) & (L > 60)) | (yy > GROUND + 1))
    f[sh | (yy > GROUND + 1)] = 0
    keep = nd.binary_dilation(biggest(f)); keep[330:440, x0 + 230:x0 + 264] = True; f = f * keep
    Y, X = np.mgrid[0:al.shape[0], 0:min(x0 + 270, al.shape[1]) - x0].astype(float)
    k = np.clip((368 - yy) / 85., 0, 1); k = k * k * (3 - 2 * k)
    lean = k * np.clip((118 - X) / 18., 0, 1) * 6 * np.sin(2 * np.pi * i / 8)
    cut = np.dstack([rgb * f[..., None], f])[:, x0:x0 + 270]
    cut = np.dstack([nd.map_coordinates(cut[..., q], [Y, X - lean], order=1) for q in range(4)])
    add('walk', cut[..., :3] / np.maximum(cut[..., 3:], .02), cut[..., 3], .682, GROUND)

# ---- running: the drawn shadows go away
rgb, al = load('run'); o = raw('run'); L = o.mean(2); sat = o.max(2) - o.min(2); yy = np.arange(al.shape[0])[:, None]
floor = {0: 200, 1: 197, 5: 203, 6: 206, 7: 207}
for i, m in enumerate(pieces(al)[1]):
    f = al * nd.binary_dilation(m, iterations=3)
    if i in floor:
        paws = nd.binary_dilation((f[186:192] > .5).any(0), iterations=5)[None, :]      # below the ankles keep only what is under a paw
        f[(yy > 191) & ~paws | (yy > floor[i]) | (yy > floor[i] - 8) & (sat < 15) & (L > 52) & (L < 125)] = 0
        f = f * nd.binary_dilation(biggest(f), iterations=2)
    add('run', rgb, f, .846, 205)

# ---- everything else is drawn the way it plays. The scales were measured, not guessed: the geometric mean of head size
#      and body area is the same in every clip, so she neither grows nor shrinks between two animations
sheet('expressions', 'emo', .51, 523)
sheet('sleeping', 'sleep', .543, 500)
sheet('funky_sleep', 'funky', .676)
sheet('jump', 'jump', .68, air=(2, 3, 4))
sheet('stretch_yawn', 'stretch', .553, 513)
sheet('grooming', 'groom', .527)
sheet('playing', 'play', .637, 481, .38)
sheet('rolling', 'roll', .65)
sheet('eating_drinking', 'food', .558, 517, .43)
single('hugging_heart', 'love', .47)
single('in_box', 'box', .475)
single('hiding_in_box', 'boxhide', .455)
single('laptop', 'laptop', .48)
single('from_behind', 'back', .465)
single('reaching', 'reach', .46, True)

# ---- the greeting: two rows, with a drawn shadow (see-through and dark) to take away
rgb, al = load('greeting'); seen = np.array(Image.open('tools/sheets/greeting.png').convert('RGBA'))[..., 3]
for y0, y1 in ((0, 350), (350, 724)):
    r, f0, v = rgb[y0:y1], al[y0:y1].copy(), seen[y0:y1]; yy = np.arange(y1 - y0)[:, None]; bottom = 291 if y0 == 0 else 304
    f0[(yy > bottom) & (v < 226) & (r.mean(2) < 110)] = 0
    for m in pieces(f0)[1]:
        f = f0 * nd.binary_dilation(m, iterations=2); add('hi', r, f, .515, np.where((f > .5).any(1))[0].max() - 1)

# ---- toys: the yarn (without its loose end) and the butterfly
rgb, al = load('playing'); Y, X = np.mgrid[0:al.shape[0], 0:al.shape[1]]
add('ball', rgb, al * np.clip(37 - np.hypot(X - 2113.5, Y - 451.5), 0, 1), .64, 452, None, False); frames[-1][3] = frames[-1][1].shape[0] / 2.
rgb, al = load('eating_butterfly'); keep = np.zeros_like(al); keep[216:277, 190:270] = 1; f = al * keep
add('butterfly', rgb, f * biggest(f, .5), .8, 250, None, False); frames[-1][3] = frames[-1][1].shape[0] / 2.

# ---- slide every frame sideways onto the previous one of its clip, so nothing jitters
def canvas(f, dx):
    c = np.zeros((260, 560), np.float32); im = f[1]; g = (im[..., :3].mean(2) / 255. + .6) * (im[..., 3] / 255.)
    x, y = int(round(280 - f[2] + dx)), int(round(220 - f[3])); w = g.shape[1]; t = max(0, -y); g = g[t:260 - y]
    c[y + t:y + t + g.shape[0], x:x + w] = g; return c
prev = None
for f in frames:
    if prev is not None and prev[0] == f[0]:
        ref = canvas(prev, 0); f[2] -= min(range(-36, 37), key=lambda d: ((canvas(f, d) - ref) ** 2).sum() + d * d * .02)
    prev = f

W = 1800; x = y = rh = 0; pos = []
for f in frames:
    h, w = f[1].shape[:2]
    if x + w + 2 > W: x = 0; y += rh + 2; rh = 0
    pos.append((x, y)); x += w + 2; rh = max(rh, h)
at = np.zeros((y + rh, W, 4), np.uint8); cnt = {}; lines = []
for f, (x, y) in zip(frames, pos):
    h, w = f[1].shape[:2]; at[y:y + h, x:x + w] = f[1]; i = cnt.get(f[0], 0); cnt[f[0]] = i + 1
    lines.append('%s %d %d %d %d %d %.1f %.1f' % (f[0], i, x, y, w, h, f[2], f[3]))
Image.fromarray(at).save('src/atlas.png', optimize=True); open('src/atlas.txt', 'w', newline='\n').write('\n'.join(lines) + '\n'); print(at.shape, cnt)

# app icon: her head
h = Image.fromarray(frames[0][1]); h = h.crop((h.width - 115, 0, h.width, 100)); q = Image.new('RGBA', (115, 115)); q.paste(h, (0, 8), h)
q.resize((256, 256), Image.LANCZOS).save('src/pufulet.ico', sizes=[(16, 16), (32, 32), (48, 48), (256, 256)])

if len(sys.argv) > 1:
    rows = []
    for c in cnt:
        fs = [f for f in frames if f[0] == c]
        for k in range(0, len(fs), 8): rows.append(fs[k:k + 8])
    for part in range(0, len(rows), 10):
        rr = rows[part:part + 10]; sh = Image.new('RGB', (240 * 8, 195 * len(rr)), (225, 228, 232)); d = ImageDraw.Draw(sh)
        for r, fs in enumerate(rr):
            d.text((4, r * 195 + 4), fs[0][0], fill=(255, 0, 0)); d.line((0, r * 195 + 180, 1920, r * 195 + 180), fill=(200, 150, 150))
            for c, f in enumerate(fs):
                im = Image.fromarray(f[1]); sh.paste(im, (int(c * 240 + 120 - f[2]), int(r * 195 + 180 - f[3])), im)
        sh.save(os.path.join(sys.argv[1], 'contact%d.png' % (part // 10)))
