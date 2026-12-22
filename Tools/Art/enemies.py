"""Procedural pixel art for the enemies and bosses. 32 px = 1 unit, like the Shifter.
Each creature is built from a few shapes (ellipses, polygons, thick lines) per frame, then shaded the same way:
light from the upper left, a dark outline, and a line where a part in front overlaps a part behind.
The frame's centre is the enemy's transform (its collider is centred there), so the feet sit on the collider's bottom.
Run: python3 enemies.py <out_dir>  -> <out_dir>/<set>/<set>_<clip>_<n>.png, plus previews in <out_dir>/_preview."""
import math, sys, os
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else 'out'


def rgb(h, a=255):
    h = h.lstrip('#')
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def mat(light, base, shade, line=True, glow=False):
    """A material: three tones. line=False: no line where it sits in front of another part.
    glow=True: flat colour, no outline next to it (eyes, glowing spots)."""
    return dict(light=rgb(light), base=rgb(base), shade=rgb(shade), line=line, glow=glow)


def decal(light, base, shade):
    """Markings painted on a part: no line around them."""
    m = mat(light, base, shade, line=False); m['decal'] = True
    return m


def flat(c):
    return mat(c, c, c, line=False, glow=True)


class Canvas:
    def __init__(self, w, h, outline):
        self.w, self.h = w, h
        self.cx, self.cy = w / 2, h / 2
        self.px = {}          # (x, y) -> (material, order, group)
        self.order = 0
        self.outline = rgb(outline)

    # All shapes take coordinates relative to the frame centre, y up, in pixels.
    def _fill(self, test, m, group, box):
        self.order += 1
        x0, y0, x1, y1 = box
        for y in range(max(0, int(self.cy + y0) - 1), min(self.h, int(self.cy + y1) + 2)):
            for x in range(max(0, int(self.cx + x0) - 1), min(self.w, int(self.cx + x1) + 2)):
                if test(x + 0.5 - self.cx, y + 0.5 - self.cy):
                    self.px[(x, y)] = (m, self.order, group if group is not None else id(m))

    def ellipse(self, x, y, rx, ry, m, rot=0.0, group=None):
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        r = max(rx, ry)

        def t(px, py):
            dx, dy = px - x, py - y
            u, v = dx * c + dy * s, -dx * s + dy * c
            return (u / rx) ** 2 + (v / ry) ** 2 <= 1.0
        self._fill(t, m, group, (x - r, y - r, x + r, y + r))

    def poly(self, pts, m, group=None):
        xs, ys = [p[0] for p in pts], [p[1] for p in pts]

        def t(px, py):
            inside = False
            j = len(pts) - 1
            for i in range(len(pts)):
                xi, yi = pts[i]; xj, yj = pts[j]
                if (yi > py) != (yj > py) and px < (xj - xi) * (py - yi) / (yj - yi) + xi:
                    inside = not inside
                j = i
            return inside
        self._fill(t, m, group, (min(xs), min(ys), max(xs), max(ys)))

    def line(self, x0, y0, x1, y1, w, m, group=None, w1=None):
        """A thick line with round ends; w1 = width at the far end (tapers)."""
        w1 = w if w1 is None else w1

        def t(px, py):
            dx, dy = x1 - x0, y1 - y0
            L = dx * dx + dy * dy
            k = 0.0 if L == 0 else max(0.0, min(1.0, ((px - x0) * dx + (py - y0) * dy) / L))
            qx, qy = x0 + k * dx, y0 + k * dy
            return math.hypot(px - qx, py - qy) <= (w + (w1 - w) * k) / 2
        r = max(w, w1)
        self._fill(t, m, group, (min(x0, x1) - r, min(y0, y1) - r, max(x0, x1) + r, max(y0, y1) + r))

    def limb(self, pts, w, m, group=None, w_end=None):
        """A chain of thick lines through pts (a leg or an arm), one group so the joints don't get lines."""
        g = group if group is not None else object()
        w_end = w if w_end is None else w_end
        n = len(pts) - 1
        for i in range(n):
            a = w + (w_end - w) * i / n
            b = w + (w_end - w) * (i + 1) / n
            self.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], a, m, g, b)

    def dot(self, x, y, m):
        self.order += 1
        p = (int(math.floor(self.cx + x)), int(math.floor(self.cy + y)))
        if 0 <= p[0] < self.w and 0 <= p[1] < self.h:
            self.px[p] = (m, self.order, id(m))

    def erase_ellipse(self, x, y, rx, ry):
        for p in list(self.px):
            if ((p[0] + 0.5 - self.cx - x) / rx) ** 2 + ((p[1] + 0.5 - self.cy - y) / ry) ** 2 <= 1:
                del self.px[p]

    def render(self, alpha=255):
        img = Image.new('RGBA', (self.w, self.h), (0, 0, 0, 0))
        P = self.px

        def put(x, y, c):
            img.putpixel((x, self.h - 1 - y), c[:3] + (min(c[3], alpha),))

        for (x, y), (m, o, g) in P.items():
            if m['glow']:
                put(x, y, m['base']); continue
            c = m['base']
            if m['line'] and any(q in P and P[q][1] > o and P[q][2] != g and not P[q][0]['glow'] and not P[q][0].get('decal')
                                 for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))):
                c = self.outline
            elif (x - 1, y) not in P or (x, y + 1) not in P:
                c = m['light']
            elif (x + 1, y) not in P or (x, y - 1) not in P or (x, y - 2) not in P:
                c = m['shade']
            put(x, y, c)
        for (x, y) in list(P):
            for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if q not in P and 0 <= q[0] < self.w and 0 <= q[1] < self.h:
                    if P[(x, y)][0]['glow'] and P[(x, y)][0].get('soft'):
                        continue
                    put(q[0], q[1], self.outline)
        return img


def lerp(a, b, t):
    return a + (b - a) * t


def wave(i, n, phase=0.0):
    return math.sin(2 * math.pi * (i / n) + phase)


# =========================================================================================== Dew Slug
# Ordinary Zone 1 enemy (EnemyController). Collider 1.1 x 0.6 units = 35 x 19 px. Mossy olive, a dewdrop on its back.

SLUG = dict(body=mat('#c9d77a', '#9cab4c', '#6d7a31'), belly=mat('#d6dc92', '#b9c06c', '#9ba05c', line=False),
            drop=mat('#e9fffb', '#a6e9e4', '#62b3b8'), eye=flat('#2a2236'), glint=flat('#ffffff'),
            spot=decal('#87953f', '#7f8c3b', '#6d7a31'))


