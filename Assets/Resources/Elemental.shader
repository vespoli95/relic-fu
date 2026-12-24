// Port of web/src/combat/fireVisual.ts. A batch of quads encodes the
// instance number in uv.z so all platforms can render it with one draw.
Shader "RelicFu/Elemental"
{
    Properties {
        _Mode ("Fireball / pool / nova", Float) = 0
        _Radius ("Radius", Float) = 1
        _Seed ("Phase", Float) = 0
        _Progress ("Progress", Float) = 0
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
            float _Mode, _Radius, _Seed, _Progress;
            struct data { float4 pos:SV_POSITION; float2 coord:TEXCOORD0; float seed:TEXCOORD1; };
            data vert(float4 vertex:POSITION, float3 uv:TEXCOORD0) {
                data o;
                o.coord = uv.xy;
                o.seed = uv.z;
                float3 center = UnityObjectToViewPos(float3(0,0,0));
                if (_Mode == 0) {
                    float2 back = -normalize(UNITY_MATRIX_MV._m02_m12);
                    float2 across = float2(back.y,-back.x);
                    center.xy += length(UNITY_MATRIX_MV._m00_m10_m20) *
                        (across*uv.x*.8 + back*(uv.y*3.1-.7));
                } else if (_Mode == 1 && uv.z==0) {
                    center = UnityObjectToViewPos(float3(uv.x,0,1-uv.y*2)*_Radius);
                } else {
                    bool pool = _Mode == 1;
                    float angle = uv.z * (pool ? 2.4 : 6.283185/38);
                    float dist = _Radius * (pool ? sqrt(max(0,uv.z-1)/16)*.84 : 1-.78*pow(1-_Progress,2));
                    float size = pool ? _Radius*(1-_Progress*.8) : .4+1.8*sin(_Progress*3.14159);
                    center = UnityObjectToViewPos(float3(cos(angle)*dist,0,-sin(angle)*dist));
                    center.xy += float2(uv.x*.42,(uv.y-.12)*(.82+.42*frac(uv.z*.618)))*size;
                }
                o.pos = mul(UNITY_MATRIX_P,float4(center,1));
                return o;
            }
            float hash(float2 p) {
              float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
              q += dot(q, q.yzx + 33.33);
              return frac((q.x + q.y) * q.z);
            }
            float flameNoise(float2 p) {
              float2 i = floor(p), f = frac(p);
              f = f*f*(3.0-2.0*f);
              return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                         lerp(hash(i+float2(0,1)),hash(i+1.0),f.x),f.y);
            }
            float4 frag(data input) : SV_Target {
              float2 coord = input.coord;
              float seed = input.seed;
              float time = _Time.y + _Seed, progress = _Progress;
              float h = coord.y;
              float2 flow = float2(coord.x * 2.5 + seed * 7.0, h * 3.5 - time * 4.8);
              float n = flameNoise(flow) * 0.52 + flameNoise(flow * 2.3) * 0.3 + flameNoise(flow * 4.7) * 0.18;
              float x = coord.x + (flameNoise(flow * 0.52) - 0.5) * h * 0.85;
              float heat, alpha;
              if (_Mode == 1 && seed < 0.5) {
                float r = length(float2(coord.x, h * 2.0 - 1.0));
                heat = 0.02 + 0.53 * flameNoise(coord * 8.0 + n) + 0.28 * smoothstep(0.84, 0.98, r);
                alpha = (1.0 - smoothstep(0.96, 1.01, r)) * 0.88;
              } else
              {
                if (_Mode==0) {
                  float d = length(float2(x, min(0.0, h - 0.23) * 3.9));
                  float streaks = flameNoise(float2(x * 15.0, h * 4.0 - time * 9.0));
                  d += (streaks - 0.5) * smoothstep(0.2, 0.72, h) * 0.6;
                  heat = 1.25 - d * 1.65 - max(h - 0.23, 0.0) * 1.65
                         + (n - 0.5) * (0.28 + h);
                } else {
                  heat = 1.1 - abs(x) * 0.95 - h * 1.25 + (n - 0.5) * 1.14;
                  heat -= max(0.0, 0.24 - h) * 2.6;
                }
                alpha = smoothstep(-0.12, 0.47, heat) * smoothstep(0.0, 0.2, h)
                      * (1.0 - smoothstep(0.82, 1.0, max(abs(coord.x),h)));
              }
              float3 color = lerp(float3(0.91,0.045,0.002), float3(1.0,0.32,0.008),
                               smoothstep(0.05,0.6,heat));
              color = lerp(color, float3(1.0,0.93,0.32), smoothstep(0.48,0.88,heat));
              color = lerp(color, float3(1.0,1.0,0.91), smoothstep(0.85,1.15,heat));
              return float4(color, alpha * (1.0 - progress * progress));
            }

            ENDCG
        }
    }
}
