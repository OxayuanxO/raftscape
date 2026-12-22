// 程式化火焰：面向鏡頭、繞垂直軸，受風彎曲。亮度為物理單位（nits）。
Shader "OceanRaft/Flame"
{
    Properties { _Amount("Amount", Float) = 1  _Nits("Nits", Float) = 10  _Seed("Seed", Float) = 0  _Wind("Wind", Vector) = (0,0,0,0)  _Size("Size (w,h)", Vector) = (.2,.4,0,0)  _Detail("Detail", Float) = 1 }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11 vulkan metal
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    float _Amount, _Nits, _Seed, _Detail; float4 _Wind, _Size;
    struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
    struct V { float4 pos : SV_Position; float2 uv : TEXCOORD0; float3 rws : TEXCOORD1; };
    float H(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
    float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
    float F(float2 p) { return N(p) * .55 + N(p * 2.1 + 7.3) * .29 + N(p * 4.3 + 3.1) * .16; }
    V Vert(A v)
    {
        V o; float3 c = TransformObjectToWorld(float3(0, 0, 0)); float3 view = -c; view.y = 0; view = normalize(view + 1e-5); float3 right = normalize(cross(float3(0, 1, 0), view));
        float y = v.uv.y, k = y * y * .75 + y * .25; float3 up = normalize(float3(_Wind.x * .8, 1, _Wind.z * .8)); // 風大時火焰壓低並拉長
        float3 w = c + right * (v.uv.x - .5) * _Size.x + lerp(float3(0, 1, 0), up, k) * y * _Size.y * (.55 + .45 * _Amount) + float3(_Wind.x, 0, _Wind.z) * k * _Size.y * .35;
        o.rws = w; o.pos = TransformWorldToHClip(w); o.uv = v.uv; return o;
    }
    float4 Frag(V i) : SV_Target
    {
        float2 uv = i.uv; float t = _Time.y, y = uv.y; float x = (uv.x - .5) * 2;
        float spd = lerp(.9, 1.9, _Detail); float2 q = float2(x * 1.5 * _Detail + _Seed, y * 1.9 * _Detail - t * spd);
        float warp = (F(q) - .5) * lerp(.35, 1.05, _Detail) * smoothstep(.05, .9, y); float warp2 = (F(q * 1.9 + 11) - .5) * .35 * _Detail * smoothstep(.1, .9, y); x += warp + warp2;
        float w = .62 * pow(saturate(y * 5.5 + .10), .55) * pow(saturate(1 - y), .72); float d = abs(x) / max(w, .001); // 水滴形輪廓
        float tongues = F(float2(x * 2.6 + _Seed * 2, y * 2.4 - t * spd * 1.35)); float body = saturate(1.12 - d - (tongues - .42) * 1.5 * y * _Detail);
        float e = smoothstep(0, .55, body); float hot = smoothstep(.30, 1.0, body) * smoothstep(1.0, .15, y); float base = smoothstep(0, .16, y);
        float3 col = lerp(float3(1, .16, .015), float3(1, .42, .07), smoothstep(.1, .6, body)); col = lerp(col, float3(1, .72, .30), hot);
        float lum = e * (.35 + 1.5 * hot + .4 * body) * lerp(.35, 1, base) * smoothstep(0, .35, _Amount); lum *= smoothstep(1, .80, y);
        float ex = GetCurrentExposureMultiplier(); return float4(col * lum * _Nits * ex, e * .25 * _Amount);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+20" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 HLSLPROGRAM
            ENDHLSL }
    }
}