def slug(t=0.0, stretch=0.0, droop=0.0, dazed=False):
    c = Canvas(48, 32, '#231c2e')
    foot = -9.5                       # collider bottom: -0.3 units
    L = 15 + stretch                  # half length
    # Body: a chain of blobs from the thin tail (left) to the round head (right), flat along the ground
    k = stretch * 0.5
    for (bx, r_) in ((-16, 1.5), (-11, 3.0), (-5, 4.8), (1, 5.8), (7, 5.0)):
        bx = bx * (1 + stretch * 0.06)
        c.ellipse(bx, foot + r_ + 0.3, r_ + 1.4, r_, SLUG['body'], group='b')
    c.ellipse(12 + k, foot + 5.2, 4.6, 4.8, SLUG['body'], group='b')
    c.line(-16 - stretch, foot + 1, 14 + k, foot + 1, 2.4, SLUG['body'], group='b')
    c.line(-14 - stretch, foot + 0.8, 14 + k, foot + 0.8, 1.2, SLUG['belly'])
    # Moss spots on its back
    for sx, sy in ((-10, 4.5), (-5, 8), (4, 8.5)):
        c.ellipse(sx * (1 + stretch * 0.06), foot + sy, 1.4, 1.0, SLUG['spot'])
    # Dewdrop riding on its back
    dx = -0.5 + k * 0.3
    c.ellipse(dx, foot + 13.6, 3.4, 3.4, SLUG['drop'])
    c.poly([(dx - 2.6, foot + 15.2), (dx + 2.6, foot + 15.2), (dx, foot + 19.6)], SLUG['drop'])
    c.dot(dx - 1.2, foot + 14.6, SLUG['glint'])
    # Eye stalks, swaying
    hx, hy = 13 + k, foot + 9
    for j, (bx, length) in enumerate(((-1.5, 6.5), (1.5, 5.5))):
        sway = math.sin(t + j * 1.3) * 1.2
        ang = math.radians(75 - droop * 75 - j * 20)
        ex = hx + bx + math.cos(ang) * length + sway
        ey = hy + math.sin(ang) * length - droop * 2
        c.line(hx + bx, hy - 1, ex, ey, 1.6, SLUG['body'], group='b')
        c.ellipse(ex, ey, 2.0, 2.0, SLUG['body'], group='b')
        e = SLUG['glint'] if dazed else SLUG['eye']
        c.dot(ex + 0.4, ey, e); c.dot(ex + 0.4, ey - 1, e)
    # Mouth
    c.dot(15 + k, foot + 5.5, SLUG['eye'])
    return c.render()


def slug_set():
    f = {}
    for i in range(4):
        f[f'crawl_{i}'] = slug(t=i * math.pi / 2, stretch=1.5 * wave(i, 4))
    for i in range(2):
        f[f'idle_{i}'] = slug(t=i * math.pi)
    for i in range(2):
        f[f'stagger_{i}'] = slug(t=i * 0.6, droop=0.8 + 0.2 * i, dazed=True)
    return f


# =========================================================================================== Bats
# Mist Bat: ordinary (collider circle 1 unit). Dusk Bat: the Flight donor (1.3 units), violet glowing wings
# (Flight's accent colour) and amber eyes.

def bat_palette(donor):
    if donor:
        return dict(fur=mat('#8b78a8', '#5e4d7c', '#3f3258'), wing=mat('#b58cff', '#7d5cc9', '#4f3a8a'),
                    vein=mat('#d9c2ff', '#d9c2ff', '#d9c2ff', line=False), ear_in=mat('#c9a0e8', '#a27ccc', '#7d5ca6'),
                    eye=flat('#ffb35a'), pupil=flat('#2a1a10'), fang=flat('#f4efff'), outline='#1b1428')
    return dict(fur=mat('#a7a1bf', '#7d7699', '#57516f'), wing=mat('#8d89ad', '#625e86', '#423f60'),
                vein=mat('#9e9abd', '#9e9abd', '#9e9abd', line=False), ear_in=mat('#c7b3c9', '#a8909f', '#7d6a7a'),
                eye=flat('#eaf2ff'), pupil=flat('#1f1a2e'), fang=flat('#f4f2ff'), outline='#1d1a2a')


def bat(p, size, w, h, flap=0.0, folded=False, dazed=False, bob=0.0):
    """size: body radius in px. flap: -1 wings down .. 1 wings up."""
    c = Canvas(w, h, p['outline'])
    r = size
    by = bob
    span = r * 3.4
    if not folded:
        # Wings behind the body: a scalloped membrane between a raised arm and finger tips
        for side in (-1, 1):
            m = p['wing']
            tip_y = by + flap * r * 1.6
            shoulder = (side * r * 0.55, by + r * 0.25)
            elbow = (side * r * 1.7, by + r * 0.6 + flap * r * 0.9)
            tip = (side * span, tip_y)
            low = [(side * span * 0.85, tip_y - r * 0.9), (side * span * 0.55, by - r * 0.55 + flap * r * 0.5),
                   (side * r * 1.2, by - r * 0.6 + flap * r * 0.3)]
            pts = [shoulder, elbow, tip] + low + [(side * r * 0.5, by - r * 0.3)]
            c.poly(pts, m, group=('w', side))
            # Scallops: bite out half circles along the trailing edge
            for a, b in zip([tip] + low[:-1], low):
                mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
                c.erase_ellipse(mx + 0.5, my - 1.4, abs(a[0] - b[0]) * 0.32 + 1, r * 0.35)
            # Finger bones
            for f_ in low[:2]:
                c.line(elbow[0], elbow[1], f_[0], f_[1], 1, p['vein'])
            c.limb([shoulder, elbow, tip], max(2, r * 0.22), p['fur'], group=('arm', side), w_end=1)
    else:
        for side in (-1, 1):
            c.ellipse(side * r * 0.8, by - r * 0.2, r * 0.45, r * 0.95, p['wing'], rot=side * 12, group=('w', side))
    # Body and head (one round furry shape) with ears
    c.ellipse(0, by - r * 0.1, r * 0.85, r, p['fur'], group='body')
    for side in (-1, 1):
        c.poly([(side * r * 0.25, by + r * 0.6), (side * r * 0.85, by + r * 0.45), (side * r * 0.75, by + r * 1.45)],
               p['fur'], group='body')
        c.poly([(side * r * 0.42, by + r * 0.65), (side * r * 0.72, by + r * 0.6), (side * r * 0.68, by + r * 1.1)],
               p['ear_in'])
    # Face (looking right a little: the bat faces its flying direction)
    ey = by + r * 0.25
    for ex in (-r * 0.32, r * 0.32):
        if dazed:
            c.line(ex - 1, ey - 1, ex + 1, ey + 1, 1, p['pupil']); c.line(ex - 1, ey + 1, ex + 1, ey - 1, 1, p['pupil'])
        else:
            c.ellipse(ex, ey, max(1.5, r * 0.19), max(1.8, r * 0.24), p['eye'])
            c.dot(ex + 0.5, ey - 0.5, p['pupil'])
    c.dot(-r * 0.15, by - r * 0.3, p['fang']); c.dot(r * 0.15, by - r * 0.3, p['fang'])
    # Little feet
    for side in (-1, 1):
        c.line(side * r * 0.3, by - r * 1.05, side * r * 0.35, by - r * 1.3, 1.2, p['fur'], group='body')
    return c.render()


