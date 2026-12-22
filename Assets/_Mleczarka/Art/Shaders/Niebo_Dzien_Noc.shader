// Niebo gry: płynne przejście między dwiema panoramami HDRI (obracanymi za słońcem), zachmurzenie, gwiazdy i księżyc.
Shader "Mleczarka/Niebo dzień i noc"
{
    Properties
    {
        [NoScaleOffset] _TexA ("Panorama A", 2D) = "grey" {}
        [NoScaleOffset] _TexB ("Panorama B", 2D) = "grey" {}
        _Blend ("Przejście A-B", Range(0,1)) = 0
        _RotA ("Obrót A (rad)", Float) = 0
        _RotB ("Obrót B (rad)", Float) = 0
        _Tint ("Barwa", Color) = (1,1,1,1)
        _Exposure ("Ekspozycja", Float) = 1
        _Overcast ("Zachmurzenie", Range(0,1)) = 0
        _CloudColor ("Kolor chmur", Color) = (0.6,0.63,0.68,1)
        _Stars ("Gwiazdy", Range(0,1)) = 0
        _MoonDir ("Kierunek księżyca", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _TexA, _TexB; half4 _TexA_HDR, _TexB_HDR;
            float _Blend, _RotA, _RotB, _Exposure, _Overcast, _Stars; half4 _Tint, _CloudColor; float4 _MoonDir;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata_base v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o;
            }
            float2 Uv (float3 d, float rot)
            {
                float lat = acos(clamp(d.y, -1, 1)), lon = atan2(d.z, d.x) + rot;
                return float2(0.5 - lon * 0.5 / UNITY_PI, 1 - lat / UNITY_PI);
            }
            float Hash (float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 a = DecodeHDR(tex2Dlod(_TexA, float4(Uv(d, _RotA), 0, 0)), _TexA_HDR);
                half3 b = DecodeHDR(tex2Dlod(_TexB, float4(Uv(d, _RotB), 0, 0)), _TexB_HDR);
                half3 c = lerp(a, b, _Blend);
                // zachmurzenie: niebo szarzeje, ale zostaje lekka struktura chmur z panoramy
                half lum = dot(min(c, 1.6), half3(0.3, 0.59, 0.11));
                c = lerp(c, _CloudColor.rgb * (0.72 + 0.28 * lum), _Overcast);
                c *= _Tint.rgb * _Exposure;
                // gwiazdy: komórki na kuli, migotanie, zanikają przy horyzoncie i za chmurami
                if (_Stars > 0.001)
                {
                    float3 q = d * 140; float3 cell = floor(q); float h = Hash(cell);
                    float3 off = frac(q) - 0.5; float s = smoothstep(0.35, 0.0, length(off)) * step(0.988, h);
                    float tw = 0.7 + 0.3 * sin(_Time.y * (2 + h * 5) + h * 100);
                    float vis = _Stars * (1 - _Overcast) * smoothstep(0.02, 0.35, d.y);
                    c += s * tw * vis * lerp(half3(1, 0.85, 0.7), half3(0.75, 0.85, 1), frac(h * 57)) * 0.9;
                    float m = dot(d, normalize(_MoonDir.xyz));
                    float disc = smoothstep(0.99925, 0.9994, m);
                    c += (disc * half3(1.0, 0.97, 0.88) * 1.3 + pow(saturate(m), 900) * 0.18 * half3(0.6, 0.7, 1)) * _Stars * (1 - _Overcast * 0.9);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
