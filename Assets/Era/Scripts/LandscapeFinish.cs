using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Era
{
    // One world-space field for static ground contact and plant clearance. It
    // works with the original baked meadow and with freshly generated realms.
    internal sealed class LandscapeFinish
    {
        const int Resolution=1024;
        const float Size=640f,Scale=Resolution/Size;
        const int Across=6;
        readonly Texture2D ground;
        static Texture2D strokes;
        readonly Material pigment;
        readonly Renderer[] patches=new Renderer[Across*Across];
        readonly List<Mesh> owned=new List<Mesh>();
        readonly Transform root;
        readonly System.Random random;
        readonly Color flower,second,stem;
        internal int flowers,porches;
        internal bool clearShrines;
        static readonly int Contact=Shader.PropertyToID("_EraGroundMarks");
        static readonly int Brush=Shader.PropertyToID("_EraFieldBrush");
        static readonly int[] Petal={0xF5EAC0,0xF4C05F,0xDEEFE5,0xEB9959,0xECC5CB,0xDFE8ED,0xF1DAFA};
        static readonly int[] Accent={0xA6B9E0,0xC76342,0x7FADD6,0xE2B681,0xAD99C7,0x89C6CB,0xC88BBF};
        static Color Tone(int h)=>new Color32((byte)(h>>16),(byte)(h>>8),(byte)h,255);

        public LandscapeFinish(Transform parent,int stage)
        {
            root=new GameObject("09 / Wayside flowers and doorstep masonry").transform;
            root.SetParent(parent,false);
            random=new System.Random(8127+stage*819);
            flower=Tone(Petal[stage-1]);second=Tone(Accent[stage-1]);
            stem=Color.Lerp(CampaignData.GrassColors[stage-1],Tone(0x47604E),.58f);

            var mask=new Color32[Resolution*Resolution];
            foreach(var prop in WorldMap.Props)
            {
                float radius=prop.size*(prop.kind==0?.58f:prop.kind==1?.96f:.38f);
                Stamp(mask,prop.position,radius,radius,0,prop.kind==0?2.45f*prop.size:1f,.18f,false);
                if(prop.kind==1)
                    Stamp(mask,prop.position+new Vector3(.82f,0,-.35f)*prop.size,.49f*prop.size,.49f*prop.size,0,.65f,.14f,false);
            }
            var beds=new Patch[Across*Across];
            foreach(var b in WorldMap.Buildings)
            {
                var half=b.HalfSize;
                Stamp(mask,b.position,half.x+.33f,half.y+.33f,b.angle,1.56f,.76f,true);
                if(b.ruined)continue;
                var facing=Quaternion.Euler(0,b.angle,0);
                var door=b.position+facing*Vector3.back*(2.61f*b.size);
                Stamp(mask,door+facing*Vector3.back*.72f,.96f,1.38f,b.angle,1.45f,.91f,true);
                Stair(Bed(beds,door),b,facing);
            }
            foreach(var p in WorldMap.Landmarks)
                Stamp(mask,p,3.98f,3.98f,0,1.89f,.88f,false,true);
            Stamp(mask,Vector3.zero,16.75f,16.75f,0,10f,.49f,false);
            clearShrines=true;
            foreach(var p in WorldMap.Landmarks)
                for(int i=0;i<32;i++)
                {
                    float a=i*Mathf.PI/16;
                    var edge=p+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*3.5f;
                    if(mask[Pixel(edge)].r<224)clearShrines=false;
                }

            Scatter(mask,beds);
            pigment=new Material(Shader.Find("Era/Faceted Realm")){name="Wayside / matte petals and slate"};
            pigment.SetFloat("_Cull",0);
            pigment.SetFloat("_Bounce",.13f);
            for(int i=0;i<beds.Length;i++)
                if(beds[i]!=null)patches[i]=beds[i].Build(root,pigment,owned);
            ground=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true){
                name="Realm contact / "+stage,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            ground.SetPixels32(mask);ground.Apply(false,true);
            if(strokes==null)strokes=PaintBrush();
            Shader.SetGlobalTexture(Contact,ground);
            Shader.SetGlobalTexture(Brush,strokes);
        }

        public void Cull(Vector3 eye)
        {
            foreach(var r in patches)
                if(r!=null)r.enabled=r.bounds.SqrDistance(eye)<125*125;
        }

        public void Dispose(bool ownDrawables)
        {
            Object.Destroy(ground);
            if(!ownDrawables)return;
            Object.Destroy(pigment);
            foreach(var mesh in owned)Object.Destroy(mesh);
        }

        static int Pixel(Vector3 point)=>Mathf.Clamp((int)(point.z*Scale+512),0,1023)*Resolution+
            Mathf.Clamp((int)(point.x*Scale+512),0,1023);

        // R density exclusion, G contact darkening, B earth apron, A low
        // foliage exclusion for the stone platforms in the baked meadow.
        static void Stamp(Color32[] map,Vector3 p,float w,float h,float angle,float falloff,
            float soil,bool rectangle,bool clearLowPlants=false)
        {
            float a=angle*Mathf.Deg2Rad,c=Mathf.Cos(a),s=Mathf.Sin(a);
            float reach=(rectangle?Mathf.Sqrt(w*w+h*h):w)+falloff+1;
            int x0=Mathf.Max(0,(int)((p.x-reach)*Scale+512)),x1=Mathf.Min(1023,(int)((p.x+reach)*Scale+512));
            int y0=Mathf.Max(0,(int)((p.z-reach)*Scale+512)),y1=Mathf.Min(1023,(int)((p.z+reach)*Scale+512));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
            {
                float dx=(x-511.5f)/Scale-p.x,dz=(y-511.5f)/Scale-p.z;
                float d=rectangle?Mathf.Max(Mathf.Abs(c*dx-s*dz)-w,Mathf.Abs(s*dx+c*dz)-h):Mathf.Sqrt(dx*dx+dz*dz)-w;
                if(d>falloff)continue;
                float shade=Mathf.SmoothStep(1,0,d/falloff);
                float close=Mathf.SmoothStep(1,0,d/.62f);
                ref var pixel=ref map[y*Resolution+x];
                pixel.r=(byte)Mathf.Max(pixel.r,close*255);
                pixel.g=(byte)Mathf.Max(pixel.g,shade*152+close*103);
                pixel.b=(byte)Mathf.Max(pixel.b,shade*soil*255);
                if(clearLowPlants)pixel.a=(byte)Mathf.Max(pixel.a,close*255);
            }
        }

        // A seamless packed texture. Short overlapping strokes in red, wash
        // in green, stones in blue and tightly clustered taller grasses in alpha.
        static Texture2D PaintBrush()
        {
            const int n=256;
            var map=new Color32[n*n];
            var rng=new System.Random(3537);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)map[y*n+x]=new Color32(128,128,0,128);
            for(int layer=0;layer<4;layer++)
            {
                int count=layer==0?3600:layer==1?227:layer==2?441:130;
                for(int k=0;k<count;k++)
                {
                    int cx=rng.Next(n),cy=rng.Next(n);
                    float a=(float)rng.NextDouble()*Mathf.PI,c=Mathf.Cos(a),s=Mathf.Sin(a);
                    int length=layer==0?rng.Next(2,7):layer==1?rng.Next(6,32):layer==2?rng.Next(1,5):rng.Next(7,22);
                    float width=length*(layer==0?.24f:layer==1?.68f:layer==2?.59f:.8f);
                    float tint=rng.Next(11,245);
                    for(int j=-length;j<=length;j++)for(int i=-length;i<=length;i++)
                    {
                        float u=(c*i+s*j)/length,v=(c*j-s*i)/width,d=u*u+v*v;
                        if(d>=1)continue;
                        float t=1-d;
                        ref var p=ref map[((j+cy)&255)*n+((i+cx)&255)];
                        if(layer==0)p.r=(byte)Mathf.Lerp(p.r,tint,Mathf.Min(1,t*1.6f));
                        else if(layer==1)p.g=(byte)Mathf.Lerp(p.g,tint,t);
                        else if(layer==2)p.b=(byte)Mathf.Lerp(p.b,Mathf.Clamp(144+(u-v)*66,32,254),Mathf.Min(1,t*2));
                        else p.a=(byte)Mathf.Lerp(p.a,tint,t);
                    }
                }
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,true){
                name="Meadow / layered strokes",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
            tex.SetPixels32(map);tex.Apply(true,true);return tex;
        }

        float Next(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        static Patch Bed(Patch[] beds,Vector3 p)
        {
            int k=Mathf.Clamp((int)((p.z+300)/100),0,5)*Across+Mathf.Clamp((int)((p.x+300)/100),0,5);
            return beds[k]??(beds[k]=new Patch());
        }

        void Stair(Patch bed,WorldBuilding b,Quaternion facing)
        {
            // The threshold occupies the recessed half metre up to the
            // existing wall capsule. The foot of the stairs follows the slope.
            Vector3 at=b.position+facing*Vector3.back*(2.54f*b.size+.32f);
            float rise=b.position.y+.055f*b.size-WorldMap.Ground(at);
            if(rise<.07f)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt(rise/.22f),1,4);
            var side=facing*Vector3.right;var front=facing*Vector3.back;
            float depth=(.39f+.09f*b.size)/steps;
            for(int i=0;i<steps;i++)
            {
                float half=(.76f+.05f*i)*b.size;
                Vector3 center=b.position+front*(2.495f*b.size+depth*(i+.48f));
                float top=b.position.y+.053f*b.size-rise*i/steps;
                float bottom=Mathf.Min(top-.12f,Mathf.Min(WorldMap.Ground(center+side*half),WorldMap.Ground(center-side*half))-.17f);
                center.y=top;
                bed.Slab(center,side*half,front*(depth*.54f),top-bottom,i%2==0?Tone(0x9E927F):Tone(0x867D6F));
            }
            porches++;
        }

        void Scatter(Color32[] map,Patch[] beds)
        {
            for(int cluster=0;cluster<1450;cluster++)
            {
                float x=Next(-283,283),z=Next(-283,283);
                bool bank=cluster<226,edge=cluster>=226&&cluster<353;
                if(bank)
                {
                    int river=cluster%2;
                    x=WorldMap.RiverCenter(z,river)+(random.Next(2)==0?1:-1)*(WorldMap.RiverWidth(z,river)+Next(.42f,2.4f));
                }
                if(edge)z=Mathf.Sin(x*.026f)*8+(random.Next(2)==0?1:-1)*Next(2.2f,3.8f);
                if(x*x+z*z>290*290)continue;
                var petal=random.Next(3)==0?second:flower;
                float turn=Next(0,6.28f);
                int count=random.Next(3,8);
                for(int n=0;n<count;n++)
                {
                    float d=Mathf.Sqrt(n)*Next(.17f,.72f),a=turn+n*2.39996f;
                    var p=new Vector3(x+d*Mathf.Cos(a),0,z+d*Mathf.Sin(a));
                    if(map[Pixel(p)].r>16||Mathf.Abs(p.z-Mathf.Sin(p.x*.026f)*8)<1.9f||WorldMap.InWater(p.x,p.z,.23f))continue;
                    p.y=WorldMap.Ground(p)-.049f;
                    Patch bed=Bed(beds,p);
                    float size=Next(.77f,1.26f);
                    var top=p+new Vector3(Mathf.Cos(a)*.075f,bank?.80f:.44f,Mathf.Sin(a)*.075f)*size;
                    var fx=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var fy=Vector3.Cross(fx,Vector3.up);
                    bed.Leaf(p,top,fy*.016f*size,stem);
                    bed.Leaf(p,top,fx*.016f*size,stem);
                    for(int i=0;i<4;i++)
                    {
                        float b=a+i*2.39996f;
                        var dir=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                        var tip=p+(dir*Next(.10f,.26f)+Vector3.up*Next(.24f,bank?.67f:.35f))*size;
                        bed.Leaf(p,tip,Vector3.Cross(dir,Vector3.up)*(.054f*size),Color.Lerp(stem,Tone(0x96A861),Next(0,.82f)));
                    }
                    if(bank)
                    {
                        bed.Lance(top,Vector3.up*.193f*size,fx*.035f*size,fy*.035f*size,Tone(0xA46A37));
                        continue;
                    }
                    bed.Flower(top,fx,fy,petal,.088f*size);
                    flowers++;
                }
            }
        }

        sealed class Patch
        {
            readonly List<Vector3> pos=new List<Vector3>();
            readonly List<Color32> col=new List<Color32>();
            readonly List<int> indices=new List<int>();

            int Add(Vector3 p,Color c){pos.Add(p);col.Add(c.linear);return pos.Count-1;}
            void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(c,d,a);}
            public void Leaf(Vector3 p,Vector3 tip,Vector3 side,Color color)
            {
                Vector3 mid=Vector3.Lerp(p,tip,.61f)+Vector3.up*.017f;
                int a=Add(p,color*.69f);Add(mid-side,color);Add(mid+side,color*1.03f);Add(tip,color*1.14f);
                Tri(a,a+1,a+2);Tri(a+1,a+3,a+2);
            }
            public void Lance(Vector3 basePoint,Vector3 h,Vector3 x,Vector3 y,Color color)
            {
                int a=Add(basePoint,color*.78f);
                Vector3 mid=basePoint+h*.51f;
                Add(mid+x,color);Add(mid+y,color*.89f);Add(mid-x,color);Add(mid-y,color*.94f);
                Add(basePoint+h,color*1.23f);
                for(int i=0;i<4;i++)
                {
                    int b=a+1+i,c=a+1+(i+1)%4;
                    Tri(a,b,c);Tri(a+5,c,b);
                }
            }
            public void Flower(Vector3 top,Vector3 x,Vector3 y,Color petal,float r)
            {
                // Raised, five-lobed corolla with a separate pollen centre.
                Vector3 axis=Vector3.up+x*.23f;
                int a=Add(top,petal*.74f);
                for(int i=0;i<5;i++)
                {
                    float f=i*Mathf.PI*.4f;
                    Vector3 radial=(x*Mathf.Cos(f)+y*Mathf.Sin(f))*r;
                    Vector3 cross=Vector3.Cross(radial,axis);
                    var tip=top+radial+axis*r*.32f-Vector3.up*radial.x*.16f;
                    var mid=Vector3.Lerp(top,tip,.67f);
                    int k=Add(mid-cross*.38f,petal*.9f);Add(tip,petal);Add(mid+cross*.38f,petal*.98f);
                    Quad(a,k+2,k+1,k);
                }
                Lance(top,axis*r*.48f,x*r*.34f,y*r*.34f,Tone(0xE5A14D));
            }
            public void Slab(Vector3 top,Vector3 x,Vector3 z,float height,Color stone)
            {
                int a=pos.Count;
                for(int i=0;i<3;i++)
                {
                    Vector3 p=top-Vector3.up*(i==0?height:i==1?.036f:0);
                    var c=stone*(i==0?.58f:i==1?.87f:1f);
                    var w=x*(i==2?.97f:1);var d=z*(i==2?.84f:1);
                    Add(p-w-d,c);Add(p+w-d,c);Add(p+w+d,c);Add(p-w+d,c);
                }
                Quad(a+8,a+9,a+10,a+11);
                for(int k=0;k<8;k++)
                {
                    int i=a+k,j=(k%4==3)?i-3:i+1;
                    Quad(i,j,j+4,i+4);
                }
            }
            public Renderer Build(Transform parent,Material material,List<Mesh> owned)
            {
                var mesh=new Mesh{name="Wildflowers, reed beds and steps",indexFormat=pos.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(pos);mesh.SetColors(col);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                owned.Add(mesh);
                var go=new GameObject(mesh.name);go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                return renderer;
            }
        }
    }
}
