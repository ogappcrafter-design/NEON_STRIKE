// Assets/NeonStrike/Shaders/MinionTeam.shader
// We Who Remain — lane minions in their team's colour.
//
// Works for textured models (the Architecture knight) and vertex-coloured ones (the Strip demon):
//   _UseVertexColor 1 multiplies in the mesh's vertex colours.
//   _HueAmount pulls the model's own colours toward the team colour (keeping its light and dark).
//   A soft neon rim in the team colour keeps small minions readable against the map.

Shader "NeonStrike/MinionTeam"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TeamColor ("Team colour", Color) = (0.7,0.35,1,1)
        _HueAmount ("Team hue amount", Range(0,1)) = 0.4
        _UseVertexColor ("Use vertex colour", Float) = 0
        _RimPower ("Rim sharpness", Float) = 2.5
        _RimStrength ("Rim strength", Float) = 0.7
        _Brightness ("Brightness", Float) = 1.0
        _SelfLit ("Self light (shows detail in shade)", Range(0,1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert noforwardadd
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _TeamColor;
        half _HueAmount;
        half _UseVertexColor;
        half _RimPower;
        half _RimStrength;
        half _Brightness;
        half _SelfLit;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 viewDir;
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed3 c = tex2D(_MainTex, IN.uv_MainTex).rgb;
            c *= lerp(fixed3(1,1,1), IN.color.rgb, _UseVertexColor);
            half lum = dot(c, half3(0.299, 0.587, 0.114));
            fixed3 team = saturate(lum * _TeamColor.rgb * 2.0);
            o.Albedo = saturate(lerp(c, team, _HueAmount) * _Color.rgb * _Brightness);
            half rim = 1.0 - saturate(dot(normalize(IN.viewDir), o.Normal));
            o.Emission = _TeamColor.rgb * pow(rim, _RimPower) * _RimStrength + o.Albedo * _SelfLit;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
