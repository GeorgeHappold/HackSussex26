// Low-poly water for URP. Uses the vertex colours from SimpleWater
// (dark troughs, light crests, crest foam), with your texture as detail,
// a sun sparkle and a light sky tint on angled/distant water.
Shader "Custom/LowPolyWater"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint (alpha = opacity)", Color) = (1, 1, 1, 1)
        _TextureStrength ("Texture Detail", Range(0, 1)) = 0.6
        _TextureBrightness ("Texture Brightness", Range(0.5, 6)) = 3
        _Smoothness ("Smoothness", Range(0, 1)) = 0.75
        _SpecularStrength ("Sun Sparkle", Range(0, 3)) = 1
        _FresnelColor ("Sky Tint", Color) = (0.72, 0.88, 1, 1)
        _FresnelPower ("Sky Tint Falloff", Range(0.5, 8)) = 4
        _FresnelStrength ("Sky Tint Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _TextureStrength;
                half _TextureBrightness;
                half _Smoothness;
                half _SpecularStrength;
                half4 _FresnelColor;
                half _FresnelPower;
                half _FresnelStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(p.positionCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Texture adds light/dark detail; the vertex colour decides the hue
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                half lum = dot(tex, half3(0.299, 0.587, 0.114));
                half detail = lerp(1.0, lum * _TextureBrightness, _TextureStrength);
                half3 albedo = IN.color.rgb * _BaseColor.rgb * detail;

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light light = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half atten = light.shadowAttenuation * light.distanceAttenuation;

                half NdotL = saturate(dot(N, light.direction));
                half3 diffuse = albedo * light.color * NdotL * atten;
                half3 ambient = albedo * SampleSH(N);

                float3 H = normalize(light.direction + V);
                half specPower = exp2(_Smoothness * 10.0 + 1.0);
                half spec = pow(saturate(dot(N, H)), specPower) * _SpecularStrength * atten;

                half fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower) * _FresnelStrength;

                half3 col = diffuse + ambient + light.color * spec;
                col = lerp(col, _FresnelColor.rgb, fresnel);
                col = MixFog(col, IN.fogFactor);

                return half4(col, _BaseColor.a * IN.color.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
