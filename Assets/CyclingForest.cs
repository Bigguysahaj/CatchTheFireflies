using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Replaces Forest.png with a layered scene animated by palette cycling, with drifting fog
// between the layers. Add this to the background quad; nothing else needs wiring up.
// Pick the level in the Inspector, or call Show(CyclingForest.Level.JazzStreet) in play.
//
// The scene is drawn once per frame at 640x360 and the quad shows the result, so the cost
// does not grow with the window.
[RequireComponent(typeof(Renderer))]
public class CyclingForest : MonoBehaviour
{
    const int MaxLights = 8;

    public enum Level { Forest, JazzStreet }
    static readonly string[] Files = { "forest", "street" };

    public Level level = Level.Forest;
    [Range(0, 2)] public float fog = 1f;
    [Range(0, 3)] public float cycleSpeed = 1f;
    [Tooltip("Blend between palette steps. Off is the hard-stepped 1990s look.")]
    public bool smoothCycling = false;
    [Tooltip("How far the nearest layer slides, in art pixels (the margin is 32 x 12).")]
    public Vector2 parallax = new Vector2(26, 8);

    [Header("Firefly light")]
    public Color fireflyColor = new Color(1f, 0.78f, 0.28f);
    [Range(0, 3)] public float fireflyLight = 1f;
    [Tooltip("Depth the fireflies hover at: 0 = in front of everything, 1 = the sky.")]
    [Range(0, 1)] public float fireflyDepth = 0.42f;
    [Tooltip("Leave empty to use every active renderer whose GameObject is named \"Glow\".")]
    public Transform[] fireflies;

    [Header("Jazz street")]
    [Tooltip("Clicking a firefly plays a note: low on the left, high on the right.")]
    public bool clicksPlayNotes = true;

    struct Range { public int start, count; public float speed; }
    struct Trigger { public int start, channel; public Color32[] lit; }

    Range[] ranges;
    Trigger[] triggers;
    JazzBand band;
    Color32[] basePalette, palette;
    Texture2D layersA, layersB, noise, paletteTexture;
    RenderTexture target;
    Material material;
    Renderer quad;
    Vector2 view, pan;
    Vector4 moon, farFog, nearFog, moonlight;
    float clock, cycleClock, sceneFog, nextSearch;
    int lightCount;
    readonly List<Transform> found = new List<Transform>();
    readonly Vector4[] lights = new Vector4[MaxLights];
    readonly Vector4[] lightColors = new Vector4[MaxLights];

    Material original, display;

    public void Answer(Vector3 position)
    {
        if (!band) return;
        Bounds b = quad.bounds;
        band.PlayNote((int)((position.x - b.min.x) / b.size.x * JazzBand.Notes));
    }

    public void SetVolume(float volume)
    {
        if (band) band.SetVolume(volume);
    }

    public void Restore()
    {
        enabled = false;
        if (band) { band.SetVolume(0); Destroy(band); }
        if (quad && original) quad.sharedMaterial = original;
        GetComponent<ForestFrame>()?.Refresh();
        Destroy(this);
    }

    void Start()
    {
        quad = GetComponent<Renderer>();
        var shader = Resources.Load<Shader>("CyclingForest/ForestScene");
        if (shader == null)
        {
            Debug.LogError("CyclingForest: ForestScene.shader is missing from Resources/CyclingForest.", this);
            enabled = false;
            return;
        }

        material = new Material(shader);
        Show(level);

        target = new RenderTexture((int)view.x, (int)view.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        { name = "Cycling forest", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        original = quad.sharedMaterial;
        display = quad.material;
        display.mainTexture = target;
        GetComponent<ForestFrame>()?.Refresh();
    }

    public void Show(Level next)
    {
        level = next;
        if (material == null) return;       // not started yet; Start will load it
        var data = Resources.Load<TextAsset>("CyclingForest/" + Files[(int)next]);
        if (data == null)
        {
            Debug.LogError("CyclingForest: " + Files[(int)next] + ".bytes is missing from Resources/CyclingForest.", this);
            enabled = false;
            return;
        }
        FreeTextures();
        Load(data.bytes);
        Resources.UnloadAsset(data);

        cycleClock = 0f;
        if (next == Level.JazzStreet && band == null) band = gameObject.AddComponent<JazzBand>();
        if (next != Level.JazzStreet && band != null) { Destroy(band); band = null; }
    }

    static Color32[] Colours(BinaryReader r, int n)
    {
        var c = new Color32[n];
        for (int i = 0; i < n; i++) c[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
        return c;
    }

    static Vector4 Rgb(BinaryReader r) { return new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), 1f); }

    void Load(byte[] bytes)
    {
        using (var r = new BinaryReader(new MemoryStream(bytes)))
        {
            r.ReadBytes(4);
            int w = r.ReadUInt16(), h = r.ReadUInt16();
            view = new Vector2(r.ReadUInt16(), r.ReadUInt16());
            int noiseSize = r.ReadUInt16();
            ranges = new Range[r.ReadUInt16()];
            triggers = new Trigger[r.ReadUInt16()];
            moon = new Vector4(r.ReadSingle(), r.ReadSingle());
            sceneFog = r.ReadSingle();
            farFog = Rgb(r);
            nearFog = Rgb(r);
            moonlight = Rgb(r);
            for (int i = 0; i < ranges.Length; i++)
                ranges[i] = new Range { start = r.ReadUInt16(), count = r.ReadUInt16(), speed = r.ReadSingle() };

            for (int i = 0; i < triggers.Length; i++)
            {
                int first = r.ReadUInt16(), count = r.ReadUInt16(), channel = r.ReadUInt16();
                triggers[i] = new Trigger { start = first, channel = channel, lit = Colours(r, count) };
            }
            basePalette = Colours(r, 256);
            palette = (Color32[])basePalette.Clone();

            layersA = Raw(r, w, h, FilterMode.Point, TextureWrapMode.Clamp);
            layersB = Raw(r, w, h, FilterMode.Point, TextureWrapMode.Clamp);
            noise = Raw(r, noiseSize, noiseSize, FilterMode.Bilinear, TextureWrapMode.Repeat);

            material.SetVector("_Canvas", new Vector4(w, h));
        }
        paletteTexture = new Texture2D(256, 1, TextureFormat.RGBA32, false, true)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        material.SetTexture("_LayersA", layersA);
        material.SetTexture("_LayersB", layersB);
        material.SetTexture("_Noise", noise);
        material.SetTexture("_Palette", paletteTexture);
        material.SetVector("_View", view);
    }

    static Texture2D Raw(BinaryReader r, int w, int h, FilterMode filter, TextureWrapMode wrap)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { filterMode = filter, wrapMode = wrap };
        t.LoadRawTextureData(r.ReadBytes(w * h * 4));
        t.Apply(false, true);
        return t;
    }

