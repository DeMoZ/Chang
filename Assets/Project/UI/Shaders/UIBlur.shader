Shader "Chang/UI/Blur"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Direction ("Direction", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Direction;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 step = _Direction.xy * _MainTex_TexelSize.xy;
                fixed4 color = tex2D(_MainTex, i.uv) * 0.2270270270;
                color += tex2D(_MainTex, i.uv + step * 1.3846153846) * 0.3162162162;
                color += tex2D(_MainTex, i.uv - step * 1.3846153846) * 0.3162162162;
                color += tex2D(_MainTex, i.uv + step * 3.2307692308) * 0.0702702703;
                color += tex2D(_MainTex, i.uv - step * 3.2307692308) * 0.0702702703;
                return color;
            }
            ENDCG
        }
    }
}
