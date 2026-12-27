Texture2D<float4> SpriteTexture : register(t0, space2);
SamplerState SpriteSampler : register(s0, space2);

#define MAX_MASKS 8

cbuffer MsdfParams : register(b0, space3)
{
    float2 UnitRange;
    float DistanceBias;
    float Reserved;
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
    float2 TexCoord : TEXCOORD0;
    float4 Color : TEXCOORD1;
    float2 WorldPos : TEXCOORD2;
};

float median(float r, float g, float b)
{
    return max(min(r, g), min(max(r, g), b));
}

float sdRoundedBox(float2 p, float2 halfSize, float4 radii)
{
    float2 rPair = (p.x >= 0.0f) ? radii.xy : radii.zw;
    float r = (p.y < 0.0f) ? rPair.x : rPair.y;
    float2 q = abs(p) - halfSize + r;
    return min(max(q.x, q.y), 0.0f) + length(max(q, 0.0f)) - r;
}

float evalMaskCoverage(float2 worldPos, MaskEntry mask)
{
    float3 w = float3(worldPos, 1.0f);
    float2 p = float2(dot(w, mask.Row0.xyz), dot(w, mask.Row1.xyz));
    float2 halfSize = float2(mask.Row0.w, mask.Row1.w);
    float sd = sdRoundedBox(p, halfSize, mask.Radii) + mask.Params.y;
    float smoothness = mask.Params.x;

    if (smoothness <= 0.0f)
        return (sd <= 0.0f) ? 1.0f : 0.0f;

    float gradLen = max(length(float2(ddx(sd), ddy(sd))), 1e-5f);
    float pxDist = sd / gradLen;
    return clamp(0.5f - (pxDist / smoothness), 0.0f, 1.0f);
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
    float4 texel = SpriteTexture.Sample(SpriteSampler, input.TexCoord);
    float sd = median(texel.r, texel.g, texel.b);
    float2 screenTexSize = 1.0f / max(fwidth(input.TexCoord), float2(1e-6f, 1e-6f));
    float screenPxRange = max(0.5f * dot(UnitRange, screenTexSize), 1.0f);
    float screenPxDistance = screenPxRange * (sd - 0.5f + DistanceBias);
    float opacity = clamp(screenPxDistance + 0.5f, 0.0f, 1.0f);
    float maskAlpha = evalMaskStack(input.WorldPos);
    return float4(input.Color.rgb, input.Color.a * opacity * maskAlpha);
}
