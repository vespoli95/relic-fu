Shader "RelicRumble/Current"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader {
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ArenaLight.cginc"
            struct Output { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=float3(v.vertex.x, mul(unity_ObjectToWorld,v.vertex).z, o.pos.w);
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                // Downstream is negative world Z. Streaks travel faster near midstream.
                float t = _Time.y;
                float x = i.p.x;
                float z = i.p.y + t * 5;
                float riffle = sin(z*3 + 6*x + sin(z*2-x*5));
                float wave = sin(z*5 + 12*x + riffle);
                float edge = smoothstep(.74,.95,abs(x)+.045*wave);
                float gleam = sin(x*36 + .38*riffle) + cos(z*2.1+2*sin(x*19));
                float3 color = lerp(float3(.007,.135,.225),float3(.02,.48,.49),.39+.1*riffle+.1*wave+.44*edge);
                color += float3(.38,.55,.55) * (smoothstep(1.78,2,gleam) + edge*smoothstep(.22,.86,wave));
                return float4(toScreen(color,i.p.z),1);
            }
            ENDCG
        }
    }
}
