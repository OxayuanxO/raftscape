// 閃電雲光（乘亮既有雲層）、閃電主幹、彩虹。
Shader "OceanRaft/SkyFx"
{
    Properties { _Fx("Params", Vector) = (0,0,0,0) [HideInInspector] _Src("", Float) = 1 [HideInInspector] _Dst("", Float) = 1 }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11 vulkan metal
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    float4 _Fx, _FxCol, _FxDir;
    struct A { float3 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
    struct V { float4 pos : SV_Position; float2 uv : TEXCOORD0; float4 c : COLOR; float3 rp : TEXCOORD1; };
    V Vert(A v) { V o; float3 r = TransformObjectToWorld(v.p); o.pos = TransformWorldToHClip(r); o.uv = v.uv; o.c = v.c; o.rp = r; return o; }
    float H(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
    float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
    float F(float2 p) { return N(p) * .5 + N(p * 2.1 + 3) * .28 + N(p * 4.3 + 9) * .22; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent-10" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend [_Src] [_Dst] ZWrite Off Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2
            HLSLPROGRAM
            float4 Frag(V i) : SV_Target
            {
                if (_Fx.x < .5) // 雲光：加亮，雜訊模擬雲層內部的厚薄
                {
                    float2 q = i.uv * 2 - 1; float r = length(q); float2 k = i.uv * float2(6, 9) + _Fx.zz; k += (float2(F(k * .7 + 5), F(k * .7 + 11)) - .5) * 2.2; float cl = F(k); float a = pow(saturate(1 - r), 1.9) * (.18 + 1.2 * smoothstep(.28, .78, cl)) * smoothstep(0, .28, i.uv.y); return float4(_FxCol.rgb * a * _Fx.y, 0);
                }
                if (_Fx.x < 1.5) // 主幹
                {
                    float x = abs(i.uv.x * 2 - 1); float a = exp(-x * x * 14) + .10 * (1 - x) * (1 - x); return float4(_FxCol.rgb * a * i.c.a * _Fx.y, 0);
                }
                float3 d = normalize(i.rp); float th = degrees(acos(clamp(dot(d, _FxDir.xyz), -1, 1))); // 與反日點的夾角
                float3 e = (th - float3(42.25, 41.55, 40.75)) / float3(.62, .60, .66); float3 c = exp(-e * e); c.r += .16 * exp(-pow((th - 40.35) / .5, 2)); c += .10 * smoothstep(43, 40.5, th) * smoothstep(20, 40, th);
                float3 e2 = (th - float3(50.6, 51.9, 53.2)) / float3(1.1, 1.1, 1.2); c += exp(-e2 * e2) * .24; float az = atan2(d.x, d.z); float v = .60 + .55 * F(float2(az * 3.1 + 4, d.y * 4 + 2));
                return float4(c * _FxCol.rgb * _Fx.y * v * smoothstep(-.02, .015, d.y + .012), 0);
            }
            ENDHLSL }
    }
}
