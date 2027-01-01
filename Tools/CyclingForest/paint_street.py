"""Paints the jazz street as six indexed-colour layers (layers/street)."""
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt
import paint
from paint import H, W, X, Y, BAYER, canopy, clump, cyc, dab, ix, new, noise, put, save
from palette import R, use
from glyphs import GLYPHS

rng = np.random.default_rng(5)
paint.rng = np.random.default_rng(8); paint.MOON = (330, 104)
MOON, CURB, ROAD = paint.MOON, 286, 308

def c(name, i): return R[name][0] + i
def box(L, x, y, w, h, v): L[max(0, int(y)):max(0, int(y+h)), max(0, int(x)):max(0, int(x+w))] = v
def frame(L, x, y, w, h, v, t=1):
    for a in ((x, y, w, t), (x, y+h-t, w, t), (x, y, t, h), (x+w-t, y, t, h)): box(L, *a, v)
def shade(L, x, y, w, h, name, level):
    m = (X >= x) & (X < x+w) & (Y >= y) & (Y < y+h); put(L, m, ix(name, level)); return m
def mask(draw):
    im = Image.new("1", (W, H)); draw(ImageDraw.Draw(im)); return np.array(im)

def text(L, s, x, y, v, scale=1, vertical=False):
    for ch in s:
        h = GLYPHS[ch]; w = len(h)//4; rows = [int(h[i*w//4:(i+1)*w//4], 16) for i in range(16)]
        for j, r in enumerate(rows):
            for i in range(w):
                if r >> (w-1-i) & 1: box(L, x+i*scale, y+j*scale, scale, scale, v)
        if vertical: y += 16*scale
        else: x += w*scale

def neon(L, name, draw, halo=8, soft=False):
    """Tube in the trigger's first colour, dithered glow in its second."""
    m = mask(draw); d = distance_transform_edt(~m); s = R[name][0]
    g = np.exp(-d/(halo*.42))*(1.0 if soft else .95)
    L[(g > BAYER*.95+.05) & (d < halo) & ~m] = s+1
    L[m] = s

def siding(L, x, y, w, h, name, base, course=7, seed=0):
    """Plank or tile wall: courses, staggered joints, moonlight from the alley."""
    row = np.floor((Y-y)/course); jx = (X + (row % 2)*11 + seed*5) % 22
    grime = noise(18, 30, 4)
    lv = base + .16*(grime-.5) + .2*np.exp(-np.abs(X-MOON[0])/90) - .1*((Y-y) % course < 1) - .07*(jx < 1) + .05*np.sin(row*12.9+np.floor((X+(row % 2)*11)/22)*7.1)
    return shade(L, x, y, w, h, name, lv)

