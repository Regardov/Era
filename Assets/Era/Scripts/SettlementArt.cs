using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Era
{
    // One library of palette-indexed Blender meshes. Houses share their mesh
    // within a realm. Player collision and roof support stay with WorldMap.
    static class SettlementArt
    {
        public const string RootName = "Architecture 034";
        public static readonly string[] Names = {
            "Timber cottage", "Copper forge", "Herbalist lodge", "Old stone ruin",
            "Waystone sanctuary", "Citadel rampart"
        };

        // CurrentVersion 28 also exists as a checked-in baked scene. Replace
        // only its three old architecture branches when loading that scene.
        public static Transform UpgradeBakedScene(Transform parent, int stage)
        {
            if (parent.Find(RootName) != null) return null;
            bool legacy = false;
            foreach (Transform child in parent)
            {
                if (child.name != "08 / Autumn cottages and roofless ruins" &&
                    child.name != "07 / Continuous stone perimeter" &&
                    child.name != "05 / Ancient landmarks") continue;
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
                legacy = true;
            }
            return legacy ? Build(parent, stage) : null;
        }

        public static Transform Build(Transform parent, int stage)
        {
            var models = LoadLibrary(stage);
            var shader = Shader.Find("Era/Faceted Realm");
            if (shader == null) throw new InvalidDataException("Missing settlement shader");
            var material = new Material(shader) {name="Settlement / painted facets",enableInstancing=true};
            material.SetFloat("_Bounce",.16f);
            var root = new GameObject(RootName).transform;
            root.SetParent(parent,false);
            int intact=0;
            foreach (var b in WorldMap.Buildings)
            {
                int variant=b.ruined ? 3 : intact++ % 3;
                Place(root, models[variant], material, b.position, b.angle, b.size);
            }
            foreach (var point in WorldMap.Landmarks)
            {
                // Sample the perimeter so the complete mosaic clears the terrain.
                var origin=WorldMap.OnGround(point.x,point.z);
                for (int i=0;i<32;i++)
                {
                    float angle=i*Mathf.PI/16;
                    origin.y=Mathf.Max(origin.y,WorldMap.Height(point.x+Mathf.Cos(angle)*3.5f,
                        point.z+Mathf.Sin(angle)*3.5f));
                }
                Place(root, models[4], material, origin+Vector3.up*.04f, 0, 1);
            }
            // Twelve independently culled batches instead of 96 renderers.
            const int count=96, batch=8;
            float radius=GameData.ArenaRadius-2;
            float width=2*radius*Mathf.Tan(Mathf.PI/count)+.35f;
            float scale=width/models[5].bounds.size.x;
            var section = new CombineInstance[batch];
            for (int i=0;i<count;i+=batch)
            {
                for (int j=0;j<batch;j++)
                {
                    float angle=(i+j)*360f/count,rad=angle*Mathf.Deg2Rad;
                    var point=WorldMap.OnGround(Mathf.Sin(rad)*radius,Mathf.Cos(rad)*radius);
                    section[j]=new CombineInstance{mesh=models[5],
                        transform=Matrix4x4.TRS(point,Quaternion.Euler(0,angle,0),new Vector3(scale,1,1))};
                }
                var strip=new Mesh{name=Names[5]};
                strip.CombineMeshes(section);
                Place(root,strip,material,Vector3.zero,0,1);
            }
            if (Application.isPlaying) Object.Destroy(models[5]);
            else Object.DestroyImmediate(models[5]);
            return root;
        }

        static void Place(Transform parent,Mesh mesh,Material mat,Vector3 pos,float angle,float scale)
        {
            var go=new GameObject(mesh.name);
            go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;
            go.transform.localRotation=Quaternion.Euler(0,angle,0);
            go.transform.localScale=Vector3.one*scale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }

        static Mesh[] LoadLibrary(int stage)
        {
            var data=Resources.Load<TextAsset>("Architecture034/Settlement");
            if (data==null) throw new InvalidDataException("Missing Blender settlement library");
            using var reader=new BinaryReader(new MemoryStream(data.bytes,false));
            if (reader.ReadUInt32()!=0x34415245 || reader.ReadByte()!=Names.Length)
                throw new InvalidDataException("Unsupported settlement library");
            int slots=reader.ReadByte();
            if (slots!=40) throw new InvalidDataException("Settlement palette changed");
            var palette=new Color[slots];
            Color accent=CampaignData.Color(stage);
            for (int i=0;i<slots;i++)
            {
                var c=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),255);
                Color rgb=c;
                // Matching palette indices are listed in ArtSource/Architecture034/meshes.json.
                if (i==4) rgb=Color.Lerp(rgb,accent,.54f); // shutters and pennants
                if (i==28 || i==29) rgb=Color.Lerp(rgb,accent,.72f); // cut gems
                if (stage>1 && (i<4 || i>=32)) rgb=Color.Lerp(rgb,accent,.19f);
                if (stage>1 && i>=13 && i<=16) rgb=Color.Lerp(rgb,accent,.12f);
                float light=i==19 || i==20 || i==28 || i==29 ? 2.4f : 1;
                palette[i]=rgb.linear*light;
                palette[i].a=1;
            }
            var models=new Mesh[Names.Length];
            for (int i=0;i<models.Length;i++)models[i]=ReadMesh(reader,palette,Names[i]);
            if (reader.BaseStream.Position!=reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected bytes after settlement meshes");
            return models;
        }

        static Mesh ReadMesh(BinaryReader reader, Color[] palette, string name)
        {
            int pointCount=reader.ReadUInt16(),faceCount=reader.ReadUInt16();
            var points=new Vector3[pointCount];
            for(int i=0;i<pointCount;i++)
                points[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            // Only split at face boundaries so that the triangulation of a
            // planar shingle never introduces a diagonal shading seam.
            var vertices=new List<Vector3>(faceCount*4);
            var colors=new List<Color>(faceCount*4);
            var indices=new List<int>(faceCount*6);
            for(int f=0;f<faceCount;f++)
            {
                int mat=reader.ReadByte(),length=reader.ReadByte(),start=vertices.Count;
                if(mat>=palette.Length || length<3)throw new InvalidDataException("Invalid face in "+name);
                for(int j=0;j<length;j++)
                {
                    int point=reader.ReadUInt16();
                    if(point>=pointCount)throw new InvalidDataException("Invalid index in "+name);
                    vertices.Add(points[point]);
                    colors.Add(palette[mat]);
                    if(j<2)continue;
                    indices.Add(start);
                    indices.Add(start+j-1);
                    indices.Add(start+j);
                }
            }
            var mesh=new Mesh{name=name};
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
