using UnityEngine;

public partial class Firefly
{
    enum Pin { Off, Hold, Beat }
    Pin pin;
    Handpan.Ring pinnedRing;
    [SerializeField, Range(40, 180)] int bpm = 90;
    double nextBeat = -1;
    double beatFlash = -1;

    // The audio clock keeps all repeating fireflies on one beat grid.
    static double Clock => Application.isBatchMode ? Time.realtimeSinceStartupAsDouble : AudioSettings.dspTime;
    double BeatLength => 60.0 / bpm;

    static Pin Modifier()
    {
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return Pin.Hold;
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) return Pin.Beat;
        return Pin.Off;
    }

    void TogglePin(Pin requested)
    {
        bool switchingOff = pin == requested;
        ClearPin();
        if (switchingOff) return;

        if (!leader.take.Recording) leader.take.Begin();
        pin = requested;
        leader.ShowPitch(semitones);
        sparks.Play();
        if (pin == Pin.Hold)
        {
            pinnedRing = leader.pan.Strike(50 + semitones, leader.volume, true);
        }
        else if (leader.nextBeat < 0)
        {
            // The first click sets the downbeat. Later pins join the next beat.
            leader.nextBeat = Clock;
            leader.TickBeats();
        }
    }

    void TickBeats()
    {
        if (nextBeat < 0 || finished) return;
        double now = Clock;
        if (nextBeat > now + .06) return;
        // Skip missed beats after an editor pause instead of firing a burst.
        if (now - nextBeat >= BeatLength)
            nextBeat += System.Math.Ceiling((now - nextBeat) / BeatLength) * BeatLength;
        if (nextBeat > now + .06) return;
        foreach (Firefly fly in flies)
        {
            if (fly.pin != Pin.Beat) continue;
            float delay = Mathf.Max(0f, (float)(nextBeat - Clock));
            pan.Strike(50 + fly.semitones, volume * .82f, false, delay);
            fly.beatFlash = nextBeat;
        }
        nextBeat += BeatLength;
    }

    void ClearPin()
    {
        if (pin == Pin.Off) return;
        pin = Pin.Off;
        pinnedRing?.Release();
        pinnedRing = null;
        beatFlash = -1;
        if (leader && !leader.flies.Exists(f => f && f.pin == Pin.Beat))
            leader.nextBeat = -1;
    }

    void StopPins()
    {
        foreach (Firefly fly in flies) fly.ClearPin();
        nextBeat = -1;
    }

    void SetTempo(int value)
    {
        value = Mathf.Clamp(value, 40, 180);
        if (value == bpm) return;
        double now = Clock;
        double remaining = (nextBeat - now) / BeatLength;
        bpm = value;
        if (nextBeat >= 0) nextBeat = now + System.Math.Max(0, remaining) * BeatLength;
    }

    void DrawPins()
    {
        if (Event.current.type != EventType.Repaint) return;
        foreach (Firefly fly in flies)
        {
            if (fly.pin == Pin.Off) continue;
            Vector3 point = Camera.main.WorldToScreenPoint(fly.transform.position);
            float y = Screen.height - point.y + Screen.height * .061f * fly.transform.localScale.x;
            Rect tag = new Rect(Mathf.Clamp(point.x - 48, 2, Screen.width - 98), Mathf.Min(y, Screen.height - 27), 96, 24);
            double age = Clock - fly.beatFlash;
            bool pulse = fly.pin == Pin.Beat && age >= 0 && age < .13;
            Color accent = fly.pin == Pin.Hold ? gold : new Color(.55f, 1f, .90f);
            Fill(tag, pulse ? accent : ink);
            string mode = fly.pin == Pin.Hold ? "HOLD" : "BEAT";
            TextAt(tag, mode + "  " + NoteName(fly.semitones), 14, pulse ? ink : accent);
        }
    }
}