def bat_set(donor):
    p = bat_palette(donor)
    size, w, h = (10.0, 80, 52) if donor else (8.0, 64, 40)
    f = {}
    flaps = [1.0, 0.3, -0.8, 0.0]
    bobs = [-1, 0, 1, 0]
    for i in range(4):
        f[f'fly_{i}'] = bat(p, size, w, h, flap=flaps[i], bob=bobs[i])
    for i in range(2):
        f[f'stagger_{i}'] = bat(p, size, w, h, folded=True, dazed=True, bob=-i)
    return f


# =========================================================================================== Grasshopper
# The Wall Jump donor (collider 1 x 1 unit = 32 px). Green: Wall Jump's accent colour.

HOP = dict(body=mat('#c6f7a0', '#8fdc66', '#55a040'), wing=mat('#8cc46a', '#649c45', '#43722f'),
           leg=mat('#b2ec88', '#78c556', '#4e8c3a'), far=mat('#5f9c48', '#4c8238', '#3a662b'),
           stripe=decal('#e8ff9a', '#d9f57a', '#b8d860'), eye=flat('#2a1e2e'), glint=flat('#ffffff'),
           shin=mat('#9ad874', '#6cb24c', '#4a8236'))


def grasshopper(tilt=0.0, dy=0.0, knee=1.0, legs='fold', ant=0.0, dazed=False, dx=0.0, mirror=False):
    """tilt: degrees, nose up. knee: 1 folded high, 0 low. legs: fold / kick / spread / cling."""
    c = Canvas(48, 48, '#1c2418')
    foot = -16
    ox, oy = 0, foot + 10
    ca, sa = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))

    def P(x, y):
        x, y = x - ox, y - oy
        x, y = x * ca - y * sa, x * sa + y * ca
        return (ox + (-x if mirror else x) + dx, oy + y + dy)

    def E(x, y, rx, ry, m, rot=0, group=None):
        X, Y = P(x, y); c.ellipse(X, Y, rx, ry, m, rot=(-(rot + tilt) if mirror else rot + tilt), group=group)

    def L(pts, w, m, group=None, w_end=None):
        c.limb([P(*q) for q in pts], w, m, group=group, w_end=w_end)

    hip = (-3, foot + 9)
    if legs == 'fold':
        far_knee, near_knee = (-9, foot + 15 + 3 * knee), (-10, foot + 14 + 4 * knee)
        far_foot, near_foot = (-6, foot + 0.5), (-8, foot + 0.5)
    elif legs == 'kick':
        far_knee, near_knee = (-11, foot + 7), (-12, foot + 6)
        far_foot, near_foot = (-19, foot + 3), (-20, foot + 2)
    elif legs == 'spread':
        far_knee, near_knee = (-9, foot + 13), (-11, foot + 12)
        far_foot, near_foot = (-5, foot + 2), (-15, foot + 3)
    else:   # cling: feet pressed to the wall behind (the body is rotated, so "down" here is the wall)
        far_knee, near_knee = (-8, foot + 14), (-9, foot + 13)
        far_foot, near_foot = (-4, foot + 1), (-7, foot + 1)
    # Far legs (behind the body)
    L([hip, far_knee, far_foot], 3, HOP['far'], w_end=1.4)
    L([(4, foot + 8), (7, foot + 3), (9, foot + 0.5)], 1.4, HOP['far'])
    # Body: abdomen, thorax, head
    E(-8, foot + 9, 8.5, 4.2, HOP['body'], rot=8, group='b')
    E(2, foot + 10.5, 5.2, 5.0, HOP['body'], group='b')
    E(8.5, foot + 13, 4.4, 5.0, HOP['body'], rot=-25, group='b')
    # Folded wings along the back, a light stripe on the side
    c.poly([P(1, foot + 15), P(-16, foot + 11), P(-15, foot + 9.5), P(2, foot + 12)], HOP['wing'])
    for i in range(3):
        X, Y = P(-12 + i * 4, foot + 7.5)
        c.ellipse(X, Y, 1.2, 0.8, HOP['stripe'])
    # Eye and mouth
    X, Y = P(9.5, foot + 15)
    c.ellipse(X, Y, 2.0, 2.3, HOP['eye'])
    if dazed:
        c.dot(X - 1, Y + 1, HOP['glint']); c.dot(X + 0.6, Y - 0.6, HOP['glint'])
    else:
        c.dot(X + 0.6, Y + 0.8, HOP['glint'])
    # Antennae: two long thin whips swept back
    for k in (0, 1):
        a0 = P(8 + k, foot + 17.5)
        mid = P(4 - k * 2, foot + 25 + ant * 2 - k)
        end = P(-4 - k * 3 + ant * 2, foot + 28 + ant * 3 - k * 2 - (6 if dazed else 0))
        c.limb([a0, mid, end], 1, HOP['far'] if k else HOP['leg'])
    # Front legs (near)
    L([(5, foot + 7), (6, foot + 3), (8, foot + 0.5)], 1.6, HOP['leg'])
    L([(1, foot + 7), (1, foot + 3), (3, foot + 0.5)], 1.6, HOP['leg'])
    # Near hind leg: big thigh, thin shin (in front of everything)
    L([hip, near_knee], 4.2, HOP['leg'], w_end=2.6)
    L([near_knee, near_foot], 1.8, HOP['shin'])
    return c.render()


def grasshopper_set():
    f = {}
    for i in range(2):
        f[f'idle_{i}'] = grasshopper(ant=i * 0.8)
    for i in range(2):
        f[f'crouch_{i}'] = grasshopper(dy=-3, knee=1.4, ant=0.5, dx=i * 0.6)
    f['jump_0'] = grasshopper(tilt=20, legs='kick', ant=-1.5, dy=2)
    f['fall_0'] = grasshopper(tilt=-12, legs='spread', ant=1.2)
    f['cling_0'] = grasshopper(tilt=90, legs='cling', mirror=True, dx=-6, dy=6, ant=0.6)
    for i in range(2):
        f[f'stagger_{i}'] = grasshopper(tilt=-6, dy=-2, knee=0.2, legs='spread', ant=2, dazed=True, dx=i * 0.6)
    return f


