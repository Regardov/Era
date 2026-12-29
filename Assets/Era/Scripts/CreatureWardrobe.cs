using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Era
{
    // One static mesh per moving socket. Meshes and material are shared between
    // all live instances, including the gallery and the animation test scenes.
    internal static class CreatureWardrobe
    {
        const string Resource = "Creatures034/Regalia";
        static Material material;
        static readonly Dictionary<string, List<Section>> library = new Dictionary<string, List<Section>>();
        sealed class Section
        {
            public string joint;
            public Mesh mesh;
        }

        static void Load()
        {
            var data = Resources.Load<TextAsset>(Resource);
            var shader = Shader.Find("Era/Character Surface");
            if (data == null || shader == null) throw new InvalidDataException("Missing ERA creature regalia or shader");
            material = new Material(shader) { name = "ERA / carved cloth, hide and metal", enableInstancing = true };
            library.Clear();
            using var reader = new BinaryReader(new MemoryStream(data.bytes));
            if (reader.ReadUInt32() != 0x34334345) throw new InvalidDataException("Unexpected creature mesh version");
            int records = reader.ReadUInt16();
            for (int n = 0; n < records; n++)
            {
                string key = reader.ReadString(), socket = reader.ReadString();
                int count = 3 * reader.ReadUInt16();
                var vertices = new Vector3[count];
                var colors = new Color[count];
                var finish = new Vector2[count];
                var indices = new int[count];
                for (int i = 0; i < count; i += 3)
                {
                    Color rgb = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
                    if (QualitySettings.activeColorSpace == ColorSpace.Linear) rgb = rgb.linear;
                    var surface = new Vector2(reader.ReadByte() / 255f, reader.ReadByte() / 255f);
                    for (int j = i; j < i + 3; j++)
                    {
                        indices[j] = j;
                        colors[j] = rgb;
                        finish[j] = surface;
                        vertices[j] = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * .0001f;
                    }
                }
                var mesh = new Mesh { name = "ERA / " + key + " / " + socket,
                    vertices = vertices, colors = colors, uv2 = finish, triangles = indices };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                if (!library.TryGetValue(key, out var parts)) library[key] = parts = new List<Section>();
                parts.Add(new Section { joint = socket, mesh = mesh });
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected trailing creature mesh data");
        }

        public static CreatureMotion Equip(CreatureMotion actor, string key)
        {
            if (!Application.isPlaying) return actor;
            if (material == null) Load();
            if (!library.TryGetValue(key, out var parts))
            {
                Debug.LogError("Missing creature design " + key);
                return actor;
            }
            foreach (var part in parts)
            {
                Transform joint = null;
                if (part.joint == "body") joint = actor.body;
                else if (actor.skeletal != null) joint = actor.skeletal.Bone(part.joint);
                else
                {
                    foreach (var limb in actor.limbs) if (limb.name == part.joint) { joint = limb; break; }
                    if (joint == null)
                        foreach (var child in actor.GetComponentsInChildren<Transform>(true))
                            if (child.name == part.joint) { joint = child; break; }
                }
                if (joint == null)
                {
                    Debug.LogError("Missing joint " + part.joint + " on " + key);
                    continue;
                }
                var detail = new GameObject("Regalia / " + key);
                detail.layer = joint.gameObject.layer;
                detail.transform.SetParent(joint, false);
                // KayKit's imported skeleton faces local -Z.
                if (actor.skeletal != null) detail.transform.localRotation = Quaternion.Euler(0, 180, 0);
                detail.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                detail.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            return actor;
        }
    }
}
