// The decorations' look (LevelManager, pieces with a colour and no look of their own): the same hand as the islands
// and leaves, so a rock, a table or a person in the garden belongs to the same painting: banded warm light with violet
// shade, normals rumpled by noise so facets read as brush work, small flecks of lighter and darker paint, a sunset
// rim and the far-off haze. Everything is a function of world position, so slices stay closed.
Shader "Fordyland/Decor"
{
	Properties
	{
		_Color ("Color", Color) = (1, 1, 1, 1)
		_Rim ("Sunset rim", Color) = (1, 0.65, 0.45, 1)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Color, _Rim;

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 wpos : TEXCOORD0;
				half3 wnormal : TEXCOORD1;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
			{
				v2f o;
				o.wpos = mul(unity_ObjectToWorld, vertex).xyz;
				o.pos = mul(UNITY_MATRIX_VP, float4(o.wpos, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				float3 p = i.wpos;
				float3 q3 = p * 3.1;
				half3 rumple = half3(noise2(q3.xy + q3.z), noise2(q3.yz + 7.3), noise2(q3.zx + 3.1)) - 0.5;
				n = normalize(n + rumple * 0.7);
				half dab = noise2(p.xz * 6 + p.y * 5) * 0.65 + noise2(p.xz * 13 + p.y * 11) * 0.35;
				half3 col = _Color.rgb * (0.82 + 0.36 * dab);
				col *= bandedLight(n);
				half3 v = normalize(_WorldSpaceCameraPos - p);
				col += _Rim.rgb * pow(1 - saturate(dot(n, v)), 3) * 0.35;
				col = applyHaze(col, p, 1);
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}
