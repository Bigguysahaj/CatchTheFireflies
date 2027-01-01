"""Packs each scene in layers/ into one file the game loads
(Assets/Resources/CyclingForest/<scene>.bytes). Raw bytes, because Unity's image importer
would turn indexed colour into RGB and lose the indices.

Layout, little-endian: "CYC2", u16 width, height, view width, view height, noise size,
range count, trigger count; 12 f32: moon x y, fog amount, far fog rgb, near fog rgb,
moonlight rgb. Per range: u16 start, count, f32 entries per second. Per trigger:
u16 start, count, channel, then its lit colours as RGBA8. Then the 1024-byte palette;
RGBA8 layers 0-3; RGBA8 layers 4-5; RGBA8 tiling noise. Image rows run bottom to top."""
import os, struct
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from palette import MOOD, R, SCENES, TRIGGERS, colours, rgba, use

here = os.path.dirname(os.path.abspath(__file__))
N, VIEW = 128, (640, 360)

def layer(scene, i):
    im = Image.open(os.path.join(here, "layers", scene, f"{i}.png"))
    assert im.mode == "P", f"{scene} layer {i} must be an indexed-colour PNG"
    return np.array(im)[::-1]

def tile_noise(seed, s):
    rng = np.random.default_rng(seed); out = 0
    for o in range(4):
        n = gaussian_filter(rng.standard_normal((N, N)), s/2**o, mode="wrap"); out = out + n/n.std()*.5**o
    rank = out.ravel().argsort().argsort().reshape(N, N)      # equalised: predictable coverage
    return (rank*255//(N*N-1)).astype(np.uint8)

for scene in SCENES:
    use(scene)
    L = [layer(scene, i) for i in range(6)]; h, w = L[0].shape
    assert all(l.shape == (h, w) for l in L), "all layers must be the same size"
    zero = np.zeros_like(L[0])
    cyc = [(s, len(c), v) for s, c, v in R.values() if v]
    b = b"CYC2" + struct.pack("<7H", w, h, *VIEW, N, len(cyc), len(TRIGGERS))
    b += struct.pack("<12f", *MOOD["moon"], MOOD["fog"], *MOOD["far"], *MOOD["near"], *MOOD["light"])
    b += b"".join(struct.pack("<HHf", *c) for c in cyc)
    for start, channel, lit in TRIGGERS:
        b += struct.pack("<3H", start, len(lit), channel) + bytes(v for c in lit for v in rgba(c))
    b += bytes(v for c in colours() for v in c)
    for chans in (L[:4], [L[4], L[5], zero, zero], [tile_noise(i, 13) for i in range(4)]):
        b += np.stack(chans, -1).astype(np.uint8).tobytes()
    open(os.path.join(here, f"../../Assets/Resources/CyclingForest/{scene}.bytes"), "wb").write(b)
    print(scene, len(b), "bytes")
