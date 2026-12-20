Shader "GoldTon/BorderlandsOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.015, 0.015, 0.015, 1)
        _Thickness ("Thickness (px)", Float) = 1.35
        _DepthThreshold ("Depth Threshold", Float) = 0.045
        _NormalThreshold ("Normal Threshold", Float) = 0.5
        _FadeStart ("Fade Start (m)", Float) = 42
        _FadeEnd ("Fade End (m)", Float) = 90
        _Strength ("Strength", Range(0, 1)) = 0.92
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
            float _FadeStart;
            float _FadeEnd;
            float _Strength;

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord.xy;
                float4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);

                // v2.31: Borderlands-style black ink outline — silhouette edges from depth jumps and crease lines
                // from normal discontinuities, faded with distance so the far hills stay readable.
                float2 texel = (_ScreenParams.zw - 1.0) * max(0.5, _Thickness);
                float eyeC = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                bool bgC = eyeC >= _ProjectionParams.z - 1.0;
                float3 nC = bgC ? float3(0.0, 1.0, 0.0) : SampleSceneNormals(uv);

                float edge = 0.0;
                float2 offsets[4] =
                {
                    float2(texel.x, 0.0), float2(-texel.x, 0.0),
                    float2(0.0, texel.y), float2(0.0, -texel.y)
                };

                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float2 uvn = clamp(uv + offsets[i], float2(0.001, 0.001), float2(0.999, 0.999));
                    float eyeN = LinearEyeDepth(SampleSceneDepth(uvn), _ZBufferParams);
                    bool bgN = eyeN >= _ProjectionParams.z - 1.0;
                    if (bgC != bgN)
                    {
                        edge = 1.0;
                        continue;
                    }

                    if (bgC && bgN)
                    {
                        continue;
                    }

                    float depthDiff = abs(eyeN - eyeC) / max(1.0, min(eyeC, eyeN));
                    if (depthDiff > _DepthThreshold)
                    {
                        edge = max(edge, 0.9);
                    }

                    float3 nN = SampleSceneNormals(uvn);
                    float normalDiff = 1.0 - saturate(dot(nC, nN));
                    if (normalDiff > _NormalThreshold)
                    {
                        edge = max(edge, 0.72);
                    }
                }

                float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, eyeC);
                float ink = saturate(edge * fade * _Strength);
                return float4(lerp(color.rgb, _OutlineColor.rgb, ink), color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
