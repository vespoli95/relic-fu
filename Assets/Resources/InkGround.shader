// Marks on the ground, drawn in square tiles. Sizes are in meters from the middle of the object.
Shader "RelicRumble/InkGround"
{
    Properties {
        _Color ("Ink", Color) = (1,1,1,1)
        _Kind ("Ring / danger edge / outside a danger edge / dashes", Float) = 0
        _Radius ("Outer radius, or length of the dashes", Float) = 1
        _Fade ("Share of the tiles that are gone", Float) = 0
    }
    SubShader {
        Tags { "Queue"="AlphaTest+10" "DisableBatching"="True" }
        Pass {
            Cull Off
            ZWrite Off
            Offset -1,-1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Color;
            float _Kind, _Radius, _Fade, _InkTile;
            struct data { float4 pos:SV_POSITION; float2 at:TEXCOORD0; };
            data vert(float4 vertex:POSITION) {
                data o;
                o.pos = UnityObjectToClipPos(vertex);
                float2 offset = mul((float3x3)unity_ObjectToWorld, vertex.xyz).xz;
                if (_Kind == 3) {
                    float2 ahead = normalize(unity_ObjectToWorld._m02_m22);
                    offset = float2(dot(offset,float2(ahead.y,-ahead.x)), dot(offset,ahead));
                }
                o.at = offset;
                return o;
            }
            float hash(float2 p) {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            // The ink at a point: 0 for none, 1 for the color, 2 for ivory, 3 for the color without a dark line.
            float tile(float2 p, float size) {
                float2 cell = floor(p/size), middle = (cell+.5)*size;
                if (hash(cell) < _Fade) return 0;
                if (_Kind == 3)
                    return abs(p.x) < size*.5 && middle.y > 0 && middle.y < _Radius && fmod(cell.y,3) < 2 ? 1 : 0;
                float d = length(middle), wide = min(size*2,_Radius*.45);
                if (_Kind == 2) {
                    if (d > _Radius+wide) return fmod(abs(cell.x+cell.y*3),8) < 1 ? 3 : 0;
                    if (d < _Radius) return 0;
                    d -= wide;
                } else if (d > _Radius || d < _Radius-wide) return 0;
                if (_Kind == 0) return 1;
                // Checks two tiles long, the same number all the way round.
                float checks = max(3,floor(_Radius*3.14159/(size*4)))*2;
                float turn = floor((atan2(middle.y,middle.x)/6.283185+.5)*checks) + step(_Radius-size,d);
                return 1 + fmod(turn,2);
            }
            float4 frag(data i) : SV_Target {
                float size = max(.02,_InkTile);
                float ink = tile(i.at,size);
                float3 color = ink > 1.5 && ink < 2.5 ? float3(1,.965,.808) : _Color.rgb;
                if (ink < .5) {
                    // A dark line, a third of a tile wide, around whatever is drawn.
                    float edge = size*.34;
                    float4 around = float4(tile(i.at+float2(edge,0),size),tile(i.at-float2(edge,0),size),
                        tile(i.at+float2(0,edge),size),tile(i.at-float2(0,edge),size));
                    clip(any(around > .5 && around < 2.5) ? 1 : -1);
                    color = float3(.035,.043,.071);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                return float4(color,1);
            }
            ENDCG
        }
    }
}
