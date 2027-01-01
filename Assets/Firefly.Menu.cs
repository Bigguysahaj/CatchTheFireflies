using UnityEngine;

// This is the display half of Firefly.cs. Only the original draws it.
public partial class Firefly
{
    bool menuOpen;
    string notice;
    float noticeUntil;
    readonly Color gold = new Color(1f, .84f, .51f);
    readonly Color ink = new Color(.025f, .075f, .115f, .96f);
    readonly Color ivory = new Color(1f, .97f, .83f);
    readonly string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    string NoteName(int offset)
    {
        int midi = 50 + offset;
        return names[midi % 12] + (midi / 12 - 1);
    }

    void Notify(string text) { notice = text; noticeUntil = Time.unscaledTime + 2f; }

    bool Blocked()
    {
        if (finished || menuOpen || take.Playing || take.Loading) return true;
        Vector3 p = Input.mousePosition;
        return p.y > Screen.height - 50 && p.x < 112;
    }

    void Fill(Rect r, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    GUIStyle lettering;
    readonly GUIContent label = new GUIContent();
    int shownScore = -1, shownGoal = -1, shownSecond = -1;
    string count, timer;
    Font interfaceFont;
    Texture2D gramophone;
    string lastPitch;
    string lastInstrument;
    float playedAt = -10f;

    void ShowPitch(int interval)
    {
        lastPitch = NoteName(interval);
        lastInstrument = major ? "D major" : "D minor";
        playedAt = Time.unscaledTime;
    }

    void TextAt(Rect r, string text, int size, Color color, bool serif = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (lettering == null)
        {
            interfaceFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 20);
            lettering = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        }
        lettering.font = serif || !interfaceFont ? scoreFont : interfaceFont;
        lettering.fontSize = size;
        lettering.normal.textColor = color;
        r.x = Mathf.Round(r.x);
        r.y = Mathf.Round(r.y);
        // Paint directly so display text never enters the skin's hover state.
        label.text = text;
        lettering.Draw(r, label, false, false, false, false);
    }

