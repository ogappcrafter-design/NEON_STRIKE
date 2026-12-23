// Kayla's title art, alive (Dec 23). The picture itself is in TitleCore.cginc; TitleGlass.cs feeds it.
Shader "NeonStrike/TitleAlley"
{
    Properties { _MainTex ("Art", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Mask, _Bg, _Noise;
            float _Aspect, _Flash, _Surge, _Fade, _Clock;
            float4 _Pan;
            float4 _DropA[8], _DropB[8];
            #include "TitleCore.cginc"
            float4 frag (v2f_img i) : SV_Target { return float4(titleColor(i.uv, _Clock), 1.0); }
            ENDCG
        }
    }
    Fallback Off
}
