"""Palette layout shared by paint.py and pack.py. Index 0 is transparent.

A static ramp is just colours. A cycling range also has a speed: the game rotates
the colours inside the range, and the pixels never change."""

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

# name: (start, colours, entries per second; 0 = static)
R = {}
def add(name, start, cols, speed=0.0):
    R[name] = (start, cols, speed)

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

def colours():
    pal = [(0, 0, 0)] * 256
    for start, cols, _ in R.values():
        pal[start:start + len(cols)] = cols
    return pal