# =========================================================================================== Beetles
# Beetle-Bull: the Dash donor (collider 1.46 x 1.42 units = 47 x 45 px), dark bronze shell, bull horns and seams in
# Dash's amber. Shard Beetle: ordinary Zone 3 enemy (1.1 x 0.9 units = 35 x 29 px), porcelain plates, one small horn.

BULL = dict(shell=mat('#a07a5c', '#6e4e3c', '#47302a'), head=mat('#8a6a52', '#5e4234', '#3d2a24'),
            leg=mat('#6a5040', '#4a362c', '#33241f'), far=mat('#3e2c24', '#33241f', '#271b17'),
            horn=mat('#fff0d6', '#e6d2b0', '#b89c78'), tip=flat('#ffb35a'), seam=decal('#ffc070', '#ffb35a', '#e08a3a'),
            eye=flat('#ffb35a'), pupil=flat('#2a1610'), outline='#1a1210', star=flat('#fff0b0'))
SHARD = dict(shell=mat('#ffffff', '#e8e2d6', '#b8b0a2'), head=mat('#f0ece4', '#cfc8ba', '#a39b8d'),
             leg=mat('#8e877c', '#6e675e', '#4e4943'), far=mat('#4e4943', '#433f3a', '#36332f'),
             horn=mat('#ffffff', '#e8e2d6', '#b8b0a2'), tip=flat('#e8e2d6'), seam=decal('#8fb2d6', '#6f93bd', '#557aa3'),
             eye=flat('#2a2630'), pupil=flat('#2a2630'), outline='#1e1c22', star=flat('#fff0b0'))


def beetle(pal, S, w, h, foot, horns='bull', tilt=0.0, dy=0.0, phase=0.0, stride=0.0, paw=0.0, dazed=False,
           legs_out=False):
    c = Canvas(w, h, pal['outline'])
    ox, oy = 0, foot + 14 * S
    ca, sa = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))

    def P(x, y):
        x, y = x * S - ox, foot + y * S - oy
        return (ox + x * ca - y * sa, oy + x * sa + y * ca + dy)

    def E(x, y, rx, ry, m, rot=0, group=None):
        X, Y = P(x, y); c.ellipse(X, Y, rx * S, ry * S, m, rot=rot + tilt, group=group)

    def leg(hx, k, near):
        # A stubby jointed leg; k: this leg's step phase
        lift = max(0.0, math.sin(k)) * 3 * stride
        fx = hx + math.cos(k) * 4 * stride + (5 if legs_out else 0) * (1 if hx > 0 else -1)
        knee = (hx + (fx - hx) * 0.5 + 2, 6 + lift * 0.5 + (2 if legs_out else 0))
        pts = [P(hx, 10), P(*knee), P(fx, lift + 0.5 - (dy / S if not legs_out else 0))]
        # Feet stay on the ground: undo the body's bob for the foot point
        pts[2] = (pts[2][0], foot + (lift + 0.5) * S if not legs_out else pts[2][1])
        c.limb(pts, (3.2 if near else 2.8) * S, pal['leg'] if near else pal['far'], w_end=2.2 * S)

    # Far legs
    for j, hx in enumerate((-10, -2, 7)):
        leg(hx + 1.5, phase + j * 2.1 + math.pi, False)
    # Shell (elytra) and the head
    E(-3, 18, 20, 14.5, pal['shell'], group='shell')
    E(-3, 11, 19, 6, pal['shell'], group='shell')
    X, Y = P(15 + (2 if tilt < 0 else 0), 12)
    hm = pal['head']
    c.ellipse(X, Y, 8 * S, 7 * S, hm, rot=tilt, group='head')
    # Seam down the shell and a few spots
    sx = [P(-3 + 18 * math.cos(math.radians(a)), 18 + 13.5 * math.sin(math.radians(a))) for a in range(20, 160, 12)]
    for q in sx:
        c.ellipse(q[0], q[1] - 1.5 * S, 0.9 * S, 0.9 * S, pal['seam'])
    for q in ((-12, 15), (-5, 22), (4, 17)):
        X2, Y2 = P(*q); c.ellipse(X2, Y2, 1.8 * S, 1.2 * S, pal['seam'])
    # Horns
    if horns == 'bull':
        # Two curved horns sweeping up and forward, the far one darker and behind
        far = dict(pal['horn']); far['base'] = far['shade']; far['light'] = far['shade']
        for pts, m in (([(13, 17), (15, 23), (19, 28), (19, 33)], far), ([(17, 16), (22, 20), (26, 25), (26, 31)], pal['horn'])):
            c.limb([P(*q) for q in pts], 4.0 * S, m, w_end=1.4 * S)
            X2, Y2 = P(*pts[-1]); c.ellipse(X2, Y2 + 0.5, 1.3 * S, 1.3 * S, pal['tip'])
    else:
        c.limb([P(19, 15), P(24, 18), P(26, 23)], 3.4 * S, pal['horn'], w_end=1.2 * S)
    # Eye
    X, Y = P(19, 13)
    if dazed:
        c.line(X - 1.5 * S, Y - 1.5 * S, X + 1.5 * S, Y + 1.5 * S, 1, pal['pupil'])
        c.line(X - 1.5 * S, Y + 1.5 * S, X + 1.5 * S, Y - 1.5 * S, 1, pal['pupil'])
    else:
        c.ellipse(X, Y, 1.8 * S, 1.8 * S, pal['eye']); c.dot(X + 0.5, Y, pal['pupil'])
    # Near legs and front leg pawing
    for j, hx in enumerate((-12, -4, 6)):
        if j == 2 and paw > 0:
            pts = [P(hx, 10), P(hx + 6, 9 + 4 * paw), P(hx + 9, 4 + 6 * paw)]
            c.limb(pts, 3.2 * S, pal['leg'], w_end=2.2 * S)
        else:
            leg(hx, phase + j * 2.1, True)
    if dazed:
        t = phase
        for k in range(3):
            a = t + k * 2.1
            X2, Y2 = P(12 + 7 * math.cos(a), 30 + 2 * math.sin(a))
            c.dot(X2, Y2, pal['star'])
    return c.render()


