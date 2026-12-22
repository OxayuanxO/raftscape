// 自發光粒子（火星、螢光點）。顏色乘上物理亮度與曝光。
Shader "OceanRaft/Glow"
{
    Properties { _Color("Color", Color) = (1,1,1,1)  _Nits("Nits", Float) = 10 }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+30" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One One ZWrite Off Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            float4 _Color; float _Nits;
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 pos : SV_Position; float2 uv : TEXCOORD0; float4 c : COLOR; };
            V Vert(A v) { V o; o.pos = TransformWorldToHClip(TransformObjectToWorld(v.p)); o.uv = v.uv; o.c = v.c; return o; }
            float4 Frag(V i) : SV_Target { float2 q = i.uv * 2 - 1; float a = saturate(1 - dot(q, q)); return float4(_Color.rgb * i.c.rgb * (a * i.c.a * _Nits * GetCurrentExposureMultiplier()), 0); }
            ENDHLSL }
    }
}
