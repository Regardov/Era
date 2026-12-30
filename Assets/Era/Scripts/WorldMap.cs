using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    public struct WorldProp
    {
        public Vector3 position;
        public float size, angle;
        public int kind;
    }
    public struct WorldBuilding
    {
        public Vector3 position;
        public float angle,size;
        public bool ruined;
        public Vector2 HalfSize=>new Vector2(3.3f,2.6f)*size;
        public float PlatformTop(Vector3 point)
        {
            if(ruined)return position.y+.72f*size;
            var local=Quaternion.Euler(0,-angle,0)*(point-position);
            // Same pitch and ridge as the Blender kit, with a level lip outside the eaves.
            return position.y+Mathf.Max(1.305f*size,3.054f*size-Mathf.Abs(local.x)*.53f);
        }
    }

    // Shared terrain and collision definitions. No client-only decorative physics affects movement.
    public static class WorldMap
    {
        public static int Stage {get;private set;}=1;
        static List<WorldProp> props;
        static List<WorldBuilding> buildings;
        public static List<WorldProp> Props=>props??(props=CreateProps());
        public static List<WorldBuilding> Buildings=>buildings??(buildings=CreateBuildings());
        public static readonly Vector3[] Landmarks = { WorldTreeLayout.Sanctuary, new Vector3(-95,0,70), new Vector3(105,0,80), new Vector3(60,0,-110) };
        public static void SetStage(int stage)
        {stage=Mathf.Clamp(stage,1,CampaignData.StageCount);if(Stage==stage)return;Stage=stage;props=null;buildings=null;}
        public static float Height(float x,float z)
        {
            float height=NaturalHeight(x,z);
            for(int river=0;river<2;river++)
            {
                float width=RiverWidth(z,river),distance=Mathf.Abs(x-RiverCenter(z,river));
                if(distance>=width+3)continue;
                float water=RiverWaterHeight(z,river);
                if(distance<width)height=water-.65f*(1-distance*distance/(width*width));
                else height=Mathf.Lerp(water,height,Mathf.SmoothStep(0,1,(distance-width)/3));
            }
            return height;
        }
        static float NaturalHeight(float x,float z)
        {
            float r=Mathf.Sqrt(x*x+z*z),blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(16,39,r));
            foreach(var landmark in Landmarks)if(landmark.x!=0||landmark.z!=0)
                blend*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(7,Stage>=4?25:17,Vector2.Distance(new Vector2(x,z),new Vector2(landmark.x,landmark.z))));
            float broad=(Mathf.PerlinNoise(x*.012f+Stage*7.31f,z*.012f+91)-.45f)*(10+Stage*1.7f);
            float ridge=Mathf.Sin(x*.022f+Stage*.8f)*Mathf.Cos(z*.019f-Stage*.37f)*(2.2f+Stage*.35f);
            float detail=(Mathf.PerlinNoise(x*.046f+19,z*.046f+Stage*2)-.5f)*1.2f;
            float knolls=Mathf.Sin(x*.052f+Stage)*Mathf.Sin(z*.041f)*1.5f;
            return (broad+ridge+detail+knolls)*blend;
        }
        public static float RiverCenter(float z,int river)=>river==0?48+Mathf.Sin(z*.019f+Stage*.3f)*16+Mathf.Sin(z*.043f)*4:-96+Mathf.Sin(z*.016f-Stage*.5f)*21;
        public static float RiverWidth(float z,int river)=>(river==0?3.2f:2.1f)+Mathf.Sin(z*.027f+Stage)*.35f;
        public static float RiverWaterHeight(float z,int river)=>NaturalHeight(RiverCenter(z,river),z)-.12f;
        public static bool InWater(float x,float z,float margin=0)
        {for(int river=0;river<2;river++)if(Mathf.Abs(x-RiverCenter(z,river))<RiverWidth(z,river)+margin)return true;return false;}
        public static float Ground(Vector3 position) => Height(position.x, position.z);
        public static Vector3 OnGround(float x, float z) => new Vector3(x, Height(x,z), z);
        // The three stone uprights in the exported sanctuary are 120 degrees apart.
        // Leave the central mosaic open for movement.
        public const float ColumnRadius=.53f;
        public static readonly Vector3[] PillarOffsets={
            new Vector3(2.94f,0,0),new Vector3(-1.47f,0,2.5461f),new Vector3(-1.47f,0,-2.5461f)
        };
        static Vector3 ResolveSanctuary(Vector3 p,float radius)
        {
            float clearance=ColumnRadius+radius;
            foreach(var centre in Landmarks)
            {
                float dx=p.x-centre.x,dz=p.z-centre.z;
                float limit=2.94f+clearance;
                if(dx*dx+dz*dz>limit*limit)continue;
                foreach(var axis in PillarOffsets)
                {
                    float x=dx-axis.x,z=dz-axis.z,sq=x*x+z*z;
                    if(sq>=clearance*clearance)continue;
                    if(sq<.000001f){x=1;z=0;sq=1;}
                    float k=clearance/Mathf.Sqrt(sq);
                    dx=axis.x+x*k;dz=axis.z+z*k;
                    p.x=centre.x+dx;p.z=centre.z+dz;
                }
            }
            return p;
        }
        public static bool ClearLocation(Vector3 point,float clearance)
        {
            if(WorldTreeLayout.ContainsTrunk(point,clearance)||(ResolveSanctuary(point,clearance)-point).sqrMagnitude>.000001f)return false;
            if(new Vector2(point.x,point.z).magnitude>GameData.ArenaRadius-clearance-8||InWater(point.x,point.z,clearance))return false;
            foreach(var building in Buildings)if(BuildingContains(building,point,clearance))return false;
            foreach(var prop in Props)
                if(prop.kind!=2&&Vector2.Distance(new Vector2(point.x,point.z),new Vector2(prop.position.x,prop.position.z))<(prop.kind==0?.48f:.85f)*prop.size+clearance)return false;
            for(int i=0;i<8;i++)
            {float a=i*Mathf.PI/4;if(Mathf.Abs(Height(point.x+Mathf.Cos(a)*clearance,point.z+Mathf.Sin(a)*clearance)-point.y)>clearance*.22f)return false;}
            return true;
        }
        public static Vector3 RandomClearLocation(System.Random random,float clearance,Vector3 avoid,float separation)
        {
            for(int attempt=0;attempt<1024;attempt++)
            {
                float a=(float)random.NextDouble()*Mathf.PI*2,r=Mathf.Sqrt((float)random.NextDouble())*(GameData.ArenaRadius-32);
                var point=OnGround(Mathf.Cos(a)*r,Mathf.Sin(a)*r);
                if(Vector3.Distance(point,avoid)>=separation&&ClearLocation(point,clearance))return point;
            }
            // The sanctuary is authored flat and clear; retain a safe fallback for future terrain.
            foreach(var point in Landmarks)if(Vector3.Distance(point,avoid)>=separation&&ClearLocation(OnGround(point.x,point.z),clearance))return OnGround(point.x,point.z);
            return OnGround(WorldTreeLayout.Sanctuary.x,WorldTreeLayout.Sanctuary.z);
        }
        public static string Region(Vector3 p)
        {
            if (p.sqrMagnitude < 38*38) return "THE WAKING SANCTUARY";
            if (p.x < -45) return "LAVENDER GROVE";
            if (p.z < -50) return "AMBERWILDS";
            if (p.x > 50) return "THE FALLEN GARDENS";
            return "MOSS LIGHT MEADOWS";
        }
        static List<WorldProp> CreateProps()
        {
            var result = new List<WorldProp>(); var random = new System.Random(91247+Stage*513);
            for (int i = 0; i < 560; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2;
                float r = 24 + Mathf.Sqrt((float)random.NextDouble()) * (GameData.ArenaRadius-40);
                var p = OnGround(Mathf.Sin(a)*r, Mathf.Cos(a)*r);
                if(InWater(p.x,p.z,1.3f))continue;
                bool settlement=false;foreach(var building in Buildings)if(BuildingContains(building,p,4)){settlement=true;break;}if(settlement)continue;
                int kind = i < 240 ? 0 : i<350?1:2;
                float size = kind == 0 ? .85f+(float)random.NextDouble()*1.05f : kind==1?.7f+(float)random.NextDouble()*1.8f:.65f+(float)random.NextDouble()*.8f;
                if(kind==0&&i%9==0)size*=1.65f;
                result.Add(new WorldProp { position = p, size = size, kind = kind, angle = (float)random.NextDouble()*360 });
            }
            return result;
        }
        static List<WorldBuilding> CreateBuildings()
        {
            var result=new List<WorldBuilding>();var rng=new System.Random(68423+Stage*917);
            for(int i=0;i<32;i++)for(int attempt=0;attempt<12;attempt++)
            {
                float angle=i*2.399963f+Stage*.41f+attempt*.08f,r=48+Mathf.Sqrt(i/31f)*194;
                var p=OnGround(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r);bool clear=!InWater(p.x,p.z,8);
                foreach(var landmark in Landmarks)if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(landmark.x,landmark.z))<20)clear=false;
                foreach(var other in result)if(Vector3.Distance(other.position,p)<19)clear=false;
                float min=p.y,max=p.y;
                for(int k=0;k<8;k++){float a=k*Mathf.PI/4,h=Height(p.x+Mathf.Cos(a)*6,p.z+Mathf.Sin(a)*6);min=Mathf.Min(min,h);max=Mathf.Max(max,h);}
                if(!clear||max-min>2.6f)continue;
                var building=new WorldBuilding{position=new Vector3(p.x,max,p.z),size=.85f+(float)rng.NextDouble()*.25f,angle=(float)rng.NextDouble()*360,ruined=i%4==3};
                // Foundations follow the high side of a hill. Keep at least one
                // eave within a normal jump, including room for the capsule to clear it.
                var side=Quaternion.Euler(0,building.angle,0)*Vector3.right;
                var runUp=side*(building.HalfSize.x+1.6f);
                float bestApproach=Mathf.Max(Ground(p+runUp),Ground(p-runUp));
                // Preserve existing seeded layouts, including the downstream prop sequence.
                // This sample is the generation clearance, separate from the playable roof.
                float landing=building.position.y+(building.ruined?.72f:
                    1.992f-(building.HalfSize.x-.6f)*.204f)*building.size;
                if(landing-bestApproach>1.91f)continue;
                result.Add(building);break;
            }
            return result;
        }
        public static bool BuildingContains(WorldBuilding building,Vector3 point,float margin)
        {
            var local=Quaternion.Euler(0,-building.angle,0)*(point-building.position);var half=building.HalfSize;
            return Mathf.Abs(local.x)<half.x+margin&&Mathf.Abs(local.z)<half.y+margin;
        }
        public static Vector3 Resolve(Vector3 from, Vector3 delta, float radius)
            =>Resolve(from,delta,radius,from.y);
        public static Vector3 Resolve(Vector3 from, Vector3 delta, float radius,float actorFeet)
        {
            Vector3 next = from + delta;
            var planar = Vector2.ClampMagnitude(new Vector2(next.x,next.z), GameData.ArenaRadius-radius-6);
            next.x=planar.x; next.z=planar.y;
            for (int pass=0; pass<2; pass++)
            {
            next=ResolveSanctuary(WorldTreeLayout.ResolveTrunk(next,radius),radius);
            foreach(var building in Buildings)
            {
                float bound=4.4f*building.size+radius;
                if(Mathf.Abs(next.x-building.position.x)>bound||Mathf.Abs(next.z-building.position.z)>bound)continue;
                var inverse=Quaternion.Euler(0,-building.angle,0);var local=inverse*(next-building.position);var half=building.HalfSize+Vector2.one*radius;
                if(Mathf.Abs(local.x)>=half.x||Mathf.Abs(local.z)>=half.y)continue;
                if(actorFeet>=building.PlatformTop(next)-.035f)continue;
                // One 18 cm collision substep climbs at most 9.54 cm on a pitched roof.
                if(BuildingContains(building,from,0) && actorFeet>=building.PlatformTop(from)-.035f &&
                    actorFeet>=building.PlatformTop(next)-.13f)continue;
                if(half.x-Mathf.Abs(local.x)<half.y-Mathf.Abs(local.z))local.x=(local.x<0?-1:1)*half.x;
                else local.z=(local.z<0?-1:1)*half.y;
                var corrected=building.position+Quaternion.Euler(0,building.angle,0)*local;next.x=corrected.x;next.z=corrected.z;
            }
            foreach (var prop in Props)
            {
                if(prop.kind==2)continue; // Low shrubs bend visually and do not trap movement.
                float extent = (prop.kind == 0 ? 0.48f : 0.85f)*prop.size + radius;
                float dx=next.x-prop.position.x, dz=next.z-prop.position.z;
                float sq=dx*dx+dz*dz;
                if (sq>=extent*extent) continue;
                if (sq<0.0001f) { dx=1; dz=0; sq=1; }
                float scale=extent/Mathf.Sqrt(sq); next.x=prop.position.x+dx*scale; next.z=prop.position.z+dz*scale;
            }
            }
            var inside=Vector2.ClampMagnitude(new Vector2(next.x,next.z),GameData.ArenaRadius-radius-6);next.x=inside.x;next.z=inside.y;
            return WorldTreeLayout.ResolveTrunk(next,radius);
        }
        public static float Support(Vector3 point,float previousFeet)
        {
            float support=Ground(point);
            foreach(var building in Buildings)
            {
                float bound=4.4f*building.size;
                if(Mathf.Abs(point.x-building.position.x)>bound||Mathf.Abs(point.z-building.position.z)>bound||!BuildingContains(building,point,0))continue;
                float top=building.PlatformTop(point);
                if(top>support&&previousFeet>=top-.16f)support=top;
            }
            return support;
        }
        public static void PopulateChests(WorldState state)
        {
            var positions = new List<Vector2> { new Vector2(6,2), new Vector2(-11,10), new Vector2(16,-12) };
            for(int i=0;i<GameData.ChestCount-3;i++) { float a=i*2.399963f; float r=35+Mathf.Sqrt(i/(float)(GameData.ChestCount-4))*(GameData.ArenaRadius-60); positions.Add(new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r)); }
            for(int i=0;i<positions.Count;i++)
            {
                var v=positions[i];if(i>2){float a=(state.stage-1)*.63f;v=new Vector2(v.x*Mathf.Cos(a)-v.y*Mathf.Sin(a),v.x*Mathf.Sin(a)+v.y*Mathf.Cos(a));} var p=Resolve(OnGround(v.x,v.y),Vector3.zero,1);
                p.y=Ground(p); int tier=i>4 && i%4==0 ? 1 : 0;
                int baseCost=Mathf.RoundToInt((tier==1?30:10+(i%5)*2)*(1+.10f*(state.stage-1)));
                state.chests.Add(new ChestState { id=state.nextId++,position=p,baseCost=baseCost,cost=GameData.ChestPrice(baseCost,state.openedChests),tier=tier });
            }
        }
    }
}
