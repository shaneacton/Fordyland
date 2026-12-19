// Level 1's plants and wood (LevelManager.LookMaterial "foliage", "bark"): soft banded light, colour that varies over
// the shape, a sunset rim, and (_Sway) a gentle sway in the wind that grows with height above the islands' top (_Root).
// The sway moves every copy of a corner the same way, so slices stay closed.
Shader "Fordyland/Foliage"
{
	Properties
	{
		_Color ("Color", Color) = (0.36, 0.7, 0.42, 1)
		_Rim ("Sunset rim", Color) = (1, 0.65, 0.45, 1)
		_Sway ("Sway", Float) = 0
		_Root ("Height the sway starts at", Float) = 4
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
			float _Sway, _Root;

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 wpos : TEXCOORD0;
				half3 wnormal : TEXCOORD1;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
			{
				v2f o;
				float3 w = mul(unity_ObjectToWorld, vertex).xyz;
				float h = saturate((w.y - _Root) / 3);
				float t = _Time.y;
				w.x += _Sway * h * (sin(t * 1.3 + w.z * 0.35) + 0.4 * sin(t * 2.9 + w.y));
				w.z += _Sway * h * 0.6 * sin(t * 1.1 + w.x * 0.4 + 1.7);
				o.wpos = w;
				o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				float3 p = i.wpos;
				half vary = noise2(p.xz * 1.7 + p.y * 1.3);
				half3 col = _Color.rgb * (0.85 + 0.3 * vary);
				col = lerp(col, col * half3(1.12, 1.1, 0.8), saturate((p.y - _Root) / 6)); // tops catch more sun
				col *= bandedLight(n);
				half3 v = normalize(_WorldSpaceCameraPos - p);
				col += _Rim.rgb * pow(1 - saturate(dot(n, v)), 3) * 0.4;
				col = applyHaze(col, p, 1);
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}
