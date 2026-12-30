using UnityEngine;
using UnityEngine.Rendering;

namespace Era
{
    // One planar footprint for both the authoritative hit and the projected outline.
    public readonly struct StrikeFootprint
    {
        public readonly Vector3 origin, forward;
        public readonly float reach, radius;
        public const float RearLimit = -.1f;
        public StrikeFootprint(WorldState state, EnemyState e)
        {
            forward=e.attackDirection;
            origin=e.attackStyle==3 ? e.attackPosition : e.position;
            if(e.attackStyle==4)
            {
                var dive=Vector3.ProjectOnPlane(e.attackPosition-e.position,Vector3.up).magnitude;
                origin=ActorBodies.Move(state,e.position,forward*Mathf.Min(4,dive),ActorBodies.Enemy(e),e.id,false);
                origin.y=WorldMap.Ground(origin)+.7f;
            }
            reach=e.attackStyle==4 ? 2.4f : e.attackStyle==3 || e.attackStyle==2 ? 0 : EnemyCatalog.Reach(e.kind);
            float scale=e.summonGeneration>0 && e.kind==EnemyKind.Slime ? .6f : 1;
            radius=e.attackStyle==3 ? 3 : e.attackStyle==2 ? 2.5f : .9f+EnemyCatalog.Radius(e.kind)*scale*.3f;
        }

        public bool Contains(Vector3 point)
        {
            var delta=point-origin;
            delta.y=0;
            float along=Vector3.Dot(delta,forward);
            if(reach>0 && along<0 && along<=RearLimit*delta.magnitude)return false;
            return (delta-forward*Mathf.Clamp(along,0,reach)).sqrMagnitude<radius*radius;
        }
    }

    sealed class AttackMark
    {
        readonly LineRenderer line;
        readonly Vector3[] border=new Vector3[48];
        int serial=-1;
        Vector3 last,projection;
        public AttackMark(Transform parent)
        {
            var obj=new GameObject("Attack hitbox warning");
            obj.transform.SetParent(parent,false);
            line=obj.AddComponent<LineRenderer>();
            line.useWorldSpace=true;
            line.sharedMaterial=PresentationFx.SharedMaterial;
            line.loop=true;
            line.shadowCastingMode=ShadowCastingMode.Off;
            line.receiveShadows=false;
            line.numCornerVertices=2;
            line.positionCount=border.Length;
        }

        public void Hide(){if(line.enabled)line.enabled=false;}
        public void Retire(){Object.Destroy(line.gameObject);}
        public void Show(WorldState state,EnemyState e)
        {
            line.enabled=true;
            float t=1-Mathf.Clamp01(e.meleeWindup/Mathf.Max(.001f,e.attackDuration));
            Color colour=e.attackStyle==2 ? new Color(.8f,.55f,1) :
                Color.Lerp(new Color(1,.53f,.12f),new Color(1,.14f,.065f),t);
            colour.a=.76f+.24f*t;
            line.startColor=line.endColor=colour;
            line.widthMultiplier=.068f+.057f*t*t;
            if(serial==e.attackSerial && e.attackStyle!=4 && (last-e.position).sqrMagnitude<.0025f)return;
            var shape=new StrikeFootprint(state,e);
            if(serial==e.attackSerial && e.attackStyle==4 && (shape.origin-projection).sqrMagnitude<.0025f)return;
            projection=shape.origin;
            last=e.position;
            serial=e.attackSerial;
            Vector3 axis=shape.reach>0 ? shape.forward : Vector3.forward;
            var right=Vector3.Cross(Vector3.up,axis);
            for(int i=0;i<border.Length;i++)
            {
                Vector3 p;
                if(shape.reach==0)
                {
                    float a=2*Mathf.PI*i/border.Length;
                    p=shape.origin+(axis*Mathf.Cos(a)+right*Mathf.Sin(a))*shape.radius;
                }
                else if(i<21)
                {
                    float a=Mathf.PI*(i/20f-.5f);
                    p=shape.origin+axis*(shape.reach+Mathf.Cos(a)*shape.radius)+right*(Mathf.Sin(a)*shape.radius);
                }
                else
                {
                    // Trace both sides, then the short backward arc and the notch at the feet.
                    int j=i<=34?i-21:47-i;
                    var side=i<=34?right:-right;
                    if(j<7)p=shape.origin+side*shape.radius+axis*(shape.reach*(6-j)/7f);
                    else
                    {
                        float a=Mathf.Asin(StrikeFootprint.RearLimit);
                        p=shape.origin+(axis*Mathf.Sin(a)+side*Mathf.Cos(a))*(shape.radius*(13-j)/6f);
                    }
                }
                p.y=WorldMap.Support(p,shape.origin.y)+.078f;
                border[i]=p;
            }
            line.SetPositions(border);
        }
    }
}
