using UnityEngine;
using UnityEngine.Rendering;

namespace Era
{
    public sealed class WorldEnvironment : MonoBehaviour
    {
        public const int CurrentVersion=28;
        public int bakedVersion,stage=1;
        public string mapName="Seven Realms / streams, rolling hills, old trees and living meadow";
        bool runtimeGenerated;
        static Material skyMaterial;
        Transform upgradedArchitecture;
        internal LandscapeFinish landscape;

        // Sky, mist, sun and ground make up a single key per biome. Colours are
        // authored in sRGB. Global shader vectors below are converted exactly once.
        readonly struct Scheme
        {
            public readonly Color sky,haze,key,meadow,shade,straw,path;
            public readonly float power;
            public Scheme(int zenith,int horizon,int light,float brightness,int field,int loam,int seed,int road)
            {
                sky=Rgb(zenith);haze=Rgb(horizon);key=Rgb(light);power=brightness;
                meadow=Rgb(field);shade=Rgb(loam);straw=Rgb(seed);path=Rgb(road);
            }
            static Color Rgb(int h)=>new Color32((byte)(h>>16),(byte)(h>>8),(byte)h,255);
        }
        static readonly Scheme[] Schemes={
            new Scheme(0x548FAF,0xC2D3C9,0xFFE6BF,1.10f,0x819855,0x446951,0xC8BF6B,0xCEAC76),
            new Scheme(0x7294A6,0xECCDA9,0xFFDEAB,1.06f,0xB08B50,0x766745,0xDCBC75,0xC9976F),
            new Scheme(0x4D83B5,0xB5D9E5,0xEDF3FF,1.15f,0x699786,0x455F63,0xB7CDC1,0xBCAE90),
            new Scheme(0x7F717C,0xDEB294,0xFFD4A0,1.03f,0x957556,0x5C504B,0xC0915A,0xCA926C),
            new Scheme(0x444364,0x9898AD,0xE2CCDD,.95f,0x526F66,0x374C56,0x9CA982,0x958271),
            new Scheme(0x3D5978,0x8FAFC0,0xDEEBFF,1.04f,0x6C8179,0x414F60,0xADBDAD,0xA29B8C),
            new Scheme(0x463765,0xAB94BA,0xFBD0EA,.96f,0x826D91,0x4F4F6F,0xC99FB4,0xAF8E85)
        };

        void Awake()
        {
            if(Application.isPlaying && bakedVersion==CurrentVersion)
            {
                upgradedArchitecture=SettlementArt.UpgradeBakedScene(transform,stage);
                Finish();
            }
        }

        public void Build()
        {
            bakedVersion=CurrentVersion;stage=WorldMap.Stage;runtimeGenerated=Application.isPlaying;
            SceneryBuilder.Build(transform,stage);
            SettlementArt.Build(transform,stage);
            var v=new VisualFactory();
            var lighting=v.Group("06 / Realm lighting",transform);
            var sun=new GameObject("Realm sun").AddComponent<Light>();sun.transform.SetParent(lighting,false);
            var fill=new GameObject("Sky bounce").AddComponent<Light>();fill.transform.SetParent(lighting,false);
            Finish();
        }

        static Quaternion SunAngle(int s)=>Quaternion.Euler(39+s%3*5,-32+s*13,0);

        void Finish()
        {
            var scheme=Schemes[stage-1];
            foreach(var lamp in GetComponentsInChildren<Light>(true))
            {
                if(lamp.name=="Realm sun")
                {
                    lamp.type=LightType.Directional;
                    lamp.color=scheme.key;
                    lamp.intensity=scheme.power;
                    lamp.shadows=LightShadows.Soft;
                    lamp.shadowStrength=.70f;
                    lamp.shadowNormalBias=.32f;
                    lamp.shadowBias=.035f;
                    lamp.transform.rotation=SunAngle(stage);
                    RenderSettings.sun=lamp;
                }
                else if(lamp.name=="Sky bounce")
                {
                    lamp.type=LightType.Directional;
                    lamp.color=Color.Lerp(scheme.sky,new Color(.87f,.95f,1),.57f);
                    lamp.intensity=.24f;
                    lamp.shadows=LightShadows.None;
                    lamp.transform.rotation=Quaternion.Euler(32,148+stage*13,0);
                }
            }
            ApplyAtmosphere();
            if(Application.isPlaying)landscape=new LandscapeFinish(transform,stage);
        }

        public static void ApplyAtmosphere()
        {
            int s=WorldMap.Stage;
            var scheme=Schemes[s-1];
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Color.Lerp(scheme.sky,scheme.haze,.61f);
            RenderSettings.ambientEquatorColor=Color.Lerp(scheme.haze,scheme.shade,.49f)*.84f;
            RenderSettings.ambientGroundColor=Color.Lerp(scheme.shade,scheme.path,.38f)*.71f;
            RenderSettings.ambientIntensity=1f;
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=scheme.haze;
            RenderSettings.fogDensity=s==5?.0062f:s>=4?.0054f:.0049f;
            Shader.SetGlobalVector("_FieldTone",scheme.meadow.linear);
            Shader.SetGlobalVector("_FieldShadow",scheme.shade.linear);
            Shader.SetGlobalVector("_FieldSun",scheme.straw.linear);
            Shader.SetGlobalVector("_PathTone",scheme.path.linear);
            var shader=Shader.Find("Era/Painted Sky");
            if(shader!=null)
            {
                if(skyMaterial==null)skyMaterial=new Material(shader){name="Realm sky"};
                skyMaterial.SetColor("_Zenith",scheme.sky);
                skyMaterial.SetColor("_Horizon",scheme.haze);
                skyMaterial.SetVector("_SunDirection",SunAngle(s)*Vector3.back);
                RenderSettings.skybox=skyMaterial;
            }
        }
        void OnDestroy()
        {
            landscape?.Dispose(!runtimeGenerated);
            // Baked terrain uses serialized assets. Only the replacement models
            // of a legacy scene are runtime-owned alongside the fresh worlds.
            Transform owner=runtimeGenerated?transform:upgradedArchitecture;
            if(owner==null)return;
            var meshes=new System.Collections.Generic.HashSet<Mesh>();var materials=new System.Collections.Generic.HashSet<Material>();
            foreach(var f in owner.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh!=null&&f.sharedMesh.name!="Sphere"&&f.sharedMesh.name!="Cylinder"&&f.sharedMesh.name!="Cube"&&f.sharedMesh.name!="Capsule"&&f.sharedMesh.name!="Quad")meshes.Add(f.sharedMesh);
            foreach(var r in owner.GetComponentsInChildren<Renderer>(true))foreach(var material in r.sharedMaterials)if(material!=null)materials.Add(material);
            foreach(var mesh in meshes)Destroy(mesh);foreach(var material in materials)Destroy(material);
        }
    }
}
