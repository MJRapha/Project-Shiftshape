"""Procedural pixel art for the Shifter (the player). 32x32 frames, feet on the bottom row, 32 px = 1 unit.
Each frame is drawn from a few pose numbers (lean, stretch, foot offsets, wisp sway), so every frame keeps the same
shapes and colours. Run: python3 shifter.py <out_dir>  -> one PNG per frame + preview.png (8x, on the game's blue)."""
import math, sys, os
from PIL import Image

W = H = 32
OUT = sys.argv[1] if len(sys.argv) > 1 else 'out'

# Palette: a pale, ghostly body; dark hollow eyes; a small cyan Essence core (the HUD's Essence colour)
OUTLINE = (34, 28, 54, 255)
LIGHT = (240, 237, 248, 255)
BODY = (214, 209, 232, 255)
SHADE = (168, 160, 196, 255)
DEEP = (122, 113, 156, 255)
EYE = (22, 18, 40, 255)
GLINT = (130, 245, 225, 255)
CORE = (115, 242, 217, 255)
CORE_DIM = (70, 170, 165, 255)


def body_mask(lean=0.0, stretch=1.0, squash=1.0, sway=0.0, sway2=0.0, foot_l=0, foot_r=0, feet=True,
              wisp_len=1.0, bob=0, flat_back=False):
    """Returns a set of filled pixels (x, y), y up from the bottom row."""
    px = set()
    base = 3 + bob                     # bottom of the body (feet below it)
    belly_y = base + 6                 # widest point
    top = base + int(round(20 * stretch))
    half_w = 6.2 * squash

    for y in range(base, top + 1):
        # Teardrop: round bottom, tapering top
        if y <= belly_y:
            t = (belly_y - y) / max(1.0, belly_y - base + 0.6)
            hw = half_w * math.sqrt(max(0.0, 1 - t * t))
        else:
            t = (y - belly_y) / max(1.0, top - belly_y)
            hw = half_w * (1 - t ** 1.6) + 0.6 * (1 - t)
        cx = 15.5 + lean * (y - base) * 0.18 + sway * max(0, y - (top - 6)) * 0.25
        for x in range(W):
            if abs(x + 0.5 - cx) <= hw:
                px.add((x, y))

    # Wisps: three flame tips over the head that sway (the body has no fixed shape)
    # The main tip curls with `sway`; two small tufts lower on the head follow it a little
    tips = [(-2.6, 0.4, sway2 * 0.5), (0.0, 1.0, sway), (2.4, 0.35, sway2 * 0.4)]
    for dx, length, s in tips:
        n = int(round(7 * length * wisp_len))
        x0 = 15.5 + lean * (top - base) * 0.18 + dx
        y0 = top - 2 - abs(dx) * 0.9
        for i in range(n):
            f = i / max(1, n)
            w = 1.7 * (1 - f) + 0.35
            cx = x0 + s * (f ** 1.5) * 3.0
            y = int(round(y0 + i))
            for x in range(W):
                if abs(x + 0.5 - cx) <= w:
                    px.add((x, y))

    if feet:
        # Two short legs with a foot pointing forward; an offset moves a leg forward (+) or back (-),
        # and a leg far from the middle is lifted (the stride)
        for fx in (13 + foot_l, 17 + foot_r):
            fx = int(fx)
            lift = 1 if abs(fx - 15) >= 4 else 0
            for y in range(lift, base + 2):
                px.add((fx, y)); px.add((fx + 1, y))
            px.add((fx + 2, lift))   # toe
    if flat_back:
        # Back pressed flat against a wall on the left (wall slide)
        px = {(x, y) for (x, y) in px if x >= 12 or y <= 2}
    return {(x, y) for (x, y) in px if 0 <= x < W and 0 <= y < H}


