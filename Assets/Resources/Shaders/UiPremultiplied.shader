// 이펙트 카메라가 찍은 그림(RenderTexture)을 UI 위에 얹는다.
// 투명 바탕에 파티클을 그리면 색이 이미 알파와 곱해져 있으므로 One / OneMinusSrcAlpha로 섞어야 가장자리가 검게 뜨지 않는다.
Shader "ChainKnights/UiPremultiplied"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 정점 알파(그림 전체 투명도)는 색과 알파에 같이 곱한다
                fixed4 c = tex2D(_MainTex, i.uv);
                return c * i.color.a;
            }
            ENDCG
        }
    }
}
