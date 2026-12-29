// Flat square tiles for sparks and symbols. Each corner carries its place in uv, so a symbol faces the camera
// without a script, or lies flat when its uv is zero.
Shader "RelicRumble/InkTiles"
{
    SubShader {
        Tags { "Queue"="AlphaTest+20" "DisableBatching"="True" }
        Pass {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct app { float4 vertex:POSITION; float2 place:TEXCOORD0; float3 corner:TEXCOORD1; float4 color:COLOR; };
            struct data { float4 pos:SV_POSITION; float3 corner:TEXCOORD0; float3 ink:TEXCOORD1; };
            data vert(app v) {
                data o;
                float3 view = UnityObjectToViewPos(v.vertex.xyz);
                view.xy += v.place * length(unity_ObjectToWorld._m00_m10_m20);
                o.pos = mul(UNITY_MATRIX_P, float4(view,1));
                o.corner = v.corner;
                o.ink = v.color.rgb;
                return o;
            }
            float4 frag(data i) : SV_Target {
                // corner.z is where a spark's dark line starts. Symbols have their outline as tiles.
                float3 ink = max(abs(i.corner.x),abs(i.corner.y)) > i.corner.z ? float3(.035,.043,.071) : i.ink;
                #ifndef UNITY_COLORSPACE_GAMMA
                    ink = GammaToLinearSpace(ink);
                #endif
                return float4(ink,1);
            }
            ENDCG
        }
    }
}
