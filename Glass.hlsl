// The input and output textures use the same byte order as the WinForms bitmap.
Texture2D<float4> wallpaper : register(t0);
Texture2D<float4> tint : register(t1);
RWTexture2D<unorm float4> result : register(u0);
cbuffer GlassParams : register(b0) {
    int2 extent;
    int2 offset;
    float radius;
    float weight;
    float2 padding;
};

float3 sampleGlass(int2 pixel) {
    float3 background = wallpaper.Load(int3(pixel + offset, 0)).rgb;
    if (weight == 1.0) return background;
    // The tint already includes opacity. Match the CPU's 8-bit blend before bending.
    return tint.Load(int3(pixel, 0)).rgb + round(background * weight * 255.0) / 255.0;
}

[numthreads(16, 16, 1)]
void main(uint3 id : SV_DispatchThreadID) {
    int2 p = int2(id.xy);
    if (any(p >= extent)) return;
    float2 halfSize = extent * 0.5;
    float2 delta = p + 0.5 - halfSize;
    float2 q = abs(delta) - halfSize + radius;
    float2 n = max(q, 0.0);
    float len = length(n);
    float depth = max(0.0, radius - len - min(0.0, max(q.x, q.y)));
    if (depth >= 18.0) {
        result[p] = float4(sampleGlass(p), 1.0);
        return;
    }

    n = len > 0.0 ? n / len : (q.x > q.y ? float2(1, 0) : float2(0, 1));
    n *= sign(delta);
    float t = 1.0 - depth / 18.0;
    float bend = 12.0 * t * t * (0.6 + 0.4 * t);
    float2 uv = clamp(p - bend * n, 0.0, extent - 1.001);
    int2 a = int2(uv);
    float2 f = frac(uv);
    float3 top = lerp(sampleGlass(a), sampleGlass(a + int2(1, 0)), f.x);
    float3 bottom = lerp(sampleGlass(a + int2(0, 1)), sampleGlass(a + int2(1, 1)), f.x);
    float light = dot(n, float2(-0.52, -0.85));
    float rim = saturate(1.0 - depth / 2.6);
    float shine = rim * (0.24 + 0.62 * abs(light)) + 0.16 * t * t * max(light, 0.0);
    float shade = (0.08 + 0.12 * max(0.0, -light)) * t * t * (1.0 - rim);
    float3 color = lerp(top, bottom, f.y) * (1.0 - shade) * (1.0 - shine) + shine;
    result[p] = float4(color, 1.0);
}
