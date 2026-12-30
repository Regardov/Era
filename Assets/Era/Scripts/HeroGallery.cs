using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    // One plinth, seven inlaid leaves. All stone courses and enamel are one
    // vertex-coloured draw call shared by the title, selection and lobby.
    public sealed class HeroGallery : MonoBehaviour
    {
        const float Height=.31f;
        readonly Vector3 basePoint=new Vector3(1,0,-1);
        Transform lightRig;
        void Awake()
        {
            var stone=new GameObject("Compass of the seven realms");
            stone.transform.SetParent(transform,false);
            stone.transform.position=basePoint;
            var owned=stone.AddComponent<OwnedVisualResource>();
            owned.material=new Material(Shader.Find("Era/Character Surface")){name="Slate, brass and malachite"};
            owned.mesh=Inlay();
            stone.AddComponent<MeshFilter>().sharedMesh=owned.mesh;
            stone.AddComponent<MeshRenderer>().sharedMaterial=owned.material;
            lightRig=new GameObject("Gallery lights").transform;
            lightRig.SetParent(transform,false);
            Lamp(new Vector3(2.8f,4.7f,-3.3f),new Color(1,.84f,.63f),1.35f);
            Lamp(new Vector3(-1,3.8f,2),new Color(.72f,.87f,1),1.1f);
        }

        void Lamp(Vector3 point,Color color,float power)
        {
            var lamp=new GameObject("Raking light").AddComponent<Light>();
            lamp.transform.SetParent(lightRig,false);
            lamp.transform.position=basePoint+point;
            lamp.transform.LookAt(basePoint+Vector3.up*1.95f);
            lamp.type=LightType.Spot;lamp.spotAngle=61;lamp.range=9;
            lamp.color=color;lamp.intensity=power;
            lamp.shadows=LightShadows.None;
        }

        public void Frame(Camera camera,HeroMotion hero,GameApp app)
        {
            float t=Time.unscaledTime;
            bool centre=app.Page==MenuPage.Characters || app.State!=null;
            // Keep the model inside its new panel even on the first frame of a page change.
            float offset=centre?-.023f:.179f;
            float motion=PresentationMotion.Intensity;
            float spin=motion*Mathf.Sin(t*.32f);
            hero.transform.SetPositionAndRotation(basePoint+Vector3.up*Height,
                Quaternion.Euler(0,157+spin*9,0));
            hero.transform.localScale=Vector3.one*1.65f;
            camera.fieldOfView=36;
            float distance=Mathf.Max(8.65f,9.3f/camera.aspect);
            var view=Quaternion.Euler(8.5f,-27+spin*1.7f,0);
            float visibleWidth=2*distance*Mathf.Tan(18*Mathf.Deg2Rad)*camera.aspect;
            var focus=hero.transform.position+Vector3.up*1.83f;
            camera.transform.SetPositionAndRotation(focus+view*new Vector3(-offset*visibleWidth,0,-distance),view);
        }

        static Mesh Inlay()
        {
            var points=new List<Vector3>(4200);
            var colors=new List<Color>(4200);
            var surface=new List<Vector2>(4200);
            Color Stone(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c.linear;}
            Color slate=Stone("526568"),edge=Stone("2D4247"),rim=Stone("B78A4B"),gold=Stone("EDC981");
            Color copper=Stone("89633C"),jade=Stone("24645F"),mint=Stone("589B88");
            Vector3 P(float angle,float radius,float height) =>
                new Vector3(Mathf.Sin(angle)*radius,height,Mathf.Cos(angle)*radius);
            void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint,bool metal=false)
            {
                points.Add(a);points.Add(b);points.Add(c);
                var finish=metal?new Vector2(.42f,.48f):new Vector2(.15f,.015f);
                for(int j=0;j<3;j++){colors.Add(tint);surface.Add(finish);}
            }
            void Band(float inner,float low,float outer,float high,Color tint,bool metal=false)
            {
                for(int j=0;j<56;j++)
                {
                    float a=j*Mathf.PI/28,b=(j+1)*Mathf.PI/28;
                    var u=P(a,inner,low);var v=P(b,inner,low);
                    var w=P(b,outer,high);var x=P(a,outer,high);
                    Color paint=tint*(.94f+.026f*(j/2%4));
                    Tri(u,x,w,paint,metal);
                    if(inner>0)Tri(u,w,v,paint,metal);
                }
            }
            Band(0,Height,.87f,Height,slate);
            Band(.87f,Height,.9f,Height,rim,true);
            Band(.9f,Height,1.52f,Height,edge);
            Band(1.52f,Height,1.552f,Height,gold,true);
            Band(1.552f,Height,1.76f,Height,slate);
            Band(1.76f,Height,1.84f,.246f,rim,true);
            Band(1.84f,.246f,1.84f,.195f,copper,true);
            Band(1.84f,.195f,1.80f,.17f,edge);
            Band(1.80f,.17f,1.80f,.085f,jade);
            Band(1.80f,.085f,1.93f,.033f,slate);
            Band(1.93f,.033f,1.93f,-.21f,edge);
            for(int j=0;j<14;j++)
            {
                float a=j*Mathf.PI/7;
                float r=j%2==0?1.46f:1.26f;
                var start=P(a,.95f,.315f);var tip=P(a,r,.315f);
                var left=P(a-.115f,1.16f,.315f);var right=P(a+.115f,1.16f,.315f);
                var ridge=P(a,1.16f,.339f);
                Tri(start,left,ridge,jade);Tri(ridge,left,tip,mint);
                Tri(start,ridge,right,rim,true);Tri(ridge,tip,right,copper,true);
                var q=P(a,1.573f,.315f);var k=P(a,1.72f,.315f);
                var l=P(a-.044f,1.645f,.315f);var h=P(a+.044f,1.645f,.315f);
                Tri(q,l,k,gold,true);Tri(q,k,h,rim,true);
            }
            var mesh=new Mesh{name="Seven leaves / stone inlay"};
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetUVs(1,surface);
            int[] indices=new int[points.Count];for(int i=0;i<indices.Length;i++)indices[i]=i;
            mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
