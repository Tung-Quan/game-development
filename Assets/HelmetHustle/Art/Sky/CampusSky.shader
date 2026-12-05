// Campus sky: a gradient sky with a sun disk, a warm glow around the sun near the horizon and
// drifting procedural clouds. CampusWeather drives every colour from the round's time of day and
// the weather, so this shader holds no time-of-day logic of its own.
Shader "HelmetHustle/CampusSky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.20, 0.45, 0.86, 1)
        _HorizonColor ("Horizon", Color) = (0.70, 0.83, 0.96, 1)
        _GroundColor ("Below horizon", Color) = (0.36, 0.35, 0.34, 1)
        _SunColor ("Sun", Color) = (1, 0.97, 0.92, 1)
        _SunGlowColor ("Sun glow", Color) = (1, 0.93, 0.84, 1)
        _SunDirection ("Direction towards the sun", Vector) = (0.3, 0.7, 0.4, 0)
        _SunSize ("Sun size (radians)", Range(0.005, 0.1)) = 0.028
        _SunVisibility ("Sun visibility", Range(0, 1)) = 1
        _CloudColor ("Cloud lit side", Color) = (1, 0.98, 0.95, 1)
        _CloudShadeColor ("Cloud shaded side", Color) = (0.62, 0.68, 0.78, 1)
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.38
        _CloudSoftness ("Cloud edge softness", Range(0.02, 1)) = 0.28
        _CloudScale ("Cloud scale", Float) = 1.1
        _CloudSpeed ("Cloud drift speed", Float) = 0.012
        _Exposure ("Exposure", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunGlowColor;
                float4 _SunDirection;
                float _SunSize;
                float _SunVisibility;
                half4 _CloudColor;
                half4 _CloudShadeColor;
                float _CloudCover;
                float _CloudSoftness;
                float _CloudScale;
                float _CloudSpeed;
                float _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                [unroll] for (int octave = 0; octave < 5; octave++)
                {
                    sum += amplitude * ValueNoise(p);
                    p = p * 2.03 + float2(17.1, 9.2);
                    amplitude *= 0.5;
                }
                return sum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float3 sunDir = normalize(_SunDirection.xyz);
                float up = saturate(dir.y);
                float mu = dot(dir, sunDir);

                // Below the horizon: fade into the ground colour.
                if (dir.y < 0.0)
                {
                    float3 ground = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-dir.y * 5.0));
                    return half4(ground * _Exposure, 1);
                }

                // Sky gradient, brighter and paler towards the horizon.
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.5));

                // Warm glow on the sun's side of the sky, strongest along the horizon.
                float horizonBand = pow(1.0 - up, 4.0);
                float sunSide = pow(saturate(mu * 0.5 + 0.5), 5.0);
                sky += _SunGlowColor.rgb * sunSide * (0.2 + 0.8 * horizonBand) * 0.55 * _SunVisibility;

                // Clouds projected on a flat layer above the campus.
                float2 uv = dir.xz / (dir.y + 0.12) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                float noise = Fbm(uv);
                float threshold = 1.0 - _CloudCover;
                float density = smoothstep(threshold - _CloudSoftness * 0.5, threshold + _CloudSoftness * 0.5, noise);
                density *= smoothstep(0.0, 0.16, dir.y);
                float thickness = saturate((noise - threshold) / max(1.0 - threshold, 0.05));
                float3 cloud = lerp(_CloudColor.rgb, _CloudShadeColor.rgb, saturate(thickness * 1.4));
                cloud += _SunGlowColor.rgb * pow(saturate(mu), 8.0) * (1.0 - thickness) * 0.45 * _SunVisibility;

                // Sun halo and disk sit behind thin clouds and vanish behind thick ones.
                float halo = pow(saturate(mu), 64.0) * 0.3 + pow(saturate(mu), 700.0) * 1.1;
                float disk = smoothstep(cos(_SunSize * 1.2), cos(_SunSize), mu);
                float3 sun = _SunColor.rgb * min(halo + disk * 6.0, 6.0) * _SunVisibility;
                sky += sun * (1.0 - density * 0.9);

                sky = lerp(sky, cloud, density * 0.95);

                // Haze where the sky meets the horizon.
                sky = lerp(sky, _HorizonColor.rgb, pow(1.0 - up, 10.0) * 0.5);
                return half4(sky * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
