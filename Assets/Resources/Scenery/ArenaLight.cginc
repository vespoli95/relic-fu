// Evaluate the same linear diffuse, hemisphere and GGX lighting as the browser.
float3 _ArenaSun, _ArenaAmbient, _ArenaSky, _ArenaGround;
float4 _ArenaFog;
float3 fromTexture(float3 c) {
    #ifdef UNITY_COLORSPACE_GAMMA
        return GammaToLinearSpace(c);
    #else
        return c;
    #endif
}
float3 toScreen(float3 c, float depth) {
    float fog = depth * _ArenaFog.w;
    // Three applies the fog chunk after converting the surface to display RGB.
    #ifdef UNITY_COLORSPACE_GAMMA
        return lerp(LinearToGammaSpace(_ArenaFog.rgb),LinearToGammaSpace(max(0,c)),exp(-fog*fog));
    #else
        return lerp(_ArenaFog.rgb,c,exp(-fog*fog));
    #endif
}
float3 arenaLight(float3 albedo, float3 n, float3 world, float metal, float roughness, float shadow) {
    float3 l = normalize(float3(-24,25,-12));
    float3 v = normalize(_WorldSpaceCameraPos.xyz-world);
    float3 h = normalize(l+v);
    float nl = saturate(dot(n,l)), nv = saturate(dot(n,v)), nh = saturate(dot(n,h));
    float vh = saturate(dot(v,h));
    float3 hemi = lerp(_ArenaGround,_ArenaSky,n.y*.5+.5);
    float3 diffuse = albedo * (1-metal) / UNITY_PI;
    float a2 = pow(max(.0525,roughness),4);
    float denom = nh*nh*(a2-1)+1;
    float distr = a2 / (UNITY_PI * denom * denom);
    float visibility = .5 / max(.00001,nl*sqrt(nv*nv*(1-a2)+a2)+nv*sqrt(nl*nl*(1-a2)+a2));
    float3 fresnel = lerp(lerp(.04,albedo,metal),1,exp2((-5.55473*vh-6.98316)*vh));
    return diffuse*(_ArenaAmbient+hemi) + (diffuse+fresnel*distr*visibility)*_ArenaSun*nl*shadow;
}
