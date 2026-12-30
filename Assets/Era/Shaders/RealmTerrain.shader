Shader "Era/Realm Terrain"
{
    Properties {_Color("Meadow tint",Color)=(.4,.57,.27,1) _MainTex("Meadow",2D)="white"{} _StoneTex("Rock",2D)="white"{} _RealmStage("Realm",Float)=1}
    SubShader {
        Tags {"RenderType"="Opaque"}
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex,_StoneTex,_EraGroundMarks,_EraFieldBrush;
        fixed4 _Color;float _RealmStage;
        half4 _FieldTone,_FieldShadow,_FieldSun,_PathTone;
        struct Input {float3 worldPos;float3 worldNormal;};

        void surf(Input i,inout SurfaceOutputStandard o)
        {
            float2 p=i.worldPos.xz;
            // Blend two brush sizes and working angles. Packed strokes are
            // prefiltered so the meadow settles into broad shapes at distance.
            float2 rotated=float2(.8*p.x+.6*p.y,.8*p.y-.6*p.x);
            half4 brush=tex2D(_EraFieldBrush,p*.186);
            half4 wash=tex2D(_EraFieldBrush,rotated*.029);
            half4 stain=tex2D(_EraFieldBrush,p*.011+float2(.18,.47));
            half3 contact=tex2D(_EraGroundMarks,p/640+.5).rgb;
            half3 detail=tex2D(_MainTex,rotated*.214).rgb;
            half3 rock=tex2D(_StoneTex,p*.167).rgb;
            half stoneLight=dot(rock,half3(.24,.56,.20));
            half luma=dot(detail,half3(.28,.55,.17));
            half slope=saturate((.985-i.worldNormal.y)*3.95);
            half grassLight=saturate(.49+(wash.g-.5)*.81+(stain.g-.5)*.75+(brush.g-.5)*.27);
            half3 field=lerp(_FieldShadow.rgb,_FieldTone.rgb,smoothstep(.04,.69,grassLight));
            field=lerp(field,_FieldSun.rgb,smoothstep(.55,.95,grassLight)*.64);
            // Grazing light over the shorter, trampled grass.
            field*=.84+.23*luma+.52*(brush.r-.45)+.23*(wash.a-.45);
            field*=1-.14*wash.b;

            float roadDistance=abs(p.y-sin(p.x*.026)*8);
            float edge=roadDistance+(wash.g-.5)*.93+(brush.g-.5)*.44;
            half lane=1-smoothstep(1.02,2.24,edge);
            half track=1-smoothstep(.04,.32,abs(edge-.72));
            half chips=brush.b*1.6;
            half3 path=_PathTone.rgb*(.84+.27*stoneLight+.20*(wash.r-.5)-track*.125);
            path=lerp(path,path*half3(.83,.88,.92)+.062,saturate(chips));
            half3 ground=lerp(field,path,saturate(max(lane*.94,contact.b*(.85+.22*brush.g))));
            half3 outcrop=lerp(_FieldShadow.rgb,half3(.21,.22,.20),.77)*(.67+stoneLight*.9);
            ground=lerp(ground,outcrop,slope*.74);

            float river0=48+sin(p.y*.019+_RealmStage*.3)*16+sin(p.y*.043)*4;
            float river1=-96+sin(p.y*.016-_RealmStage*.5)*21;
            float width=sin(p.y*.027+_RealmStage)*.35;
            float bank=min(abs(p.x-river0)-3.2,abs(p.x-river1)-2.1)-width;
            half bed=1-smoothstep(-.28,1.53,bank+(brush.g-.5)*.79);
            half wet=1-smoothstep(-.15,.42,bank);
            half3 shingle=lerp(_PathTone.rgb*half3(.71,.81,.95),half3(.092,.16,.15),wet);
            shingle*=.70+stoneLight*.51+chips*.36+.44*wash.b;
            ground=lerp(ground,shingle,bed);
            // A broad contact tint ties tree roots, mossy rocks and doorsteps
            // to the ground even outside the directional shadow cascades.
            o.Albedo=ground*lerp(half3(1,1,1),half3(.56,.64,.65),contact.g);
            o.Emission=o.Albedo*.041;
            [branch]if(wet>.01)
            {
                float ripple=abs(sin(p.x*4+sin(p.y*3+_Time.y*.65))+sin(p.y*4.7-_Time.y*.8));
                o.Emission+=half3(.032,.068,.054)*pow(saturate(1-ripple*.78),8)*wet;
            }
            o.Smoothness=lerp(.075,.21,wet);o.Metallic=0;
            o.Occlusion=.98-contact.g*.32;o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