def beetle_set(donor):
    if donor:
        pal, S, w, h, foot, horns = BULL, 1.0, 72, 64, -22.5, 'bull'
    else:
        pal, S, w, h, foot, horns = SHARD, 0.7, 48, 40, -14.5, 'shard'
    B = lambda **k: beetle(pal, S, w, h, foot, horns, **k)
    f = {}
    for i in range(2):
        f[f'idle_{i}'] = B(dy=-0.6 * i)
    for i in range(4):
        f[f'walk_{i}'] = B(phase=i * math.pi / 2, stride=1.0, dy=0.6 * abs(wave(i, 4)))
    for i in range(2):
        f[f'windup_{i}'] = B(tilt=7, paw=1.0 - i, dy=1)
    for i in range(4):
        f[f'charge_{i}'] = B(tilt=-8, phase=i * math.pi / 2, stride=1.8, dy=-1 + abs(wave(i, 4)))
    for i in range(2):
        f[f'dazed_{i}'] = B(dazed=True, dy=-1.5, phase=i * 1.0)
    for i in range(2):
        f[f'stagger_{i}'] = B(dazed=True, dy=-2.5 - i * 0.5, legs_out=True, phase=i * 1.0 + 0.5)
    return f


# =========================================================================================== Dew Mantis (boss, Zone 1)
# Collider 2.2 x 2.6 units = 70 x 83 px. Leaf green, Wall Jump's light green on the blades, red eyes.

MANTIS = dict(body=mat('#9fd86e', '#5f9c42', '#3d6b2c'), abd=mat('#8cc860', '#4f8a38', '#335f26'),
              wing=mat('#c4ee98', '#94cc6c', '#6a9e4c'), vein=decal('#7fb85a', '#7fb85a', '#6a9e4c'),
              leg=mat('#7cba58', '#4a8034', '#325a24'), far=mat('#3e6a2c', '#355c26', '#2a4a1e'),
              blade=mat('#f2ffd8', '#c6f29a', '#8cc860'), teeth=decal('#ffffff', '#f2ffd8', '#c6f29a'),
              eye=mat('#ffd0b8', '#ff6a4a', '#c23a2a', line=False), pupil=flat('#3a0e0e'), outline='#16220f')


def mantis(tilt=0.0, dy=0.0, dx=0.0, phase=0.0, stride=0.0, arms='rest', legs='stand', head=0.0, wings=0.0,
           dazed=False):
    c = Canvas(112, 112, MANTIS['outline'])
    foot = -41.5
    ox, oy = 0, foot + 26
    ca, sa = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))

    def P(x, y):
        x, y = x - ox, foot + y - oy
        return (ox + x * ca - y * sa + dx, oy + x * sa + y * ca + dy)

    def E(x, y, rx, ry, m, rot=0, group=None):
        X, Y = P(x, y); c.ellipse(X, Y, rx, ry, m, rot=rot + tilt, group=group)

    def L(pts, w, m, group=None, w_end=None):
        c.limb([P(*q) for q in pts], w, m, group=group, w_end=w_end)

    def leg(hip, fx, k, near):
        lift = max(0.0, math.sin(k)) * 5 * stride
        fx = fx + math.cos(k) * 6 * stride
        if legs == 'tuck':
            pts = [P(*hip), P(hip[0] + (fx - hip[0]) * 0.4, hip[1] + 4), P(fx * 0.7, 8)]
        elif legs == 'wall':
            pts = [P(*hip), P(hip[0] - 10, hip[1] + 8), (-35.0, foot + hip[1] + (fx * 0.6))]
        else:
            knee = (hip[0] + (fx - hip[0]) * 0.55, hip[1] + 12 + lift)
            pts = [P(*hip), P(*knee), (P(fx, 0)[0], foot + 0.5 + lift)]
        c.limb(pts, 3.0 if near else 2.6, MANTIS['leg'] if near else MANTIS['far'], w_end=2.0)

    def arm(near):
        sh = (14, 50) if near else (11, 51)
        m = MANTIS['blade'] if near else MANTIS['far']
        mf = MANTIS['leg'] if near else MANTIS['far']
        if arms == 'rest':      # folded in front of the chest, the praying pose
            el, wr, tip = (24, 40), (22, 54), (30, 47)
        elif arms == 'raised':  # high and open, about to strike
            el, wr, tip = (24, 66), (36, 76), (44, 64)
        elif arms == 'strike':  # thrown forward
            el, wr, tip = (30, 52), (50, 52), (54, 42)
        elif arms == 'down':    # pointing down (the dive)
            el, wr, tip = (20, 38), (24, 22), (30, 16)
        elif arms == 'droop':
            el, wr, tip = (20, 36), (24, 26), (20, 20)
        else:                   # 'wide': spread out (the roar)
            el, wr, tip = (28, 64), (44, 72), (50, 82)
        if not near:
            el, wr, tip = (el[0] - 4, el[1] + 1), (wr[0] - 4, wr[1] + 1), (tip[0] - 4, tip[1] + 1)
        L([sh, el], 5.0 if near else 4.0, mf, w_end=4.0)
        L([el, wr], 5.0 if near else 4.0, mf, w_end=3.0)
        L([wr, tip], 4.0 if near else 3.0, m, w_end=1.0)
        if near:
            for k in (0.3, 0.55, 0.8):
                X, Y = P(lerp(el[0], wr[0], k), lerp(el[1], wr[1], k))
                c.dot(X, Y - 2, MANTIS['teeth'])

    # Far side: legs, arm
    for j, (hip, fx) in enumerate((((-6, 26), -26), ((2, 27), -6), ((6, 28), 16))):
        leg(hip, fx + 4, phase + j * 2.1 + math.pi, False)
    arm(False)
    # Abdomen with folded wings over it
    E(-16, 24, 20, 10, MANTIS['abd'], rot=22, group='abd')
    for k in range(4):
        X, Y = P(-28 + k * 7, 17 + k * 4)
        c.ellipse(X, Y, 1, 4.5, MANTIS['vein'], rot=-60 + tilt)
    wl = wings * 10
    c.poly([P(2, 34), P(-30, 22 + wl), P(-34, 24 + wl * 1.4), P(-6, 40)], MANTIS['wing'], group='wing')
    # Thorax (a long neck) and head
    L([(0, 28), (6, 44), (12, 56)], 9, MANTIS['body'], group='body', w_end=6)
    E(0, 29, 8, 7, MANTIS['body'], group='body')
    hx, hy = 14, 62
    ha = math.radians(head)
    hp = lambda x, y: P(hx + x * math.cos(ha) - y * math.sin(ha), hy + x * math.sin(ha) + y * math.cos(ha))
    c.poly([hp(-7, 3), hp(7, 3), hp(1, -7)], MANTIS['body'], group='body')
    for ex in (-5, 6):
        X, Y = hp(ex, 3)
        c.ellipse(X, Y, 3.6, 3.6, MANTIS['eye'])
        if dazed:
            c.dot(X - 1, Y + 1, MANTIS['pupil']); c.dot(X + 1, Y - 1, MANTIS['pupil'])
        else:
            c.dot(X + 1, Y, MANTIS['pupil']); c.dot(X + 1, Y - 1, MANTIS['pupil'])
    for k in (0, 1):
        a0 = hp(-1 + k * 2, 5)
        c.limb([a0, hp(-6 + k * 5, 16), hp(-16 + k * 6, 22 - (8 if dazed else 0))], 1, MANTIS['leg'])
    # Near side: legs, arm
    for j, (hip, fx) in enumerate((((-6, 26), -26), ((2, 27), -6), ((6, 28), 16))):
        leg(hip, fx, phase + j * 2.1, True)
    arm(True)
    return c.render()


