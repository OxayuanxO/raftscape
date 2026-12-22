// 海鳥材質：翅膀在頂點著色器中沿翼展彎曲（肩關節＋腕關節），支援 GPU Instancing。
#ifndef BIRD_BEND
#define BIRD_BEND
UNITY_INSTANCING_BUFFER_START(BirdProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BirdPose)  // x 肩角 y 腕角（相對） z 外翼後掠 w 扭轉
    UNITY_DEFINE_INSTANCED_PROP(float4, _BirdShape) // x 肩寬 y 內翼長 z 關節柔軟度
UNITY_INSTANCING_BUFFER_END(BirdProps)

void BirdBend(inout float3 p, inout float3 n)
{
    float4 A = UNITY_ACCESS_INSTANCED_PROP(BirdProps, _BirdPose), S = UNITY_ACCESS_INSTANCED_PROP(BirdProps, _BirdShape);
    float side = p.x < 0 ? -1 : 1, X = abs(p.x) - S.x; if (X <= 0 || S.y <= 0) return;
    float o = S.z * log(1 + exp(min((X - S.y) / S.z, 40))), i = X - o, a1 = A.x, a2 = A.x + A.y, k = saturate(o / max(S.z * 2, 1e-4));
    float ang = lerp(a1, a2, k) * smoothstep(0, S.x * .6 + .01, X), y = p.y, nx = n.x * side;
    float2 c = float2(S.x + i * cos(a1) + o * cos(a2), i * sin(a1) + o * sin(a2));
    p.x = side * (c.x - y * sin(ang)); p.y = c.y + y * cos(ang) + A.w * p.z * saturate(X / (S.y * 2)); p.z -= o * A.z;
    n = float3(side * (nx * cos(ang) - n.y * sin(ang)), nx * sin(ang) + n.y * cos(ang), n.z);
}
#endif

#if !defined(HAVE_MESH_MODIFICATION) && defined(ATTRIBUTES_NEED_NORMAL)
#define BIRD_HAS_N 1
#endif
#ifndef HAVE_MESH_MODIFICATION
#define HAVE_MESH_MODIFICATION
AttributesMesh ApplyMeshModification(AttributesMesh input, float3 timeParameters)
{
    float3 n = float3(0, 1, 0);
#ifdef BIRD_HAS_N
    n = input.normalOS;
#endif
    BirdBend(input.positionOS, n);
#ifdef BIRD_HAS_N
    input.normalOS = n;
#endif
    return input;
}
#endif

#define GetSurfaceAndBuiltinData BirdBaseSurface
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
#undef GetSurfaceAndBuiltinData
#ifndef BIRD_LIT_DATA
#define BIRD_LIT_DATA
void GetSurfaceAndBuiltinData(FragInputs input, float3 V, inout PositionInputs posInput, out SurfaceData surfaceData, out BuiltinData builtinData RAY_TRACING_OPTIONAL_PARAMETERS)
{
    BirdBaseSurface(input, V, posInput, surfaceData, builtinData);
#if (SHADERPASS == SHADERPASS_GBUFFER) || (SHADERPASS == SHADERPASS_FORWARD)
    surfaceData.baseColor *= input.color.rgb;
#endif
}
#endif
