#define MAX_MASKS 8

cbuffer EdgeEffectParams : register(b0, space3)
{
    float4 Row0;            // (M11, M21, CenteredM31, HalfWidth)
    float4 Row1;            // (M12, M22, CenteredM32, HalfHeight)
    float4 EffectRadii;     // (TopRight, BottomRight, TopLeft, BottomLeft)
    float4 HollowRadii;     // (TopRight, BottomRight, TopLeft, BottomLeft)
    float4 OffsetAndParams; // (OffsetX, OffsetY, Radius, Smoothness)
    float4 Flags;           // (Hollow, IsGlow, Reserved0, Reserved1)
};

struct MaskEntry
{
    float4 Row0;   // (M11, M21, CenteredM31, HalfWidth)
    float4 Row1;   // (M12, M22, CenteredM32, HalfHeight)
    float4 Radii;  // (TopRight, BottomRight, TopLeft, BottomLeft)
    float4 Params; // (Smoothness, Inset, Reserved0, Reserved1)
};

cbuffer MaskStackParams : register(b1, space3)
{
    float4 MaskMeta; // x = MaskCount
    MaskEntry Masks[MAX_MASKS];
};

struct FragmentInput
{
    float4 Position : SV_Position;
    float2 WorldPos : TEXCOORD0;
    float4 Color : TEXCOORD1;
};

float sdRoundedBox(float2 p, float2 halfSize, float4 radii)
{
    float2 rPair = (p.x >= 0.0f) ? radii.xy : radii.zw;
    float r = (p.y < 0.0f) ? rPair.x : rPair.y;
    float2 q = abs(p) - halfSize + r;
    return min(max(q.x, q.y), 0.0f) + length(max(q, 0.0f)) - r;
}

float evalEdgeCoverage(float sd, float smoothness)
{
    if (smoothness <= 0.0f)
        return (sd <= 0.0f) ? 1.0f : 0.0f;

    float gradLen = max(length(float2(ddx(sd), ddy(sd))), 1e-5f);
    float pxDist = sd / gradLen;
    return clamp(0.5f - (pxDist / smoothness), 0.0f, 1.0f);
}

float evalMaskCoverage(float2 worldPos, MaskEntry mask)
{
    float3 w = float3(worldPos, 1.0f);
    float2 p = float2(dot(w, mask.Row0.xyz), dot(w, mask.Row1.xyz));
    float2 halfSize = float2(mask.Row0.w, mask.Row1.w);
    float sd = sdRoundedBox(p, halfSize, mask.Radii) + mask.Params.y;
    return evalEdgeCoverage(sd, mask.Params.x);
}

float evalMaskStack(float2 worldPos)
{
    int count = (int)(MaskMeta.x + 0.5f);
    float coverage = 1.0f;

    [unroll]
    for (int i = 0; i < MAX_MASKS; i++)
    {
        if (i < count)
            coverage *= evalMaskCoverage(worldPos, Masks[i]);
    }

    return coverage;
}

float4 main(FragmentInput input) : SV_Target0
{
    float3 w = float3(input.WorldPos, 1.0f);
    float2 p = float2(dot(w, Row0.xyz), dot(w, Row1.xyz));
    float2 halfSize = float2(Row0.w, Row1.w);

    float2 pEffect = p - OffsetAndParams.xy;
    float radius = max(OffsetAndParams.z, 1e-5f);
    float smoothness = OffsetAndParams.w;

    float sdEffect = sdRoundedBox(pEffect, halfSize, EffectRadii);
    float u = clamp(sdEffect / radius, 0.0f, 1.0f);

    // Windowed Gaussian decay over [0, radius] reaching strictly 0 at u = 1.
    const float edgeMin = 0.0111089965f; // exp(-4.5)
    float falloff = (exp(-4.5f * u * u) - edgeMin) / (1.0f - edgeMin);

    if (Flags.x >= 0.5f)
    {
        float sdContainer = sdRoundedBox(p, halfSize, HollowRadii);
        float interiorCoverage = evalEdgeCoverage(sdContainer, smoothness);
        falloff *= (1.0f - interiorCoverage);
    }

    float maskAlpha = evalMaskStack(input.WorldPos);
    return float4(input.Color.rgb, input.Color.a * falloff * maskAlpha);
}