def mantis_set():
    f = {}
    for i in range(2):
        f[f'idle_{i}'] = mantis(dy=-i, wings=0)
    for i in range(4):
        f[f'walk_{i}'] = mantis(phase=i * math.pi / 2, stride=1.0, dy=0.8 * abs(wave(i, 4)))
    for i in range(2):
        f[f'windup_{i}'] = mantis(tilt=6, arms='raised', dx=(-1) ** i, head=8, wings=0.3)
    for i in range(2):
        f[f'dash_{i}'] = mantis(tilt=-14, arms='strike', phase=i * math.pi, stride=1.5, dy=-2, wings=0.5)
    f['leap_0'] = mantis(tilt=8, arms='raised', legs='tuck', wings=1.0, head=6)
    f['cling_0'] = mantis(tilt=4, arms='raised', legs='wall', dx=2, head=10)
    f['dive_0'] = mantis(tilt=-24, arms='down', legs='tuck', wings=1.0, head=-10)
    for i in range(2):
        f[f'tired_{i}'] = mantis(arms='droop', dy=-3 - i, head=-25, dazed=True)
    for i in range(2):
        f[f'roar_{i}'] = mantis(tilt=5, arms='wide', head=18 + i * 4, wings=0.6 + i * 0.4, dx=(-1) ** i * 0.6)
    return f


# =========================================================================================== Gloamwing (boss, Zone 2)
# Body collider 2.6 x 1.4 units = 83 x 45 px; the wings reach far past it. A moth-bat: furry body, big moth wings
# with glowing eye spots in Flight's violet, amber eyes.

GLOAM = dict(fur=mat('#b6a4d6', '#8670ac', '#5c4a80'), wing=mat('#a48ae6', '#6c54aa', '#47367a'),
             far=mat('#5a468e', '#4a3a78', '#3a2d60'), edge=decal('#d8c8ff', '#c4b0f4', '#a890e0'),
             spot=flat('#c8a8ff'), spot_hot=flat('#fff2ff'), ring=flat('#3a2d60'),
             eye=flat('#ffbf5a'), pupil=flat('#2a1608'), mouth=flat('#2a1430'), fang=flat('#f6f0ff'),
             ant=mat('#d8c8f0', '#a894cc', '#7c6aa0'), outline='#150f22')


def gloamwing(flap=0.0, tilt=0.0, dy=0.0, glow=0.0, mouth=False, dazed=False, swept=False):
    """flap: wing angle in degrees, 0 = straight up, 90 = straight back."""
    c = Canvas(160, 144, GLOAM['outline'])
    ca, sa = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))

    def P(x, y):
        return (x * ca - y * sa, x * sa + y * ca + dy)

    def wing(sx, sy, angle, near):
        a = math.radians(angle + tilt)
        cw, sw = math.cos(a), math.sin(a)
        # Shape drawn pointing up and a little back from the shoulder; rotated back by angle
        def R(x, y):
            # rotate (x, y) clockwise by a (towards the back = -x)
            X = x * cw - y * sw
            Y = x * sw + y * cw
            bx, by = P(sx, sy)
            return (bx + X, by + Y)
        m = GLOAM['wing'] if near else GLOAM['far']
        fore = [(0, 0), (-2, 16), (-10, 32), (-22, 43), (-35, 47), (-46, 42), (-49, 31), (-41, 18), (-22, 6)]
        hind = [(-6, -4), (-24, 6), (-38, 3), (-42, -6), (-36, -15), (-22, -16)]
        c.poly([R(*q) for q in hind], m, group=('hw', near))
        c.poly([R(*q) for q in fore], m, group=('fw', near))
        if near:
            for q in ((-33, 43), (-43, 37), (-22, 38)):
                X, Y = R(*q); c.ellipse(X, Y, 2.2, 2.2, GLOAM['edge'])
            X, Y = R(-28, 30)
            r = 6 + glow * 2
            c.ellipse(X, Y, r + 1.5, r + 1.5, GLOAM['ring'])
            c.ellipse(X, Y, r, r, GLOAM['spot'])
            c.ellipse(X, Y, r * 0.45 + glow, r * 0.45 + glow, GLOAM['spot_hot'])
            X, Y = R(-30, -6)
            c.ellipse(X, Y, 3 + glow, 3 + glow, GLOAM['spot'])

    if swept:
        wing(-4, 8, 105, False)
    else:
        wing(-4, 10, flap - 12, False)
    # Body: a big furry oval, the head in front
    bx = [P(x, y) for x, y in ((0, 0), (22, 4), (-20, -6))]
    c.ellipse(bx[0][0], bx[0][1], 24, 16, GLOAM['fur'], rot=tilt, group='body')
    c.ellipse(bx[2][0], bx[2][1], 12, 10, GLOAM['fur'], rot=tilt, group='body')
    for k in range(5):   # fur tufts along the belly
        X, Y = P(-22 + k * 9, -14 + abs(k - 2))
        c.ellipse(X, Y, 3, 3, GLOAM['fur'], group='body')
    hx, hy = bx[1]
    c.ellipse(hx, hy, 12, 11, GLOAM['fur'], group='body')
    # Ears and feathery antennae
    for k, (ex, ey) in enumerate(((16, 12), (24, 13))):
        X, Y = P(ex, ey)
        c.poly([(X - 3, Y), (X + 3, Y), (X + 1 - k, Y + 8)], GLOAM['fur'], group='body')
    for k in (0, 1):
        base = P(18 + k * 4, 14)
        tip = P(4 + k * 6, 34 - k * 2 - (10 if dazed else 0))
        mid = P(10 + k * 6, 28 - k)
        c.limb([base, mid, tip], 1.4, GLOAM['ant'])
        for j in range(4):
            q = (lerp(mid[0], tip[0], j / 4), lerp(mid[1], tip[1], j / 4))
            c.line(q[0], q[1], q[0] - 3, q[1] + 2, 1, GLOAM['ant'])
    # Eyes and mouth
    for ex in (22, 30):
        X, Y = P(ex, 7)
        if dazed:
            c.line(X - 1.5, Y - 1.5, X + 1.5, Y + 1.5, 1, GLOAM['pupil']); c.line(X - 1.5, Y + 1.5, X + 1.5, Y - 1.5, 1, GLOAM['pupil'])
        else:
            c.ellipse(X, Y, 3, 3.4, GLOAM['eye']); c.dot(X + 1, Y, GLOAM['pupil']); c.dot(X + 1, Y - 1, GLOAM['pupil'])
    X, Y = P(28, -1)
    if mouth:
        c.ellipse(X, Y - 1, 3.5, 3, GLOAM['mouth'])
        c.dot(X - 2, Y, GLOAM['fang']); c.dot(X + 2, Y, GLOAM['fang'])
    else:
        c.dot(X - 1.5, Y, GLOAM['fang']); c.dot(X + 1.5, Y, GLOAM['fang'])
    # Near wing in front
    if swept:
        wing(2, 8, 100, True)
    else:
        wing(2, 12, flap, True)
    return c.render()


