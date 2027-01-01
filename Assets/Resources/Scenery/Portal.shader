// What is in a portal's doorway: a starry sky over the portal's colour, as in an old manuscript, in flat shades and small
// square tiles. It moves in steps, like every other effect. See Inks.
Shader "RelicRumble/Portal"
{
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Color;
            float _InkSteps;

            struct data { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            data vert(appdata_base v) {
                data o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=v.vertex.xy;
                return o;
            }
            // The same for the same place, from 0 to 1.
            float hash(float2 c) { return frac(sin(dot(c, float2(12.99,78.23))) * 43758.55); }
            float4 frag(data i):SV_Target {
                float time = _InkSteps > 0 ? floor(_Time.y * _InkSteps) / _InkSteps : _Time.y;
                const float tile = 0.065;
                float2 cell = floor(i.p / tile), p = (cell + 0.5) * tile;
                // Bands from the portal's colour at the bottom to a night sky at the top, with a slow swell.
                float height = p.y / 2.55 + 0.035 * sin(p.x * 5.0 + time * 0.9);
                float band = floor(saturate(height) * 6.0) / 5.0;
                float3 night = lerp(float3(0.06,0.09,0.25), _Color.rgb, 0.1), pale = lerp(_Color.rgb, float3(1.0,0.97,0.84), 0.6);
                float3 color = band < 0.25 ? lerp(pale, _Color.rgb, band * 4.0) : lerp(_Color.rgb, night, saturate((band - 0.25) * 1.7));
                // One star in some squares of seven tiles: a cross that twinkles between one tile and five.
                float2 square = floor(cell / 7.0), at = cell - square * 7.0 - 3.0;
                at -= floor(float2(hash(square), hash(square + 5.0)) * 3.0) - 1.0;
                float shine = 0.5 + 0.5 * sin(time * (1.0 + hash(square + 9.0)) + 6.3 * hash(square + 2.0));
                float arm = abs(at.x) + abs(at.y);
                if (band > 0.3 && hash(square + 13.0) > 0.3 && (arm < 0.5 || (arm < 1.5 && shine > 0.45))) color = float3(1.0,0.95,0.74);
                return float4(color, 1);
            }
            ENDCG
        }
    }
}
