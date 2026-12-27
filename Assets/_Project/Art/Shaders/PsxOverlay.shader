Shader "Cuidacoches/PSX/ScreenOverlay"
{
    Properties
    {
        [Header(PSX Pixelation)]
        _PixelSize ("Pixel Size", Range(0, 16)) = 4
        _Levels ("Posterize Levels", Range(1, 100)) = 20.3
        _Gamma ("Gamma (Input, Output)", Vector) = (0.33, 5.35, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "PsxOverlay"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _PixelSize;
            float _Levels;
            float4 _Gamma;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord.xy;
                float pixelSize = max(_PixelSize, 0.0);
                if (pixelSize > 0.0)
                {
                    float2 texSize = _BlitTexture_TexelSize.zw;
                    float2 pixelCount = texSize / pixelSize;
                    uv = floor(uv * pixelCount) / pixelCount;
                }

                half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);

                float3 rgb = max(color.rgb, 0.0);
                rgb = pow(rgb, max(_Gamma.x, 0.001));

                float greyscale = max(rgb.r, max(rgb.g, rgb.b));
                float levels = max(_Levels, 0.001);
                float lower = floor(greyscale * levels) / levels;
                float higher = ceil(greyscale * levels) / levels;
                float level = abs(lower - greyscale) < abs(higher - greyscale) ? lower : higher;
                float adjustment = greyscale > 1e-6 ? level / greyscale : 0.0;

                rgb *= adjustment;
                rgb = pow(max(rgb, 0.0), max(_Gamma.y, 0.001));

                return half4(rgb, color.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
