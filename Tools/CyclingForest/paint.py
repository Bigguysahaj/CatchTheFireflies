"""Paints the forest as six indexed-colour layers (layers/forest/0.png = sky ... 5.png = nearest).
Open them in Aseprite or any indexed editor, or replace them, then run pack.py."""
import math, os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom
from palette import R, colours, use

W, H = 704, 384            # canvas; the game shows 640x360, the rest is parallax margin
rng = np.random.default_rng(11)
Y, X = np.mgrid[0:H, 0:W].astype(float)
B2 = np.array([[0, 2], [3, 1]])
def up(b): return np.block([[4*b, 4*b+2], [4*b+3, 4*b+1]])
BAYER = np.tile((up(up(B2)) + .5) / 64, (H // 8, W // 8))
MOON = (452, 84)

def noise(sx, sy, octaves=4):
    out = np.zeros((H, W)); amp = 1
    for _ in range(octaves):
        n = gaussian_filter(rng.standard_normal((H, W)), (sy, sx), mode="wrap")
        out += amp * n / n.std(); amp *= .5; sx /= 2; sy /= 2
    out -= out.min(); return out / out.max()

def ix(name, level, dither=True):
    """0..1 -> palette index in a static ramp, ordered-dithered."""
    s, c, _ = R[name]; n = len(c)
    v = np.clip(level, 0, 1) * (n - 1)
    return (s + np.clip(np.floor(v + (BAYER if dither else .5)), 0, n - 1)).astype(np.uint8)

def cyc(name, phase):
    """Phase (1 = one trip round the range) -> index. Colour travels toward higher phase."""
    s, c, _ = R[name]; n = len(c)
    return (s + np.floor(phase * n).astype(int) % n).astype(np.uint8)

def put(L, mask, idx): L[mask] = idx[mask]
def new(): return np.zeros((H, W), np.uint8)

def dab(L, x, y, a, l, w, val):
    """One leaf: a small tapered stroke."""
    dx, dy = math.cos(a), math.sin(a)
    for t in range(int(l)):
        hw = w * math.sin(math.pi * (t + .7) / (l + .4))
        for s in range(-int(hw), int(hw) + 1):
            px, py = int(x + dx*t - dy*s), int(y + dy*t + dx*s)
            if 0 <= px < W and 0 <= py < H: L[py, px] = val

def clump(L, cx, cy, rx, ry, name, leaf=3, density=1.0, bright=1.0, shimmer=.25):
    """Leaf mass lit from the moon: dark leaves first, moonlit ones on top."""
    s, c, _ = R[name]; n = len(c)
    mx, my = MOON[0]-cx, MOON[1]-cy; m = math.hypot(mx, my) + 1; mx /= m; my = my/m - .55
    N = int(rx * ry * 3.1 * density / leaf)
    r = np.sqrt(rng.random(N)); a = rng.random(N) * 6.283
    u, v = r*np.cos(a), r*np.sin(a)
    lit = np.clip(.38 + .48*(u*mx + v*my) + rng.normal(0, .13, N), 0, 1) * bright
    for i in np.argsort(lit):
        x, y, q = cx + u[i]*rx, cy + v[i]*ry, lit[i]
        if "leaf" in R and q > .55*bright and rng.random() < shimmer and name in ("tree", "mid"):
            val = int(cyc("leaf", np.array((x*.9 + y*.5)/120 + rng.normal(0, .05))))
        else: val = s + int(np.clip(q*(n-1) + rng.random()*.6, 0, n-1))
        dab(L, x, y, rng.normal(1.2, .8), leaf + rng.random()*2, leaf*.34, val)

def canopy(L, cx, cy, rx, ry, name, k, **kw):
    cs = [(rng.normal(0, .5), rng.normal(0, .48)) for _ in range(k)]
    for u, v in sorted(cs, key=lambda c: -c[1]):
        if u*u + v*v < 1.5:
            f = .28 + rng.random()*.2
            clump(L, cx+u*rx, cy+v*ry, rx*f, ry*f*.85, name, **kw)

def conifer(L, x, base, h, name, hi=1.0):
    s, c, _ = R[name]; n = len(c); w = h * .2; side = 1 if MOON[0] > x else -1
    jag = rng.random(int(h) + 2)
    for j in range(int(h)):
        t = j / h; tier = (j % max(4, h/9)) / max(4, h/9)
        hw = w * t**.85 * (.5 + .55*tier) + jag[j]*1.6
        for i in range(-int(hw), int(hw) + 1):
            px, py = int(x+i), int(base-h+j)
            if 0 <= px < W and 0 <= py < H:
                e = i*side/(hw+1)
                q = (.14 + .3*max(0, e) + .25*(1-tier)*(e > .15) + .12*rng.random()) * hi
                L[py, px] = s + int(np.clip(q*n, 0, n-1))

def trunk(L, x0, y0, x1, y1, w0, w1, name="bark", bright=1.0):
    """Tapered limb with vertical bark grain and a moonlit edge."""
    s, c, _ = R[name]; n = len(c)
    d = math.hypot(x1-x0, y1-y0); side = 1 if MOON[0] > (x0+x1)/2 else -1
    bend, ph = rng.normal(0, d*.035), rng.random()*9
    for j in range(int(d*1.5)):
        t = j/(d*1.5); cx = x0+(x1-x0)*t + bend*math.sin(t*math.pi) + math.sin(t*9+ph)*w0*.05
        cy = y0+(y1-y0)*t; hw = (w0+(w1-w0)*t**.6)/2
        for i in range(-int(hw+.5), int(hw+.5)+1):
            px, py = int(cx+i), int(cy)
            if 0 <= px < W and 0 <= py < H:
                e = i/(hw+.5)*side
                g = math.sin(i*1.25 + math.sin(py*.07+i*.3)*2 + ph) * .5 + .5
                q = (.1 + .2*g + .62*max(0, e)**3 + .12*(BAYER[py, px]-.5)) * bright
                L[py, px] = s + int(np.clip(q*n, 0, n-1))

def fern(L, x, y, size, name, k=9, bright=1.0):
    s, c, _ = R[name]; n = len(c)
    for a in np.linspace(-2.75, -.4, k) + rng.normal(0, .08, k):
        l = size*(.75+rng.random()*.4); px, py, an = x, y, a; droop = .9 if math.cos(a) > 0 else -.9
        steps = int(l)
        for j in range(steps):
            t = j/steps; px += math.cos(an); py += math.sin(an); an += droop*1.5/steps
            fl = size*.24*math.sin(math.pi*min(1, t*.9+.12))
            q = (.25+.6*t*(.5+.5*rng.random()))*bright; v = s+int(np.clip(q*n, 0, n-1))
            if j % 2 == 0:
                for sg in (-1, 1): dab(L, px, py, an+sg*1.05, fl+1, .6, v)
            elif 0 <= px < W and 0 <= py < H: L[int(py), int(px)] = v

def grassblade(L, x, y, h, lean, val):
    for j in range(int(h)):
        px, py = int(x + lean*(j/h)**2), int(y-j)
        if 0 <= px < W and 0 <= py < H: L[py, px] = val

# ---- 0 sky -----------------------------------------------------------------
def sky():
    d = np.hypot(X-MOON[0], (Y-MOON[1])*1.1)
    cl = noise(70, 12, 5)
    lv = .06 + .34*(Y/260)**1.5 + .55*np.exp(-d/62) + .16*np.exp(-d/190)
    lv += np.clip(cl-.5, 0, 1)*(.25+1.1*np.exp(-d/110))
    L = ix("sky", lv)
    for _ in range(330):
        x, y = rng.integers(0, W), int(rng.random()**1.4*210)
        if d[y, x] > 60: L[y, x] = R["star"][0] + rng.integers(0, 16)
    disc = np.hypot(X-MOON[0], Y-MOON[1]) < 21
    put(L, disc, ix("moon", .95 - .75*np.clip(noise(6, 6, 3)-.42, 0, 1)*2.2))
    return L

# ---- 1 far ridges ----------------------------------------------------------
def far():
    L = new()
    for base, amp, h, hi, seed in ((196, 26, 30, 1.25, 1), (222, 18, 44, .85, 4)):
        ridge = lambda x: base - amp*math.sin(x/97+seed) - amp*.5*math.sin(x/41+seed*2)
        put(L, Y > np.vectorize(ridge)(X[0])[None, :], ix("far", np.full((H, W), .1)))
        for x in sorted(range(-4, W+4, 5), key=lambda _: rng.random()):
            conifer(L, x+rng.normal(0, 2), ridge(x)+12, h*(.6+rng.random()*.7), "far", hi)
    return L

# ---- 2 cliff and waterfall -------------------------------------------------
FX, FTOP, FBOT = 344, 150, 252
def cliff():
    L = new(); n = noise(14, 14, 5); warp = noise(30, 22, 4)*46
    # fractured columns: slabs of warped x, each broken by ledges at its own height
    u = (X + warp)/15; slab = np.floor(u); cut = (Y + warp*.5 + np.sin(slab*12.99)*37)/31
    h = np.sin(slab*78.2 + np.floor(cut)*37.7)*.5+.5; fx, fy = u % 1, cut % 1
    top = 158 + 16*np.sin(X/60+1) - 34*np.exp(-((X-FX)/120)**2) + 14*(noise(9, 400, 3)-.5)
    body = Y > top
    face = .2 + .3*h + .34*(n-.4) + .24*fx**2 - .3*(fx < .1) + .24*np.exp(-fy*9) - .16*fy
    put(L, body, ix("rock", face + .14*np.exp(-np.abs(X-FX)/60) - (Y-top)*.0016))
    col = gaussian_filter(rng.standard_normal(W), .7); col = np.round(col/col.std()*2.4)/5
    edge = 21 + 5*np.sin(Y/17) + (Y-FTOP)*.1 + 5*(noise(40, 3, 3)-.5)
    rockisle = (np.abs(X-FX-7-3*np.sin(Y/9)) < 5*np.sin(np.clip((Y-178)/50, 0, 1)*np.pi))
    f = (np.abs(X-FX) < edge) & (Y > FTOP-7+3*np.sin(X/7)+((X-FX)/13)**2) & (Y < FBOT+12) & ~rockisle
    fall = np.clip((Y-FTOP+6)/108, 0, 2)**.8
    put(L, f, cyc("fall", fall*2.1 + col[None, :] + .1*noise(2, 9, 2) + (BAYER-.5)*.05))
    # two side trickles
    for x0, y0, w in ((301, 186, 1.6), (397, 178, 2.1)):
        xx = x0 + 2*np.sin(Y/13)
        put(L, (np.abs(X-xx) < w) & (Y > y0) & (Y < 262) & (noise(2, 7, 2) > .3), cyc("fall", fall*1.9 + col[None, :]*1.4))
    # spray, its phase rises outward from the plunge
    d = np.hypot((X-FX)/1.9, (Y-FBOT-4)*1.15); sp = noise(5, 4, 3)
    put(L, (d < 34) & (sp*1.25 > BAYER*.6 + d/46), cyc("foam", d/36 + sp*1.3))
    for x in sorted(range(-5, W+5, 9), key=lambda _: rng.random()):
        if abs(x-FX) > 40:
            tp = top[200, min(max(x, 0), W-1)]
            conifer(L, x, tp+10+rng.random()*8, 30+abs(x-FX)*.16+rng.random()*34, "mid", 1.1)
    for _ in range(50):
        x = FX + rng.choice([-1, 1])*(32+rng.random()*300); y = 180+rng.random()*60
        clump(L, x, y, 9+rng.random()*13, 6+rng.random()*7, "mid", leaf=2, bright=1.05)
    return L

# ---- 3 clearing and stream -------------------------------------------------
def stream_shape():
    t = np.clip((Y-244)/(H-244), 0, 1)
    c = FX + 44*np.sin(t*3.6)*t**.5 - 58*t**2
    w = 62 - 30*np.sin(np.clip(t*3.2, 0, 1)*np.pi/2) + 118*t**1.7
    return t, c, w

def clearing():
    L = new(); t, c, w = stream_shape(); n = noise(26, 7, 5)
    top = 250 + 9*np.sin(X/50) - 20*np.clip(np.abs(X-FX)/330, 0, 1) + 8*(n-.5)
    land = Y > top
    bank = np.abs(X-c) - w + 14*(n-.5)*(.4+t)
    light = .16 + .5*(n-.35) + .5*np.exp(-np.clip(bank, 0, 999)/24) - .18*t
    put(L, land, ix("soil", light))
    water = (bank < 0) & (Y > 244)
    wob = noise(30, 3, 4)
    persp = np.log1p(t*7)                       # ripples compress with distance
    ph = persp*3.4 - np.abs(X-c)/(w+1)*.35 + wob*2.6
    L[water] = cyc("stream", ph)[water]
    mx = MOON[0]-36-70*t; sp = np.abs(X-mx+16*np.sin(Y/4.+wob*8))
    gl = water & (sp < 9+26*t) & (noise(11, 1.1, 3) > .5-.1*(1-t))
    L[gl] = cyc("glint", ph*1.3 + wob)[gl]
    foam = (bank < 0) & (bank > -2.2-2*t) & (Y > 246) & (noise(5, 2, 2) > .42)
    L[foam] = cyc("foam", persp*3 + wob*3)[foam]
    d = np.hypot((X-FX)/3.2, (Y-252)*1.5)
    sm = water & (d < 24) & (noise(6, 2, 3) > .25+d/50); L[sm] = cyc("foam", d/24+wob*2)[sm]
    # stones with a wet rim
    for _ in range(34):
        y = 258+rng.random()**.8*118; tt = (y-244)/(H-244); yy = int(min(y, H-1))
        s = rng.choice([-1, 1]); x = c[yy, 0]+s*w[yy, 0]*(.62+rng.random()*.5)
        r = 3+12*tt*(.5+rng.random())
        e = ((X-x)/(r*1.5))**2 + ((Y-y)/r)**2 + .5*(n-.5)
        rim = (e < 1.25) & (Y > y+r*.2) & water; L[rim] = cyc("foam", persp*3+X/30)[rim]
        put(L, (e < 1) & (Y < y+r*.6), ix("rock", .3-.5*(Y-y)/r+.22*(X-x)/r*np.sign(MOON[0]-x)+.5*(n-.5)))
    # tree groups standing at the edge of the clearing
    for x, y, h in ((92, 262, 190), (172, 256, 150), (226, 254, 118), (478, 256, 122), (545, 258, 158), (628, 264, 200)):
        for dx in (-.16, .2): trunk(L, x, y-h*.45, x+dx*h, y-h*.85, h*.045, 1.5, bright=.95)
        trunk(L, x-2, y+4, x+rng.normal(0, 5), y-h*.8, h*.085, h*.03, bright=1.05)
        canopy(L, x, y-h*.86, h*.38, h*.3, "tree", 15, leaf=3, bright=.92)
        clump(L, x-7, y+3, h*.13, 6, "tree", leaf=3); clump(L, x+10, y+4, h*.11, 5, "tree", leaf=3)
    # grass, back to front; its phase runs along the wind
    for y in np.sort(252+rng.random(3600)**.85*132):
        x = rng.random()*W; yy, xx = int(min(y, H-1)), int(x); tt = (y-250)/134
        if not land[yy, xx] or bank[yy, xx] < 1: continue
        near = math.exp(-bank[yy, xx]/70)
        if rng.random() < .16+.36*near:
            v = int(cyc("grass", np.array((x+y*.7)/170 + n[yy, xx]*.9 + rng.normal(0, .04))))
        else: v = R["soil"][0] + int(rng.integers(1, 6)+4*near)
        grassblade(L, x, y, 3+10*tt*(.6+rng.random()*.7), rng.normal(1, 2.5), v)
    for _ in range(90):
        x, y = rng.random()*W, 268+rng.random()*104; yy, xx = int(y), int(x)
        if bank[yy, xx] > 4 and n[yy, xx] > .5:
            v = R["flower"][0]+rng.integers(0, 8); dab(L, x, y, 0, 2, .5, v); dab(L, x, y-1, 0, 2, .5, v)
    return L

# ---- 4 near trees ----------------------------------------------------------
def near():
    L = new()
    for x, w, lean in ((38, 50, 10), (668, 58, -14)):
        for s in (-1, 1):
            trunk(L, x+s*w*.95, H+4, x+s*w*.18, 300, w*.34, w*.3, bright=.72)
        sg = 1 if x < W/2 else -1
        trunk(L, x, H+6, x+lean, -12, w, w*.66, bright=.85)
        trunk(L, x+lean*.5, 132, x+sg*112, 34, 17, 5, bright=.8)
        trunk(L, x+lean*.5, 92, x+sg*74, -10, 13, 5, bright=.8)
        for _ in range(20):                       # moss and ivy up the moonlit side
            y = 130+rng.random()*240; clump(L, x+sg*w*.3+rng.normal(0, 5), y, 6+rng.random()*6, 5, "tree", leaf=3, bright=.75)
        canopy(L, x+sg*62, 18, 112, 42, "tree", 24, leaf=4, bright=.72)
    for x in range(-10, W+20, 17):
        e = abs(x-W/2)/(W/2)
        if e > .5: fern(L, x+rng.normal(0, 6), H-6+rng.random()*16, 30+44*(e-.35), "tree", k=7, bright=.85)
    return L

# ---- 5 foreground silhouettes ----------------------------------------------
def front():
    L = new()
    for x in (-6, 42, 96, 606, 660, 712):
        fern(L, x, H+8, 62+rng.random()*22, "front", k=10)
    for cx, sg in ((0, 1), (W, -1)):
        trunk(L, cx-sg*8, 62, cx+sg*150, 10, 9, 2, "front", bright=.7)
        for i in range(26):
            u = rng.random(); x = cx+sg*u*176; y = (4+rng.random()*26)*(1-.6*u) + 26*(1-u)
            for _ in range(7): dab(L, x+rng.normal(0, 7), y+rng.normal(0, 5), rng.normal(1.5, .6), 9+rng.random()*6, 2.6, R["front"][0]+rng.integers(0, 5))
    return L

def save(scene, layers):
    here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "layers", scene); os.makedirs(here, exist_ok=True)
    for i, L in enumerate(layers):
        im = Image.fromarray(L, "P"); im.putpalette([v for c in colours() for v in c[:3]])
        im.save(os.path.join(here, f"{i}.png"), transparency=bytes(c[3] for c in colours()))

if __name__ == "__main__":
    use("forest"); save("forest", [fn() for fn in (sky, far, cliff, clearing, near, front)])
