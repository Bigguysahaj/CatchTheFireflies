using UnityEngine;
using System;
using System.IO;
using System.Collections.Generic;

// Record taps, not the microphone. Each tap remembers its sample, time, pitch and gain.
public class FireflyTake
{
    struct Hit { public AudioClip clip; public int frame; public float pitch, gain, release; }
    readonly List<Hit> hits = new List<Hit>();
    readonly AudioSource[] voices = new AudioSource[24];
    readonly AudioSource player;
    const int Rate = 48000;
    const int Limit = 300;
    double start;
    public bool Recording { get; private set; }
    public bool Playing => player.isPlaying;
    public bool Ready => player.clip != null;
    public string Message { get; private set; } = "";
    public string Folder { get; private set; }
    public string PathSaved { get; private set; }
    public float Seconds => (float)(Time.realtimeSinceStartupAsDouble - start);

    public FireflyTake(GameObject camera)
    {
        player = camera.AddComponent<AudioSource>();
        player.playOnAwake = false;
        Folder = Path.Combine(Application.isEditor ?
            Directory.GetParent(Application.dataPath).FullName : Application.persistentDataPath, "Recordings");
        // Reload the most recent take after leaving and re-entering Play mode.
        try
        {
            if (!Directory.Exists(Folder)) return;
            var files = Directory.GetFiles(Folder, "Fireflies-*.wav");
            if (files.Length == 0) return;
            Array.Sort(files, StringComparer.Ordinal);
            PathSaved = files[files.Length - 1];
            using var reader = new BinaryReader(File.OpenRead(PathSaved));
            if (reader.BaseStream.Length < 44 || reader.BaseStream.Length > Rate * (Limit + 7) * 2) return;
            reader.BaseStream.Position = 40;
            int bytes = reader.ReadInt32();
            if (bytes != reader.BaseStream.Length - 44 || bytes <= 0) return;
            float[] samples = new float[bytes / 2];
            for (int i = 0; i < samples.Length; i++) samples[i] = reader.ReadInt16() / 32768f;
            Preview(samples);
        }
        catch (Exception e) { Debug.LogWarning(e.Message); }
    }

    // Reuse idle sources so overlapping notes can ring at different pitches.
    public AudioSource GetVoice()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i]) voices[i] = player.gameObject.AddComponent<AudioSource>();
            if (!voices[i].isPlaying) return voices[i];
        }
        // At high tempos recycle the longest-playing tail, never the same new hit.
        AudioSource oldest = voices[0];
        foreach (AudioSource voice in voices)
            if (voice.time > oldest.time) oldest = voice;
        oldest.Stop();
        return oldest;
    }

    public void Begin()
    {
        player.Stop();
        hits.Clear();
        start = Time.realtimeSinceStartupAsDouble;
        Recording = true;
        Message = "";
    }

    public void Log(AudioClip clip, float pitch, float gain, float delay = 0f)
    {
        if (!Recording) return;
        if (Seconds >= Limit) { Save(); return; }
        hits.Add(new Hit { clip = clip, frame = Mathf.RoundToInt((Seconds + delay) * Rate), pitch = pitch, gain = gain });
    }

    public void LogRing(AudioClip clip, float pitch, float gain, float onset, float duration)
    {
        if (!Recording) return;
        hits.Add(new Hit { clip = clip, pitch = pitch, gain = gain, frame = Mathf.RoundToInt(onset * Rate), release = duration });
    }

    static int EndFrame(Hit hit)
    {
        float duration = hit.release > 0 ? hit.release + Handpan.Ring.Tail : hit.clip.length / hit.pitch;
        return hit.frame + Mathf.CeilToInt(duration * Rate);
    }
    public void Replay()
    {
        if (Playing) player.Stop();
        else if (Ready && !Recording) player.Play();
    }

    public void Save()
    {
        if (!Recording) return;
        Recording = false;
        if (hits.Count == 0) { Message = "No taps recorded"; return; }
        try
        {
            // Keep the last note's tail even if Stop was pressed immediately.
            int length = Mathf.CeilToInt(Mathf.Min(Seconds, Limit) * Rate);
            foreach (var hit in hits)
                length = Math.Max(length, EndFrame(hit));
            float[] mix = new float[length];
            var cache = new Dictionary<AudioClip, float[]>();
            foreach (var hit in hits)
            {
                var clip = hit.clip;
                if (!cache.TryGetValue(clip, out var data))
                {
                    data = new float[clip.samples * clip.channels];
                    if (!clip.GetData(data, 0)) throw new IOException("Cannot read " + clip.name);
                    cache.Add(clip, data);
                }
                // A higher pitch reads the same recording faster.
                double step = hit.pitch * clip.frequency / Rate;
                int channels = clip.channels;
                int end = EndFrame(hit);
                int frames = clip.samples;
                for (int i = hit.frame; i < end; i++)
                {
                    double pos = (i - hit.frame) * step;
                    float level = hit.gain;
                    if (hit.release > 0)
                    {
                        pos %= frames;
                        level *= Handpan.Ring.Level((i - hit.frame) / (float)Rate, hit.release);
                    }
                    int index = (int)pos;
                    if (index >= frames) break;
                    for (int c = 0; c < channels; c++)
                    {
                        int k = index * channels + c;
                        mix[i] += Mathf.Lerp(data[k], data[(k + channels) % data.Length], (float)(pos - index)) * level / channels;
                    }
                }
            }
            float peak = 0;
            foreach (float value in mix) peak = Mathf.Max(peak, Mathf.Abs(value));
            if (peak > 0.97f) for (int i = 0; i < length; i++) mix[i] *= 0.97f / peak;

            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, "Fireflies-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".wav");
            // Standard 16-bit mono PCM WAV, playable without Unity.
            using (var writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew)))
            {
                writer.Write(0x46464952); writer.Write(36 + 2 * length); writer.Write(0x45564157);
                writer.Write(0x20746D66); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(Rate); writer.Write(Rate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(0x61746164); writer.Write(2 * length);
                foreach (float sample in mix) writer.Write((short)(sample * 32767));
            }
            PathSaved = path;
            Message = "WAV saved";
            Preview(mix);
            Debug.Log("Saved " + path);
        }
        catch (Exception e) { Message = "Save failed - see Console"; Debug.LogException(e); }
    }

    void Preview(float[] samples)
    {
        if (player.clip) UnityEngine.Object.Destroy(player.clip);
        player.clip = AudioClip.Create("Last take", samples.Length, 1, Rate, false);
        player.clip.SetData(samples, 0);
    }

    public void Close()
    {
        if (Recording) Save();
        if (player && player.clip) UnityEngine.Object.Destroy(player.clip);
        foreach (var source in voices) if (source) UnityEngine.Object.Destroy(source);
        if (player) UnityEngine.Object.Destroy(player);
    }
}
