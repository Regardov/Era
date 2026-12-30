using UnityEngine;

namespace Era
{
    // Clip the spring arm against the two roof planes and all four walls
    // of a rotated building. The near clip plane needs a little extra room.
    public static class OrbitClearance
    {
        public const float Padding = .235f;

        static bool Clip(float gap, float rate, ref float enter, ref float exit)
        {
            if (Mathf.Abs(rate) < .000001f) return gap >= 0;
            float t = gap / rate;
            if (rate > 0) exit = Mathf.Min(exit, t);
            else enter = Mathf.Max(enter, t);
            return exit >= enter;
        }

        public static float Building(WorldBuilding b, Vector3 origin, Vector3 ray, float reach)
        {
            var delta = origin - b.position;
            float broad = reach + 4.4f * b.size + Padding;
            if (delta.x * delta.x + delta.z * delta.z > broad * broad) return reach;
            var half = b.HalfSize + Vector2.one * Padding;
            var inv = Quaternion.Euler(0, -b.angle, 0);
            var p = inv * delta;
            var d = inv * ray;
            float lo = 0, hi = reach;
            if (!Clip(half.x - p.x, d.x, ref lo, ref hi) ||
                !Clip(half.x + p.x, -d.x, ref lo, ref hi) ||
                !Clip(half.y - p.z, d.z, ref lo, ref hi) ||
                !Clip(half.y + p.z, -d.z, ref lo, ref hi)) return reach;

            float top = b.PlatformTop(b.position) - origin.y + Padding * 1.53f;
            float pitch = b.ruined ? 0 : .53f;
            if (!Clip(top - pitch * p.x, d.y + pitch * d.x, ref lo, ref hi) ||
                !Clip(top + pitch * p.x, d.y - pitch * d.x, ref lo, ref hi)) return reach;
            return Mathf.Max(.025f, lo - .02f);
        }

        public static float Walls(Vector3 origin, Vector3 ray, float reach)
        {
            foreach (var b in WorldMap.Buildings) reach = Building(b, origin, ray, reach);
            foreach(var centre in WorldMap.Landmarks)
            {
                float dx=origin.x-centre.x,dz=origin.z-centre.z,limit=reach+4;
                if(dx*dx+dz*dz>limit*limit)continue;
                foreach(var offset in WorldMap.PillarOffsets)
                {
                    var q=centre+offset;
                    float x=origin.x-q.x,z=origin.z-q.z;
                    const float radius=WorldMap.ColumnRadius+.17f;
                    float a=ray.x*ray.x+ray.z*ray.z,b=x*ray.x+z*ray.z;
                    float d=b*b-a*(x*x+z*z-radius*radius);
                    if(a<.00001f || d<=0 || b>=0)continue;
                    float root=Mathf.Sqrt(d);
                    float enter=Mathf.Max(0,(-b-root)/a),exit=Mathf.Min(reach,(-b+root)/a);
                    if(enter>exit)continue;
                    float top=WorldMap.Ground(q)+2.84f;
                    if(Clip(top-origin.y,ray.y,ref enter,ref exit))
                        reach=Mathf.Min(reach,Mathf.Max(.025f,enter-.02f));
                }
            }
            return reach;
        }

        public static Vector3 Orbit(float pitch,float yaw)
            => Quaternion.Euler(pitch, yaw, 0) * Vector3.back;

        // A temporary high angle keeps the hero in view when the boom is
        // trapped against a facade. Release only after the obstacle has passed.
        public static float Elevation(Vector3 pivot,float yaw,float pitch,float distance,float last,float dt)
        {
            float desired = pitch;
            if (Walls(pivot, Orbit(pitch,yaw),distance) < 3.1f)
            {
                float lo = Mathf.Max(0,pitch), hi = 86;
                for(int i=0;i<7;i++)
                {
                    float test = (lo + hi) * .5f;
                    if(Walls(pivot,Orbit(test,yaw),distance)<3.1f)lo=test;
                    else hi=test;
                }
                desired=hi;
            }
            float correction = desired-pitch;
            if (last > correction) correction = PresentationMotion.Damp(last, correction, 7f, dt);
            return Mathf.Min(correction,86-pitch);
        }

        static bool Blocked(Vector3 point, bool roots)
            => point.y < WorldMap.Ground(point) + .66f || (roots && WorldTreeLayout.ContainsTrunk(point, .25f));

        public static float Landscape(Vector3 origin,Vector3 ray,float distance)
        {
            bool roots=origin.x*origin.x+origin.z*origin.z<100*100;
            int samples=Mathf.Max(1,Mathf.CeilToInt(distance/(roots?.18f:.34f)));
            float clear=0;
            for(int i=1;i<=samples;i++)
            {
                float along=distance*i/samples;
                if(Blocked(origin+ray*along,roots))
                {
                    for(int j=0;j<8;j++)
                    {
                        float mid=(clear+along)*.5f;
                        if(Blocked(origin+ray*mid,roots))along=mid;
                        else clear=mid;
                    }
                    return clear;
                }
                clear=along;
            }
            return distance;
        }
    }
}
