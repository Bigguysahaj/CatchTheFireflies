// Composites six indexed-colour layers back to front with a slab of fog in each gap.
// Needs declared first: _LayersA, _LayersB, _Palette, _Noise, _View, _Canvas, _Pan,
// _Clock, _Fog, _Moon, _FogFar, _FogNear, _MoonColor, _Light[8], _LightColor[8].
// Positions are in art pixels, origin bottom left. Also compiled as GLSL by preview.py.

float Bayer2(float2 a) { a = floor(a); return frac(a.x * 0.5 + a.y * a.y * 0.75); }
float Bayer4(float2 a) { return Bayer2(a * 0.5) * 0.25 + Bayer2(a); }

// Where a screen pixel lands on a layer; far layers (depth 1) hardly move.
float2 Shift(float depth) { return floor(_Pan.xy * (1.0 - depth) + 0.5); }
float2 LayerUV(float2 p, float depth) { return (p + Shift(depth) + (_Canvas.xy - _View.xy) * 0.5 + 0.5) / _Canvas.xy; }

// Firefly light reaching a given depth: soft falloff on screen, and in depth.
float3 Fireflies(float2 p, float depth, float reach)
{
    float3 sum = float3(0.0, 0.0, 0.0);
    for (int i = 0; i < 8; i++)
    {
        float2 d = p - _Light[i].xy;
        float dz = (depth - _Light[i].z) * 3.2;
        float a = dot(d, d) / (reach * reach);
        sum += _LightColor[i].rgb * (_Light[i].w / (1.0 + a * (2.0 + a * 3.0)) * exp(-dz * dz));
    }
    return sum;
}

void Layer(inout float3 col, float index, float2 p, float depth)
{
    float id = floor(index * 255.0 + 0.5);
    float4 c4 = tex2D(_Palette, float2((id + 0.5) / 256.0, 0.5));   // alpha: rain, glows, clear pixels
    float3 c = c4.rgb;
    c += (c * 2.2 + 0.025) * Fireflies(p, depth, 46.0);
    col = lerp(col, c, c4.a);
}

// One fog slab: two drifting noise octaves, thicker near the ground, lit by the moon
// (in shafts) and by the fireflies inside it. base/thick are art pixels.
void FogSlab(inout float3 col, float2 p, float depth, float base, float thick, float amount, float bayer)
{
    float2 q = p + Shift(depth);
    float scale = lerp(1.0, 2.1, depth);
    float2 w = q * float2(0.0011, 0.0034) * scale;
    float a = tex2D(_Noise, w + float2(_Clock * 0.0065, _Clock * 0.0011) + depth * 3.7).r;
    float b = tex2D(_Noise, w * 2.3 + float2(-_Clock * 0.0048, _Clock * 0.0021) + a * 0.16).g;
    float body = smoothstep(0.34, 0.9, a * 0.62 + b * 0.5);
    float h = max(q.y - base, 0.0) / thick;
    float density = amount * (body * 1.9 + 0.1) * exp(-h * h);

    float2 m = p - _Moon.xy;
    float dist = length(m);
    float ray = tex2D(_Noise, float2(atan2(m.x, -m.y) * 0.62 + _Clock * 0.0012, depth * 1.7 + _Clock * 0.002)).b;
    float shaft = smoothstep(0.42, 0.9, ray) * smoothstep(14.0, 60.0, dist) * exp(-dist / 260.0) * smoothstep(0.1, 0.75, -m.y / max(dist, 1.0));
    float glow = exp(-dist / 75.0);

    float3 tint = lerp(_FogNear.rgb, _FogFar.rgb, depth);
    tint += _MoonColor.rgb * (glow * 0.55 + shaft * 0.75);
    float3 lit = Fireflies(p, depth, 62.0);

    float alpha = 1.0 - exp(-_Fog * (density + shaft * 0.34 * depth));
    alpha = floor(alpha * 22.0 + bayer) / 22.0;         // stays in the pixel-art look
    col = lerp(col, tint, alpha) + lit * (0.05 + alpha * 0.8) * min(_Fog, 1.0);
}

float3 Forest(float2 uv)
{
    float2 p = floor(uv * _View.xy);
    float bayer = Bayer4(p);
    float3 col = float3(0.0, 0.0, 0.0);
    Layer(col, tex2D(_LayersA, LayerUV(p, 1.00)).r, p, 1.00);
    Layer(col, tex2D(_LayersA, LayerUV(p, 0.90)).g, p, 0.90);
    FogSlab(col, p, 0.82, 128.0, 74.0, 1.15, bayer);
    Layer(col, tex2D(_LayersA, LayerUV(p, 0.74)).b, p, 0.74);
    FogSlab(col, p, 0.62, 112.0, 62.0, 0.80, bayer);
    Layer(col, tex2D(_LayersA, LayerUV(p, 0.48)).a, p, 0.48);
    FogSlab(col, p, 0.36, 58.0, 66.0, 0.62, bayer);
    Layer(col, tex2D(_LayersB, LayerUV(p, 0.22)).r, p, 0.22);
    FogSlab(col, p, 0.12, 0.0, 58.0, 0.55, bayer);
    Layer(col, tex2D(_LayersB, LayerUV(p, 0.00)).g, p, 0.00);
    return saturate(col);
}
