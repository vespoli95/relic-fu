Shader "RelicFu/FighterPaint"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Flash ("Hit flash", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        struct Input
        {
            float4 color : COLOR;
            float4 screenPos;
        };

        fixed4 _Color;
        half _Flash;

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // Screen-door transparency keeps the Bandit's overlapping parts
            // depth-sorted when the local player activates Smoke Bomb.
            if (_Color.a < 1)
            {
                float2 pixel = floor(IN.screenPos.xy / IN.screenPos.w * _ScreenParams.xy);
                clip(_Color.a - frac(dot(pixel, float2(0.5, 0.25))));
            }
            fixed3 paint = IN.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                paint = GammaToLinearSpace(paint);
            #endif
            o.Albedo = lerp(paint * _Color.rgb, fixed3(1,1,1), _Flash);
            o.Smoothness = 0.34;
            o.Metallic = 0.14;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
