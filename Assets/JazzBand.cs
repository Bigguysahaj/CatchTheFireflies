using System;
using System.Collections.Generic;
using UnityEngine;

// Plays the swing loop in Resources/Jazz and answers fireflies with notes that fit the
// current chord. CyclingForest adds this by itself for the jazz street level.
public class JazzBand : MonoBehaviour
{
    public const int Bass = 4, FirstNote = 5, Notes = 8, Channels = FirstNote + Notes;

    [Range(0, 1)] public float bandVolume = 0.45f;
    [Range(0, 1)] public float noteVolume = 0.8f;

    [Serializable] class Hit { public int tick = 0, channel = 0, midi = 0; public float volume = 0; }
    [Serializable] class Tune
    {
        public float bpm = 0;
        public int ticksPerBeat = 0, ticksPerBar = 0, length = 0;
        public int[] notes = null;
        public Hit[] hits = null;
    }
    struct Flash { public double time; public int channel; }

    const double LookAhead = 0.2;
    static readonly string[] ClipNames = { "kick", "snare", "hat", "ride", "bass", "vibes" };
    static readonly int[] ClipMidi = { 0, 0, 0, 0, 40, 72 };   // pitch the last two were recorded at

    Tune tune;
    readonly AudioClip[] clips = new AudioClip[6];
    readonly AudioSource[] voices = new AudioSource[32];
    readonly double[] lastHit = new double[Channels];
    readonly List<Flash> coming = new List<Flash>();
    GameObject speakers;
    double start, tickLength;
    int nextHit, nextVoice, loops;

    // Beats since the band came in; the street's colours cycle on this clock.
    public float Beat
    {
        get { return tune == null ? 0f : (float)(Math.Max(0, AudioSettings.dspTime - start) / (tickLength * tune.ticksPerBeat)); }
    }

    void Awake()
    {
        var text = Resources.Load<TextAsset>("Jazz/tune");
        if (text == null)
        {
            Debug.LogError("JazzBand: Resources/Jazz/tune.json is missing.", this);
            enabled = false;
            return;
        }
        tune = JsonUtility.FromJson<Tune>(text.text);
        for (int i = 0; i < clips.Length; i++) clips[i] = Resources.Load<AudioClip>("Jazz/" + ClipNames[i]);

        speakers = new GameObject("Jazz band");
        speakers.transform.SetParent(transform, false);
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = speakers.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            voices[i].spatialBlend = 0f;
        }
        for (int i = 0; i < Channels; i++) lastHit[i] = -10;
        tickLength = 60.0 / tune.bpm / tune.ticksPerBeat;
        start = AudioSettings.dspTime + 0.4;
    }

    float master = 1f;
    readonly float[] levels = new float[32];

    // Also mute scheduled notes when listening to a saved handpan take.
    public void SetVolume(float value)
    {
        if (master == value) return;
        master = value;
        for (int i = 0; i < voices.Length; i++)
            if (voices[i]) voices[i].volume = levels[i] * master;
    }

    void Update()
    {
        double now = AudioSettings.dspTime;
        while (true)
        {
            Hit h = tune.hits[nextHit];
            double at = start + (loops * (double)tune.length + h.tick) * tickLength;
            if (at > now + LookAhead) break;
            // After a stall, skip what was missed instead of playing it all at once.
            if (at > now - 0.03) Play(h.channel, h.midi, h.volume * bandVolume, at, h.channel);
            if (++nextHit == tune.hits.Length) { nextHit = 0; loops++; }
        }
        for (int i = coming.Count - 1; i >= 0; i--)
            if (coming[i].time <= now) { lastHit[coming[i].channel] = coming[i].time; coming.RemoveAt(i); }
    }

    // Plays one of eight rising notes (0-7) from the chord of the moment, on the next swung tick.
    public void PlayNote(int note)
    {
        if (tune == null) return;
        note = Mathf.Clamp(note, 0, Notes - 1);
        long tick = Math.Max(0, (long)Math.Ceiling((AudioSettings.dspTime + 0.02 - start) / tickLength));
        int bar = (int)(tick % tune.length) / tune.ticksPerBar;
        Play(5, tune.notes[bar * Notes + note], noteVolume, start + tick * tickLength, FirstNote + note);
    }

    void Play(int clip, int midi, float volume, double at, int channel)
    {
        levels[nextVoice] = volume;
        var v = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        v.Stop();
        v.clip = clips[clip];
        v.volume = volume * master;
        v.pitch = midi == 0 ? 1f : Mathf.Pow(2f, (midi - ClipMidi[clip]) / 12f);
        v.PlayScheduled(at);
        coming.Add(new Flash { time = at, channel = channel });
    }

    // How lit a channel's neon is: full on the hit, then down in hard steps.
    public float Glow(int channel)
    {
        double hold = channel >= FirstNote ? 0.16 : 0.07;
        double age = (AudioSettings.dspTime - lastHit[channel]) / hold;
        return age < 1 ? 1f : age < 2 ? 0.6f : age < 3 ? 0.3f : 0f;
    }

    void OnDestroy() { Destroy(speakers); }
}