    void DrawGramophone()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!gramophone) gramophone = Resources.Load<Texture2D>("Gramophone");
        float unit = Mathf.Clamp(Screen.height / 540f, 0.85f, 1.6f);
        bool compact = Screen.width < 740 || Screen.width < Screen.height * 1.6f;
        float side = Mathf.Round((compact ? 64 : 96) * unit);
        float x = Mathf.Round(14 * unit);
        float y = Screen.height - side - x;
        float pulse = Mathf.Clamp01(1f - (Time.unscaledTime - playedAt) / .48f);
        float rise = Mathf.Round(4f * unit * pulse);
        if (gramophone) GUI.DrawTexture(new Rect(x,y-rise,side,side),gramophone,ScaleMode.ScaleToFit);
        float width = Mathf.Round((lastPitch != null && lastPitch.Contains("/") ? 148 : 108) * unit);
        Rect title = new Rect(x + side, y + side * .14f, width, side * .55f);
        string pitch = lastPitch ?? "—";
        int size = Mathf.RoundToInt((compact ? 28 : 39) * unit);
        if (pitch.Contains("/")) size = Mathf.RoundToInt(size * .72f);
        TextAt(title,pitch,size,ink,true);
        title.y -= 2;
        TextAt(title,pitch,size,Color.Lerp(ivory,gold,pulse),true);
        Rect caption = new Rect(title.x, title.yMax, width, Mathf.Round(22 * unit));
        TextAt(caption, lastInstrument ?? "Play a note", Mathf.RoundToInt(18 * unit), gold);
    }

    bool Button(Rect r, string text, bool selected = false)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        Fill(r, selected ? gold : hover ? new Color(.12f,.31f,.33f) : new Color(.055f,.16f,.20f,.95f));
        Fill(new Rect(r.x,r.yMax-1,r.width,1), selected || hover ? gold : new Color(.32f,.48f,.45f));
        TextAt(r, text, 16, selected ? ink : ivory);
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    void OnGUI()
    {
        if (leader != this || take == null) return;
        if (finished) { DrawFinale(); return; }
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            if (take.Loading) return;
            if (take.Playing) take.Replay();
            menuOpen = !menuOpen;
            Event.current.Use();
        }
        DrawScore();
        if (showNotes && !menuOpen) DrawGramophone();
        if (menuOpen) { DrawMenu(); return; }
        DrawPins();
        if (Button(new Rect(12,12,88,30), "Studio")) menuOpen = true;
        if (take.Recording && Event.current.type == EventType.Repaint)
        {
            int seconds = Mathf.FloorToInt(take.Seconds);
            if (seconds != shownSecond)
            {
                shownSecond = seconds;
                timer = "●  " + seconds / 60 + ":" + (seconds % 60).ToString("00");
            }
            TextAt(new Rect(Screen.width - 114, 12, 104, 30), timer, 16, gold);
        }
        if (Time.unscaledTime < noticeUntil)
            TextAt(new Rect(0,Screen.height-32,Screen.width,26), notice, 16, ivory);
    }

    enum Environment { Original, Cycling, Jazz }
    Environment environment;
    CyclingForest backdrop;

    // Swap only the background so the current take and all pins survive.
    void SelectEnvironment(Environment next)
    {
        if (environment == next) return;
        var frame = Object.FindFirstObjectByType<ForestFrame>();
        if (!frame) return;
        if (next == Environment.Original)
        {
            backdrop.Restore();
            backdrop = null;
        }
        else
        {
            if (!backdrop) backdrop = frame.gameObject.AddComponent<CyclingForest>();
            backdrop.clicksPlayNotes = false;
            backdrop.Show(next == Environment.Jazz ? CyclingForest.Level.JazzStreet : CyclingForest.Level.Forest);
        }
        environment = next;
    }

    void DrawMenu()
    {
        Fill(new Rect(0,0,Screen.width,Screen.height),new Color(0,.025f,.055f,.67f));
        Matrix4x4 old = GUI.matrix;
        float zoom = Mathf.Min(1.45f, Screen.width / 770f, Screen.height / 512f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2f-373*zoom,Screen.height/2f-244*zoom,0),Quaternion.identity,new Vector3(zoom,zoom,1));
        Fill(new Rect(0,432,746,56),ink);
        TextAt(new Rect(0,442,132,36),"Scene",21,ivory,true);
        if (Button(new Rect(132,442,194,36),"Original Forest",environment == Environment.Original))
            SelectEnvironment(Environment.Original);
        if (Button(new Rect(334,442,194,36),"Cycling Forest",environment == Environment.Cycling))
            SelectEnvironment(Environment.Cycling);
        if (Button(new Rect(536,442,194,36),"Jazz Street",environment == Environment.Jazz))
            SelectEnvironment(Environment.Jazz);
        DrawControls();
        Fill(new Rect(0,0,380,422),ink);
        Fill(new Rect(0,0,380,2),gold);
        TextAt(new Rect(0,6,380,34),"Firefly Studio",23,ivory);
        if (Button(new Rect(20,46,166,29),"D minor",!major) && major) { major = false; AssignNotes(); }
        if (Button(new Rect(194,46,166,29),"D major",major) && !major) { major = true; AssignNotes(); }
        TextAt(new Rect(20,83,148,28),"Fireflies   " + flies.Count,16,gold);
        if (Button(new Rect(194,83,79,28),"-")) SetCount(flies.Count-1);
        if (Button(new Rect(281,83,79,28),"+")) SetCount(flies.Count+1);
        if (Button(new Rect(20,119,108,28),"Shuffle")) { shuffle = true; AssignNotes(); }
        if (Button(new Rect(136,119,108,28),"Ordered",!shuffle)) { shuffle = false; AssignNotes(); }
        if (Button(new Rect(252,119,108,28),showNotes ? "Notes on" : "Notes off",showNotes)) showNotes = !showNotes;
        TextAt(new Rect(14,153,146,26),"Speed   " + speed.ToString("0.0"),15,ivory);
        speed = GUI.HorizontalSlider(new Rect(173,162,180,20),speed,0f,2f);
        TextAt(new Rect(14,182,146,26),"Volume   " + Mathf.RoundToInt(volume*100) + "%",15,ivory);
        volume = GUI.HorizontalSlider(new Rect(173,191,180,20),volume,0f,1f);
        TextAt(new Rect(14,210,146,28),"Goal   " + targetScore,16,gold);
        if (Button(new Rect(194,210,79,28),"-")) targetScore = Mathf.Max(score + 1, targetScore - 1);
        if (Button(new Rect(281,210,79,28),"+")) targetScore++;
        TextAt(new Rect(14,244,146,28),bpm + " BPM",16,gold);
        if (Button(new Rect(194,244,79,28),"-5")) SetTempo(bpm - 5);
        if (Button(new Rect(281,244,79,28),"+5")) SetTempo(bpm + 5);
        if (take.Recording)
        {
            if (Button(new Rect(20,285,340,33),"Finish song & save WAV")) FinishRound();
        }
        else if (take.Loading) TextAt(new Rect(0,285,380,33),"Loading WAV...",15,gold);
        else if (take.Playing)
        {
            if (Button(new Rect(20,285,340,33),"Stop playback")) take.Replay();
        }
        else if (Button(new Rect(20,285,340,33),string.IsNullOrEmpty(take.Message) || take.Message == "WAV saved"
            ? "Play last recording" : take.Message + " - retry")) take.PlayLatest();
        if (Button(new Rect(20,329,166,31),"Stop all pins")) StopPins();
        if (Button(new Rect(194,329,166,31),"Recordings folder")) ShowRecordings();
        if (!take.Loading && Button(new Rect(20,370,340,35),"Back to game",true))
        {
            if (take.Playing) take.Replay();
            menuOpen = false;
        }
        GUI.matrix = old;
    }

    void DrawControls()
    {
        Fill(new Rect(390,0,356,422),ink);
        Fill(new Rect(390,0,356,2),gold);
        TextAt(new Rect(390,6,356,34),"Controls",23,ivory,true);
        ControlRow(0,"Click","Play a note");
        ControlRow(1,"Hold","Freeze and sustain");
        ControlRow(2,"S + click","Play without catching");
        ControlRow(3,"Right-click","Split into two notes");
        ControlRow(4,"Ctrl + click","Pin a sustained note");
        ControlRow(5,"Alt + click","Pin a repeating beat");
        ControlRow(6,"Space","Release all pins");
        ControlRow(7,"Esc","Open or close Studio");
        TextAt(new Rect(390,332,356,23),"Repeat a pin shortcut to turn it off.",14,gold);
        TextAt(new Rect(390,356,356,23),"Three regular taps earn one catch.",14,ivory);
        TextAt(new Rect(390,380,356,23),environment == Environment.Jazz ? "Live jazz • WAV saves handpan only." : "WAV auto-saves at the goal or 5 minutes.",14,ivory);
    }

    void ControlRow(int row, string key, string action)
    {
        float y = 46 + row * 35;
        Fill(new Rect(406,y,110,28),new Color(.055f,.16f,.20f,.95f));
        TextAt(new Rect(406,y,110,28),key,15,gold);
        TextAt(new Rect(520,y,214,28),action,15,ivory);
    }

    void ShowRecordings()
    {
        System.IO.Directory.CreateDirectory(take.Folder);
        Application.OpenURL(new System.Uri(take.Folder).AbsoluteUri);
    }

    void DrawFinale()
    {
        Fill(new Rect(0,0,Screen.width,Screen.height),new Color(0,.025f,.055f,.78f));
        Matrix4x4 old = GUI.matrix;
        float zoom = Mathf.Min(1f, Screen.width / 420f, Screen.height / 340f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2f-200*zoom, Screen.height/2f-160*zoom, 0),Quaternion.identity,new Vector3(zoom,zoom,1));
        if (!gramophone) gramophone = Resources.Load<Texture2D>("Gramophone");
        if (gramophone) GUI.DrawTexture(new Rect(142,6,116,116),gramophone,ScaleMode.ScaleToFit);
        TextAt(new Rect(0,125,400,42),"Your forest song",32,ivory,true);
        TextAt(new Rect(0,171,400,24),score + " caught   /   " + (timeLimit ? "Time limit   /   " : "") + (take.Loading ? "Loading WAV" : take.Message),16,gold);
        if (take.Saving || take.Loading)
        {
            float progress = Mathf.PingPong(Time.unscaledTime * .9f, 1f);
            Fill(new Rect(88,226,224,3), new Color(.14f,.27f,.3f));
            Fill(new Rect(88 + 176 * progress,226,48,3), gold);
            GUI.matrix = old;
            return;
        }
        if (take.Ready && Button(new Rect(46,208,308,40),take.Playing ? "Stop playback" : "Listen to your song", true)) take.Replay();
        if (Button(new Rect(46,259,148,34),"Open folder")) ShowRecordings();
        if (Button(new Rect(206,259,148,34),"Play again")) NewRound();
        GUI.matrix = old;
    }

    void DrawScore()
    {
        if (Event.current.type != EventType.Repaint) return;
        int size = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .076f), 32, 56);
        int center = Screen.width / 2;
        int top = Mathf.Clamp(Screen.height / 50, 6, 20);
        if (shownScore != score || shownGoal != targetScore)
        {
            shownScore = score;
            shownGoal = targetScore;
            count = score.ToString("00") + " / " + targetScore.ToString("00");
        }
        Rect area = new Rect(center - 110, top + 2, 220, size + 8);
        TextAt(area, count, size, ink, true);
        area.y -= 2;
        TextAt(area, count, size, ivory, true);
        int gap = Mathf.Max(84, size * 2);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float x = center + gap * sign;
            float y = top + size / 2 + 4;
            Fill(new Rect(x - 11, y, 22, 1), gold);
            Fill(new Rect(x - sign * 15 - 2, y - 2, 5, 5), gold);
        }
        int captionSize = Mathf.Clamp(size / 3, 14, 18);
        Rect caption = new Rect(center - 85, area.yMax - 2, 170, captionSize + 6);
        TextAt(caption, "F I R E F L I E S", captionSize, gold);
    }
}
