// 木筏周圍的水面貼花：Foam = 拍打產生的泡沫；SimulationMask = 木筏底下浪高衰減。
Shader "OceanRaft/RaftWaterDecal"
{
    Properties
    {
        [HideInInspector] _AffectDeformation("", Float) = 0
        [HideInInspector] _AffectFoam("", Float) = 1
        [HideInInspector] _AffectSimulationMask("", Float) = 1
        [HideInInspector] _AffectLargeCurrent("", Float) = 0
        [HideInInspector] _AffectRipplesCurrent("", Float) = 0
        _Region("Region Size", Float) = 24
        _Half("Raft Half Size", Vector) = (3, 4, 0, 0)
        _Slap("Slap", Float) = 0.3
        _Side("Side Bias", Vector) = (0, 0, 0, 0)
        _Phase("Phase", Float) = 0
        _Calm("Calm", Vector) = (0.9, 0.3, 0.6, 0)
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11 vulkan metal
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    float _Region, _Slap, _Phase; float4 _Half, _Side, _Calm;
    struct V2F { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
    V2F Vert(uint id : SV_VertexID) { V2F o; o.pos = GetFullScreenTriangleVertexPosition(id); o.uv = GetFullScreenTriangleTexCoord(id); return o; }
    float H(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
    float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
    float2 Pos(float2 uv) { return (uv.yx - 0.5) * _Region; }
    float Box(float2 p) { float2 q = abs(p) - _Half.xy + .25; return length(max(q, 0)) + min(max(q.x, q.y), 0) - .25; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "ShaderGraphTargetId" = "WaterDecalSubTarget" }
        Pass
        {
            Name "Foam"
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            float4 Frag(V2F i) : SV_Target
            {
                float2 p = Pos(i.uv); float d = Box(p);
                float n = N(p * 1.6 + float2(_Phase * .35, -_Phase * .22)), n2 = N(p * 5.2 - float2(_Phase * .6, _Phase * .3)), n3 = N(p * .7 + _Phase * .11);
                float side = saturate(.55 + dot(normalize(p + 1e-4), _Side.xy) * .7 + (n3 - .5) * 1.1);
                float ring = smoothstep(.35 + 1.5 * n * n + .7 * _Slap * n3, .0, d) * smoothstep(-1.1, -.15, d);
                float burst = smoothstep(.30, .72, n * .5 + n2 * .45 + _Slap * .22);
                float s = ring * burst * side * (.26 + _Slap * .8);
                return float4(0, saturate(s * .30), saturate(s * .34), 0); // 圖集格式為 SNorm，上限為 1
            }
            ENDHLSL
        }
        Pass
        {
            Name "SimulationMask"
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            float4 Frag(V2F i) : SV_Target
            {
                float d = Box(Pos(i.uv));
                float wide = smoothstep(-.4, 6.5, d), near = smoothstep(-.6, 1.6, d);
                return float4(lerp(_Calm.x, 1, wide), lerp(_Calm.y, 1, wide), lerp(_Calm.z, 1, near), 1);
            }
            ENDHLSL
        }
    }
}
