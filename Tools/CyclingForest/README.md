# Cycling forest

A layered forest background animated by palette cycling (Mark Ferrari's technique): the
pixels never change, only the colours in the palette move. Fog drifts in the gaps between
layers and is lit by the moon and the fireflies.

## Use it in the game

Add the `CyclingForest` component to the quad that shows `Forest.png`. It replaces the
quad's texture when the game starts. Fireflies are found by the object name `Glow`; if yours
are named differently, fill in the component's `fireflies` list.

## Change the art

Needs Python with `numpy`, `pillow` and `scipy`.

1. Edit `layers/0.png` (sky) to `layers/5.png` (nearest) in an indexed-colour editor such as
   Aseprite. Keep the palette order: `palette.py` lists which entries cycle, and how fast.
   Index 0 is transparent. Running `paint.py` overwrites these files with the generated art.
2. Run `python pack.py` to rebuild `Assets/Resources/CyclingForest/forest.bytes`.
3. Optionally run `python preview.py` and open `preview.html` to see it without Unity.
