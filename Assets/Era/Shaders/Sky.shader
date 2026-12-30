Shader "Era/Painted Sky"
{
    Properties {
        _Zenith("Zenith",Color)=(.18,.42,.62,1)
        _Horizon("Horizon",Color)=(.72,.81,.77,1)
        _SunDirection("Sun direction",Vector)=(.44,.65,-.5,0)
    }
    SubShader {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata {float4 vertex:POSITION;};
            struct v2f {float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
            float4 _Zenith,_Horizon,_SunDirection;
            v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.ray=v.vertex.xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            // Low, faceted silhouettes around the horizon. Sample the horizontal
            // direction as a unit circle to avoid a seam where azimuth wraps.
            float ridge(float2 q)
            {
                float2 i=floor(q),f=frac(q);
                float left=lerp(hash(i),hash(i+float2(0,1)),f.y);
                float right=lerp(hash(i+float2(1,0)),hash(i+1),f.y);
                return lerp(left,right,f.x);
            }
            float4 frag(v2f i):SV_Target {
                float3 d=normalize(i.ray);float h=saturate(d.y);
                float3 col=lerp(_Horizon.rgb,_Zenith.rgb,pow(h,.48));
                float sun=dot(d,normalize(_SunDirection.xyz));
                col+=float3(1,.77,.40)*pow(saturate(sun),48)*.32;
                col=lerp(col,float3(1.8,1.45,.88),smoothstep(.9993,.99965,sun));
                float2 p=d.xz/max(.12,d.y)*2.1+float2(_Time.y*.0015,0);
                float cloud=noise(p)*.55+noise(p*2.05)*.28+noise(p*4.1)*.12+noise(p*8.2)*.05;
                float c=smoothstep(.52,.73,cloud)*smoothstep(.03,.16,d.y);
                col=lerp(col,lerp(float3(.78,.84,.83),float3(1,.94,.80),cloud),c*.78);
                if(h<.27)
                {
                    float2 r=d.xz/max(length(d.xz),.01);
                    float peaks=.051+ridge(r*9.1)*.142+ridge(r*23)*.042+ridge(r*67)*.012;
                    float hills=.014+ridge(r*12.7+6)*.102+ridge(r*45)*.021+ridge(r*121)*.005;
                    float fade=smoothstep(.008,.127,h);
                    float3 distant=lerp(_Horizon.rgb,_Zenith.rgb,.26+.11*fade);
                    float3 nearRidge=lerp(_Horizon.rgb,_Zenith.rgb,.44+.16*fade)*float3(.84,.90,.86);
                    float glow=pow(saturate(sun),5);
                    float snow=smoothstep(.175,.224,peaks)*smoothstep(peaks-.027,peaks,h+.006*ridge(r*81));
                    distant=lerp(distant,_Horizon.rgb*1.14,snow*.70+glow*.23);
                    col=lerp(col,distant,1-smoothstep(peaks-.0016,peaks+.0016,h));
                    col=lerp(col,nearRidge,(1-smoothstep(hills-.0016,hills+.0016,h))*.85);
                    col=lerp(_Horizon.rgb,col,smoothstep(.0,.075,h));
                }
                return float4(col,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
