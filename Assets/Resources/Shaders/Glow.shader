// Level 1's glowing things (LevelManager.LookMaterial "glow", "shard", "moon"): bright faceted colour that pulses
// slowly, bands of light climbing through it, a white-hot rim, and less haze than the rest so they shine through it.
// _Bob floats the whole shape up and down (shards, lanterns); every copy of a corner moves alike, so slices stay closed.
Shader "Fordyland/Glow"
{
	Properties
	{
		_Color ("Color", Color) = (0.35, 0.95, 1, 1)
		_Bob ("Bob", Float) = 0
		_Bands ("Climbing bands", Float) = 1
		_Haze ("Haze", Float) = 0.45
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

			fixed4 _Color;
			float _Bob, _Bands, _Haze;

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
				// the phase changes only slowly over the world, so a shape bobs almost as one and its neighbours out of step
				w.y += _Bob * sin(_Time.y * 1.4 + w.x * 0.35 + w.z * 0.27);
				o.wpos = w;
				o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				float3 p = i.wpos;
				float t = _Time.y;
				half facet = 0.72 + 0.4 * saturate(dot(n, normalize(duskLight))) + 0.1 * n.y;
				half pulse = 0.88 + 0.12 * sin(t * 1.8 + (p.x + p.z) * 0.35 + _PlayerQ * 0.6);
				half bands = (0.5 + 0.5 * sin(p.y * 5 - t * 2.2 + (p.x + p.z) * 1.5)) * _Bands;
				half3 col = _Color.rgb * facet * pulse + _Color.rgb * bands * 0.22;
				half3 v = normalize(_WorldSpaceCameraPos - p);
				half rim = pow(1 - saturate(abs(dot(n, v))), 2);
				col += lerp(_Color.rgb, half3(1, 1, 1), 0.6) * rim * 0.55;
				col = applyHaze(col, p, _Haze);
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}
