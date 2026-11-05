Shader "NoJaywalking/ImpactParticles"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 position : POSITION; half4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; half4 color : COLOR; };
            Output Vert(Input input)
            {
                Output output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.color = input.color;
                return output;
            }
            half4 Frag(Output input) : SV_Target { return input.color; }
            ENDHLSL
        }
    }
}
