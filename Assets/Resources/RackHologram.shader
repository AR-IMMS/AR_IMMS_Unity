Shader "DatacenterXR/RackHologram"
{
    Properties
    {
        _Color ("Gold tint and opacity", Color) = (1, 0.66, 0.18, 0.31)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Color;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = UnityObjectToClipPos(input.positionOS);
                output.positionWS = mul(unity_ObjectToWorld, input.positionOS).xyz;
                output.normalWS = UnityObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normalWS);
                half3 view = normalize(UnityWorldSpaceViewDir(input.positionWS));
                half3 key = normalize(half3(-0.4, 0.8, -0.5));
                half rim = pow(1.0h - saturate(dot(normal, view)), 2.4h);
                half3 reflected = reflect(-key, normal);
                half glint = pow(saturate(dot(reflected, view)), 14.0h);
                half3 gold = lerp(_Color.rgb, half3(1.0, 0.91, 0.59), saturate(rim * .8h + glint * .55h));
                return half4(gold, saturate(_Color.a + rim * .20h + glint * .16h));
            }
            ENDCG
        }
    }
}
