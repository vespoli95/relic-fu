Shader "RelicRumble/Surface"
{
    Properties {
        _MainTex ("Artwork", 2D) = "white" {}
        _Color ("Linear paint", Color) = (1,1,1,1)
        _EmissionColor ("Glow", Color) = (0,0,0,1)
        _Metal ("Metalness", Float) = 0
        _Gloss ("Roughness", Float) = 1
        _VertexPaint ("Vertex paint", Float) = 0
        _Fighter ("Fighter paint", Float) = 0
        _Flash ("Flash", Float) = 0
        _Cell ("Pixels in a tile of the see-through pattern", Float) = 1
        _Unlit ("Unlit", Float) = 0
        _Cull ("Cull", Float) = 2
        _ZWrite ("Depth", Float) = 1
    }
    SubShader {
        Pass {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite [_ZWrite]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "ArenaLight.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Color, _EmissionColor;
            float _Gloss, _Metal, _VertexPaint, _Unlit, _Fighter, _Flash, _Cell;
            struct app {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct outputData {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 norm : TEXCOORD1;
                float3 world : TEXCOORD2;
                float4 tint : TEXCOORD3;
                SHADOW_COORDS(4)
            };
            outputData vert(app v) {
                UNITY_SETUP_INSTANCE_ID(v);
                outputData o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.norm = UnityObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.tint = float4(_Color.rgb * lerp(1, v.color.rgb, _VertexPaint),o.pos.w);
                TRANSFER_SHADOW(o)
                return o;
            }
            float4 frag(outputData i) : SV_Target {
                float3 albedo = i.tint.rgb * fromTexture(tex2D(_MainTex,i.uv).rgb);
                if (_Fighter && _Color.a < 1)
                    clip(_Color.a - frac(dot(floor(i.pos.xy/_Cell), float2(0.5,0.25))));
                float3 color = arenaLight(albedo,normalize(i.norm),i.world,_Metal,_Gloss,SHADOW_ATTENUATION(i));
                color = lerp(color+_EmissionColor.rgb,albedo,_Unlit);
                return float4(lerp(toScreen(color,i.tint.w),1,_Flash),lerp(_Color.a,1,_Fighter));
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
