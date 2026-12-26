// The player's lemur (Player/Lemur.cs): flat-shaded facets in vertex colours, lit in the same three soft bands as
// everything else, with a little more light on the shadow side so the grey fur and the dark rings still read at the
// small size it is played at.
Shader "Fordyland/Lemur"
{
	Properties { _Rim ("Sunset rim", Color) = (1, 0.7, 0.5, 1) }
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		Cull Off
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Rim;

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 wpos : TEXCOORD0;
				half3 wnormal : TEXCOORD1;
				fixed4 col : COLOR;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL, fixed4 color : COLOR)
			{
				v2f o;
				o.wpos = mul(unity_ObjectToWorld, vertex).xyz;
				o.pos = mul(UNITY_MATRIX_VP, float4(o.wpos, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				o.col = color;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				half3 col = i.col.rgb * (0.25 + 0.75 * bandedLight(n));
				col = lerp(col, i.col.rgb * 1.05, 0.25);
				half3 v = normalize(_WorldSpaceCameraPos - i.wpos);
				col += _Rim.rgb * pow(1 - saturate(abs(dot(n, v))), 3) * 0.25;
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}
