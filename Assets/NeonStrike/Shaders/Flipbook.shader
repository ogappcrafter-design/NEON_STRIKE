// Assets/NeonStrike/Shaders/Flipbook.shader
// We Who Remain — plays one of Kayla's effects (Resources/FX/<Name>/sheet.png) on a single quad, on the GPU.
//
// The sheet is a grid of frames read left-to-right, top-to-bottom; frame = (time since _Start) × _Fps, so the
// CPU never touches it after spawning. _Loop 0 holds the last frame (NeonFX removes it right after).
// Sheets are PREMULTIPLIED (rgb × alpha baked in): glow effects store alpha 0 and simply add light; smoke and
// pixel flames keep their alpha and cover what's behind. One blend mode (One, OneMinusSrcAlpha) does both.
// _Tint multiplies everything, so tint.a fades an effect in and out.

Shader "NeonStrike/Flipbook"
{
    Properties
    {
        _MainTex ("Sprite sheet (premultiplied)", 2D) = "black" {}
        [HDR] _Tint ("Tint", Color) = (1,1,1,1)
        _Cols ("Columns", Float) = 1
        _Rows ("Rows", Float) = 1
        _Frames ("Frames used", Float) = 1
        _Fps ("Frames per second", Float) = 24
        _Start ("Start time", Float) = 0
        _Loop ("Loop", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _Tint;
            float _Cols, _Rows, _Frames, _Fps, _Start, _Loop;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float t = max(0, _Time.y - _Start);
                float n = max(1, _Frames);
                float f = floor(t * _Fps);
                float frame = _Loop > 0.5 ? fmod(f, n) : min(f, n - 1);
                float col = fmod(frame, _Cols);
                float row = floor(frame / _Cols);
                o.uv = (v.uv + float2(col, _Rows - 1 - row)) / float2(_Cols, _Rows);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv);
                c.rgb *= _Tint.rgb * _Tint.a;     // premultiplied: fading scales colour and coverage together
                c.a   *= _Tint.a;
                return c;
            }
            ENDCG
        }
    }
}
