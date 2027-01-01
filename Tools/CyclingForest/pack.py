"""Packs layers/*.png, the palette, the cycle ranges and fog noise into one file the
game loads (Assets/Resources/CyclingForest/forest.bytes). One file of raw bytes, because
Unity's image importer would turn indexed colour into RGB and lose the indices.

Layout, little-endian: "CYC1", u16 width, height, view width, view height, noise size,
range count; per range u16 start, count and f32 speed; 768 bytes palette;
RGBA8 layers 0-3; RGBA8 layers 4-5; RGBA8 tiling noise. Image rows run bottom to top."""
import os, struct
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from palette import R, colours

here = os.path.dirname(os.path.abspath(__file__))
N, VIEW = 128, (640, 360)

def layer(i):
    im = Image.open(os.path.join(here, "layers", f"{i}.png"))
    assert im.mode == "P", f"layer {i} must be an indexed-colour PNG"
    return np.array(im)[::-1]

def tile_noise(seed, s):
    rng = np.random.default_rng(seed); out = 0
    for o in range(4):
        n = gaussian_filter(rng.standard_normal((N, N)), s/2**o, mode="wrap"); out = out + n/n.std()*.5**o
    rank = out.ravel().argsort().argsort().reshape(N, N)      # equalised: predictable coverage
    return (rank*255//(N*N-1)).astype(np.uint8)

L = [layer(i) for i in range(6)]; h, w = L[0].shape
assert all(l.shape == (h, w) for l in L), "all layers must be the same size"
zero = np.zeros_like(L[0])
cyc = [(s, len(c), v) for s, c, v in R.values() if v]
b = b"CYC1" + struct.pack("<6H", w, h, *VIEW, N, len(cyc)) + b"".join(struct.pack("<HHf", *c) for c in cyc)
b += bytes(c for rgb in colours() for c in rgb)
for chans in (L[:4], [L[4], L[5], zero, zero], [tile_noise(i, 13) for i in range(4)]):
    b += np.stack(chans, -1).astype(np.uint8).tobytes()
out = os.path.join(here, "../../Assets/Resources/CyclingForest/forest.bytes")
open(out, "wb").write(b); print(len(b), "bytes")