def render(mask, eyes=(0, 0), eye_h=4, blink=False, core=True, core_bright=True, look=0, glow=None, extras=()):
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    put = lambda x, y, c: img.putpixel((x, H - 1 - y), c) if 0 <= x < W and 0 <= y < H else None

    # Shading: light from the upper left
    for (x, y) in mask:
        up = (x, y + 1) in mask
        left = (x - 1, y) in mask
        right = (x + 1, y) in mask
        down = (x, y - 1) in mask
        c = BODY
        if not up or not left:
            c = LIGHT
        if not right:
            c = SHADE
        if not down and y > 3:
            c = SHADE
        if not right and not down:
            c = DEEP
        put(x, y, c)
    # A soft shadow band on the right side, two pixels in
    for (x, y) in mask:
        if (x + 1, y) in mask and (x + 2, y) not in mask and (x, y + 1) in mask and y > 3:
            put(x, y, SHADE)
    # Outline around everything
    for y in range(H):
        for x in range(W):
            if (x, y) in mask:
                continue
            if any((x + dx, y + dy) in mask for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                # A glowing edge (healing) replaces the outline on every other pixel row, moving with `glow`
                if glow is not None and (y + glow[1]) % 3 != 0:
                    put(x, y, glow[0])
                else:
                    put(x, y, OUTLINE)

    # Eyes: two tall dark hollows; the right one (facing side) has a cyan glint
    ys = [y for (x, y) in mask if 6 <= y <= 18]
    if ys:
        ey = 14 + eyes[1]
        row = sorted(x for (x, y) in mask if y == ey)
        cx = (row[0] + row[-1]) / 2 if row else 15.5
        for ex in (int(round(cx - 2.5 + look + eyes[0])), int(round(cx + 1.5 + look + eyes[0]))):
            if blink:
                put(ex, ey, EYE); put(ex + 1, ey, EYE)
            else:
                for dy in range(eye_h):
                    put(ex, ey - dy, EYE); put(ex + 1, ey - dy, EYE)
                put(ex + 1, ey, GLINT)
        # Essence core: a small glow low in the chest
        if core:
            cy = 8 + eyes[1] // 2
            ccx = int(round(cx + look * 0.5))
            col = CORE if core_bright else CORE_DIM
            put(ccx, cy, col); put(ccx - 1, cy, CORE_DIM); put(ccx, cy + 1, CORE_DIM)
    for (x, y, c) in extras:
        put(x, y, c)
    return img


def frames():
    f = {}
    # Idle: breathing (stretch/squash) and wisps swaying, 6 frames, a blink in one
    for i in range(6):
        a = i / 6 * 2 * math.pi
        f[f'idle_{i}'] = render(body_mask(stretch=1.0 + 0.03 * math.sin(a), squash=1.0 - 0.03 * math.sin(a),
                                          sway=0.6 * math.sin(a), sway2=0.5 * math.sin(a + 1.3)),
                                blink=(i == 4))
    # Run: leaning forward, feet cycling, wisps trailing back, a small bob, 6 frames
    feet = [(-3, 3), (-1, 2), (2, -1), (3, -3), (1, -1), (-2, 2)]
    for i, (fl, fr) in enumerate(feet):
        bob = 1 if i in (1, 4) else 0
        f[f'run_{i}'] = render(body_mask(lean=1.1, stretch=0.96, sway=-1.3, sway2=-1.0 + 0.3 * math.sin(i),
                                         foot_l=fl, foot_r=fr, bob=bob), look=1)
    # Jump (rising): stretched, wisps streaming down
    f['jump_0'] = render(body_mask(stretch=1.12, squash=0.85, sway=0.2, sway2=0.2, wisp_len=0.6,
                                   foot_l=-1, foot_r=1), eyes=(0, 1))
    # Fall: squashed, wisps flaring up
    f['fall_0'] = render(body_mask(stretch=0.92, squash=1.08, sway=0.9, sway2=0.9, wisp_len=1.35,
                                   foot_l=-2, foot_r=2), eyes=(0, -1), eye_h=3)
    f['fall_1'] = render(body_mask(stretch=0.92, squash=1.08, sway=-0.9, sway2=-0.6, wisp_len=1.4,
                                   foot_l=-2, foot_r=2), eyes=(0, -1), eye_h=3)
    # Wall slide: back flat against the wall (on the left), looking out at where the jump goes; wisps dragged up
    f['wall_0'] = render(body_mask(lean=0.3, stretch=1.0, sway=1.0, sway2=0.8, wisp_len=1.3,
                                   foot_l=0, foot_r=2, flat_back=True), look=1)
    # Dash: low and long, wisps streaming far back
    f['dash_0'] = render(body_mask(lean=2.4, stretch=0.8, squash=1.15, sway=-2.5, sway2=-2.0, wisp_len=1.5,
                                   foot_l=-3, foot_r=-1), look=2, eye_h=3)
    # Hurt: squashed, eyes shut, core dim
    f['hurt_0'] = render(body_mask(lean=-0.8, stretch=0.88, squash=1.12, sway=1.5, sway2=1.5),
                         blink=True, core_bright=False)

    # Attack forward: wind-up (leaning back), strike (lunging forward), follow-through
    f['attack_0'] = render(body_mask(lean=-1.2, squash=1.05, sway=1.4, sway2=1.0, foot_l=-1, foot_r=1), look=0)
    f['attack_1'] = render(body_mask(lean=2.2, stretch=0.95, sway=-2.2, sway2=-1.8, wisp_len=1.2,
                                     foot_l=-2, foot_r=3), look=2, eye_h=3)
    f['attack_2'] = render(body_mask(lean=1.2, sway=-1.2, sway2=-1.0, foot_l=-1, foot_r=2), look=1)
    # Attack up: stretching up, looking up
    f['attackup_0'] = render(body_mask(stretch=1.16, squash=0.84, sway=0.0, sway2=0.0, wisp_len=1.3,
                                       foot_l=-1, foot_r=1), eyes=(0, 2), eye_h=3)
    f['attackup_1'] = render(body_mask(stretch=1.08, squash=0.9, sway=0.5, sway2=0.3, wisp_len=1.1,
                                       foot_l=-1, foot_r=1), eyes=(0, 2), eye_h=3)
    # Attack down (in the air): curled, looking down, wisps flaring up
    f['attackdown_0'] = render(body_mask(stretch=0.88, squash=1.12, sway=1.0, sway2=1.2, wisp_len=1.5,
                                         foot_l=-1, foot_r=1), eyes=(0, -3), eye_h=3)
    f['attackdown_1'] = render(body_mask(stretch=0.9, squash=1.1, sway=-0.8, sway2=-1.0, wisp_len=1.4,
                                         foot_l=-1, foot_r=1), eyes=(0, -3), eye_h=3)

    # Heal (loop): standing still, eyes shut, the core bright, a cyan glow climbing the edge, sparks rising
    for i in range(4):
        sparks = [(9 + (i * 5 + k * 7) % 14, 6 + ((i * 4 + k * 9) % 20), GLINT if (k + i) % 2 else CORE_DIM)
                  for k in range(4)]
        f[f'heal_{i}'] = render(body_mask(stretch=1.02 + 0.02 * (i % 2), sway=0.4 * math.sin(i * 1.6),
                                          sway2=0.3 * math.sin(i * 1.6 + 1), wisp_len=1.1),
                                blink=True, glow=(CORE_DIM if i % 2 else GLINT, i), extras=sparks)

    # Absorb (loop): leaning in, eyes wide, violet motes being pulled in from the front
    VIOLET = (217, 160, 255, 255)
    VIOLET_DIM = (150, 100, 200, 255)
    for i in range(4):
        motes = []
        for k in range(5):
            d = (k * 3 + i * 2) % 9           # distance in front of the body, shrinking over the frames
            motes.append((22 + d, 9 + (k * 5) % 11, VIOLET if d < 5 else VIOLET_DIM))
        f[f'absorb_{i}'] = render(body_mask(lean=1.4, squash=1.06 + 0.02 * (i % 2), sway=-1.0, sway2=-0.8,
                                            foot_l=-2, foot_r=1), look=2, eye_h=4, extras=motes)
    return f


def slash_frames():
    """The attack slash: a crescent 48x48 (1.5 units), bulging right, centre on the hit point.
    Its outer edge and its tips sit on the edge of the hit circle (radius 0.65 units = 21 px), so what it
    touches is what gets hit. Rotated by the game for up and down attacks, flipped when facing left."""
    out = {}
    S = 48
    for i, (inner, alpha, broken) in enumerate([(13.0, 255, False), (16.0, 210, False), (19.0, 140, True)]):
        img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
        outer = 23.5
        ox, oy = 24 + 20.8 - outer, 24   # the arc's centre: its outer edge 21 px right of the frame centre
        for y in range(S):
            for x in range(S):
                dx, dy = x + 0.5 - ox, (S - 1 - y) + 0.5 - oy
                r = math.hypot(dx, dy)
                a = math.degrees(math.atan2(dy, dx))
                if abs(a) > 62 or r > outer or r < inner:
                    continue
                # Thicker in the middle of the arc, thin at the tips
                tip = 1 - abs(a) / 62
                if r < inner + (outer - inner) * (1 - tip) * 0.8:
                    continue
                if broken and (x * 7 + y * 3) % 5 < 2:
                    continue
                edge = r > outer - 1.5 or r < inner + 1.2
                c = (190, 250, 240) if edge else (255, 255, 255)
                img.putpixel((x, y), c + (alpha,))
        out[f'slash_{i}'] = img
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    f = frames()
    for name, img in f.items():
        img.save(os.path.join(OUT, f'shifter_{name}.png'))
    fx_dir = sys.argv[2] if len(sys.argv) > 2 else os.path.join(OUT, 'effects')
    os.makedirs(fx_dir, exist_ok=True)
    for name, img in slash_frames().items():
        img.save(os.path.join(fx_dir, f'{name}.png'))

    # Preview: 8x, on the game's blue, with labels left to the caller
    order = list(f.keys())
    scale, pad = 8, 8
    sheet = Image.new('RGBA', (len(order) * (W * scale + pad) + pad, H * scale + 2 * pad), (52, 74, 112, 255))
    for i, name in enumerate(order):
        big = f[name].resize((W * scale, H * scale), Image.NEAREST)
        sheet.alpha_composite(big, (pad + i * (W * scale + pad), pad))
    sheet.save(os.path.join(OUT, 'preview.png'))
    print(' '.join(order))


if __name__ == '__main__':
    main()