def window(L, x, y, w, h, kind, mull=2, rows=2):
    box(L, x-2, y-2, w+4, h+4, c("metal", 1)); box(L, x-3, y+h+2, w+6, 2, c("metal", 4))
    if kind == "warm": shade(L, x, y, w, h, "warm", .5+.4*(Y-y)/h-.25*np.abs((X-x)/w-.5))
    elif kind == "tv": shade(L, x, y, w, h, "wall", .25); m = (X >= x)&(X < x+w)&(Y >= y)&(Y < y+h); put(L, m, cyc("win", np.full((H, W), rng.random())))
    else: shade(L, x, y, w, h, "wall", .12+.3*(((X-x)+(Y-y)) % 23 < 5))
    for i in range(1, mull): box(L, x+i*w//mull, y, 1, h, c("metal", 1))
    for i in range(1, rows): box(L, x, y+i*h//rows, w, 1, c("metal", 1))

def aircon(L, x, y):
    box(L, x, y, 26, 17, c("metal", 3)); frame(L, x, y, 26, 17, c("metal", 1)); box(L, x+1, y+1, 24, 1, c("metal", 5))
    m = np.hypot(X-x-10, Y-y-9); L[m < 6.5] = c("metal", 1); L[(m < 6.5) & (((X+Y) % 3) < 1)] = c("metal", 2)
    for i in range(4): box(L, x+19, y+4+i*3, 5, 1, c("metal", 1))
    box(L, x+2, y+17, 2, 4, c("metal", 2)); box(L, x+22, y+17, 2, 4, c("metal", 2))

def pipe(L, pts):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        if x0 == x1: box(L, x0, min(y0, y1), 3, abs(y1-y0)+3, c("metal", 2)); box(L, x0, min(y0, y1), 1, abs(y1-y0), c("metal", 4))
        else: box(L, min(x0, x1), y0, abs(x1-x0)+3, 3, c("metal", 2)); box(L, min(x0, x1), y0, abs(x1-x0), 1, c("metal", 4))
    for x, y in pts: box(L, x-1, y-1, 5, 5, c("metal", 3))

def awning(L, x, y, w, drop, out, a, b):
    for j in range(drop):
        e = int(out*j/drop)
        for px in range(int(x-e), int(x+w+e)):
            if 0 <= px < W:
                t = (px-(x-e))/(w+2*e); s = int(t*w/9) % 2
                L[int(y+j), px] = (a if s else b) - (1 if j > drop-4 else 0)
    for px in range(int(x-out), int(x+w+out)):
        if 0 <= px < W and (px//4) % 2: box(L, px, y+drop, 1, 2, b-1)

def lantern(L, x, y, r=7):
    box(L, x, y-r-6, 1, 6, c("metal", 1))
    m = ((X-x)/r)**2 + ((Y-y)/(r*1.25))**2 < 1
    put(L, m, cyc("lamp", np.abs(X-x)/r*.5 + rng.random())); L[m & ((Y-y) % 4 == 0)] = c("wood", 5)
    box(L, x-3, y-r*1.25-1, 7, 2, c("wood", 1)); box(L, x-3, y+r*1.25-1, 7, 2, c("wood", 1))

def lightbox(L, s, x, y, vertical=False, scale=1, bulbs=False):
    n = len(s); cw = 16*scale
    w, h = (cw+10, n*cw+10) if vertical else (sum(len(GLYPHS[k])//4 for k in s)*scale+14, cw+10)
    box(L, x-3, y-3, w+6, h+6, c("metal", 1)); shade(L, x, y, w, h, "mint", .95-.3*np.abs((X-x)/w-.5)-.3*np.abs((Y-y)/h-.5))
    frame(L, x+2, y+2, w-4, h-4, c("mint", 2)); text(L, s, x+(5 if vertical else 7), y+5, c("mint", 0), scale, vertical)
    if bulbs:                                       # marquee lights chase round the frame
        per = [(x-5+i, y-6) for i in range(0, w+10, 6)] + [(x+w+4, y-6+i) for i in range(0, h+12, 6)] \
            + [(x+w+4-i, y+h+4) for i in range(0, w+10, 6)] + [(x-6, y+h+4-i) for i in range(0, h+12, 6)]
        for i, (px, py) in enumerate(per): box(L, px, py, 2, 2, c("bulb", (i*2) % 6))

def sky():
    d = np.hypot(X-MOON[0], Y-MOON[1]); cl = noise(60, 9, 5)
    L = ix("sky", .08 + .3*(Y/250) + .5*np.exp(-d/55) + np.clip(cl-.45, 0, 1)*(.45+.9*np.exp(-d/100)))
    for _ in range(140):
        x, y = rng.integers(0, W), rng.integers(0, 150)
        if d[y, x] > 50: L[y, x] = c("star", rng.integers(0, 8))
    put(L, d < 27, ix("moon", .95-1.6*np.clip(noise(7, 7, 3)-.45, 0, 1)))
    return L

def far():
    L = new()
    for x, w, t, lv in ((-10, 90, 60, .2), (70, 80, 90, .3), (150, 60, 50, .2), (206, 46, 120, .35), (246, 34, 148, .5), (276, 26, 176, .6),
                        (352, 30, 160, .55), (376, 48, 118, .4), (420, 70, 74, .25), (484, 90, 96, .3), (570, 150, 56, .2)):
        shade(L, x, t, w, H, "far", lv + .25*np.exp(-np.hypot(X-MOON[0], Y-MOON[1])/70) - .1*((X-x) < 2) - (Y-t)*.0005)
        for yy in range(t+7, 270, 8):
            for xx in range(x+4, x+w-5, 7):
                r = rng.random()
                if r < .2: box(L, xx, yy, 3, 4, c("win", rng.integers(0, 16)))
                elif r < .75: box(L, xx, yy, 3, 4, c("far", 1))
        box(L, x+w//2, t-14, 1, 14, c("far", 2)); box(L, x+w//2-1, t-16, 2, 2, c("lamp", 0))
    return L

def back():
    L = new()
    siding(L, 196, 96, 62, 220, "brick", .3, 6); siding(L, 400, 84, 70, 230, "brick", .28, 6, 2)
    siding(L, 250, 236, 170, 70, "wall", .34, 9)
    for x, y, k in ((206, 112, "dark"), (232, 112, "tv"), (206, 152, "warm"), (232, 152, "dark"), (206, 196, "dark"), (416, 104, "tv"), (416, 148, "dark"), (416, 190, "warm")):
        window(L, x, y, 16, 22, k)
    for x in range(252, 418, 6): box(L, x, 216, 1, 20, c("metal", 2))
    box(L, 250, 215, 170, 2, c("metal", 3))
    for s in range(8): box(L, 296-s*2, 250+s*5, 66+s*4, 5, c("pave", 6-s//2)); box(L, 296-s*2, 250+s*5, 66+s*4, 1, c("pave", 8))
    canopy(L, 276, 206, 34, 24, "tree", 12, leaf=3); canopy(L, 392, 200, 28, 26, "tree", 12, leaf=3)
    for x, y in ((284, 232), (308, 238), (332, 240), (356, 238), (380, 231)): lantern(L, x, y-4, 5)
    return L

def drumkit(L, x, y):
    """Neon kit: every drum is its own palette entry, lit when that drum plays."""
    E = lambda d, cx, cy, rx, ry, w=2: d.ellipse((x+cx-rx, y+cy-ry, x+cx+rx, y+cy+ry), outline=1, width=w)
    def line(d, *p, w=2): d.line([(x+a, y+b) for a, b in p], fill=1, width=w)
    neon(L, "kick", lambda d: (E(d, 62, 58, 21, 21), E(d, 62, 58, 12, 12, 1), line(d, (45, 74), (38, 82)), line(d, (79, 74), (86, 82))))
    neon(L, "snare", lambda d: (E(d, 27, 45, 14, 4), line(d, (13, 45), (13, 55), (27, 59), (41, 55), (41, 45)), line(d, (27, 60), (27, 80)), line(d, (27, 74), (18, 82)), line(d, (27, 74), (36, 82))))
    neon(L, "hat", lambda d: (E(d, 4, 28, 13, 2), E(d, 4, 33, 13, 2), line(d, (4, 20), (4, 80)), line(d, (4, 74), (-4, 82)), line(d, (4, 74), (11, 82))))
    neon(L, "ride", lambda d: (line(d, (82, 22), (122, 10), w=3), line(d, (97, 11), (105, 9), w=3), line(d, (102, 17), (106, 80)), line(d, (106, 72), (98, 82)), line(d, (106, 72), (115, 82))))

def bass(L, x, y):
    def d(g):
        p = [(0, 12), (-5, 22), (-9, 34), (-8, 42), (-5, 48), (-8, 54), (-13, 64), (-12, 78), (-6, 86), (0, 88)]
        for s in (1, -1): g.line([(x+s*a, y+b) for a, b in p], fill=1, width=2, joint="curve")
        g.line([(x, y-14), (x, y+70)], fill=1, width=2); g.line([(x-4, y-12), (x+4, y-9)], fill=1, width=2); g.line([(x-5, y+62), (x+5, y+62)], fill=1, width=1)
    neon(L, "bass", d)

def street():
    L = new()
    # jazz bar, left
    siding(L, 0, 62, 206, 230, "wall", .3, 8); box(L, 0, 58, 210, 5, c("wall", 6)); box(L, 0, 63, 208, 2, c("wall", 1))
    drumkit(L, 52, 78)
    awning(L, 28, 182, 160, 20, 7, c("mint", 1), c("wall", 3))
    shade(L, 30, 204, 158, 82, "wood", .22+.1*(X % 6 < 1))
    shade(L, 40, 210, 64, 50, "warm", .45+.5*np.exp(-((X-72)/30)**2-((Y-228)/20)**2))   # lattice window
    for x in range(40, 105, 5): box(L, x, 210, 1, 50, c("wood", 1))
    for y in (210, 226, 243, 259): box(L, 38, y, 68, 2, c("wood", 2))
    silhouettes = mask(lambda d: (d.ellipse((58, 232, 66, 241), fill=1), d.polygon([(52, 260), (55, 243), (69, 243), (72, 260)], fill=1), d.ellipse((84, 234, 91, 242), fill=1), d.polygon([(79, 260), (82, 244), (93, 244), (96, 260)], fill=1)))
    L[silhouettes & (X % 5 != 0)] = c("wood", 1)
    box(L, 118, 208, 32, 78, c("wood", 1)); shade(L, 121, 212, 26, 34, "warm", .75-.3*(Y-212)/34); box(L, 133, 212, 2, 74, c("wood", 1)); box(L, 145, 250, 2, 8, c("warm", 4))
    for i in range(4): box(L, 120+i*7, 206, 6, 13+i % 2, c("mint", 1)); box(L, 120+i*7, 206, 1, 13, c("mint", 0))
    lantern(L, 112, 222); lantern(L, 156, 222)
    lightbox(L, "ジャズ", 212, 120, vertical=True, bulbs=True); box(L, 204, 126, 8, 3, c("metal", 3)); box(L, 204, 168, 8, 3, c("metal", 3))
    aircon(L, 10, 150); pipe(L, [(20, 171), (20, 280)]); window(L, 8, 84, 24, 34, "dark")
    box(L, 162, 250, 22, 30, c("wood", 1)); box(L, 164, 252, 18, 22, c("wall", 2)); text(L, "酒", 165, 254, c("mint", 3))
    # kissaten, right
    siding(L, 452, 44, 260, 250, "brick", .3, 9, 3); box(L, 448, 40, 264, 5, c("brick", 6)); box(L, 450, 45, 262, 2, c("brick", 1))
    lightbox(L, "喫茶蛍", 476, 132, scale=2)
    for x in (488, 528, 568): box(L, x, 121, 1, 8, c("metal", 3)); box(L, x-5, 119, 11, 3, c("tube", 0))
    awning(L, 474, 180, 122, 20, 7, c("brick", 7), c("brick", 3))
    shade(L, 476, 202, 120, 84, "wood", .2+.08*(X % 7 < 1))
    shade(L, 484, 208, 62, 54, "mint", .18+.5*np.exp(-((X-514)/26)**2-((Y-226)/22)**2))
    for i in range(3):                                       # records in the window
        m = np.hypot(X-495-i*20, Y-245); L[m < 9] = c("front", 1); L[(m < 7.5) & (m > 6)] = c("metal", 2); L[m < 3] = c(("lamp", "mint", "bloom")[i], 2)
    frame(L, 482, 206, 66, 58, c("wood", 4), 2); box(L, 514, 208, 1, 54, c("wood", 3))
    box(L, 556, 208, 32, 78, c("wood", 1)); shade(L, 560, 212, 24, 44, "warm", .6-.3*(Y-212)/44); box(L, 560, 232, 24, 2, c("wood", 1)); box(L, 581, 258, 2, 8, c("warm", 4))
    window(L, 470, 62, 30, 36, "tv"); window(L, 516, 62, 30, 36, "dark"); window(L, 562, 62, 30, 36, "warm")
    for x in range(464, 604, 5): box(L, x, 86, 1, 16, c("metal", 3))
    box(L, 462, 85, 142, 2, c("metal", 5)); box(L, 460, 102, 146, 4, c("metal", 2))
    bass(L, 634, 84); aircon(L, 604, 186); pipe(L, [(612, 207), (612, 282)]); pipe(L, [(660, 47), (660, 190), (674, 190), (674, 282)])
    window(L, 628, 206, 30, 40, "dark", 3, 3)
    # vending machine
    box(L, 410, 224, 36, 62, c("metal", 2)); frame(L, 410, 224, 36, 62, c("metal", 4)); shade(L, 413, 228, 24, 32, "mint", .9-.3*(Y-228)/32)
    for j in range(3):
        box(L, 413, 237+j*10, 24, 1, c("metal", 2))
        for i in range(5): box(L, 414+i*5, 231+j*10, 3, 6, c(("lamp", "mint", "bloom", "kick", "warm")[(i+j*2) % 5], 1))
    box(L, 439, 230, 5, 12, c("tube", 4)); box(L, 414, 268, 22, 8, c("metal", 0))
    # broken fluorescent tube in the alley
    for j in range(22): box(L, 246+j//6, 200-j, 3, 1, c("tube", 0))
    # pavement and road
    n = noise(20, 4, 4); glow = .3*np.exp(-np.abs(X-72)/50)+.3*np.exp(-np.abs(X-530)/60)+.22*np.exp(-np.abs(X-MOON[0])/50)
    tile = ((X-352)*(1+(Y-CURB)*.012)) % 24
    shade(L, 0, CURB, W, ROAD-CURB, "pave", .34+.3*(n-.5)+glow-.14*(tile < 1)-.12*((Y-CURB) % 9 < 1))
    shade(L, 0, ROAD-6, W, 1, "pave", .9+glow); shade(L, 0, ROAD-5, W, 5, "pave", .16+glow*.5)
    shade(L, 0, ROAD, W, H, "road", .3+.5*(noise(9, 2, 4)-.5)+glow*.5)
    m = (Y >= ROAD) & (Y < ROAD+3); put(L, m, cyc("flow", X/70+noise(8, 1, 2)*.8))         # gutter water
    for x, r in ((16, 15), (190, 11), (462, 10), (604, 14), (676, 16)):                         # planters
        box(L, x-r*.7, 276, r*1.4, 14, c("wood", 2)); box(L, x-r*.7, 276, r*1.4, 2, c("wood", 4)); clump(L, x, 268, r, 12, "tree", leaf=3)
    return L

def reflect(L, behind):
    """Puddles hold an upside-down copy of the picture. The copy shares the palette, so it
    animates along with the real thing for free."""
    scene = behind.copy(); scene[L > 0] = L[L > 0]; scene[L == 0] = behind[L == 0]
    n = noise(64, 7, 4); road = Y > ROAD+5
    pud = road & (n + .1*np.sin((Y-ROAD)/18) > .44)
    wob = np.round(1.6*np.sin(Y*1.1)*((Y-ROAD)/76) + (noise(6, .8, 2)-.5)*4).astype(int)
    src = np.clip(CURB - 4 - (Y-ROAD-5)*2.9, 0, H-1).astype(int); sx = np.clip(X+wob, 0, W-1).astype(int)
    L[pud] = scene[src, sx][pud]
    rim = road & ~pud & (np.roll(pud, 1, 0) | np.roll(pud, -1, 0)); L[rim] = c("road", 7)

WIRES = [(30, 16), (41, 17), (52, 18), (63, 19), (74, 20)]
def wire_y(k, x): a, sag = WIRES[k]; t = x/W; return a + sag*4*t*(1-t) - 8*t

def near():
    L = new()
    for k in range(5):                                       # five power lines make a staff
        for x in range(W): box(L, x, wire_y(k, x), 1, 1, c("metal", 3))
    for i in range(8):                                       # notes, low to high, left to right
        x = (112, 172, 232, 292, 346, 424, 486, 548)[i]; k = 4-i/2; y = (wire_y(int(k), x)+wire_y(min(4, math.ceil(k)), x))/2
        def d(g, x=x, y=y, i=i):
            g.ellipse((x-6, y-4, x+4, y+3), fill=1); up = -26 if i < 5 else -22
            g.line([(x+4, y-1), (x+4, y+up)], fill=1, width=2)
            if i % 3 == 0: g.line([(x+4, y+up), (x+11, y+up+7), (x+9, y+up+14)], fill=1, width=2)
            if i % 3 == 1: g.line([(x+4, y+up), (x+19, y+up-3)], fill=1, width=3); g.line([(x+18, y+up-3), (x+18, y-5)], fill=1, width=2); g.ellipse((x+8, y-8, x+18, y-1), fill=1)
        neon(L, f"note{i}", d, 11, True)
    # utility pole
    px = 386; lv = .25+.5*np.clip(1-np.abs(X-px-3)/7, 0, 1)**2*(X < px+7)
    shade(L, px, 0, 13, 318, "metal", .1+.35*((px+4-X) > 0)); box(L, px-26, 30, 66, 5, c("metal", 2)); box(L, px-20, 62, 54, 4, c("metal", 2))
    for dx in (-22, -8, 20, 34): box(L, px+dx, 24, 4, 7, c("metal", 6))
    box(L, px+14, 84, 20, 34, c("metal", 3)); box(L, px+14, 84, 20, 3, c("metal", 5)); box(L, px+16, 90, 3, 26, c("metal", 5))
    for y in range(150, 270, 22): box(L, px-3 if (y//22) % 2 else px+13, y, 4, 2, c("metal", 5))
    box(L, px+1, 206, 11, 26, c("mint", 1)); box(L, px+3, 210, 7, 1, c("mint", 4))
    for j in range(36):
        for i in range(13):
            if (i+j)//5 % 2: box(L, px+i, 268+j, 1, 1, c("warm", 2))
    # blossom bush round the pole
    canopy(L, px+28, 296, 42, 24, "tree", 16, leaf=3, bright=1.05)
    for _ in range(70):
        x, y = px+28+rng.normal(0, 22), 292+rng.normal(0, 11)
        if L[int(y), int(x)]: 
            v = c("bloom", rng.integers(0, 8)); box(L, x-1, y, 3, 1, v); box(L, x, y-1, 1, 3, v)
    # steam from the bar's vent and a drain
    for sx, sy, h in ((206, 300, 90), (566, 352, 80)):
        t = (sy-Y)/h; w = 5+22*np.clip(t, 0, 1); cx = sx+10*np.sin(t*5)+14*t; nn = noise(5, 7, 3)
        m = (t > 0) & (t < 1) & (np.abs(X-cx) < w) & (nn > BAYER*.5+.25+.2*t) & (L == 0); put(L, m, cyc("steam", -Y/46+nn*.9))
    # raindrops landing
    for _ in range(150):
        x, y = rng.random()*W, CURB+4+rng.random()**.8*(H-CURB-4); r = 4+7*(y-CURB)/(H-CURB); ph = rng.random()
        e = np.hypot(X-x, (Y-y)*2.6); ring = (e < r) & (L == 0); put(L, ring, cyc("ripple", e/r*.55+ph))
    return L

def front():
    L = new(); cols = R["front"][0]
    for x0, x1 in ((0, 196), (560, W)):
        for y, t in ((326, 4), (376, 3)): box(L, x0, y, x1-x0, t, cols+2)
        box(L, x0, 326, x1-x0, 1, cols+5)
        for x in range(x0+6, x1, 27): box(L, x, 326, 4, 58, cols+1); box(L, x, 328, 1, 56, cols+4)
    for cx, sg in ((0, 1), (W, -1)):
        for _ in range(900):
            u = rng.random()**1.4; dab(L, cx+sg*u*104+rng.normal(0, 5), rng.random()*64*(1-u)**.8, rng.normal(1.5, .7), 6+rng.random()*5, 1.9, cols+rng.integers(0, 5))
    solid = L > 0
    for _ in range(115):                                     # rain: still lines, moving colours
        x, ph = rng.random()*(W+80), rng.random(); k = .17
        for y in range(H):
            px = int(x-y*k)
            if 0 <= px < W and not solid[y, px]: L[y, px] = cyc("rain", np.array(y/190+ph))
    return L

if __name__ == "__main__":
    use("street")
    L = [sky(), far(), back(), street(), near(), front()]
    behind = L[0].copy()
    for l in L[1:3]: behind[l > 0] = l[l > 0]
    reflect(L[3], behind); save("street", L)
