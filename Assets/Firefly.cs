using UnityEngine;
using System.Collections.Generic;

public partial class Firefly : MonoBehaviour
{
    [SerializeField] AnimationCurve horizontal, vertical;
    [SerializeField] float speed = 1f;
    [SerializeField] GameObject glow;
    [SerializeField] ParticleSystem sparks;
    [SerializeField] int score = 0;
    [SerializeField, Range(1, 7)] int startingCount = 3;

    [SerializeField] bool major;

    // Each insect has its own tap counter, flight clock and musical interval.
    int fireflyClick, semitones, slot;
    float flightTime;
    bool isHeld = false;
    bool safePress;
    Handpan.Ring ring;
    int lastSplitFrame = -1;
    Firefly leader;

    // The original owns the group. Only it draws the menu and keeps score.
    readonly List<Firefly> flies = new List<Firefly>();
    Handpan pan;
    Font scoreFont;
    FireflyTake take;
    bool shuffle, showNotes = true;
    float volume = 0.65f;

    [SerializeField, Min(1)] int targetScore = 20;
    bool finished;
    bool timeLimit;

    void FinishRound(bool timedOut = false)
    {
        if (finished) return;
        StopPins();
        finished = true;
        timeLimit = timedOut;
        menuOpen = false;
        foreach (Firefly fly in flies)
        {
            fly.CancelInvoke();
            fly.ReleaseNote();
            fly.sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        take.Save();
    }

    void NewRound()
    {
        if (take.Playing) take.Replay();
        score = 0;
        finished = false;
        lastPitch = lastInstrument = null;
        playedAt = -10f;
        foreach (Firefly fly in flies)
        {
            fly.fireflyClick = 0;
            fly.transform.localScale = Vector3.one;
            fly.glow.SetActive(true);
        }
    }

    void Start()
    {
        // Copies already have a leader, so they never clone themselves.
        if (leader != null) return;

        SetFramePacing(Screen.currentResolution.refreshRateRatio.value);
        
        leader = this;
        flies.Add(this);

        scoreFont = Font.CreateDynamicFontFromOSFont("Palatino Linotype", 36);
        if (!Camera.main.GetComponent<AudioListener>())
            Camera.main.gameObject.AddComponent<AudioListener>();

        take = new FireflyTake(Camera.main.gameObject);
        pan = new Handpan(Camera.main.gameObject, take);
        SetCount(startingCount);
    }

    Firefly AddFly()
    {
        Firefly copy = Instantiate(this);
        copy.leader = this;
        copy.isHeld = false;
        copy.pin = Pin.Off;
        copy.pinnedRing = null;
        copy.ring = null;
        float angle = flies.Count * 2.4f;
        copy.transform.position = new Vector3(Mathf.Cos(angle) * 2.3f, Mathf.Sin(angle) * 1.4f, 0);
        copy.name = "Firefly " + (flies.Count + 1);
        copy.flightTime = flies.Count * 1.7f;
        copy.fireflyClick = 0;
        copy.transform.localScale = Vector3.one;
        copy.glow.SetActive(true);
        flies.Add(copy);
        return copy;
    }

    void SetCount(int count)
    {
        count = Mathf.Clamp(count, 1, 7);
        // Starting with one, the loop makes two copies to reach three.
        while (flies.Count < count) AddFly();
        while (flies.Count > count)
        {
            int last = flies.Count - 1;
            flies[last].ClearPin();
            Destroy(flies[last].gameObject);
            flies.RemoveAt(last);
        }

        // Keep the original in the middle, with copies on either side.
        int next = 0;
        foreach (Firefly fly in flies)
        {
            if (next == count / 2) next++;
            fly.slot = fly == this ? count / 2 : next++;
        }
        AssignNotes();
    }

    // Start with a D chord and expand into the surrounding pentatonic scale.
    static readonly int[] minorNotes = { 0, 15, 19, 7, 12, 17, 22 };
    static readonly int[] majorNotes = { 0, 16, 19, 7, 12, 14, 21 };
    int[] intervals => major ? majorNotes : minorNotes;

    void AssignNotes()
    {
        int[] choices = (int[])intervals.Clone();
        if (shuffle)
        {
            // Swap each note with a remaining choice so no two flies get the same pitch.
            for (int i = 0; i < choices.Length; i++)
            {
                int j = Random.Range(i, choices.Length);
                (choices[i], choices[j]) = (choices[j], choices[i]);
            }
        }
        else System.Array.Sort(choices, 0, flies.Count);
        foreach (Firefly fly in flies)
        {
            int pitch = choices[fly.slot];
            if (fly.pin == Pin.Hold && fly.semitones != pitch)
            {
                fly.pinnedRing.Release();
                fly.pinnedRing = pan.Strike(50 + pitch, volume, true);
            }
            fly.semitones = pitch;
        }
    }

    void Update()
    {
        if (!leader || leader.take == null) return;
        if (leader == this)
        {
            pan.Tick();
            take.PollSave();
            if (backdrop) backdrop.SetVolume(finished || take.Playing || take.Loading ? 0f : volume);
        }
        if (leader.finished) return;
        if (leader == this && take.Recording && take.Seconds >= 300f)
        {
            FinishRound(true);
            return;
        }
        if (leader == this)
        {
            if (Input.GetKeyDown(KeyCode.Space)) StopPins();
            TickBeats();
        }
        if (leader.menuOpen && isHeld) ReleaseNote();
        // Ctrl during a hold transfers the existing ring without striking again.
        if (isHeld && !safePress && Modifier() == Pin.Hold)
        {
            pin = Pin.Hold;
            pinnedRing = ring;
            ring = null;
            isHeld = false;
        }
        if (pin != Pin.Off) return;
        if (leader.menuOpen || isHeld || leader.speed <= 0f) return;
        Drift(Mathf.Min(.05f, Time.deltaTime) * leader.speed);
    }

    // Independent destinations give each firefly the full clearing, even at seven.
    Vector2 destination, velocity;
    float nextTurn;

    void Drift(float dt)
    {
        var camera = Camera.main;
        float height = camera.orthographicSize;
        float width = height * camera.aspect;
        float edge = Mathf.Max(1.3f, width - .74f);
        float bottom = -height + .7f;
        float top = height - Mathf.Max(.94f, 165f * height / Screen.height);
        Vector2 position = transform.position;
        flightTime += dt;
        if (flightTime >= nextTurn || (destination - position).sqrMagnitude < .32f)
        {
            // Prefer open destinations so a larger group spreads into the corners.
            float bestSpace = -1f;
            for (int i = 0; i < 5; i++)
            {
                Vector2 point = new Vector2(Random.Range(-edge, edge), Random.Range(bottom, top));
                float space = Mathf.Min(4f, (point - position).magnitude);
                foreach (Firefly other in leader.flies)
                    if (other != this) space = Mathf.Min(space, (point - other.destination).magnitude);
                if (space > bestSpace) { bestSpace = space; destination = point; }
            }
            nextTurn = flightTime + Random.Range(3.2f, 7.6f);
        }

        // The two Inspector curves add small bends to each journey.
        Vector2 sway = new Vector2(horizontal.Evaluate(flightTime), vertical.Evaluate(flightTime));
        Vector2 desired = (destination - position).normalized * .98f + sway * .22f;
        foreach (Firefly other in leader.flies)
        {
            if (other == this || !other.glow.activeSelf) continue;
            Vector2 gap = position - (Vector2)other.transform.position;
            float radius = .45f * (transform.localScale.x + other.transform.localScale.x) + .35f;
            desired += gap.normalized * Mathf.Max(0, radius - gap.magnitude) * 2.4f;
        }

        // Keep the gramophone corner clear without reserving a horizontal lane.
        if (position.x < -width + 3.1f && position.y < bottom + 1.1f)
            desired += new Vector2(.8f, 1.5f);
        velocity = Vector2.Lerp(velocity, Vector2.ClampMagnitude(desired, 1.65f), 1f - Mathf.Exp(-2.4f * dt));
        position += velocity * dt;
        transform.position = new Vector3(Mathf.Clamp(position.x, -edge, edge), Mathf.Clamp(position.y, bottom, top), 0);
    }

    void OnMouseOver()
    {
        if (Input.GetMouseButtonDown(1)) Split();
    }

    bool CanPlay()
    {
        return leader && leader.pan != null && !isHeld && glow.activeSelf && !leader.Blocked();
    }

    void Split()
    {
        if (!CanPlay() || pin != Pin.Off || leader.lastSplitFrame == Time.frameCount) return;
        leader.lastSplitFrame = Time.frameCount;
        if (leader.flies.Count >= 7) { leader.Notify("Seven fireflies - reduce Count to split again"); return; }

        // Prefer an open fifth, fourth or third before choosing a neighbouring pitch.
        int extra = 0;
        float best = float.NegativeInfinity;
        foreach (int candidate in leader.intervals)
        {
            if (leader.flies.Exists(f => f.semitones == candidate)) continue;
            int distance = Mathf.Abs(candidate - semitones) % 12;
            float harmony = distance == 7 || distance == 5 ? 4 : distance == 3 || distance == 4 ? 3 : distance == 0 ? 2 : 1;
            float quality = harmony + Random.value * 1.5f;
            if (quality > best) { best = quality; extra = candidate; }
        }

        Firefly child = leader.AddFly();
        child.transform.position = transform.position;
        child.semitones = extra;
        foreach (Firefly other in leader.flies)
            if (other != child && other.slot > slot) other.slot++;
        child.slot = slot + 1;
        Vector2 direction = Random.insideUnitCircle.normalized;
        child.velocity = direction * 2.8f;
        velocity = -child.velocity;
        child.transform.position += (Vector3)(direction * .25f);
        child.nextTurn = nextTurn = 0f;
        fireflyClick = 0;
        transform.localScale = Vector3.one;
        sparks.Play();
        child.sparks.Play();

        // Schedule the answer on the audio clock so it stays in time between frames.
        PlayNote(false);
        leader.pan.Strike(50 + extra, leader.volume * .85f, false, .23f);
        leader.lastPitch = leader.NoteName(semitones) + " / " + leader.NoteName(extra);
    }

    void PlayNote(bool hold)
    {
        if (!leader.take.Recording) leader.take.Begin();
        leader.ShowPitch(semitones);
        ring = leader.pan.Strike(50 + semitones, leader.volume, hold);
    }

    void OnMouseDown()
    {
        if (!CanPlay()) return;
        if (Input.GetKey(KeyCode.S))
        {
            BeginPress(true);
            return;
        }
        Pin requested = Modifier();
        if (requested != Pin.Off)
        {
            TogglePin(requested);
            return;
        }
        if (pin != Pin.Off)
        {
            leader.Notify(pin == Pin.Hold ? "Ctrl-click to release" : "Alt-click to stop");
            return;
        }
        BeginPress(false);
    }

    void BeginPress(bool safe)
    {
        // Remember S at press time so releasing the key first is safe too.
        safePress = safe;
        if (leader.backdrop) leader.backdrop.Answer(transform.position);
        isHeld = true;
        PlayNote(true);
        if (!safe) sparks.Play();
    }

    void ReleaseNote()
    {
        ring?.Release();
        ring = null;
        isHeld = false;
    }

    // Follow the display up to 60 Hz. Cap faster or unknown displays ourselves.
    static void SetFramePacing(double hz)
    {
        bool sync = hz > 0 && hz <= 60;
        QualitySettings.vSyncCount = sync ? 1 : 0;
        Application.targetFrameRate = sync ? -1 : 60;
    }

    void OnApplicationFocus(bool focused)
    {
        if (focused && leader == this) SetFramePacing(Screen.currentResolution.refreshRateRatio.value);
        if (!focused && isHeld) ReleaseNote();
    }

    void OnMouseUp()
    {
        if (!isHeld) return;
        ReleaseNote();

        if (safePress) return;

        // Score on release so even the third note can be held as long as you want.
        fireflyClick++;
        if (fireflyClick < 3)
        {
            transform.localScale *= 1.3f;
            return;
        }
        glow.SetActive(false);
        transform.localScale = Vector3.one;
        fireflyClick = 0;
        leader.score++;
        if (leader.score >= leader.targetScore) leader.FinishRound();
        else Invoke(nameof(Reappear), 2f);
    }

    void Reappear() => glow.SetActive(true);

    void OnDestroy()
    {
        ClearPin();
        ReleaseNote();
        if (leader != this) return;
        pan?.Clear();
        take?.Close();
    }
}
