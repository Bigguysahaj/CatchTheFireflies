"""Palette layouts shared by the paint scripts and pack.py. Index 0 is transparent.

A static ramp is just colours. A cycling range also has a speed: the game rotates
the colours inside the range, and the pixels never change.
A trigger is a small group of colours that jumps to its "lit" version when a sound plays."""

def hexes(s):
    return [tuple(int(h[i:i+2], 16) for i in (0, 2, 4)) for h in s.split()]

def ramp(keys, n):
    k = hexes(keys)
    out = []
    for i in range(n):
        t = i * (len(k) - 1) / max(1, n - 1)
        a = min(int(t), len(k) - 2); f = t - a
        out.append(tuple(round(k[a][c] * (1 - f) + k[a + 1][c] * f) for c in range(3)))
    return out

def loop(keys, n):
    """Ramp that joins up with its own start, so rotating it has no seam."""
    first = keys.split()[0]
    return ramp(keys + " " + first, n + 1)[:n]

R = {}          # the scene in use. name: (start, colours, entries per second; 0 = static)
TRIGGERS = []   # (start, channel, lit colours)
MOOD = {}       # fog amount and light; the moon is in view pixels from the bottom left

def add(name, start, cols, speed=0.0):
    start = start or max([1] + [s + len(c) for s, c, _ in R.values()])
    assert start + len(cols) <= 256, name
    R[name] = (start, cols, speed)

def trigger(name, channel, off, lit):
    add(name, None, off); TRIGGERS.append((R[name][0], channel, lit))

def forest():
    MOOD.update(moon=(420, 288), fog=1.0, far=(.20, .42, .52), near=(.08, .20, .27), light=(.52, .68, .62))
    add("sky",     1, ramp("070b1f 0c1634 12264c 1b3f66 2f6680 62a0a4 b5d8c4", 28))
    add("moon",   29, ramp("b9d6c8 dcebd6 f7f8e4", 3))
    add("star",   32, loop("18305a 18305a 1c3763 2a4d7c 8fb7cc f4fbf0 8fb7cc 2a4d7c 1c3763", 16), 5)
    add("fall",   48, loop("2d5f7c 4787a0 7fb9c4 d8f2ea a5d3d6 5c9db2 37708d 77b2c0 b9e0de 4f8fa8", 16), 15)
    add("foam",   64, loop("3b7189 5f9db0 9dcdd0 e2f6ee 9dcdd0 5f9db0", 16), 9)
    add("stream", 80, loop("0e2a40 123450 184560 235f78 3a8294 235f78 184560 123450", 16), 7)
    add("glint",  96, loop("1d4a62 2d6a7c 62a5a4 d9efcf fbfae0 a9d3bf 4a8a92 23566c", 16), 8)
    add("leaf",  112, loop("14393a 14393a 173f3e 1c4c46 2c6a55 55996b 2c6a55 1c4c46", 16), 4.5)
    add("grass", 128, loop("123a34 123a34 164339 1d5340 327a4c 6fae62 327a4c 1d5340", 16), 5.5)
    add("far",   144, ramp("143149 1b3f56 265267 3a6e7c 5f979a", 8))
    add("mid",   152, ramp("0b2030 102c3c 173b49 225258 3a7670 6ea690", 10))
    add("rock",  162, ramp("0a1726 122536 1c3749 2b5061 477887 82aeb0", 10))
    add("tree",  172, ramp("06121c 0a1d27 102c33 183f40 27594e 467f63 7fb07c", 12))
    add("bark",  184, ramp("050b14 0a141f 12212c 1d3340 33535c 638a86", 10))
    add("soil",  194, ramp("061318 0a2023 0f2d2b 173e35 245441", 10))
    add("front", 204, ramp("02050b 040a13 07121c 0c1d28", 6))
    add("flower",210, loop("2a5f8a 3f86ad 86cbd6 3f86ad", 8), 3)

# Sound channels: drums and bass light the neon sign, 5-12 are the eight playable notes.
KICK, SNARE, HAT, RIDE, BASS, NOTE = range(6)

