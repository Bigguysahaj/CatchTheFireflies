using System.Collections.Generic;
using UnityEngine;

// A strike and its ringing layer have separate lifetimes.
public sealed class Handpan
{
    sealed class Register
    {
        public readonly int root;
        public readonly AudioClip bright, soft, ring;
        public bool alternate;

        public Register(string name, int midi)
        {
            root = midi;
            bright = Load(name + "0");
            soft = Load(name + "1");
            ring = Load(name + "Ring");
        }

        static AudioClip Load(string name)
        {
            var clip = Resources.Load<AudioClip>("Pan/" + name);
            clip.LoadAudioData();
            return clip;
        }
    }

    readonly Register bass = new Register("Ding", 50);
    readonly Register body = new Register("Body", 62);
    readonly Register rim = new Register("Rim", 69);
    readonly FireflyTake take;
    readonly GameObject host;
    readonly List<Ring> rings = new List<Ring>();

    // Keep sustained notes separate from the short strike voices.
    readonly Stack<AudioSource> idle = new Stack<AudioSource>();

    AudioSource Rent()
    {
        if (idle.Count > 0) return idle.Pop();
        var voice = host.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.loop = true;
        return voice;
    }

    public Handpan(GameObject camera, FireflyTake recorder)
    {
        host = camera;
        take = recorder;
    }

    public Ring Strike(int midi, float volume, bool held, float delay = 0f)
    {
        Register sound = midi < 56 ? bass : midi < 66 ? body : rim;
        sound.alternate = !sound.alternate;
        AudioClip clip = sound.alternate ? sound.bright : sound.soft;
        float pitch = Mathf.Pow(2f, (midi - sound.root) / 12f);
        float gain = volume * (sound.alternate ? .92f : .83f);

        var voice = take.GetVoice();
        voice.clip = clip;
        voice.pitch = pitch;
        voice.volume = gain;
        if (delay > 0f) voice.PlayScheduled(AudioSettings.dspTime + delay);
        else voice.Play();
        take.Log(clip, pitch, gain, delay);
        if (!held) return null;

        var ring = new Ring(this, sound.ring, pitch, gain, take);
        rings.Add(ring);
        return ring;
    }

    public void Tick()
    {
        for (int i = rings.Count - 1; i >= 0; i--)
            if (rings[i].Tick()) rings.RemoveAt(i);
    }

    public sealed class Ring
    {
        const float Delay = .16f;
        public const float Tail = .85f;
        readonly FireflyTake take;
        readonly AudioClip clip;
        readonly float pitch, gain, start;
        readonly Handpan owner;
        AudioSource source;
        float released = -1f;

        public Ring(Handpan owner, AudioClip clip, float pitch, float gain, FireflyTake take)
        {
            this.owner = owner;
            this.clip = clip;
            this.pitch = pitch;
            this.gain = gain;
            this.take = take;
            start = take.Seconds;
        }

        // Share the envelope with WAV export so long presses are audible in replay.
        public static float Level(float age, float release)
        {
            float t = System.Math.Clamp((System.Math.Min(age, release) - Delay) / .37f, 0f, 1f);
            float rise = t * t * (3f - 2f * t);
            float fade = 1f - System.Math.Clamp((age - release) / Tail, 0f, 1f);
            return rise * fade * fade;
        }

        public void Release()
        {
            if (released >= 0f) return;
            released = Mathf.Max(0, take.Seconds - start);
            if (released > Delay) take.LogRing(clip, pitch, gain, start, released);
        }

        public bool Tick()
        {
            float age = take.Seconds - start;
            if (released >= 0 && (released <= Delay || age >= released + Tail))
            {
                Dispose();
                return true;
            }
            if (age < Delay) return false;
            if (!source)
            {
                source = owner.Rent();
                source.clip = clip;
                source.timeSamples = (int)(age * pitch * clip.frequency) % clip.samples;
                source.pitch = pitch;
                source.volume = 0f;
                source.Play();
            }
            source.volume = gain * Level(age, released < 0 ? age : released);
            return false;
        }

        public void Dispose()
        {
            if (!source) return;
            source.Stop();
            source.clip = null;
            owner.idle.Push(source);
            source = null;
        }
    }

    public void Clear()
    {
        foreach (var ring in rings) ring.Dispose();
        rings.Clear();
        while (idle.Count > 0) Object.Destroy(idle.Pop());
    }
}
