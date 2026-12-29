Shader "RelicRumble/Water"
{
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Color) = (0,0,0,1)
        _Foam ("Foam", Color) = (1,1,1,1)
        _Size ("Size", Vector) = (1,1,0,0)
        _Deep ("Deep", Color) = (0,0,0,0)
        _Speed ("Speed", Float) = 1
        _Band ("Width of a moat, whose mesh says how far each point is from its bank", Float) = 0
    }
    SubShader {
        
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Color;
            float4 _Size, _Foam, _Glow, ripples[16];
            int count;
            float phase, _Speed, _Band;
            float4 _Deep;
            struct data { float4 pos:SV_POSITION; float3 p:TEXCOORD0; };
            data vert(appdata_base v) {
                data o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=float3(float2(v.vertex.x,-v.vertex.z)*_Size.xy,v.texcoord.x);
                return o;
            }
            float4 frag(data i):SV_Target {
                float time = _Time.y;
                float2 p = i.p.xy;
                float2 size = _Size.xy;
                float3 water = _Color.rgb, foam = _Foam.rgb, glow = _Glow.rgb;
                float t = time*_Speed + phase;
                float2 shore = size * 0.5 - abs(p);
                float edge = _Band > 0 ? min(i.p.z, _Band - i.p.z) : min(shore.x, shore.y);
                float swell = sin(4.0*p.x + 2.2*p.y + t) + sin(6.3*p.y - 1.6*t);
                float2 q = p + 0.045 * float2(sin(5.0*p.y + t), swell);
                float crests = cos(13.0*q.y - 2.1*t) + sin(5.0*q.x + 1.5*t + q.y + 1.6*swell);
                float shallows = 1.0 - smoothstep(0.0, 0.82, edge);
                float3 deep = lerp(water * float3(0.12, 0.32, 0.60), _Deep.rgb, _Deep.a);
                float3 color = lerp(deep, water + glow * 0.62, 0.13 + 0.76 * shallows + 0.072 * swell);
                 // Moving bands of refracted light and broken whitecaps.
                float caustic = abs(sin(q.x*8.3 + t) + cos(q.y*8.0 - t) + 0.48*swell);
                color += glow * (0.32 - 0.32*smoothstep(0.0, 0.19, caustic));
                float glint = smoothstep(1.76, 1.99, crests) * smoothstep(-0.8, 0.62, swell);
                float lip = edge - 0.055 - 0.023*swell;
                float froth = 1.0 - smoothstep(0.01, 0.044, abs(lip));
                color = lerp(color, foam, 0.76 * max(glint, froth));
                 float breakup = smoothstep(-1.3, 0.9, swell + 0.55 * crests);
                float wake = 0.0;
                for (int i = 0; i < 16; i++) {
                  if (i >= count) break;
                  float3 stroke = ripples[i].xyz;
                  float age = clamp((time - stroke.z) / 0.78, 0.0, 1.0);
                  float r = length(p - stroke.xy) + 0.026 * swell + 0.014 * crests;
                  float d = r - (0.22 + 0.82 * age);
                  float ring = 1.0 - smoothstep(0.013, 0.069, abs(d));
                  float spray = 1.0 - smoothstep(0.0, 0.09, abs(d + 0.17));
                  float crest = ring * (0.3 + 0.7 * breakup) + 0.6 * spray * (1.0 - breakup);
                  wake = max(wake, crest * (1.0 - smoothstep(0.12, 1.0, age)));
                }
                return float4(LinearToGammaSpace(lerp(color,foam*1.4,wake)),1);
            }
            ENDCG
        }
    }
}