def gloamwing_set():
    f = {}
    for i, a in enumerate((-8, 30, 75, 30)):
        f[f'fly_{i}'] = gloamwing(flap=a, dy=(-2, 0, 2, 0)[i])
    for i in range(2):
        f[f'windup_{i}'] = gloamwing(flap=-22 + i * 8, tilt=8, glow=0.5)
    for i in range(2):
        f[f'swoop_{i}'] = gloamwing(swept=True, tilt=-16 + i * 2, dy=-i)
    for i in range(2):
        f[f'cast_{i}'] = gloamwing(flap=20, glow=1.5 + i, dy=-i)
    for i in range(2):
        f[f'shriek_{i}'] = gloamwing(flap=-28 + i * 6, tilt=10, mouth=True, glow=1.0, dy=i)
    for i, a in enumerate((25, 50, 70, 50)):
        f[f'tired_{i}'] = gloamwing(flap=a, tilt=-6, dy=-6 + (0, -1, -2, -1)[i], dazed=True)
    return f


# =========================================================================================== Porcelain Golem (boss, Zone 3)
# Collider 2.4 x 2.6 units = 77 x 83 px. Cream porcelain with blue glaze, Dash's amber in its eye and core.
# Every clip also comes as armor_<clip>: the glossy shell it wears in phase 2 (it hides the core).

GOLEM = dict(body=mat('#fffaf0', '#e4dccb', '#b3a792'), dark=mat('#cfc5b2', '#b3a792', '#8c8170'),
             far=mat('#a89c88', '#948977', '#7a705f'), glaze=decal('#7f9fd0', '#5c7fb8', '#46679c'),
             crack=decal('#5a5048', '#5a5048', '#5a5048'), hot=decal('#ffd08a', '#ffb35a', '#e08a3a'),
             core=flat('#ffb35a'), core_hot=flat('#fff0c8'), eye=flat('#ffb35a'), slit=flat('#2a1608'),
             shell=mat('#ffffff', '#f4f6fa', '#c6ccd8'), rim=decal('#9fb8e0', '#7f9fd0', '#5c7fb8'),
             outline='#1c1a20')


