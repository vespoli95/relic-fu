// Fire in square tiles and flat inks. A batch of quads encodes the
// instance number in uv.z so all platforms can render it with one draw.
Shader "RelicRumble/Elemental"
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
            float _Mode, _Radius, _Seed, _Progress, _InkTile, _InkSteps;
            struct data { float4 pos:SV_POSITION; float2 coord:TEXCOORD0; float seed:TEXCOORD1; float2 grid:TEXCOORD2; };
            data vert(float4 vertex:POSITION, float3 uv:TEXCOORD0) {
                data o;
                o.coord = uv.xy;
                o.seed = uv.z;
                float3 center = UnityObjectToViewPos(float3(0,0,0));
                if (_Mode == 0) {
                    float shot = length(UNITY_MATRIX_MV._m00_m10_m20);
                    o.grid = float2(.8,3.1)*shot/(_InkTile*.67);
                    float2 back = -normalize(UNITY_MATRIX_MV._m02_m12);
                    float2 across = float2(back.y,-back.x);
                    center.xy += shot *
                        (across*uv.x*.8 + back*(uv.y*3.1-.7));
                } else if (_Mode == 1 && uv.z==0) {
                    center = UnityObjectToViewPos(float3(uv.x,0,1-uv.y*2)*_Radius);
                    o.grid = float2(1,2)*_Radius/_InkTile;
                } else {
                    bool pool = _Mode == 1;
                    float angle = uv.z * (pool ? 2.4 : 6.283185/38);
                    float dist = _Radius * (pool ? sqrt(max(0,uv.z-1)/16)*.84 : 1-.78*pow(1-_Progress,2));
                    float size = pool ? _Radius*(1-_Progress*.8) : .4+1.8*sin(_Progress*3.14159);
                    center = UnityObjectToViewPos(float3(cos(angle)*dist,0,-sin(angle)*dist));
                    float2 tall = float2(.42,.82+.42*frac(uv.z*.618))*size;
                    center.xy += float2(uv.x,uv.y-.12)*tall;
                    o.grid = max(1,tall/_InkTile);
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
            float4 shown(float3 ink) {
              #ifndef UNITY_COLORSPACE_GAMMA
                ink = GammaToLinearSpace(ink);
              #endif
              return float4(ink,1);
            }
            float4 frag(data input) : SV_Target {
              // One value for each square tile, and a new one a few times a second.
              float2 coord = (floor(input.coord*input.grid)+.5)/input.grid;
              float seed = input.seed;
              float time = (_InkSteps > 0 ? floor(_Time.y*_InkSteps)/_InkSteps : _Time.y) + _Seed, progress = _Progress;
              float h = coord.y;
              float2 flow = float2(coord.x * 2.5 + seed * 7.0, h * 3.5 - time * 4.8);
              float n = flameNoise(flow) * 0.52 + flameNoise(flow * 2.3) * 0.3 + flameNoise(flow * 4.7) * 0.18;
              float x = coord.x + (flameNoise(flow * 0.52) - 0.5) * h * 0.85;
              float heat, alpha = 1;
              if (_Mode == 1 && seed < 0.5) {
                float r = length(float2(coord.x, h * 2.0 - 1.0));
                // The red and ivory checks end at the exact edge of the pool, like every danger edge.
                float tile = _InkTile/_Radius;
                clip(1 - r);
                clip(hash(floor(input.coord*input.grid)) - progress);
                if (r > 1 - tile*2) {
                    float checks = max(3,floor(_Radius*3.14159/(_InkTile*4)))*2;
                    float turn = floor((atan2(h*2-1,coord.x)/6.283185+.5)*checks) + step(1-tile,r);
                    return shown(fmod(turn,2) < 1 ? float3(.847,.196,.11) : float3(1,.965,.808));
                }
                heat = 1.35 * flameNoise(coord * 8.0 + n) - .1;
                return shown(heat < .42 ? float3(.035,.043,.071) : heat < .8 ? float3(.941,.478,.118) : float3(.949,.761,.239));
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
              // Ember, gold and ivory, with no shades between. A lone fireball also gets a dark rim. Many flames
              // side by side would turn black with one.
              alpha *= 1 - progress*progress;
              clip(alpha - (_Mode == 0 ? .16 : .3));
              return shown(_Mode == 0 && alpha < .4 ? float3(.035,.043,.071) : heat < (_Mode == 0 ? .5 : .36) ? float3(.941,.478,.118) :
                  heat < (_Mode == 0 ? .86 : .72) ? float3(.949,.761,.239) : float3(1,.965,.808));
            }

            ENDCG
        }
    }
}
