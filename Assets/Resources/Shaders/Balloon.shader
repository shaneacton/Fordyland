// The balloon at every finish (Balloon.cs), painted in the same hand as the islands: banded warm light with violet shade,
// small dabs of paint, a sunset rim, a little of the far-off haze.
// _Stripes: the envelope, twelve gores that take turns pink and cream, one to each side of the solid, with a seam between;
//   _Y0.._R2 are its outline (height, radius). _Side: the side view's flat slice, striped and shaded as though it were
//   round. _Burn: the burner lights it up from inside.
// _Weave: wickerwork.
// Everything is found from the object's own coordinates, so the paint stays put as it sways and flies.
Shader "Fordyland/Balloon"
{
	Properties
	{
		_Color ("Color", Color) = (1, 0.2, 0.6, 1)
		_Cream ("Second stripe", Color) = (1, 0.95, 0.82, 1)
		_Rim ("Sunset rim", Color) = (1, 0.7, 0.6, 1)
		_Stripes ("Stripes", Float) = 0
		_Weave ("Wickerwork", Float) = 0
		_Side ("Side view", Float) = 0
		_Burn ("Burner", Float) = 0
		_Y0 ("Heights", Vector) = (0, 1, 2, 0)
		_Y1 ("Heights", Vector) = (3, 4, 5, 0)
		_Y2 ("Heights", Vector) = (6, 7, 8, 0)
		_R0 ("Radii", Vector) = (1, 1, 1, 0)
		_R1 ("Radii", Vector) = (1, 1, 1, 0)
		_R2 ("Radii", Vector) = (1, 1, 1, 0)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 3.0
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			fixed4 _Color, _Cream, _Rim;
			float _Stripes, _Weave, _Side, _Burn;
			float4 _Y0, _Y1, _Y2, _R0, _R1, _R2;

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 wpos : TEXCOORD0;
				half3 wnormal : TEXCOORD1;
				float3 opos : TEXCOORD2;
				half3 onormal : TEXCOORD3;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
			{
				v2f o;
				o.opos = vertex.xyz;
				o.onormal = normal;
				o.wpos = mul(unity_ObjectToWorld, vertex).xyz;
				o.pos = mul(UNITY_MATRIX_VP, float4(o.wpos, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				return o;
			}

			float between(float y, float y0, float y1, float r0, float r1, float r)
			{
				return y >= y0 ? lerp(r0, r1, saturate((y - y0) / (y1 - y0))) : r;
			}

			// the envelope's radius at height y
			float radius(float y)
			{
				float r = _R0.x;
				r = between(y, _Y0.x, _Y0.y, _R0.x, _R0.y, r);
				r = between(y, _Y0.y, _Y0.z, _R0.y, _R0.z, r);
				r = between(y, _Y0.z, _Y1.x, _R0.z, _R1.x, r);
				r = between(y, _Y1.x, _Y1.y, _R1.x, _R1.y, r);
				r = between(y, _Y1.y, _Y1.z, _R1.y, _R1.z, r);
				r = between(y, _Y1.z, _Y2.x, _R1.z, _R2.x, r);
				r = between(y, _Y2.x, _Y2.y, _R2.x, _R2.y, r);
				r = between(y, _Y2.y, _Y2.z, _R2.y, _R2.z, r);
				return r;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				float3 o = i.opos, p = i.wpos;
				half3 col = _Color.rgb;
				half3 glow = 0;
				if (_Stripes > 0.5)
				{
					float r = radius(o.y), gore, across;
					const float wide = 0.5235988; // a twelfth of a turn
					if (_Side > 0.5)
					{
						float s = clamp(o.x / max(r, 0.01), -1, 1);
						gore = asin(s) / wide + 1.5; // a pink one in the middle
						float slope = (radius(o.y - 0.15) - radius(o.y + 0.15)) / 0.3;
						n = normalize(half3(s, clamp(slope, -2, 2), -sqrt(1 - s * s) - 0.05));
					}
					else gore = atan2(o.z, o.x) / wide + 12;
					across = frac(gore);
					half isPink = step(0.5, frac(floor(gore) * 0.5 + 0.25));
					// the crown and the skirt at the mouth are all pink
					isPink = max(isPink, max(step(_Y2.y - 0.1, o.y), step(o.y, _Y0.y - 0.1)));
					col = lerp(_Cream.rgb, _Color.rgb, isPink);
					float seam = min(across, 1 - across) * wide * r;
					col *= lerp(0.72, 1, smoothstep(0.008, 0.03, seam));
					// light from the burner, strongest at the mouth
					float low = saturate(1 - (o.y - _Y0.x) / (_Y2.z - _Y0.x));
					glow = lerp(half3(1, 0.62, 0.78), half3(1, 0.9, 0.95), low) * low * low * (0.16 + 0.5 * _Burn);
				}
				if (_Weave > 0.5)
				{
					// canes going over and under: rows up the wall, taking turns along it
					float along = abs(i.onormal.x) > 0.6 && _Side < 0.5 ? o.z : o.x;
					float2 c = float2(along / 0.095, o.y / 0.052);
					float row = floor(c.y);
					float over = 0.5 + 0.5 * sin((c.x + row) * 3.14159);
					float cane = 1 - pow(abs(frac(c.y) * 2 - 1), 3);
					col *= 0.5 + 0.35 * over * cane + 0.35 * cane;
				}
				half dab = noise2(o.xy * 5 + o.z * 4) * 0.65 + noise2(o.xy * 11 + o.z * 9) * 0.35;
				col *= 0.9 + 0.2 * dab;
				col *= lerp(bandedLight(n), 1, 0.18);
				col += glow * col;
				half3 v = _Side > 0.5 ? half3(0, 0, -1) : normalize(_WorldSpaceCameraPos - p);
				col += _Rim.rgb * pow(1 - saturate(dot(n, v)), 3) * 0.22;
				col = applyHaze(col, p, 0.45);
				return fixed4(col, 1);
			}
			ENDCG
		}
	}
}
