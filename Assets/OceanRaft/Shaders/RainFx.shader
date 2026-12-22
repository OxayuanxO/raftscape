// 近距離雨絲（模式 0）、甲板水花（模式 1）、屋簷滴水（模式 2）。屋頂遮蔽以木筏本地座標逐滴判定，所以屋內是乾的。
Shader "OceanRaft/RainFx"
{
    Properties { _Mode("Mode", Float) = 0  _Box("Box", Vector) = (9,7,9,0)  _Width("Width", Float) = .0015  _Gain("Gain", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+40" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            float _Mode, _Width, _Gain; float4 _Box;
            float4 _RainOffset, _RainVel, _RainAmb, _RainP; // _RainP: x 雨量 y 滴水量 z 時間 w 閃電
            float4x4 _RaftWorldToLocal, _RaftLocalToWorld; float4 _RoofRect[2], _RoofH[2], _FirePos[8];
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 pos : SV_Position; float3 uv : TEXCOORD0; float4 c : COLOR; };
            float3 H3(float3 p) { p = frac(p * float3(.1031, .1030, .0973) * 7.13); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            bool Sheltered(float3 pL, float3 vL)
            {
                if (pL.x > -.44 && pL.x < 2.64 && pL.z > -2.64 && pL.z < -.06 && pL.y < 2.38) return true; // 房間內部：四面牆擋住斜雨
                for (int i = 0; i < 2; i++) { float y = _RoofH[i].x; if (pL.y > y) continue; float3 q = pL - vL * ((pL.y - y) / min(vL.y, -.1)); if (q.x > _RoofRect[i].x && q.z > _RoofRect[i].y && q.x < _RoofRect[i].z && q.z < _RoofRect[i].w) return true; }
                return false;
            }
            float3 Lit(float3 pAbs)
            {
                float3 c = _RainAmb.rgb; float f = 0; for (int i = 0; i < 8; i++) { float3 d = _FirePos[i].xyz - pAbs; f += _FirePos[i].w / max(dot(d, d), .35); }
                return c + float3(1, .50, .17) * (f * .016 * GetCurrentExposureMultiplier()) + _RainP.w * float3(.8, .88, 1);
            }
            V Kill() { V o; o.pos = float4(0, 0, -5, 1); o.uv = 0; o.c = 0; return o; }
            V Vert(A v)
            {
                V o; float3 cam = _WorldSpaceCameraPos; float3 vL = mul((float3x3)_RaftWorldToLocal, _RainVel.xyz); float pix = 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                if (_Mode < .5)
                {
                    if (v.c.a > _RainP.x) return Kill();
                    float3 r = (frac((v.p * _Box.xyz + _RainOffset.xyz - cam) / _Box.xyz + .5) - .5) * _Box.xyz, pAbs = r + cam;
                    if (Sheltered(mul(_RaftWorldToLocal, float4(pAbs, 1)).xyz, vL)) return Kill();
                    float dist = length(r); float3 dir = normalize(_RainVel.xyz), side = normalize(cross(dir, r / max(dist, .01)));
                    float len = _RainVel.w * (.7 + .6 * v.c.r), w = max(_Width, dist * pix * .75); float a = saturate(_Width / w * 1.35);
                    a *= smoothstep(.20, .9, dist) * (1 - smoothstep(.36, .5, max(abs(r.x) / _Box.x, abs(r.z) / _Box.z)));
                    float3 q = r - dir * len * v.uv.y + side * w * (v.uv.x - .5) * 2; o.pos = TransformWorldToHClip(q); o.uv = float3(v.uv, 0); o.c = float4(Lit(pAbs), a * _Gain); return o;
                }
                if (_Mode < 1.5)
                {
                    float k = _RainP.z / .24 + v.p.x * 17.0, ph = frac(k); float3 h = H3(float3(v.p.yz * 91.7, floor(k) * .731)); if (v.c.a > _RainP.x * 1.1) return Kill();
                    float3 pL = float3(lerp(-2.95, 2.95, h.x), .014, lerp(-3.95, 3.95, h.y)); bool roof = false;
                    for (int i = 0; i < 2; i++) if (pL.x > _RoofRect[i].x && pL.z > _RoofRect[i].y && pL.x < _RoofRect[i].z && pL.z < _RoofRect[i].w) { pL.y = lerp(_RoofH[i].y, _RoofH[i].z, (pL.z - _RoofRect[i].y) / (_RoofRect[i].w - _RoofRect[i].y)) + .02; roof = true; break; }
                    if (!roof && Sheltered(pL, vL)) return Kill();
                    float3 pAbs = mul(_RaftLocalToWorld, float4(pL, 1)).xyz, r = pAbs - cam; float dist = length(r); float s = (.010 + .018 * h.z) * (.45 + ph * .9); s = max(s, dist * pix * .8);
                    float3 side = normalize(cross(float3(0, 1, 0), r)); float3 q = r + side * s * (v.uv.x - .5) * 2 + float3(0, 1, 0) * s * 1.7 * v.uv.y; o.pos = TransformWorldToHClip(q); o.uv = float3(v.uv, ph + 1); o.c = float4(Lit(pAbs), (1 - ph) * .75 * _Gain * (1 - smoothstep(9, 16, dist))); return o;
                }
                {
                    float per = lerp(.45, 3.2, v.c.g) / max(_RainP.y, .12), t = frac(_RainP.z / per + v.c.r) * per; float hang = .22, f = max(0, t - hang); float y = v.p.y - 4.9 * f * f; if (y < -.3 || v.c.b > _RainP.y * 1.25) return Kill();
                    float3 pAbs = mul(_RaftLocalToWorld, float4(v.p.x, y, v.p.z, 1)).xyz + float3(_RainVel.x, 0, _RainVel.z) * f * f * .25, r = pAbs - cam; float dist = length(r); float w = max(.0019 * saturate(t / hang + .3), dist * pix * .7), len = max(.006, 9.8 * f * .013);
                    float3 side = normalize(cross(float3(0, 1, 0), r)); float3 q = r + side * w * (v.uv.x - .5) * 2 + float3(0, len * v.uv.y, 0); o.pos = TransformWorldToHClip(q); o.uv = float3(v.uv, 0); o.c = float4(Lit(pAbs) * .85, saturate(.0019 / w * 1.6) * .60 * smoothstep(.35, 1.3, dist)); return o;
                }
            }
            float4 Frag(V i) : SV_Target
            {
                float x = i.uv.x * 2 - 1, a;
                if (i.uv.z < 1) a = (1 - x * x) * smoothstep(0, .12, i.uv.y) * smoothstep(1, .35, i.uv.y);
                else { float ph = i.uv.z - 1; float y = i.uv.y; float arc = 1.5 * abs(x) * (1.15 - abs(x)) + .25; float d = abs(y - arc * (1 - ph * .35)); a = smoothstep(.26, .02, d) * smoothstep(1, .75, abs(x)) * (.55 + .45 * sin(x * 13 + ph * 3)); a += smoothstep(.35, 0, length(float2(x, y * 1.8 - .12))) * .8; }
                a = saturate(a * i.c.a); return float4(i.c.rgb * a, a * .55);
            }
            ENDHLSL }
    }
}
