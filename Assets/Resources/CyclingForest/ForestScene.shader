Shader "Hidden/CyclingForest"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _LayersA, _LayersB, _Palette, _Noise;
            float4 _View, _Canvas, _Pan, _Moon, _FogFar, _FogNear, _MoonColor;
            float4 _Light[8], _LightColor[8];
            float _Clock, _Fog;

            #include "ForestScene.cginc"

            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 c = Forest(i.uv);
            #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);      // the art is authored in sRGB
            #endif
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
