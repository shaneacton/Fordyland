// The gems (Levels/Gems.cs): hard blue facets, each a shade of its own that jumps to white as the gem turns, with a plum
// edge round it, so it stands out against the grass and against the sunset. Deep blue is the gems' own colour.
Shader "Fordyland/Gem"
{
	Properties
	{
		_Edge ("Edge width (share of its size)", Float) = 0.13
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
		Pass
		{
			// the edge: the same gem a little bigger, seen from inside
			Cull Front
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			float _Edge;
			float4 vert(float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(float4(vertex.xyz * (1 + _Edge), 1)); }
			fixed4 frag() : SV_Target { return fixed4(0.17, 0.07, 0.3, 1); }
			ENDCG
		}
		Pass
		{
			Cull Back
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "Dusk.cginc"

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 wpos : TEXCOORD0;
				half3 wnormal : TEXCOORD1;
				nointerpolation half own : TEXCOORD2;
			};

			v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
			{
				v2f o;
				o.wpos = mul(unity_ObjectToWorld, vertex).xyz;
				o.pos = mul(UNITY_MATRIX_VP, float4(o.wpos, 1));
				o.wnormal = UnityObjectToWorldNormal(normal);
				o.own = hash21(floor(normal.xz * 7 + normal.y * 3 + 9.5));
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				half3 n = normalize(i.wnormal);
				half3 v = normalize(_WorldSpaceCameraPos - i.wpos);
				half lit = 0.5 + 0.5 * dot(n, normalize(duskLight));
				half shade = saturate(lit * 0.85 + (i.own - 0.5) * 0.5);
				half3 col = lerp(half3(0.05, 0.13, 0.72), half3(0.1, 0.42, 1.0), smoothstep(0.15, 0.55, shade));
				col = lerp(col, half3(0.45, 0.82, 1.0), smoothstep(0.55, 0.95, shade));
				// a facet that throws the light at you goes white
				half flash = saturate(dot(reflect(-v, n), normalize(duskLight)));
				col = lerp(col, half3(1, 1, 1), smoothstep(0.72, 0.92, flash) * 0.9);
				col += half3(0.1, 0.3, 0.5) * pow(1 - saturate(dot(n, v)), 2);
				return fixed4(applyHaze(col, i.wpos, 0.25), 1);
			}
			ENDCG
		}
	}
}
