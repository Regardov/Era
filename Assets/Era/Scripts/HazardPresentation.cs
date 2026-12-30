using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Era
{
    // One static, terrain-fitted decal per live attack. The two line renderers
    // retain the exact damage perimeter and the server-driven countdown.
    public sealed class HazardPresentation:MonoBehaviour
    {
        LineRenderer progress,boundary;
        MeshRenderer field;
        float duration;
        int previousStep;
        static readonly int Tint=Shader.PropertyToID("_Color");
        static MaterialPropertyBlock tint;

        // Synchronous main-thread scratch space for all attacks, including the
        // final boss's nine simultaneous circles. Unity copies the data on upload.
        static readonly List<Vector3> Points=new List<Vector3>(900);
        static readonly List<Color32> Colors=new List<Color32>(900);
        static readonly List<int> Triangles=new List<int>(4900);

        static int Add(Vector3 p,Color32 color)
        {
            Points.Add(p);Colors.Add(color);
            return Points.Count-1;
        }

        static void Triangle(int a,int b,int c)
        {
            Triangles.Add(a);Triangles.Add(b);Triangles.Add(c);
        }

        static Vector3 OnSlope(HazardState h,Vector3 offset,float lift=0)
        {
            offset.y=WorldMap.Height(h.position.x+offset.x,h.position.z+offset.z)-h.position.y+lift;
            return offset;
        }

        // Open chevrons point into the damaging side. A dark keyline keeps
        // them readable on both the gold paving and the winter grass.
        static void Chevron(HazardState h,Vector3 radial,float size,bool shadow)
        {
            var tangent=Vector3.Cross(radial,Vector3.up);
            var anchor=radial*(h.radius-.125f);
            float width=shadow?.92f:.72f;
            float depth=shadow?1.18f:1f;
            float inner=shadow?.45f:.55f;
            float lift=shadow?.023f:.032f;
            var color=shadow?new Color32(66,15,12,204):new Color32(255,215,132,249);
            Vector3 At(float x,float y)=>OnSlope(h,anchor+(tangent*x-radial*y)*size,lift);
            int k=Add(At(0,depth),color);
            Add(At(width,shadow?-.06f:.055f),color);
            Add(At(0,inner),color);
            Add(At(-width,shadow?-.06f:.055f),color);
            Triangle(k,k+1,k+2);Triangle(k,k+2,k+3);
        }

        void BuildField(HazardState h)
        {
            Points.Clear();Colors.Clear();Triangles.Clear();
            int sides=boundary.positionCount;
            int rings=Mathf.Clamp(Mathf.CeilToInt(h.radius/.78f),3,9);
            float band=Mathf.Min(h.radius*.26f,.89f);
            Add(OnSlope(h,Vector3.zero),new Color32(253,40,9,20));
            for(int j=1;j<=rings+1;j++)
            {
                bool rim=j>rings;
                int start=Points.Count;
                float t=j/(float)rings;
                float radius=(h.radius-band)*t;
                var color=rim?new Color32(255,32,5,121):new Color32(244,23,6,(byte)(20+t*t*29));
                for(int i=0;i<sides;i++)
                {
                    Vector3 p=boundary.GetPosition(i);
                    if(!rim)p=OnSlope(h,p*(radius/h.radius));
                    Add(p,color);
                    int a=start+i,b=start+(i+1)%sides;
                    if(j==1)Triangle(0,b,a);
                    else
                    {
                        Triangle(a-sides,b-sides,a);
                        Triangle(b-sides,b,a);
                    }
                }
            }

            int count=h.radius<3.6f?6:8;
            float size=Mathf.Clamp(h.radius*.15f,.31f,.52f);
            for(int i=0;i<count;i++)
            {
                float angle=(i+.5f)*Mathf.PI*2/count;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Chevron(h,radial,size,true);
                Chevron(h,radial,size,false);
            }
            var go=new GameObject("Attack / terrain wash and warning marks");
            go.transform.SetParent(transform,false);
            var mesh=new Mesh{name="Attack / fitted footprint"};
            go.AddComponent<OwnedVisualResource>().mesh=mesh;
            mesh.SetVertices(Points);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Triangles,0);
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            field=go.AddComponent<MeshRenderer>();
            field.sharedMaterial=PresentationFx.SharedMaterial;
            field.shadowCastingMode=ShadowCastingMode.Off;
            field.receiveShadows=false;
            field.sortingOrder=1;
            boundary.sortingOrder=2;
            progress.sortingOrder=3;
            tint??=new MaterialPropertyBlock();
        }

        public void Present(HazardState h)
        {
            if(progress==null)
            {
                boundary=GetComponent<LineRenderer>();
                if(boundary==null||boundary.positionCount<3||h.radius<=0)return;
                var go=new GameObject("Attack countdown / exact boundary");
                go.transform.SetParent(transform,false);
                progress=go.AddComponent<LineRenderer>();
                progress.sharedMaterial=PresentationFx.SharedMaterial;
                progress.useWorldSpace=false;
                progress.positionCount=0;
                progress.widthMultiplier=.16f;
                progress.shadowCastingMode=ShadowCastingMode.Off;
                progress.receiveShadows=false;
                duration=Mathf.Max(.01f,h.delay);
                BuildField(h);
            }

            // Persistent pools retain both the wash and the marks after firing.
            float charge=1-Mathf.Clamp01(h.delay/duration);
            float strength=Mathf.Lerp(.70f,1f,Mathf.SmoothStep(0,1,charge));
            tint.SetColor(Tint,h.triggered?new Color(1,.80f,.58f,.95f):new Color(1,1,1,strength));
            field.SetPropertyBlock(tint);
            progress.enabled=!h.triggered;
            if(h.triggered)return;
            Color c=Color.Lerp(new Color(1,.76f,.24f,.95f),new Color(1,.95f,.73f,1),charge);
            progress.startColor=progress.endColor=c;

            // Interpolate the tip between terrain samples without modifying
            // the fixed circumference. Correct a reversed step on resync too.
            int sides=boundary.positionCount;
            float cursor=charge*sides;
            int step=Mathf.Min(sides-1,Mathf.FloorToInt(cursor));
            progress.positionCount=step+2;
            Vector3 offset=Vector3.up*.025f;
            for(int i=Mathf.Min(previousStep,step);i<=step;i++)
                progress.SetPosition(i,boundary.GetPosition(i)+offset);
            var tip=Vector3.Lerp(boundary.GetPosition(step),boundary.GetPosition((step+1)%sides),cursor-step);
            progress.SetPosition(step+1,tip+offset);
            previousStep=step;
        }
    }
}
