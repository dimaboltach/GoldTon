Shader "GoldTon/BorderlandsOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)
        _Thickness ("Thickness (px at 1080p)", Float) = 1
        _DepthThreshold ("Depth Threshold", Float) = 0.045
        _NormalThreshold ("Normal Threshold", Float) = 0.62
        _NormalFadeStart ("Normal Fade Start (m)", Float) = 6
        _NormalFadeEnd ("Normal Fade End (m)", Float) = 20
        _FadeStart ("Fade Start (m)", Float) = 42
        _FadeEnd ("Fade End (m)", Float) = 90
        _Strength ("Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "BorderlandsOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _OutlineColor;
            float _Thickness;
            float _DepthThreshold;
            float _NormalThreshold;
            float _NormalFadeStart;
            float _NormalFadeEnd;
            float _FadeStart;
            float _FadeEnd;
            float _Strength;

            // v2.32: pixel-exact 8-neighbour taps. The previous pass sampled at fractional 1.6 px offsets with
            // point-filtered depth, so every tap actually jumped 2 texels and lines changed thickness and
            // shimmered while the camera moved. Load* reads exact texels, which keeps the ink crisp and stable.
            static const int2 kNeighbours[8] =
            {
                int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1),
                int2(1, 1), int2(1, -1), int2(-1, 1), int2(-1, -1)
            };

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord.xy;
                float4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);

                int2 maxPixel = int2(_CameraDepthTexture_TexelSize.zw) - 1;
                int2 center = clamp(int2(input.positionCS.xy), int2(0, 0), maxPixel);

                float eyeC = LinearEyeDepth(LoadSceneDepth((uint2)center), _ZBufferParams);
                bool bgC = eyeC >= _ProjectionParams.z - 1.0;
                float ink = 0.0;

                if (!bgC)
                {
                    float3 nC = normalize(LoadSceneNormals((uint2)center));
                    float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, eyeC);
                    float normalFade = 1.0 - smoothstep(_NormalFadeStart, _NormalFadeEnd, eyeC);

                    // Integer radius in pixels (1080p-relative) so the line keeps the same width from frame to frame.
                    int radius = max(1, (int)round(_Thickness * max(1.0, _ScreenParams.y / 1080.0)));

                    // Silhouette / depth-jump contour: draw ink ONLY on the nearer surface, never on the sky or the
                    // far surface behind it. That gives one crisp inner contour instead of a soft double halo.
                    float depthEdge = 0.0;
                    float creaseDiff = 0.0;
                    [unroll]
                    for (int i = 0; i < 8; i++)
                    {
                        int2 p = clamp(center + kNeighbours[i] * radius, int2(0, 0), maxPixel);
                        float eyeN = LinearEyeDepth(LoadSceneDepth((uint2)p), _ZBufferParams);
                        float rel = (eyeN - eyeC) / max(1.0, eyeC);
                        depthEdge = max(depthEdge, step(_DepthThreshold, rel));

                        if (i < 4)
                        {
                            float valid = 1.0 - step(_ProjectionParams.z - 1.0, eyeN);
                            float3 nN = normalize(LoadSceneNormals((uint2)p));
                            float diff = (1.0 - saturate(dot(nC, nN))) * valid;
                            creaseDiff = max(creaseDiff, diff);
                        }
                    }

                    // Normal creases (folds, corners, clamped edges) fade out with distance: without this, every
                    // grass blade and thin leaf in the mid-ground turned into a black scribble.
                    float creaseEdge = step(_NormalThreshold, creaseDiff) * normalFade;
                    float edge = max(depthEdge, creaseEdge);
                    ink = saturate(edge * fade * _Strength);
                }

                return float4(lerp(color.rgb, _OutlineColor.rgb, ink), color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