    void LateUpdate()
    {
        clock += Time.deltaTime;
        // On the street the colours move on the band's beat: one beat counts as half a second.
        if (band != null) cycleClock = band.Beat * 0.5f * Mathf.Max(1, Mathf.RoundToInt(cycleSpeed));
        else cycleClock += Time.deltaTime * cycleSpeed;
        PlaceLights();
        if (band != null && clicksPlayNotes && Input.GetMouseButtonDown(0)) PlayClickedFirefly();
        CyclePalette();

        var mouse = new Vector2(Input.mousePosition.x / Screen.width, Input.mousePosition.y / Screen.height) * 2f - Vector2.one;
        mouse = Vector2.Max(-Vector2.one, Vector2.Min(Vector2.one, mouse));
        mouse.x = mouse.x * 0.8f + Mathf.Sin(clock * 0.16f) * 0.2f;
        pan = Vector2.Lerp(pan, Vector2.Scale(mouse, parallax), 1f - Mathf.Exp(-2.5f * Time.deltaTime));

        material.SetVector("_Moon", moon);
        material.SetVector("_Pan", pan);
        material.SetFloat("_Clock", clock);
        material.SetFloat("_Fog", fog * sceneFog);
        material.SetVector("_FogFar", farFog);
        material.SetVector("_FogNear", nearFog);
        material.SetVector("_MoonColor", moonlight);
        material.SetVectorArray("_Light", lights);
        material.SetVectorArray("_LightColor", lightColors);

        Graphics.Blit(null, target, material);
    }

    // The whole animation: colours move through the palette, pixels never change.
    void CyclePalette()
    {
        foreach (var range in ranges)
        {
            float shift = Mathf.Repeat(cycleClock * range.speed, range.count);
            int whole = (int)shift;
            float part = smoothCycling ? shift - whole : 0f;
            for (int i = 0; i < range.count; i++)
            {
                int from = (i - whole + range.count * 2) % range.count;
                int before = (from - 1 + range.count) % range.count;
                palette[range.start + i] = Color32.Lerp(basePalette[range.start + from], basePalette[range.start + before], part);
            }
        }
        foreach (var t in triggers)
        {
            float glow = band != null ? band.Glow(t.channel) : 0f;
            for (int i = 0; i < t.lit.Length; i++)
                palette[t.start + i] = Color32.Lerp(basePalette[t.start + i], t.lit[i], glow);
        }
        paletteTexture.SetPixels32(palette);
        paletteTexture.Apply(false);
    }

    void PlaceLights()
    {
        bool search = fireflies == null || fireflies.Length == 0;
        if (search && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 0.5f;
            found.Clear();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && r.name.StartsWith("Glow")) found.Add(r.transform);
        }

        Bounds b = quad.bounds;
        int n = 0;
        int count = search ? found.Count : fireflies.Length;
        for (int i = 0; i < count && n < MaxLights; i++)
        {
            var t = search ? found[i] : fireflies[i];
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            float x = (t.position.x - b.min.x) / b.size.x * view.x;
            float y = (t.position.y - b.min.y) / b.size.y * view.y;
            lights[n] = new Vector4(x, y, fireflyDepth, fireflyLight);
            // SetVector later, not SetColor: these are sRGB values and the shader works in sRGB.
            lightColors[n] = fireflyColor;
            n++;
        }
        lightCount = n;
        for (; n < MaxLights; n++) lights[n] = Vector4.zero;
    }

    void PlayClickedFirefly()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 at = cam.ScreenToWorldPoint(Input.mousePosition);
        Bounds b = quad.bounds;
        float x = (at.x - b.min.x) / b.size.x * view.x, y = (at.y - b.min.y) / b.size.y * view.y;
        for (int i = 0; i < lightCount; i++)
        {
            float dx = lights[i].x - x, dy = lights[i].y - y;
            if (dx * dx + dy * dy > 24 * 24) continue;
            band.PlayNote((int)(x / view.x * JazzBand.Notes));
            return;
        }
    }

    void FreeTextures()
    {
        Destroy(layersA);
        Destroy(layersB);
        Destroy(noise);
        Destroy(paletteTexture);
    }

    void OnDestroy()
    {
        if (target != null) target.Release();
        Destroy(display);
        Destroy(target);
        Destroy(material);
        FreeTextures();
    }
}