def golem(armor=False, tilt=0.0, dy=0.0, dx=0.0, phase=0.0, stride=0.0, arms='down', legs='stand', head=0.0,
          glow=0.0, dazed=False):
    c = Canvas(128, 136, GOLEM['outline'])
    foot = -41.5
    ox, oy = 0, foot + 20
    ca, sa = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))

    def P(x, y):
        x, y = x - ox, foot + y - oy
        return (ox + x * ca - y * sa + dx, oy + x * sa + y * ca + dy)

    def E(x, y, rx, ry, m, rot=0, group=None):
        X, Y = P(x, y); c.ellipse(X, Y, rx, ry, m, rot=rot + tilt, group=group)

    def L(pts, w, m, group=None, w_end=None):
        c.limb([P(*q) for q in pts], w, m, group=group, w_end=w_end)

    def leg(hx, k, near):
        lift = max(0.0, math.sin(k)) * 4 * stride
        fx = hx + math.cos(k) * 7 * stride
        m = GOLEM['dark'] if near else GOLEM['far']
        if legs == 'tuck':
            pts = [P(hx, 22), P(hx + 6, 12), P(hx + 2, 6)]
        elif legs == 'sit':
            pts = [P(hx, 22), P(hx + 12, 14), (P(hx + 16, 0)[0], foot + 4)]
        else:
            pts = [P(hx, 22), P((hx + fx) / 2, 11 + lift), (P(fx, 0)[0], foot + 5 + lift)]
        c.limb(pts, 12 if near else 11, m, w_end=11)
        X, Y = pts[-1]
        c.ellipse(X + 2, Y - 1.5, 7.5, 4.5, m, group=('foot', near))

    def arm(near):
        sh = (8, 62) if near else (-10, 64)
        s_ = 1 if near else -1
        poses = {'down': ((14, 46), (18, 30)), 'raise': ((16, 80), (10, 96)), 'slam': ((24, 46), (30, 14)),
                 'forward': ((26, 58), (42, 56)), 'wide': ((24, 76), (40, 84)), 'droop': ((12, 44), (14, 26)),
                 'brace': ((20, 50), (24, 36))}
        el, fist = poses[arms]
        if not near:
            el, fist = (el[0] - 14, el[1] + 2), (fist[0] - 14, fist[1] + 2)
        m = GOLEM['body'] if near else GOLEM['far']
        L([sh, el], 11 if near else 10, m, w_end=10)
        L([el, fist], 10 if near else 9, m, w_end=9)
        E(fist[0], fist[1], 9.5 if near else 8.5, 8.5 if near else 7.5, m)
        if near:
            X, Y = P(fist[0] + 2, fist[1] + 1)
            c.line(X - 4, Y, X + 4, Y, 1, GOLEM['glaze'])
        return fist

    # Far side
    leg(-12, phase + math.pi, False)
    arm(False)
    # Torso: a rounded block, glaze pattern, the core in its chest
    E(-2, 46, 28, 24, GOLEM['body'], group='torso')
    E(0, 30, 22, 12, GOLEM['body'], group='torso')
    for k in range(5):
        X, Y = P(-22 + k * 10, 34 + (k % 2) * 3)
        c.ellipse(X, Y, 3.2, 2.2, GOLEM['glaze'])
    X, Y = P(-4, 58); c.line(X - 16, Y, X + 18, Y + 2, 1.4, GOLEM['glaze'])
    for q in ((-18, 50, -10, 40), (-10, 40, -14, 30), (14, 62, 20, 52)):
        a = P(q[0], q[1]); b = P(q[2], q[3])
        c.line(a[0], a[1], b[0], b[1], 1, GOLEM['hot'] if glow > 0.5 else GOLEM['crack'])
    if not armor:
        X, Y = P(6, 48)
        c.ellipse(X, Y, 6 + glow, 6 + glow, GOLEM['crack'])
        c.ellipse(X, Y, 4.5 + glow, 4.5 + glow, GOLEM['core'])
        c.ellipse(X - 1, Y + 1, 2 + glow * 0.5, 2 + glow * 0.5, GOLEM['core_hot'])
    # Head: small and low between the shoulders
    ha = math.radians(head)
    hp = lambda x, y: P(12 + x * math.cos(ha) - y * math.sin(ha), 72 + x * math.sin(ha) + y * math.cos(ha))
    X, Y = hp(0, 0)
    c.ellipse(X, Y, 11, 9, GOLEM['body'], rot=tilt + head, group='head')
    a, b = hp(2, 1), hp(10, 1)
    if dazed:
        c.line(a[0], a[1] - 1, b[0], b[1] - 2, 1.2, GOLEM['crack'])
    else:
        c.line(a[0], a[1], b[0], b[1], 2.6, GOLEM['slit'])
        c.line(a[0] + 1, a[1], b[0] - 1, b[1], 1.2, GOLEM['eye'])
    X, Y = hp(-6, 4); c.ellipse(X, Y, 2.5, 1.6, GOLEM['glaze'])
    # Armor: a glossy shell over the torso and head, rimmed in blue
    if armor:
        E(-2, 47, 29.5, 25, GOLEM['shell'], group='shell')
        for k in range(3):
            X, Y = P(-20 + k * 16, 48 + (k % 2) * 6)
            c.ellipse(X, Y, 6, 4, GOLEM['rim'])
        X, Y = P(-10, 62); c.ellipse(X, Y, 5, 2.5, flat('#ffffff'))
        X, Y = hp(-1, 6)
        c.ellipse(X, Y, 12, 4.5, GOLEM['shell'], rot=tilt + head, group='helm')
        a, b = P(-30, 44), P(26, 50)
        c.line(a[0], a[1], b[0], b[1], 1.4, GOLEM['rim'])
    # Near side
    leg(10, phase, True)
    arm(True)
    if dazed:
        for k in range(3):
            a = phase + k * 2.1
            X, Y = hp(-4 + 10 * math.cos(a), 16 + 3 * math.sin(a))
            c.dot(X, Y, flat('#fff0b0'))
    return c.render()


def golem_set():
    f = {}
    for armor in (False, True):
        pre = 'armor_' if armor else ''
        G = lambda **k: golem(armor=armor, **k)
        for i in range(2):
            f[f'{pre}idle_{i}'] = G(dy=-i)
        for i in range(4):
            f[f'{pre}walk_{i}'] = G(phase=i * math.pi / 2, stride=1.0, dy=-abs(wave(i, 4)), arms='down')
        for i in range(2):
            f[f'{pre}raise_{i}'] = G(arms='raise', tilt=4, dy=i, head=10)
        f[f'{pre}slam_0'] = G(arms='slam', tilt=-8, dy=-4, head=-8)
        for i in range(2):
            f[f'{pre}windup_{i}'] = G(arms='brace', tilt=6, dx=(-1) ** i, glow=1.0)
        for i in range(2):
            f[f'{pre}charge_{i}'] = G(arms='forward', tilt=-12, phase=i * math.pi, stride=1.6, dy=-2)
        for i in range(2):
            f[f'{pre}stunned_{i}'] = G(arms='droop', legs='sit', dy=-6, head=-20, glow=1.5, dazed=True, phase=i)
        f[f'{pre}leap_0'] = G(arms='raise', legs='tuck', tilt=4, head=8)
        for i in range(2):
            f[f'{pre}tired_{i}'] = G(arms='droop', dy=-2 - i, head=-14, tilt=-3)
        for i in range(2):
            f[f'{pre}roar_{i}'] = G(arms='wide', head=16 + i * 4, tilt=4, glow=1.0 + i, dx=(-1) ** i * 0.6)
    return f


SETS = {
    'slug': slug_set,
    'mistbat': lambda: bat_set(False),
    'duskbat': lambda: bat_set(True),
    'grasshopper': grasshopper_set,
    'bull': lambda: beetle_set(True),
    'beetle': lambda: beetle_set(False),
    'mantis': mantis_set,
    'gloamwing': gloamwing_set,
    'golem': golem_set,
}


def preview(name, frames, path):
    scale, pad = 4, 6
    w = max(f.width for f in frames.values()); h = max(f.height for f in frames.values())
    cols = min(8, len(frames))
    rows = (len(frames) + cols - 1) // cols
    sheet = Image.new('RGBA', (cols * (w * scale + pad) + pad, rows * (h * scale + pad) + pad), (52, 74, 112, 255))
    for i, (k, f) in enumerate(frames.items()):
        big = f.resize((f.width * scale, f.height * scale), Image.NEAREST)
        x, y = pad + (i % cols) * (w * scale + pad), pad + (i // cols) * (h * scale + pad)
        # The collider's bottom and centre lines would go here; just show the frame bounds faintly
        sheet.paste((60, 84, 124, 255), (x, y, x + f.width * scale, y + f.height * scale))
        sheet.alpha_composite(big, (x, y))
    sheet.save(path)


def main():
    only = sys.argv[2:] or list(SETS)
    os.makedirs(os.path.join(OUT, '_preview'), exist_ok=True)
    for name in only:
        frames = SETS[name]()
        d = os.path.join(OUT, name)
        os.makedirs(d, exist_ok=True)
        for k, img in frames.items():
            img.save(os.path.join(d, f'{name}_{k}.png'))
        preview(name, frames, os.path.join(OUT, '_preview', f'{name}.png'))
        print(name, ' '.join(frames))


if __name__ == '__main__':
    main()
