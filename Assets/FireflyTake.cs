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
    public bool Ready => PathSaved != null;
    public bool Loading => loading != null;
    System.Threading.Tasks.Task<byte[]> loading;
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
        if (Saving || Loading) return;
        DropPreview();
        PathSaved = null;
        hits.Clear();
        start = Time.realtimeSinceStartupAsDouble;
        Recording = true;
        Message = "";
    }

    public void Log(AudioClip clip, float pitch, float gain, float delay = 0f)
    {
        if (!Recording) return;
        if (Seconds >= Limit) return;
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
    public void PlayLatest()
    {
        if (Recording || Saving || Loading || Playing) return;
        Message = "";
        string folder = Folder;
        loading = System.Threading.Tasks.Task.Run(() =>
        {
            string latest = null;
            if (Directory.Exists(folder))
                foreach (string path in Directory.EnumerateFiles(folder, "Fireflies-*.wav"))
                    if (string.CompareOrdinal(path, latest) > 0) latest = path;
            return latest == null ? null : ReadPcm(latest);
        });
    }

    public void Replay()
    {
        if (Playing) player.Stop();
        else if (Ready && !Recording && !Saving && !Loading)
        {
            if (player.clip) { player.Play(); return; }
            string path = PathSaved;
            loading = System.Threading.Tasks.Task.Run(() => ReadPcm(path));
        }
    }

    // Copy Unity data once. The worker only sees plain samples and timing.
    sealed class Sound
    {
        public readonly float[] pcm;
        public readonly int frames, channels, rate;
        public Sound(AudioClip clip)
        {
            frames = clip.samples;
            channels = clip.channels;
            rate = clip.frequency;
            pcm = new float[frames * channels];
            if (!clip.GetData(pcm, 0)) throw new IOException("Cannot read " + clip.name);
        }
    }

    struct EventData
    {
        public Sound sound;
        public int start, end;
        public float gain, release;
        public double step;
    }

    System.Threading.Tasks.Task export;
    string pendingPath;
    public bool Saving => export != null;

    public void Save()
    {
        if (!Recording || Saving) return;
        Recording = false;
        if (hits.Count == 0) { Message = "No taps recorded"; return; }
        try
        {
            Message = "Saving WAV";
            int length = Mathf.CeilToInt(Mathf.Min(Seconds, Limit) * Rate);
            var cache = new Dictionary<AudioClip, Sound>();
            var events = new EventData[hits.Count];
            for (int i = 0; i < hits.Count; i++)
            {
                var h = hits[i];
                if (!cache.TryGetValue(h.clip, out var sound))
                    cache.Add(h.clip, sound = new Sound(h.clip));
                length = Math.Max(length, EndFrame(h));
                events[i] = new EventData
                {
                    sound = sound, start = h.frame, end = EndFrame(h),
                    gain = h.gain, release = h.release, step = (double)h.pitch * sound.rate / Rate
                };
            }
            string path = Path.Combine(Folder, "Fireflies-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".wav");
            pendingPath = path;
            export = System.Threading.Tasks.Task.Run(() => Render(events, length, path));
        }
        catch (Exception e) { Failed(e); }
    }

    static void MixBlock(EventData[] events, float[] mix, int offset, int count)
    {
        Array.Clear(mix, 0, count);
        foreach (var h in events)
        {
            var sound = h.sound;
            var pcm = sound.pcm;
            int channels = sound.channels;
            for (int i = Math.Max(offset, h.start); i < Math.Min(offset + count, h.end); i++)
            {
                double pos = (i - h.start) * h.step;
                float level = h.gain;
                if (h.release > 0)
                {
                    pos %= sound.frames;
                    level *= Handpan.Ring.Level((i - h.start) / (float)Rate, h.release);
                }
                int index = (int)pos;
                if (index >= sound.frames) break;
                float fraction = (float)(pos - index);
                for (int c = 0; c < channels; c++)
                {
                    int k = index * channels + c;
                    float a = pcm[k], b = pcm[(k + channels) % pcm.Length];
                    mix[i - offset] += (a + (b - a) * fraction) * level / channels;
                }
            }
        }
    }

    static void Render(EventData[] events, int length, string path)
    {
        // Measure the peak first so every block uses the same gain.
        var mix = new float[Rate];
        float peak = 0;
        for (int offset = 0; offset < length; offset += Rate)
        {
            int count = Math.Min(Rate, length - offset);
            MixBlock(events, mix, offset, count);
            for (int j = 0; j < count; j++) peak = Math.Max(peak, Math.Abs(mix[j]));
        }
        float scale = peak > .97f ? .97f / peak : 1f;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        // Publish only complete WAVs. Write PCM in blocks instead of a call per sample.
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using (var writer = new BinaryWriter(new FileStream(temp, FileMode.CreateNew)))
            {
                writer.Write(0x46464952); writer.Write(36 + 2 * length); writer.Write(0x45564157);
                writer.Write(0x20746D66); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(Rate); writer.Write(Rate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(0x61746164); writer.Write(2 * length);
                byte[] buffer = new byte[Rate * 2];
                for (int offset = 0; offset < length; offset += buffer.Length / 2)
                {
                    int count = Math.Min(length - offset, buffer.Length / 2);
                    MixBlock(events, mix, offset, count);
                    for (int j = 0; j < count; j++)
                    {
                        float value = mix[j] * scale;
                        short sample = (short)(value * 32767);
                        buffer[2*j] = (byte)sample;
                        buffer[2*j+1] = (byte)(sample >> 8);
                    }
                    writer.Write(buffer, 0, count * 2);
                }
            }
            File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    void Failed(Exception e)
    {
        Message = "Save failed - see log";
        Debug.LogException(e);
    }

    public void PollSave()
    {
        if (Loading && loading.IsCompleted)
        {
            try
            {
                byte[] pcm = loading.GetAwaiter().GetResult();
                if (pcm == null) { Message = "No recordings yet"; return; }
                Preview(pcm);
                player.Play();
            }
            catch (Exception e) { Debug.LogWarning(e.Message); Message = "Playback unavailable"; }
            finally { loading = null; }
        }
        if (!Saving || !export.IsCompleted) return;
        try
        {
            export.GetAwaiter().GetResult();
            PathSaved = pendingPath;
            Message = "WAV saved";
            Debug.Log("Saved " + PathSaved);
        }
        catch (Exception e) { Failed(e); }
        finally { export = null; }
    }

    // Read only our 48 kHz mono PCM format, on demand.
    static byte[] ReadPcm(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (reader.BaseStream.Length < 46 || reader.BaseStream.Length > Rate * (Limit + 10) * 2 + 44 ||
            reader.ReadInt32() != 0x46464952 || reader.ReadInt32() != reader.BaseStream.Length - 8 ||
            reader.ReadInt32() != 0x45564157 || reader.ReadInt32() != 0x20746D66 ||
            reader.ReadInt32() != 16 || reader.ReadInt16() != 1 || reader.ReadInt16() != 1 ||
            reader.ReadInt32() != Rate || reader.ReadInt32() != 2 * Rate ||
            reader.ReadInt16() != 2 || reader.ReadInt16() != 16 || reader.ReadInt32() != 0x61746164)
            throw new InvalidDataException("Unsupported recording format");
        int count = reader.ReadInt32();
        if (count != reader.BaseStream.Length - 44 || count % 2 != 0)
            throw new InvalidDataException("Incomplete recording");
        byte[] bytes = reader.ReadBytes(count);
        if (bytes.Length != count) throw new EndOfStreamException();
        return bytes;
    }

    void DropPreview()
    {
        player.Stop();
        var clip = player.clip;
        player.clip = null;
        if (clip) UnityEngine.Object.Destroy(clip);
    }

    void Preview(byte[] pcm)
    {
        DropPreview();
        int cursor = 0;
        player.clip = AudioClip.Create("Last take", pcm.Length / 2, 1, Rate, true,
            buffer =>
            {
                int count = Math.Min(buffer.Length, (pcm.Length - cursor) / 2);
                for (int i = 0; i < count; i++, cursor += 2)
                    buffer[i] = (short)(pcm[cursor] | pcm[cursor + 1] << 8) / 32768f;
                Array.Clear(buffer, count, buffer.Length - count);
            },
            position => cursor = Math.Max(0, Math.Min(position, pcm.Length / 2)) * 2);
    }

    public void Close()
    {
        if (Recording) Save();
        // Wait only during teardown, when no more frames can poll the task.
        if (Saving)
        {
            try { export.GetAwaiter().GetResult(); }
            catch (Exception e) { Failed(e); }
        }
        if (player && player.clip) UnityEngine.Object.Destroy(player.clip);
        foreach (var source in voices) if (source) UnityEngine.Object.Destroy(source);
        if (player) UnityEngine.Object.Destroy(player);
    }
}
