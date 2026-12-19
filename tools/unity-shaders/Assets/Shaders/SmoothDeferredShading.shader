// Modomium: Valheim's deferred lighting without colour banding.
//
// Derived from Unity's built-in shaders Internal-DeferredShading.shader and
// UnityStandardBRDF.cginc (BRDF2_Unity_PBS), Copyright (c) 2016 Unity Technologies,
// released under the MIT licence; see THIRD-PARTY-NOTICES.md at the repository root
// for the licence text. Modified as described below: lighting rewritten to match
// Valheim's toon shading, with a smooth ramp instead of a stepped one.
//
// Replica of ToonDeferredShading2017 (Valheim's deferred lighting shader, which replaces
// Hidden/Internal-DeferredShading in the GraphicsSettings), read from its compiled GLSL
// (26 lighting variants + LDR decode pass):
//   - same passes, render states, keywords and variants as Unity's standard shader;
//   - position, attenuation, cookies, shadows and fade: UnityDeferredCalculateLightParams (unchanged);
//   - specular: simplified GGX from BRDF2_Unity_PBS (linear space), no indirect term;
//   - colour = (albedo + specular x specular colour) x light colour x ramp(NdotL) x 1.1.
// Only intended difference: the stepped ramp on NdotL (colour bands) is replaced by
// SmoothRamp, continuous and increasing, with the same average brightness per step.

Shader "Hidden/Modomium/SmoothDeferredShading" {
Properties {
    _LightTexture0 ("", any) = "" {}
    _LightTextureB0 ("", 2D) = "" {}
    _ShadowMapTexture ("", any) = "" {}
    _SrcBlend ("", Float) = 1
    _DstBlend ("", Float) = 1
}
SubShader {

// Pass 1: lighting (LDR: subtractive ARGB8 buffer exp2(-c); HDR: floating-point addition)
Pass {
    ZWrite Off
    Blend [_SrcBlend] [_DstBlend]

CGPROGRAM
#pragma target 3.0
#pragma vertex vert_deferred
#pragma fragment frag
#pragma multi_compile_lightpass
#pragma multi_compile ___ UNITY_HDR_ON

#pragma exclude_renderers nomrt

#include "UnityCG.cginc"
#include "UnityDeferredLibrary.cginc"
#include "UnityPBSLighting.cginc"
#include "UnityStandardUtils.cginc"
#include "UnityGBuffer.cginc"
#include "UnityStandardBRDF.cginc"

sampler2D _CameraGBufferTexture0;
sampler2D _CameraGBufferTexture1;
sampler2D _CameraGBufferTexture2;

// Replaces the vanilla ramp: smoothstep of width 0.05 at NdotL thresholds 0 / 0.2 / 0.4 / 0.6 / 0.8 / 0.9,
// steps 0 -> 0.1 -> 0.3 -> 0.5 -> 0.7 -> 0.9 -> 1.1 (reached from NdotL = 0.95).
// Here: a polyline through the centre of each step, (0.125, 0.1) (0.325, 0.3) ... (0.875, 0.9)
// (0.975, 1.1), starting at (0, 0) and capped at 1.1: the average over each step stays the vanilla
// one (difference <= 0.013, except the 0 -> 0.05 fade of the terminator, which is softened). Increasing
// slopes (0.8, 1, 4/3, 2) up to the cap: the polyline is the max of the four lines.
float SmoothRamp(float ndotl)
{
    float x = saturate(ndotl);
    float y = max(max(0.8 * x, x - 0.025), max((4.0 * x - 0.8) / 3.0, 2.0 * x - 0.85));
    return min(y, 1.1);
}

half4 CalculateLight (unity_v2f_deferred i)
{
    float3 wpos;
    float2 uv;
    float atten, fadeDist;
    half3 lightDir;
    UnityDeferredCalculateLightParams (i, wpos, uv, lightDir, atten, fadeDist);

    half3 lightColor = _LightColor.rgb * atten;

    // G-buffer
    half4 gbuffer0 = tex2D (_CameraGBufferTexture0, uv);
    half4 gbuffer1 = tex2D (_CameraGBufferTexture1, uv);
    half4 gbuffer2 = tex2D (_CameraGBufferTexture2, uv);
    UnityStandardData data = UnityStandardDataFromGbuffer(gbuffer0, gbuffer1, gbuffer2);

    float3 viewDir = -normalize(wpos - _WorldSpaceCameraPos);
    float3 normal = data.normalWorld;

    // Specular: BRDF2_Unity_PBS, GGX branch in linear space (as in vanilla)
    float3 halfDir = Unity_SafeNormalize (float3(lightDir) + viewDir);
    float nl = saturate(dot(normal, lightDir));
    float nh = saturate(dot(normal, halfDir));
    float lh = saturate(dot(lightDir, halfDir));

    float perceptualRoughness = SmoothnessToPerceptualRoughness (data.smoothness);
    float roughness = PerceptualRoughnessToRoughness(perceptualRoughness);
    float a2 = roughness * roughness;
    float d = nh * nh * (a2 - 1.f) + 1.00001f;
    float specularTerm = a2 / (max(0.1f, lh * lh) * (roughness + 0.5f) * (d * d) * 4);

    // Ramp (the only change), then vanilla's 1.1 gain
    float ramp = SmoothRamp(nl) * 1.1;

    half3 color = (data.diffuseColor + specularTerm * data.specularColor) * lightColor * ramp;
    return half4(color, 1);
}

#ifdef UNITY_HDR_ON
half4
#else
fixed4
#endif
frag (unity_v2f_deferred i) : SV_Target
{
    half4 c = CalculateLight(i);
    #ifdef UNITY_HDR_ON
    return c;
    #else
    return exp2(-c);
    #endif
}

ENDCG
}


// Pass 2: final decode, only without HDR (logarithmic buffer -> main target)
Pass {
    ZTest Always Cull Off ZWrite Off
    Stencil {
        ref [_StencilNonBackground]
        readmask [_StencilNonBackground]
        // With comp alone, only the front-face state would be applied (case 583207)
        compback equal
        compfront equal
    }

CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#pragma exclude_renderers nomrt

#include "UnityCG.cginc"

sampler2D _LightBuffer;
struct v2f {
    float4 vertex : SV_POSITION;
    float2 texcoord : TEXCOORD0;
};

v2f vert (float4 vertex : POSITION, float2 texcoord : TEXCOORD0)
{
    v2f o;
    o.vertex = UnityObjectToClipPos(vertex);
    o.texcoord = texcoord.xy;
#ifdef UNITY_SINGLE_PASS_STEREO
    o.texcoord = TransformStereoScreenSpaceTex(o.texcoord, 1.0f);
#endif
    return o;
}

fixed4 frag (v2f i) : SV_Target
{
    return -log2(tex2D(_LightBuffer, i.texcoord));
}
ENDCG
}

}
Fallback Off
}
