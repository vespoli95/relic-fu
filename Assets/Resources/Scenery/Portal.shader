Shader "RelicRumble/Portal"
{
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
        
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Color;
            
            struct data { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            data vert(appdata_base v) {
                data o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=v.vertex.xy;
                return o;
            }
            float4 frag(data i):SV_Target {
                float time = _Time.y;
                float2 p = i.p;
                float3 tint = _Color.rgb;
                float r = length(p);
                float a = atan2(p.y, p.x);
                float wave = sin(5.0*a - time*3.0 + 11.0*r) + 0.5*sin(9.0*a + time*4.0);
                float spiral = 0.5 + 0.5*sin(3.0*a + 18.0*r - time*4.0 + wave);
                float edge = abs(r - 0.88 + 0.026*wave);
                float glow = exp(-edge * 7.0);
                float arc = exp(-edge * 32.0);
                float3 energy = tint * (glow + r * spiral * spiral * 0.52) + arc;
                float3 color = float3(0.04,0.02,0.18) + energy;
                float alpha = 0.72 * (1.0 - smoothstep(0.75,0.96,r)) + glow;
                return  float4(color, min(1.0, alpha) * (1.0 - smoothstep(1.1,1.35,r)));
            }
            ENDCG
        }
    }
}
