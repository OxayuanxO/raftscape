// 以 HDRP LitData 為基礎，加上：逐件色差、日曬鹽漬、雨水潮濕、積水與雨點漣漪。
#define GetSurfaceAndBuiltinData BaseGetSurfaceAndBuiltinData
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
#undef GetSurfaceAndBuiltinData

#ifndef RAFT_LIT_DATA
#define RAFT_LIT_DATA

float4 _RaftWet;            // x 潮濕度  y 目前雨量  z 時間  w 鹽漬強度
float4x4 _RaftWorldToLocal; // 絕對世界座標 → 木筏本地座標

TEXTURE3D(_RaftSkyVis); SAMPLER(sampler_RaftSkyVis); float4 _RaftSkyMin, _RaftSkyInv, _RaftBounce, _RaftOvercast; // Min.w 啟用，Inv.w 門窗開啟程度
// 該位置朝某方向看得到多少天空（木筏本地座標）
float4 RaftSky(float3 pL, float3 nL)
{
    if (_RaftSkyMin.w < .5) return float4(0, 0, 0, 1);
    float3 q = (pL + nL * .078 - _RaftSkyMin.xyz) * _RaftSkyInv.xyz, e = min(q, 1 - q); float edge = saturate(min(e.x, min(e.y, e.z)) * 12);
    float4 s = SAMPLE_TEXTURE3D_LOD(_RaftSkyVis, sampler_RaftSkyVis, saturate(q), 0); s.xyz = s.xyz * 2 - 1;
    float3 c = abs(pL - float3(1.10, 1.15, -1.35)) - float3(1.49, 1.16, 1.24); if (max(c.x, max(c.y, c.z)) < 0) s *= _RaftSkyInv.w;
    return lerp(float4(0, 0, 0, 1), s, edge);
}

float RaftHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float2 RaftHash2(float2 p) { float n = RaftHash(p); return float2(n, RaftHash(p + n + 17.1)); }
float RaftNoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(RaftHash(i), RaftHash(i + float2(1, 0)), f.x), lerp(RaftHash(i + float2(0, 1)), RaftHash(i + float2(1, 1)), f.x), f.y);
}
float RaftFbm(float2 p) { return RaftNoise(p) * .55 + RaftNoise(p * 2.13 + 7.7) * .28 + RaftNoise(p * 4.31 + 3.1) * .17; }

// 雨點打在積水上的同心圓漣漪，回傳切線空間 xy 擾動
float2 RaftRipple(float2 uv, float t, float amount)
{
    float2 sum = 0;
    for (int k = 0; k < 2; k++)
    {
        float2 q = uv * (k == 0 ? 9.0 : 14.0) + k * 5.3, cell = floor(q), f = frac(q) - .5;
        float2 rnd = RaftHash2(cell + k * 31.7); float ph = frac(t * (.9 + rnd.x * .7) + rnd.y);
        float2 d = f - (rnd - .5) * .55; float r = length(d);
        float ring = sin((r - ph * .55) * 46.0) * smoothstep(.10, .0, abs(r - ph * .5)) * (1 - ph);
        sum += d / max(r, 1e-3) * ring * step(rnd.x, amount);
    }
    return sum;
}

void GetSurfaceAndBuiltinData(FragInputs input, float3 V, inout PositionInputs posInput, out SurfaceData surfaceData, out BuiltinData builtinData RAY_TRACING_OPTIONAL_PARAMETERS)
{
    BaseGetSurfaceAndBuiltinData(input, V, posInput, surfaceData, builtinData);
#if (SHADERPASS == SHADERPASS_GBUFFER) || (SHADERPASS == SHADERPASS_FORWARD)
    float4 vc = input.color;
    float3 pL = mul(_RaftWorldToLocal, float4(GetAbsolutePositionWS(posInput.positionWS), 1)).xyz;
    float3 nG = input.tangentToWorld[2]; float up = saturate(nG.y);
    surfaceData.baseColor *= vc.rgb * 1.16;

    // 日曬褪色與鹽漬：朝上、受曝露的木頭較灰白，邊緣帶鹽粒
    float expo = vc.a;
    float big = RaftFbm(pL.xz * 1.7 + pL.y * .6), fine = RaftFbm(pL.xz * 11.0 + pL.y * 9.0);
    float salt = _RaftWet.w * expo * smoothstep(.48, .86, big * .62 + fine * .45) * (.3 + .7 * up) * (1 - surfaceData.metallic);
    surfaceData.baseColor = lerp(surfaceData.baseColor, float3(.50, .49, .46), salt * .30);

    // 吃水線附近的水痕：越靠近海面越深、越濕
    float splash = saturate(1 - (pL.y + .42 + big * .16) / .30) * expo;
    float wet = saturate(_RaftWet.x * expo * (.42 + .58 * up) + splash * .92);
    float cover = saturate(wet * 1.5 - (1 - big) * .45);
    float porous = saturate(1 - surfaceData.perceptualSmoothness * 1.15) * (1 - surfaceData.metallic);
    surfaceData.baseColor *= lerp(1, .46, cover * porous);
    float puddle = smoothstep(.55, .70, big * .8 + _RaftWet.x * .28) * smoothstep(.90, .985, up) * _RaftWet.x * expo;
    surfaceData.perceptualSmoothness = lerp(surfaceData.perceptualSmoothness, max(surfaceData.perceptualSmoothness, .74), cover * .9);
    surfaceData.perceptualSmoothness = lerp(surfaceData.perceptualSmoothness, .955, puddle);
    surfaceData.normalWS = normalize(lerp(surfaceData.normalWS, nG, puddle * .9 + cover * .22));
    float3x3 w2l = (float3x3)_RaftWorldToLocal; float3 nL = normalize(mul(w2l, surfaceData.normalWS)); float4 sky = RaftSky(pL, normalize(mul(w2l, nG)));
    float vis = saturate(sky.w + dot(sky.xyz, nL)); float3 cb = abs(pL - float3(1.10, 1.15, -1.35)) - float3(1.49, 1.16, 1.24); bool cabin = max(cb.x, max(cb.y, cb.z)) < 0;
    builtinData.emissiveColor += _RaftBounce.rgb * surfaceData.baseColor * (1 - surfaceData.metallic) * (1 - vis) * (.55 - .45 * nL.y) * (cabin ? .16 * _RaftSkyInv.w : 1);
    vis += (1 - vis) * (cabin ? .045 + .11 * _RaftSkyInv.w : .32); // 甲板與牆面之間的反射光
    builtinData.emissiveColor += _RaftOvercast.rgb * surfaceData.baseColor * (1 - surfaceData.metallic * .6) * vis * surfaceData.ambientOcclusion * (.68 + .32 * nL.y);
    surfaceData.ambientOcclusion *= vis;
    float3 rL = mul(w2l, reflect(-V, surfaceData.normalWS)); surfaceData.specularOcclusion *= saturate((sky.w + dot(sky.xyz, rL) * 1.5) * 1.05);
    float rain = _RaftWet.y * expo;
    if (rain > .01 && up > .5)
    {
        float2 r = RaftRipple(pL.xz, _RaftWet.z, saturate(rain * 1.2)) * (.10 + .32 * puddle) * cover;
        surfaceData.normalWS = normalize(surfaceData.normalWS + float3(r.x, 0, r.y));
    }
#endif
}
#endif
