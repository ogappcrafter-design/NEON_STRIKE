// Assets/NeonStrike/Shaders/ContactShadow.shader
// We Who Remain — the soft shadow on the street along the foot of every raised curb.
//
// Multiplies whatever is under it by its vertex colour (0.55 at the curb, fading to 1 = no change), so it darkens
// the painted street without hiding it. No depth write, pulled slightly towards the camera so it never flickers
// against the painting it lies on. Fades out with the fog, like everything else on the map.

Shader "NeonStrike/ContactShadow"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+20" "IgnoreProjector"="True" }
        LOD 100
        Blend DstColor Zero
        ZWrite Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; UNITY_FOG_COORDS(0) };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half4 c = half4(i.color.rgb, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, half4(1, 1, 1, 1));
                return c;
            }
            ENDCG
        }
    }
}
