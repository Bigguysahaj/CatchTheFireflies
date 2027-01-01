using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Replaces Forest.png with a layered forest animated by palette cycling, with drifting fog
// between the layers. Add this to the background quad; nothing else needs wiring up.
//
// The scene is drawn once per frame at 640x360 and the quad shows the result, so the cost
// does not grow with the window.
[RequireComponent(typeof(Renderer))]
public class CyclingForest : MonoBehaviour
{
    const int MaxLights = 8;

    [Range(0, 2)] public float fog = 1f;
    [Range(0, 3)] public float cycleSpeed = 1f;
    [Tooltip("Blend between palette steps. Off is the hard-stepped 1990s look.")]
    public bool smoothCycling = true;
    [Tooltip("How far the nearest layer slides, in art pixels (the margin is 32 x 12).")]
    public Vector2 parallax = new Vector2(26, 8);

    [Header("Firefly light")]
    public Color fireflyColor = new Color(1f, 0.78f, 0.28f);
    [Range(0, 3)] public float fireflyLight = 1f;
    [Tooltip("Depth the fireflies hover at: 0 = in front of everything, 1 = the sky.")]
    [Range(0, 1)] public float fireflyDepth = 0.42f;
    [Tooltip("Leave empty to use every active renderer whose GameObject is named \"Glow\".")]
    public Transform[] fireflies;

    [Header("Fog colour")]
    public Color farFog = new Color(0.20f, 0.42f, 0.52f);
    public Color nearFog = new Color(0.08f, 0.20f, 0.27f);
    public Color moonlight = new Color(0.52f, 0.68f, 0.62f);

    struct Range { public int start, count; public float speed; }

    Range[] ranges;
    Color32[] basePalette, palette;
    Texture2D layersA, layersB, noise, paletteTexture;
    RenderTexture target;
    Material material;
    Renderer quad;
    Vector2 view, pan;
    float clock, nextSearch;
    readonly List<Transform> found = new List<Transform>();
    readonly Vector4[] lights = new Vector4[MaxLights];
    readonly Vector4[] lightColors = new Vector4[MaxLights];

    void Start()
    {
        quad = GetComponent<Renderer>();
        var data = Resources.Load<TextAsset>("CyclingForest/forest");
        var shader = Resources.Load<Shader>("CyclingForest/ForestScene");
        if (data == null || shader == null)
        {
            Debug.LogError("CyclingForest: forest.bytes or ForestScene.shader is missing from Resources/CyclingForest.", this);
            enabled = false;
            return;
        }

        material = new Material(shader);
        Load(data.bytes);
        Resources.UnloadAsset(data);

        target = new RenderTexture((int)view.x, (int)view.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        { name = "Cycling forest", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        quad.material.mainTexture = target;
    }

    void Load(byte[] bytes)
    {
        using (var r = new BinaryReader(new MemoryStream(bytes)))
        {
            r.ReadBytes(4);
            int w = r.ReadUInt16(), h = r.ReadUInt16();
            view = new Vector2(r.ReadUInt16(), r.ReadUInt16());
            int noiseSize = r.ReadUInt16();
            ranges = new Range[r.ReadUInt16()];
            for (int i = 0; i < ranges.Length; i++)
                ranges[i] = new Range { start = r.ReadUInt16(), count = r.ReadUInt16(), speed = r.ReadSingle() };

            basePalette = new Color32[256];
            for (int i = 0; i < 256; i++)
                basePalette[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255);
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
        CyclePalette();
        PlaceLights();

        var mouse = new Vector2(Input.mousePosition.x / Screen.width, Input.mousePosition.y / Screen.height) * 2f - Vector2.one;
        mouse = Vector2.Max(-Vector2.one, Vector2.Min(Vector2.one, mouse));
        mouse.x = mouse.x * 0.8f + Mathf.Sin(clock * 0.16f) * 0.2f;
        pan = Vector2.Lerp(pan, Vector2.Scale(mouse, parallax), 1f - Mathf.Exp(-2.5f * Time.deltaTime));

        // Follows the moon painted in layers/0.png, which moves with the sky (depth 1: not at all).
        material.SetVector("_Moon", new Vector4(420, 288));
        material.SetVector("_Pan", pan);
        material.SetFloat("_Clock", clock);
        material.SetFloat("_Fog", fog);
        // SetVector, not SetColor: these are sRGB values and the shader works in sRGB.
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
            float shift = Mathf.Repeat(clock * range.speed * cycleSpeed, range.count);
            int whole = (int)shift;
            float part = smoothCycling ? shift - whole : 0f;
            for (int i = 0; i < range.count; i++)
            {
                int from = (i - whole + range.count * 2) % range.count;
                int before = (from - 1 + range.count) % range.count;
                palette[range.start + i] = Color32.Lerp(basePalette[range.start + from], basePalette[range.start + before], part);
            }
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
            lightColors[n] = fireflyColor;
            n++;
        }
        for (; n < MaxLights; n++) lights[n] = Vector4.zero;
    }

    void OnDestroy()
    {
        if (target != null) target.Release();
        Destroy(target);
        Destroy(material);
        Destroy(layersA);
        Destroy(layersB);
        Destroy(noise);
        Destroy(paletteTexture);
    }
}
