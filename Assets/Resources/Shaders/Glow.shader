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
		_Glass ("Glassiness (0: solid)", Float) = 0
		_Flame ("Fire (1: tongues of flame)", Float) = 0
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
		Pass
		{
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Front
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#define BACK 1
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Color;
			float _Bob, _Bands, _Haze, _Glass, _Flame;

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
				// fire: tongues licking upwards, white-gold at the tips, deep red at the roots; solid so it always reads
				if (_Flame > 0.5)
				{
					float tongue = fbm2(float2((p.x + p.z) * 1.6 + _PlayerQ * 0.0, p.y * 1.5 - t * 3.5));
					half3 fire = lerp(half3(0.95, 0.12, 0.04), half3(1, 0.8, 0.25), smoothstep(0.3, 0.8, tongue));
					fire = lerp(fire, half3(1, 0.97, 0.7), smoothstep(0.75, 0.95, tongue));
					return fixed4(fire * 1.1, 1);
				}
				// glass: each crystal is more or less clear, found from where it stands (they are metres apart)
				half clear = lerp(0.35, 0.8, noise2(p.xz * 1.1 + 3.7));
				half edge = rim * 0.7 + 0.2; // clearer in the middle, denser at the edges
				half a = saturate(clear * (0.55 + edge) + 0.12 * bands);
				if (BACK) { col *= 0.65; a *= 0.7; }
				return fixed4(col, _Glass > 0.5 ? a : 1);
			}
			ENDCG
		}
		Pass
		{
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite On
			Cull Back
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#define BACK 0
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Color;
			float _Bob, _Bands, _Haze, _Glass, _Flame;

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
				// fire: tongues licking upwards, white-gold at the tips, deep red at the roots; solid so it always reads
				if (_Flame > 0.5)
				{
					float tongue = fbm2(float2((p.x + p.z) * 1.6 + _PlayerQ * 0.0, p.y * 1.5 - t * 3.5));
					half3 fire = lerp(half3(0.95, 0.12, 0.04), half3(1, 0.8, 0.25), smoothstep(0.3, 0.8, tongue));
					fire = lerp(fire, half3(1, 0.97, 0.7), smoothstep(0.75, 0.95, tongue));
					return fixed4(fire * 1.1, 1);
				}
				// glass: each crystal is more or less clear, found from where it stands (they are metres apart)
				half clear = lerp(0.35, 0.8, noise2(p.xz * 1.1 + 3.7));
				half edge = rim * 0.7 + 0.2; // clearer in the middle, denser at the edges
				half a = saturate(clear * (0.55 + edge) + 0.12 * bands);
				if (BACK) { col *= 0.65; a *= 0.7; }
				return fixed4(col, _Glass > 0.5 ? a : 1);
			}
			ENDCG
		}
	}
}
