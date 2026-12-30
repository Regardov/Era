using UnityEngine;
namespace Era
{
    // Cached relief chart; live markers are drawn separately without another world camera.
    public static class RealmCartography
    {
        public const int Resolution=384;
        public static float Extent=>GameData.ArenaRadius+14;
        public static Vector2 UV(Vector3 p)=>new Vector2(.5f+p.x/(Extent*2),.5f+p.z/(Extent*2));
        public static Texture2D Create()
        {
            int n=Resolution;float step=Extent*2/(n-1);var heights=new float[n*n];var pixels=new Color32[n*n];
            Color realm=CampaignData.GrassColors[WorldMap.Stage-1];
            Color low=Color.Lerp(new Color(.195f,.325f,.30f),realm,.12f);
            Color high=Color.Lerp(new Color(.68f,.65f,.43f),realm,.18f);
            var shallows=new Color(.37f,.70f,.68f);var water=new Color(.11f,.39f,.46f);
            var bank=new Color(.78f,.73f,.49f);var path=new Color(.89f,.78f,.56f);
            var ink=new Color(.102f,.194f,.184f);
            float edge=GameData.ArenaRadius;
            for(int y=0;y<n;y++)
            {
                float wz=y*step-Extent;
                float half=Mathf.Sqrt(Mathf.Max(0,(edge+5)*(edge+5)-wz*wz));
                int left=Mathf.Max(0,Mathf.FloorToInt((Extent-half)/step));
                int right=Mathf.Min(n-1,n-1-left);
                for(int x=left;x<=right;x++)heights[y*n+x]=WorldMap.Height(x*step-Extent,wz);
            }
            // Inset the rivers and illuminate the relief from the north-west. Fade
            // contour lines on flat ground so the starting meadow stays readable.
            for(int y=0;y<n;y++)
            {
                float wz=y*step-Extent;
                float riverA=WorldMap.RiverCenter(wz,0),riverB=WorldMap.RiverCenter(wz,1);
                float widthA=WorldMap.RiverWidth(wz,0),widthB=WorldMap.RiverWidth(wz,1);
                for(int x=0;x<n;x++)
                {
                    float wx=x*step-Extent,radius=Mathf.Sqrt(wx*wx+wz*wz);
                    int k=y*n+x;float h=heights[k];
                    if(radius>edge+1)
                    {
                        pixels[k]=(x+y)%6==0?new Color(.14f,.22f,.23f):new Color(.09f,.15f,.17f);
                        continue;
                    }
                    float dx=heights[k+1]-heights[k-1],dz=heights[k+n]-heights[k-n];
                    float slope=Mathf.Abs(dx)+Mathf.Abs(dz);
                    float light=Mathf.Clamp(1+.19f*(dx-dz),.72f,1.19f);
                    Color c=Color.Lerp(low,high,Mathf.InverseLerp(-5,9,h))*light;
                    float contour=1-Mathf.Abs(Mathf.Repeat(h,2.4f)-1.2f);
                    c=Color.Lerp(c,ink,Mathf.Clamp01((contour-.70f)*4)*Mathf.Min(.33f,slope*.46f));
                    float road=Mathf.Abs(wz-Mathf.Sin(wx*.026f)*8);
                    c=Color.Lerp(c,path,Mathf.Clamp01(2.4f-road)*.83f);
                    float river=Mathf.Min(Mathf.Abs(wx-riverA)-widthA,Mathf.Abs(wx-riverB)-widthB);
                    if(river<1.6f)c=river>0?Color.Lerp(c,bank,(1.6f-river)*.45f):Color.Lerp(water,shallows,Mathf.Clamp01(river+1.6f)*.48f);
                    pixels[k]=Color.Lerp(c,bank,Mathf.Clamp01(1.7f-Mathf.Abs(radius-edge)));
                }
            }
            foreach(var prop in WorldMap.Props)
            {
                Vector2 uv=UV(prop.position);int px=Mathf.RoundToInt(uv.x*(n-1)),py=Mathf.RoundToInt(uv.y*(n-1)),radius=prop.kind==0?Mathf.Max(1,Mathf.RoundToInt(prop.size*1.15f)):1;
                Color tint=prop.kind==0?Color.Lerp(low,new Color(.10f,.22f,.19f),.7f):prop.kind==1?new Color(.47f,.48f,.40f):low;
                for(int dy=-radius;dy<=radius;dy++)for(int dx=-radius;dx<=radius;dx++)
                {int x=px+dx,y=py+dy;if(x<0||y<0||x>=n||y>=n||dx*dx+dy*dy>radius*radius)continue;pixels[y*n+x]=tint*(dy>0?1.1f:.85f);}
            }
            foreach(var building in WorldMap.Buildings)
            {
                var uv=UV(building.position);int px=Mathf.RoundToInt(uv.x*(n-1)),py=Mathf.RoundToInt(uv.y*(n-1));
                float a=building.angle*Mathf.Deg2Rad,cos=Mathf.Cos(a),sin=Mathf.Sin(a);
                var extent=building.HalfSize/step;int limit=Mathf.CeilToInt(extent.magnitude)+1;
                for(int dy=-limit;dy<=limit;dy++)for(int dx=-limit;dx<=limit;dx++)
                {
                    int x=px+dx,y=py+dy;if(x<0||y<0||x>=n||y>=n)continue;
                    float lx=dx*cos-dy*sin,lz=dx*sin+dy*cos;
                    float border=Mathf.Max(Mathf.Abs(lx)-extent.x,Mathf.Abs(lz)-extent.y);
                    if(border>1)continue;
                    pixels[y*n+x]=border>0?ink:building.ruined?bank:lx<0?new Color(.83f,.51f,.30f):new Color(.61f,.31f,.20f);
                }
            }
            var texture=new Texture2D(n,n,TextureFormat.RGB24,false){name="Realm "+WorldMap.Stage+" / relief chart",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(false,true);return texture;
        }
    }
}
