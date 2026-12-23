Shader "RelicFu/Elemental"
{
    Properties
    {
        _Color ("Tint", Color) = (1,0.4,0.06,1)
        _Portal ("Portal", Float) = 0
        _Seed ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            float _Portal, _Seed;
            struct varyings { float4 position : SV_POSITION; float3 local : TEXCOORD0; };
            varyings vert(appdata_base v)
            {
                varyings o;
                o.local = v.vertex.xyz * 2;
                float t = _Time.y * 6.4 + _Seed;
                if (_Portal < .5)
                {
                    float tip = saturate(.5 + v.vertex.y);
                    v.vertex.xz *= 1.12 - tip * .52;
                    v.vertex.xz += sin(t + v.vertex.y * float2(5,7) + float2(0,2)) * .16 * tip;
                    v.vertex.y += tip * (.12 * sin(t * 1.8) + .18 * cos(t + o.local.x * 3));
                }
                o.position = UnityObjectToClipPos(v.vertex);
                return o;
            }
            float4 frag(varyings i) : SV_Target
            {
                float t = _Time.y + _Seed;
                float3 p = i.local;
                if (_Portal > .5)
                {
                    float r = length(p.xz);
                    float angle = atan2(p.z, p.x + .0001);
                    float curl = sin(angle * 4 + 14 * r - 7 * t + 1.4 * sin(angle * 3 + t));
                    float glow = pow(saturate(.5 + .5 * curl), 4);
                    float rim = smoothstep(.75, .98, r);
                    return float4(lerp(_Color.rgb * (.24 + glow), 1, rim * .78), .8 + .2 * rim);
                }
                float heat = saturate(.55 - .54 * p.y + .15 * sin(10*p.x + p.y*8 - t*12)
                    + .13 * sin(7*p.z + p.y*6 - t*16));
                float3 ember = lerp(float3(.95,.045,.005), _Color.rgb, smoothstep(.1,.56,heat));
                float3 c = lerp(ember, float3(1,.95,.55), smoothstep(.52,.9,heat));
                return float4(c, smoothstep(.02,.38,heat) * _Color.a);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
