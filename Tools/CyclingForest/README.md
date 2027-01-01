# Cycling scenes

Layered backgrounds animated by palette cycling (Mark Ferrari's technique): the pixels never
change, only the colours in the palette move. Fog drifts in the gaps between layers and is lit
by the moon and the fireflies. There are two levels:

- **Forest**: a moonlit stream.
- **Jazz street**: a rainy night street. The colours cycle in time with a swing band, each drum
  lights its part of the neon kit, and the power lines are a staff whose notes light up as they
  are played.

## Use it in the game

Press Esc and choose a background in the Scene row. Firefly.Menu.cs attaches
CyclingForest at runtime and restores the painting when you choose Original Forest.
Leave the saved quad unchanged. The jazz accompaniment is live only.

Fireflies are found by the object name `Glow`; if yours are named differently, fill in the
component's `fireflies` list. On the jazz street, clicking a firefly plays a note from the
current chord, low on the left and high on the right. To trigger notes from your own code, turn
off `clicksPlayNotes` and call `GetComponent<JazzBand>().PlayNote(0..7)`.

## Change the art

Needs Python with `numpy`, `pillow` and `scipy`.

1. Edit the PNGs in `layers/forest` or `layers/street` (0 is the sky, 5 the nearest) in an
   indexed-colour editor such as Aseprite. Keep the palette order: `palette.py` lists which
   entries cycle and how fast, and which light up with a sound. Index 0 is transparent.
   Running `paint.py` or `paint_street.py` overwrites these files with the generated art.
2. Run `python pack.py` to rebuild the files in `Assets/Resources/CyclingForest`.

## Change the music

`jazz.py` makes the samples and the tune (tempo, chords, bass line, drum pattern) in
`Assets/Resources/Jazz`. The samples are ordinary WAV files, so you can also swap in recorded
ones with the same names. Keep the bass at E2 and the vibes at C5, since they are re-pitched.

## Preview without Unity

Run `python preview.py` and open `preview.html`.

Sign lettering is from GNU Unifont (SIL Open Font License 1.1).
