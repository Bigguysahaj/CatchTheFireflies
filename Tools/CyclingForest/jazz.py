"""Synthesises the jazz kit and writes the tune the JazzBand component plays
(Assets/Resources/Jazz). Time is in ticks: 3 to a beat, so swing falls on the third."""
import json, os, wave
import numpy as np
from scipy.signal import butter, sosfilt

out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Jazz"); os.makedirs(out, exist_ok=True)
SR = 44100; rng = np.random.default_rng(3)
def T(sec): return np.arange(int(SR*sec))/SR
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "band", fs=SR, output="sos"), x)
def hz(m): return 440*2**((m-69)/12)
def noise(t): return rng.standard_normal(len(t))

def cymbal(t, freqs):
    return sum(np.sign(np.sin(2*np.pi*f*t + i)) for i, f in enumerate(freqs))/len(freqs)

def kick():
    t = T(.45); f = 52 + 70*np.exp(-t*38)
    return np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t*9) + .12*band(noise(t), 800, 3000)*np.exp(-t*160)
def snare():                                            # brushes: a soft sweep and a little shell
    t = T(.32); env = np.minimum(t/.006, 1)*np.exp(-t*17)
    return band(noise(t), 1400, 7500)*env*.8 + .28*np.sin(2*np.pi*190*t)*np.exp(-t*30)
def hat():
    t = T(.12); return (band(noise(t), 6500, 15000) + band(cymbal(t, (5300, 6170, 7420, 8230)), 6000, 15000))*np.exp(-t*48)
def ride():
    t = T(1.5); m = cymbal(t, (2960, 3610, 4283, 5127, 5890, 7341))
    return (band(m, 3000, 13000)*(.75*np.exp(-t*16)+.25*np.exp(-t*2.6)) + .25*band(noise(t), 5000, 13000)*np.exp(-t*4)
            + .25*np.sin(2*np.pi*3270*t)*np.exp(-t*28))
def bass(m=40):
    t = T(1.1); f = hz(m)
    s = sum(a*np.sin(2*np.pi*f*k*t)*np.exp(-t*(2.2+k*1.5)) for k, a in ((1, 1), (2, .55), (3, .28), (4, .14), (5, .07)))
    return (s + .1*band(noise(t), 300, 1500)*np.exp(-t*70))*np.minimum(t/.004, 1)*np.clip((1.1-t)/.15, 0, 1)
def vibes(m=72):
    t = T(2.4); f = hz(m); trem = 1 - .22*(.5-.5*np.cos(2*np.pi*5.2*t))
    s = np.sin(2*np.pi*f*t)*np.exp(-t*1.9) + .32*np.sin(2*np.pi*f*4*t)*np.exp(-t*7) + .08*np.sin(2*np.pi*f*9.9*t)*np.exp(-t*24)
    return s*trem*np.minimum(t/.002, 1)*np.clip((2.4-t)/.3, 0, 1)

for name, fn, peak in (("kick", kick, .8), ("snare", snare, .95), ("hat", hat, .75), ("ride", ride, .75), ("bass", bass, .6), ("vibes", vibes, .7)):
    x = fn(); x = x/np.abs(x).max()*peak; x[-200:] *= np.linspace(1, 0, 200)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype("<i2").tobytes())

KICK, SNARE, HAT, RIDE, BASS = range(5)
#        walking bass, one per beat; the eight notes a firefly can play over the bar
BARS = [((36, 39, 43, 46), (60, 63, 67, 70, 72, 74, 75, 79)),    # Cm7
        ((45, 48, 45, 39), (60, 63, 67, 69, 72, 74, 75, 79)),    # Am7b5
        ((38, 41, 44, 42), (60, 62, 65, 68, 72, 74, 77, 80)),    # Dm7b5
        ((43, 41, 38, 37), (59, 62, 65, 68, 71, 74, 77, 80)),    # G7b9
        ((36, 43, 46, 42), (60, 63, 67, 70, 72, 74, 75, 79)),    # Cm7
        ((41, 44, 48, 40), (60, 63, 65, 68, 72, 75, 77, 80)),    # Fm7
        ((38, 41, 44, 42), (60, 62, 65, 68, 72, 74, 77, 80)),    # Dm7b5
        ((43, 47, 50, 35), (59, 62, 65, 68, 71, 74, 77, 80))]*2  # G7b9
hits = []
def hit(tick, ch, vel, midi=0): hits.append(dict(tick=int(tick), channel=ch, volume=round(float(vel), 2), midi=midi))
for b, (walk, _) in enumerate(BARS):
    o = b*12
    for beat in range(4):
        hit(o+beat*3, RIDE, (.72, .9, .72, .9)[beat]); hit(o+beat*3, BASS, .8+.1*(beat == 0), walk[beat])
        hit(o+beat*3, KICK, .5 if beat == 0 else .22)                       # feathered
        if beat % 2: hit(o+beat*3, HAT, .8); hit(o+beat*3+2, RIDE, .5); hit(o+beat*3, SNARE, .26)
    for tick in range(12):                                                  # comping
        if tick % 3 == 2 and rng.random() < .3: hit(o+tick, SNARE, rng.uniform(.25, .6))
        elif tick % 3 == 1 and rng.random() < .1: hit(o+tick, SNARE, .2)
    if rng.random() < .4: hit(o+rng.choice([5, 8, 11]), KICK, .7)
    if rng.random() < .3: hit(o+11, BASS, .4, walk[3])
    if b in (7, 15):                                                        # turnaround fill
        for i, v in enumerate((.35, .45, .6, .5, .7, .85)): hit(o+6+i, SNARE if i % 3 else KICK, v)
hits.sort(key=lambda h: h["tick"])
json.dump(dict(bpm=108, ticksPerBeat=3, length=len(BARS)*12, ticksPerBar=12, notes=[n for _, ns in BARS for n in ns], hits=hits),
          open(os.path.join(out, "tune.json"), "w"), indent=None, separators=(",", ":"))
