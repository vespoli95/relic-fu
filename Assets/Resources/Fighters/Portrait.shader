// The lobby studio lights: a warm hemisphere, a key and an amber rim, evaluated
// with the same diffuse and GGX terms as the browser portrait renderer.
Shader "RelicRumble/Portrait"
{
    Properties {
        _MainTex ("Artwork", 2D) = "white" {}
        _Color ("Linear paint", Color) = (1,1,1,1)
        _EmissionColor ("Glow", Color) = (0,0,0,1)
        _Metal ("Metalness", Float) = 0
        _Gloss ("Roughness", Float) = 1
        _VertexPaint ("Vertex paint", Float) = 0
        _Unlit ("Unlit", Float) = 0
        _Cull ("Cull", Float) = 2
        _ZWrite ("Depth", Float) = 1
    }
    SubShader {
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite [_ZWrite]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Color, _EmissionColor;
            float _Gloss, _Metal, _VertexPaint, _Unlit;
            struct v2f {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 norm : TEXCOORD1;
                float3 world : TEXCOORD2;
                float3 tint : TEXCOORD3;
            };
            v2f vert(appdata_full v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.norm = UnityObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.tint = _Color.rgb * lerp(1, v.color.rgb, _VertexPaint);
                return o;
            }
            float3 lamp(float3 albedo, float3 n, float3 v, float3 l, float3 light) {
                float3 h = normalize(l+v);
                float nl = saturate(dot(n,l)), nv = saturate(dot(n,v)), nh = saturate(dot(n,h)), vh = saturate(dot(v,h));
                float a2 = pow(max(.0525,_Gloss),4);
                float d = nh*nh*(a2-1)+1;
                float distribution = a2 / (UNITY_PI*d*d);
                float visibility = .5 / max(.00001,nl*sqrt(nv*nv*(1-a2)+a2)+nv*sqrt(nl*nl*(1-a2)+a2));
                float3 fresnel = lerp(lerp(.04,albedo,_Metal),1,exp2((-5.55473*vh-6.98316)*vh));
                return (albedo*(1-_Metal)/UNITY_PI + fresnel*distribution*visibility)*light*nl;
            }
            float4 frag(v2f i) : SV_Target {
                float3 art = tex2D(_MainTex,i.uv).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                    art = GammaToLinearSpace(art);
                #endif
                float3 albedo = i.tint*art, n = normalize(i.norm);
                float3 v = normalize(_WorldSpaceCameraPos.xyz-i.world);
                // Linear #ffeed8 over #916650 at 1.3.
                float3 hemi = lerp(float3(.2830,.1329,.0802),float3(1,.8550,.6867),n.y*.5+.5)*1.3;
                float3 color = albedo*(1-_Metal)/UNITY_PI*hemi;
                color += lamp(albedo,n,v,normalize(float3(2,3,4)),float3(1,.8308,.6239)*2.65);
                color += lamp(albedo,n,v,normalize(float3(-1.6,1.1,-2)),float3(1,.4020,.0802)*4);
                color = lerp(color+_EmissionColor.rgb,albedo,_Unlit);
                #ifdef UNITY_COLORSPACE_GAMMA
                    color = LinearToGammaSpace(max(0,color));
                #endif
                return float4(color,_Color.a);
            }
            ENDCG
        }
    }
}
