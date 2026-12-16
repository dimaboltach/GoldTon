Shader "GoldTon/ShadowOnly"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (0.35, 0.35, 0.35, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        // Only the shadow caster pass: the object is invisible to the camera but casts a real shadow.
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }

    Fallback Off
}
