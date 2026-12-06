// Cartoon / toon post-process for URP (Unity 2022.2+ / Unity 6)
// Use with: Renderer Data -> Add Renderer Feature -> Full Screen Pass Renderer Feature
// Requirements on the feature: Color + Depth + Normal
Shader "Custom/ToonPostProcess"
{
    Properties
    {
        [Header(Color Banding)]
        _Bands ("Shading Bands", Range(2, 12)) = 4
        _BandStrength ("Band Strength", Range(0, 1)) = 1
        _Saturation ("Saturation", Range(0, 2)) = 1.25

        [Header(Outlines)]
        _OutlineColor ("Outline Color", Color) = (0.05, 0.03, 0.08, 1)
        _OutlineThickness ("Outline Thickness (px)", Range(0.5, 4)) = 1.5
        _DepthThreshold ("Depth Sensitivity", Range(0.001, 0.5)) = 0.08
        _NormalThreshold ("Normal Sensitivity", Range(0.05, 2)) = 0.5
        _OutlineFadeDistance ("Outline Fade Distance", Float) = 60
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "ToonPost"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float  _Bands;
            float  _BandStrength;
            float  _Saturation;
            float4 _OutlineColor;
            float  _OutlineThickness;
            float  _DepthThreshold;
            float  _NormalThreshold;
            float  _OutlineFadeDistance;

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                // ---------- color banding (cel shading look) ----------
                float lum  = Luminance(col);
                float qLum = floor(lum * _Bands + 0.5) / _Bands;           // snap brightness to bands
                float3 banded = col * (qLum / max(lum, 1e-4));             // keep hue, change brightness
                col = lerp(col, banded, _BandStrength);

                // saturation boost
                float grey = Luminance(col);
                col = lerp(grey.xxx, col, _Saturation);

                // ---------- outlines (Roberts cross on depth + normals) ----------
                float2 t = _ScreenSize.zw * _OutlineThickness;

                float2 uv0 = uv + float2(-t.x, -t.y);
                float2 uv1 = uv + float2( t.x,  t.y);
                float2 uv2 = uv + float2( t.x, -t.y);
                float2 uv3 = uv + float2(-t.x,  t.y);

                float d0 = EyeDepth(uv0);
                float d1 = EyeDepth(uv1);
                float d2 = EyeDepth(uv2);
                float d3 = EyeDepth(uv3);
                float centerDepth = EyeDepth(uv);

                // relative depth difference so far objects don't get thick lines
                float depthEdge = sqrt(pow(d1 - d0, 2) + pow(d3 - d2, 2)) / max(centerDepth, 1e-3);

                float3 n0 = SampleSceneNormals(uv0);
                float3 n1 = SampleSceneNormals(uv1);
                float3 n2 = SampleSceneNormals(uv2);
                float3 n3 = SampleSceneNormals(uv3);
                float normalEdge = sqrt(dot(n1 - n0, n1 - n0) + dot(n3 - n2, n3 - n2));

                float edge = max(
                    smoothstep(_DepthThreshold, _DepthThreshold * 1.5, depthEdge),
                    smoothstep(_NormalThreshold, _NormalThreshold * 1.2, normalEdge)
                );

                // fade outlines out in the distance
                edge *= saturate(1.0 - centerDepth / max(_OutlineFadeDistance, 1e-3));

                col = lerp(col, _OutlineColor.rgb, edge * _OutlineColor.a);

                return float4(col, 1);
            }
            ENDHLSL
        }
    }
}