def street():
    MOOD.update(moon=(298, 268), fog=.62, far=(.13, .32, .36), near=(.05, .15, .18), light=(.40, .60, .54))
    def clear(cols, alpha): return [c + (a,) for c, a in zip(cols, alpha)]
    add("sky",   1, ramp("061a20 0a262d 103840 1b5257 3b7d79 8cc4ab", 16))
    add("moon",  None, ramp("b4e6cb d9fbe2 f0fff0", 3))
    add("star",  None, loop("14414a 1d5a60 a9dcc8 1d5a60", 8), 2)
    add("far",   None, ramp("0a2730 0e333b 154650 205d64 35797a", 8))
    add("win",   None, loop("123c45 123c45 2e6a6a e9dd98 e9dd98 cfe6b0 2e6a6a 123c45", 16), 1)
    add("wall",  None, ramp("070f13 0c1a1e 13272b 1d383b 2b4f50 467370 6fa195", 10))
    add("brick", None, ramp("080d12 101a20 1a2a31 283d45 3b5660 587c82 86aaa6", 10))
    add("wood",  None, ramp("0c0e0d 17190f 282616 433a1e 6e5a2c a78b47", 8))
    add("metal", None, ramp("060b0e 101c20 1f3237 35504f 5b7f77 94bba8", 8))
    add("pave",  None, ramp("080f14 0e1a20 16272e 20363e 2f4d55 476c70", 10))
    add("road",  None, ramp("050a0e 091216 0e1b20 15272c 20383c", 8))
    add("tree",  None, ramp("07161a 0c2428 143639 1f4c4b 326962 4f8c7a", 8))
    add("bloom", None, loop("3f6f93 6f9dc4 b9d9ee 6f9dc4", 8), 3)
    add("front", None, ramp("020507 04090c 071015 0c1a20", 6))
    add("lamp",  None, loop("d98a3a f0b458 ffe09a f7c76c e39a44 f2bc62", 8), 6)
    add("mint",  None, ramp("2c6a5c 4f9c83 86cdaa b2eecb d8ffe2", 6))
    add("warm",  None, ramp("2b2410 5b4a1e 9c8136 d8bd61 f6e7a0", 6))
    add("tube",  None, loop("e4fff4 e4fff4 e4fff4 3c6f72 e4fff4 e4fff4 24484d 9fd8cc", 16), 8)
    wet = ramp("5f9aa0 a8d6cf e6fff6", 3)
    add("rain",   None, clear(wet + [wet[2]]*13, [70, 130, 190] + [0]*13), 32)
    add("ripple", None, clear([wet[2]]*2 + [wet[1]]*2 + [wet[1]]*12, [210, 150, 90, 40] + [0]*12), 16)
    add("steam",  None, clear(ramp("7fb3ac b9dccc 7fb3ac", 12), [0, 20, 60, 90, 60, 20, 0, 20, 50, 70, 50, 10]), 6)
    add("flow",   None, loop("15333b 1f4b53 3f7d80 a5d6cb 3f7d80 1f4b53", 12), 12)
    add("bulb",   None, loop("fff0b4 c98f3c 4a3518", 6), 8)
    tube_off, wall_off = (54, 84, 84), (16, 31, 34)
    for name, ch, lit, halo in (("kick", KICK, "ff6a4d", "7a2f2a"), ("snare", SNARE, "a8ffe0", "2f7468"),
                                ("hat", HAT, "ffe27a", "75652f"), ("ride", RIDE, "ffb84a", "7d5526"), ("bass", BASS, "c79bff", "54447c")):
        trigger(name, ch, [tube_off, wall_off], hexes(lit + " " + halo))
    for i, c in enumerate("7dffd6 8ff7a8 d3f57e ffe36b ffbd5c ff9a6b ff86a0 f59bea".split()):
        trigger(f"note{i}", NOTE + i, [(62, 98, 96, 255), (0, 0, 0, 0)], [hexes(c)[0] + (255,), hexes(c)[0] + (95,)])

SCENES = {"forest": forest, "street": street}

def use(scene):
    R.clear(); TRIGGERS.clear(); MOOD.clear(); SCENES[scene]()

def rgba(c): return tuple(c) if len(c) == 4 else tuple(c) + (255,)

def colours():
    pal = [(0, 0, 0, 0)] + [(0, 0, 0, 255)] * 255
    for start, cols, _ in R.values():
        pal[start:start + len(cols)] = [rgba(c) for c in cols]
    return pal
