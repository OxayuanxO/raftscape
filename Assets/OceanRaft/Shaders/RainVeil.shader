// 遠方的雨幕與環繞鏡頭的雨層。圓柱面，顏色由 C# 依當下天色給定（已含曝光）。
Shader "OceanRaft/RainVeil"
{
    Properties { _Veil("R H Alpha Tile", Vector) = (12,14,.3,700)  _Arc("Dir Width Bottom Soft", Vector) = (0,10,-1,0)  _Flow("Speed Slant Stretch Far", Vector) = (9,.1,1.2,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+20" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            float4 _Veil, _Arc, _Flow, _VeilCol, _RainP;
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_Position; float3 uv : TEXCOORD0; };
            float H(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float N(float2 p, float wrap) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); float x0 = fmod(i.x + wrap * 8, wrap), x1 = fmod(i.x + 1 + wrap * 8, wrap); return lerp(lerp(H(float2(x0, i.y)), H(float2(x1, i.y)), f.x), lerp(H(float2(x0, i.y + 1)), H(float2(x1, i.y + 1)), f.x), f.y); }
            V Vert(A v) { V o; float3 cam = _WorldSpaceCameraPos; float y = _Flow.w > .5 ? _Arc.z + v.p.y * _Veil.y : cam.y + (v.p.y - .42) * _Veil.y; o.pos = TransformWorldToHClip(float3(v.p.x * _Veil.x, y - cam.y, v.p.z * _Veil.x)); o.uv = float3(v.uv, y); return o; }
            float4 Frag(V i) : SV_Target
            {
                float t = _RainP.z, u = i.uv.x + i.uv.z * _Flow.y / (6.2832 * _Veil.x), y = i.uv.z; float a;
                if (_Flow.w < .5)
                {
                    float s1 = N(float2(u * _Veil.w, (y + t * _Flow.x) / _Flow.z), _Veil.w), s2 = N(float2(u * _Veil.w * .5 + 31, (y + t * _Flow.x * .9) / (_Flow.z * 1.7)), _Veil.w * .5); float gust = N(float2(u * 12, y * .06 + t * .35), 12);
                    a = smoothstep(.60, .98, s1) * .8 + smoothstep(.62, 1, s2) * .6; a *= (.45 + 1.0 * gust) * smoothstep(0, .2, i.uv.y) * smoothstep(1, .75, i.uv.y);
                }
                else
                {
                    float ang = abs(fmod(i.uv.x * 6.2832 - _Arc.x + 9.4248 + 6.2832, 6.2832) - 3.1416); float edge = 1 - smoothstep(_Arc.y * .45, _Arc.y, ang + (N(float2(u * 24, 3), 24) - .5) * .35);
                    float big = N(float2(u * 60, 1.5 + t * .010), 60), mid = N(float2(u * 210, y * .0012 + t * .03), 210), fine = N(float2(u * _Veil.w, y * .004 + t * .25), _Veil.w);
                    a = edge * (.45 + .60 * big + .34 * mid + .16 * fine) * smoothstep(1, .35, i.uv.y) * lerp(1, .72, smoothstep(0, .25, i.uv.y));
                }
                a = saturate(a * _Veil.z); return float4(_VeilCol.rgb * a, a * _VeilCol.a);
            }
            ENDHLSL }
    }
}
