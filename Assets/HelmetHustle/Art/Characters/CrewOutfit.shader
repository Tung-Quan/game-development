// Clothing for the humanoid crew, guards and students. The mannequin mesh has only three parts
// (body, arms, legs), so this shader dresses it by body region instead of by texture: skin on the
// face and hands (and arms for short sleeves / tank tops), a shirt with an optional stripe, chest
// print or hi-vis vest, trousers (plain or denim), and sneakers with soles. Cloth is draped: each
// clothed vertex is pushed out onto a smooth, loose shape (an oval around the torso, even tubes
// around the limbs) with the shape's normal, so the mannequin's grooves, joint balls and plates
// disappear under the fabric; the step where a sleeve or trouser leg ends reads as a hem. Bone positions come from CrewOutfit every frame, so all of
// this follows the animation. Lit with URP's PBR lighting, shadows and fog.
Shader "HelmetHustle/CrewOutfit"
{
    Properties
    {
        _Shirt ("Shirt", Color) = (0.14, 0.42, 0.52, 1)
        _ShirtAlt ("Shirt stripe / print", Color) = (0.9, 0.9, 0.9, 1)
        _Vest ("Vest", Color) = (0.8, 0.88, 0.25, 1)
        _Trousers ("Trousers", Color) = (0.15, 0.17, 0.2, 1)
        _Skin ("Skin", Color) = (0.82, 0.58, 0.41, 1)
        _Shoes ("Shoes", Color) = (0.1, 0.1, 0.11, 1)
        _Sole ("Sole", Color) = (0.9, 0.9, 0.88, 1)
        _Belt ("Belt", Color) = (0.12, 0.1, 0.09, 1)
        _Strap ("Backpack straps (alpha 1 = wearing)", Color) = (0, 0, 0, 0)
        _Style ("Sleeve, pattern, denim, vest", Vector) = (0, 0, 0, 0)
        _ClothSmoothness ("Cloth smoothness", Range(0, 1)) = 0.18
        _SkinSmoothness ("Skin smoothness", Range(0, 1)) = 0.42
        _ShoeSmoothness ("Shoe smoothness", Range(0, 1)) = 0.55
        [HideInInspector] _Slot ("Slot (0 body, 1 arms, 2 legs)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Shirt, _ShirtAlt, _Vest, _Trousers, _Skin, _Shoes, _Sole, _Belt, _Strap;
            float4 _Style;   // x sleeve (0 long, 1 short, 2 tank), y pattern (0 plain, 1 stripes, 2 chest print), z denim, w hi-vis vest
            half _ClothSmoothness, _SkinSmoothness, _ShoeSmoothness;
            float _Slot;
            // World positions (w unused) of the joints, and the chest frame (right / forward axes).
            float4 _Neck, _Hips, _Chest, _ChestRight, _ChestForward;
            float4 _ShoulderL, _ShoulderR, _ElbowL, _ElbowR, _HandL, _HandR, _HipL, _HipR, _KneeL, _KneeR, _FootL, _FootR;
        CBUFFER_END

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p); float2 f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
        }

        // True when p lies in the segment beyond joint 'end' (continuing the start→end bone), within
        // 'reach' metres along it and 'radius' metres from its axis: a hand past a wrist, a foot past an ankle.
        bool Beyond(float3 p, float3 start, float3 end, float margin, float reach, float radius)
        {
            float3 axis = end - start;
            axis /= max(length(axis), 1e-4);
            float3 v = p - end;
            float along = dot(v, axis);
            return along > margin && along < reach && length(v - along * axis) < radius;
        }

        // How far down the upper arm p is: 0 at the shoulder, 1 at the elbow, 1.5 on the forearm.
        float UpperArm(float3 p)
        {
            if (Beyond(p, _ShoulderL.xyz, _ElbowL.xyz, 0, 0.35, 0.09) || Beyond(p, _ShoulderR.xyz, _ElbowR.xyz, 0, 0.35, 0.09)) return 1.5;
            float3 aL = _ElbowL.xyz - _ShoulderL.xyz; float3 aR = _ElbowR.xyz - _ShoulderR.xyz;
            float tL = saturate(dot(p - _ShoulderL.xyz, aL) / max(dot(aL, aL), 1e-4));
            float tR = saturate(dot(p - _ShoulderR.xyz, aR) / max(dot(aR, aR), 1e-4));
            return distance(p, _ShoulderL.xyz + aL * tL) < distance(p, _ShoulderR.xyz + aR * tR) ? tL : tR;
        }

        bool OnFoot(float3 p, float3 knee, float3 foot, float margin) { return Beyond(p, knee, foot, margin, 0.3, 0.2); }

        // Region colour, smoothness and how far the cloth stands off the body (metres).
        void Region(float3 p, float3 n, float2 uv, out half3 albedo, out half smoothness, out float cloth)
        {
            albedo = _Shirt.rgb; smoothness = _ClothSmoothness; cloth = 0;
            if (dot(_Neck.xyz, _Neck.xyz) < 1e-6) return;
            half3 skin = _Skin.rgb;
            float weave = 0.93 + 0.07 * Noise(uv * 220) + 0.03 * Noise(p.xz * 40 + p.y * 30);

            // Hands (the mannequin keeps them in the body part, so body and arms are both tested).
            if (_Slot < 1.5 && (Beyond(p, _ElbowL.xyz, _HandL.xyz, -0.012, 0.22, 0.075) || Beyond(p, _ElbowR.xyz, _HandR.xyz, -0.012, 0.22, 0.075)))
            { albedo = skin; smoothness = _SkinSmoothness; return; }

            if (_Slot > 0.5 && _Slot < 1.5)
            {
                // Arms: sleeve length by style, with a slightly darker hem band.
                float t = UpperArm(p);
                float end = _Style.x < 0.5 ? 9 : (_Style.x < 1.5 ? 0.55 : 0.06);
                if (t > end) { albedo = skin; smoothness = _SkinSmoothness; cloth = 6; return; }
                cloth = 2;
                albedo = (_Style.y > 0.5 && _Style.y < 1.5 && frac(t * 3.5) < 0.42 ? _ShirtAlt.rgb : _Shirt.rgb) * weave;
                if (_Style.x < 0.5 && (Beyond(p, _ElbowL.xyz, _HandL.xyz, -0.05, 0, 0.07) || Beyond(p, _ElbowR.xyz, _HandR.xyz, -0.05, 0, 0.07))) albedo *= 0.82;
                else if (t > end - 0.07) albedo *= 0.85;
                return;
            }

            if (_Slot < 0.5 && p.y > _Neck.y + 0.025) { albedo = skin; smoothness = _SkinSmoothness; return; }

            if (_Slot < 0.5 && p.y >= _Hips.y + 0.05)
            {
                if (p.y < _Hips.y + 0.095) { albedo = _Belt.rgb; smoothness = 0.35; cloth = 1; return; }
                // Torso. h: 0 at the hips, 1 at the neck; x/z in the chest's own frame.
                float span = max(_Neck.y - _Hips.y, 0.1);
                float h = saturate((p.y - _Hips.y) / span);
                float3 d = p - _Chest.xyz;
                float x = dot(d, _ChestRight.xyz); float z = dot(d, _ChestForward.xyz);
                cloth = 1;
                albedo = _Shirt.rgb;
                if (_Style.y > 0.5 && _Style.y < 1.5 && frac(h * 9) < 0.42) albedo = _ShirtAlt.rgb;
                if (_Style.y > 1.5 && z > 0)
                {
                    // Chest print: a ring with a bold cross-bar.
                    float2 q = float2(x, (h - 0.68) * span);
                    float r = length(q);
                    if (abs(r - 0.055) < 0.011 || (abs(q.y) < 0.012 && abs(q.x) < 0.07) || (abs(q.x) < 0.012 && r < 0.045)) albedo = _ShirtAlt.rgb;
                }
                // Shirt hem and a little fold shading toward the waist.
                albedo *= (h < 0.16 ? 0.86 : 1) * (0.93 + 0.07 * h) * weave;
                if (_Style.w > 0.5 && h > 0.22 && h < 0.96 && !(z > 0 && abs(x) < 0.03))
                {
                    // Open hi-vis vest with reflective bands.
                    cloth = 5; smoothness = 0.3;
                    bool band = abs(h - 0.42) < 0.03 || (z > 0 && abs(abs(x) - 0.085) < 0.016 && h > 0.45);
                    albedo = band ? half3(0.85, 0.87, 0.86) : _Vest.rgb * weave;
                }
                // Backpack straps: two bands down the chest, over the shoulders and down the back.
                if (_Strap.a > 0.5 && abs(abs(x) - 0.085) < 0.019 && h > (z > 0 ? 0.36 : 0.55))
                { albedo = _Strap.rgb * (abs(abs(x) - 0.085) > 0.014 ? 0.75 : 1); smoothness = 0.25; }
                return;
            }

            // Legs (and the body part below the belt): sneakers past the ankles, else trousers.
            bool left = OnFoot(p, _KneeL.xyz, _FootL.xyz, -0.045);
            if (left || OnFoot(p, _KneeR.xyz, _FootR.xyz, -0.045))
            {
                bool onSole = p.y < (left ? _FootL.y : _FootR.y) - 0.072;
                albedo = onSole ? _Sole.rgb : _Shoes.rgb; smoothness = onSole ? 0.3 : _ShoeSmoothness; cloth = 4;
                return;
            }
            cloth = 3;
            albedo = _Trousers.rgb;
            if (_Style.z > 0.5)
            {
                // Denim: twill lines, uneven dye, lighter where the front of the thighs and knees wear.
                float twill = 0.92 + 0.08 * step(0.5, frac((uv.x + uv.y) * 260));
                float fade = saturate(dot(n, _ChestForward.xyz)) * 0.2 * Noise(p.xy * 6 + 3);
                albedo = albedo * twill * (0.86 + 0.24 * Noise(uv * 60)) + fade;
            }
            else albedo *= weave;
            // Trouser hem just above the shoe.
            if (OnFoot(p, _KneeL.xyz, _FootL.xyz, -0.08) || OnFoot(p, _KneeR.xyz, _FootR.xyz, -0.08)) albedo *= 0.85;
        }

        // Places p on a smooth tube of radius R around the segment a→b (R blends ra→rb along it), with
        // the tube's normal. Grooves are filled and sticking-out joints pressed flat, so none show.
        void Tube(inout float3 p, inout float3 n, float3 a, float3 b, float ra, float rb)
        {
            float3 ab = b - a;
            float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-4));
            float3 c = a + ab * t;
            float3 r = p - c;
            float d = length(r);
            if (d < 1e-4) return;
            float3 dir = r / d;
            float R = lerp(ra, rb, t);
            p = c + dir * R;
            n = dir;
        }

        float SegmentDistance(float3 p, float3 a, float3 b)
        {
            float3 ab = b - a;
            float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-4));
            return distance(p, a + ab * t);
        }

        // Torso: an oval around the hips→neck line, wider at the chest, in the chest's frame.
        void DrapeTorso(inout float3 p, inout float3 n, bool vest)
        {
            {
                float3 up = normalize(_Neck.xyz - _Hips.xyz);
                float span = max(dot(_Neck.xyz - _Hips.xyz, up), 0.1);
                float h = dot(p - _Hips.xyz, up) / span;
                float3 axis = _Hips.xyz + up * (h * span);
                float3 right = normalize(_ChestRight.xyz - up * dot(_ChestRight.xyz, up));
                float3 forward = normalize(cross(right, up));
                if (dot(forward, _ChestForward.xyz) < 0) forward = -forward;
                float3 d = p - axis;
                float x = dot(d, right); float z = dot(d, forward);
                float rx = (h < 0.45 ? lerp(0.165, 0.162, saturate(h / 0.45)) : lerp(0.162, 0.188, saturate((h - 0.45) / 0.35))) + (vest ? 0.014 : 0);
                float rz = (h < 0.45 ? 0.122 : lerp(0.122, 0.136, saturate((h - 0.45) / 0.35))) + (vest ? 0.014 : 0);
                // Round off toward the shoulders and collar so the shirt closes in under the neck.
                float top = saturate((h - 0.82) / 0.18);
                rx *= 1 - 0.45 * top * top; rz *= 1 - 0.35 * top * top;
                float e = length(float2(x / rx, z / rz));
                // Every cloth point goes onto the oval: dents filled, chest plates and ribs pressed flat.
                if (e > 1e-4)
                {
                    p += (right * x + forward * z) * (1 / e - 1);
                    n = normalize(right * (x / (rx * rx)) + forward * (z / (rz * rz)));
                }
            }
        }

        // Drapes a clothed vertex over the loose garment shape for its region.
        void Drape(inout float3 p, inout float3 n, float cloth)
        {
            float loose = _Style.z > 0.5 ? 1.12 : 1.0;   // denim cut a little baggier
            if (cloth > 0.5 && cloth < 1.5 || cloth > 4.5 && cloth < 5.5) { DrapeTorso(p, n, cloth > 4.5); return; }
            if (cloth > 1.5 && cloth < 2.5 || cloth > 5.5)
            {
                // Sleeves (or bare arms under a short sleeve / tank: a slim tube that smooths the joints).
                bool bare = cloth > 5.5;
                // Sleeves: an even tube along the nearer arm, roomier at the top.
                bool left = min(SegmentDistance(p, _ShoulderL.xyz, _ElbowL.xyz), SegmentDistance(p, _ElbowL.xyz, _HandL.xyz)) <
                            min(SegmentDistance(p, _ShoulderR.xyz, _ElbowR.xyz), SegmentDistance(p, _ElbowR.xyz, _HandR.xyz));
                float3 s = left ? _ShoulderL.xyz : _ShoulderR.xyz, e = left ? _ElbowL.xyz : _ElbowR.xyz, w = left ? _HandL.xyz : _HandR.xyz;
                if (SegmentDistance(p, s, e) < SegmentDistance(p, e, w)) Tube(p, n, s, e, bare ? 0.046 : 0.066, bare ? 0.04 : 0.058);
                else Tube(p, n, e, w, bare ? 0.04 : 0.058, bare ? 0.033 : 0.05);
                return;
            }
            if (cloth > 2.5 && cloth < 3.5)
            {
                // Trousers: straight legs from the hip to the shoe; the seat is part of the torso oval below.
                bool left = min(SegmentDistance(p, _HipL.xyz, _KneeL.xyz), SegmentDistance(p, _KneeL.xyz, _FootL.xyz)) <
                            min(SegmentDistance(p, _HipR.xyz, _KneeR.xyz), SegmentDistance(p, _KneeR.xyz, _FootR.xyz));
                float3 hip = left ? _HipL.xyz : _HipR.xyz, knee = left ? _KneeL.xyz : _KneeR.xyz, foot = left ? _FootL.xyz : _FootR.xyz;
                // Seat and fly follow the bottom of the torso oval; the top of each leg blends into it.
                float below = -dot(p - _Hips.xyz, normalize(_Neck.xyz - _Hips.xyz));
                float3 seatP = p, seatN = n, legP = p, legN = n;
                DrapeTorso(seatP, seatN, false);
                if (SegmentDistance(p, hip, knee) < SegmentDistance(p, knee, foot)) Tube(legP, legN, hip, knee, 0.098 * loose, 0.084 * loose);
                else Tube(legP, legN, knee, foot, 0.084 * loose, 0.076 * loose);
                float w = saturate((below - 0.05) / 0.12);
                p = lerp(seatP, legP, w);
                n = normalize(lerp(seatN, legN, w));
                return;
            }
            if (cloth > 3.5 && cloth < 4.5) p += n * 0.008;   // shoes
        }

        float3 Dress(float3 positionWS, inout float3 normalWS, float2 uv)
        {
            half3 albedo; half smoothness; float cloth;
            Region(positionWS, normalWS, uv, albedo, smoothness, cloth);
            Drape(positionWS, normalWS, cloth);
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;   // dressed (draped) position, for lighting
                float3 bodyWS : TEXCOORD1;       // body position, for regions
                float3 normalWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 body = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = Dress(body, o.normalWS, input.uv);
                o.bodyWS = body;
                o.uv = input.uv;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 albedo; half smoothness; float cloth;
                float3 normal = normalize(input.normalWS);
                // Colours from the smooth draped surface, so prints, stripes and straps have clean edges.
                Region(input.positionWS, normal, input.uv, albedo, smoothness, cloth);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normal;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fog;
                data.bakedGI = SampleSH(normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = Dress(TransformObjectToWorld(input.positionOS.xyz), normalWS, input.uv);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return TransformWorldToHClip(Dress(TransformObjectToWorld(input.positionOS.xyz), normalWS, input.uv));
            }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(Dress(TransformObjectToWorld(input.positionOS.xyz), o.normalWS, input.uv));
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
