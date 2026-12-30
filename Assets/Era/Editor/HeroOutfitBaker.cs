using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Era.Editor
{
    // Bake once in the editor. The player never imports Blender files or JSON.
    public static class HeroOutfitBaker
    {
        const string Folder = "Assets/Era/Resources/Outfits034";
        const string Source = "ArtSource/Characters/Outfits034/";
#pragma warning disable CS0649
        [Serializable] sealed class Dye { public string key, hex; }
        [Serializable] sealed class Patch { public string name, hex, edit; public int first, count; }
        [Serializable] sealed class Vertex { public float[] p, w; public int[] j; }
        [Serializable] sealed class Garment
        {
            public string hero;
            public Dye[] palette;
            public Patch[] ranges, sections;
            public string[] bones;
            public Vertex[] vertices;
            public int[] triangles;
        }
#pragma warning restore CS0649

        [MenuItem("ERA/Art/Bake hero outfits")]
        public static void Prepare()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Era/Resources", "Outfits034");
            Bake("Ember", "Shoulder_Armor_L", ArcherAnimationImporter.VisualScale);
            Bake("Lumen", "AW_Belt", AuraWeaverImporter.VisualScale);
            Bake("Echo", "Blender character / Echo", 1f);
            AssetDatabase.SaveAssets();
        }

        static Color DyeColor(string hex)
        {
            if (!ColorUtility.TryParseHtmlString("#" + hex, out var c))
                throw new InvalidDataException(hex);
            return c;
        }

        static void Bake(string hero, string target, float scale)
        {
            var data = JsonUtility.FromJson<Garment>(File.ReadAllText(Source + hero + ".json"));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Era/Resources/Characters/" + hero + ".prefab");
            if (!prefab || prefab.GetComponent<AuthoredCharacter>().model != hero || data.hero != hero)
                throw new InvalidDataException("Mismatched outfit " + hero);
            var root = Object.Instantiate(prefab);
            try
            {
                var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == target);
                string path = Folder + "/" + hero + ".asset";
                var outfit = AssetDatabase.LoadAssetAtPath<HeroOutfit>(path);
                var mesh = Merge(data, skin, root.transform, scale, outfit ? outfit.mesh : null);
                if (mesh.vertexCount != skin.sharedMesh.vertexCount + data.triangles.Length ||
                    mesh.GetIndexCount(mesh.subMeshCount - 1) != data.triangles.Length)
                    throw new InvalidDataException("Stale garment geometry for " + hero);
                if (!outfit)
                {
                    outfit = ScriptableObject.CreateInstance<HeroOutfit>();
                    AssetDatabase.CreateAsset(outfit, path);
                    outfit.mesh = mesh;
                    outfit.trim = new Material(Shader.Find("Era/Character Surface")) {name = hero + " / trim"};
                    AssetDatabase.AddObjectToAsset(mesh, outfit);
                    AssetDatabase.AddObjectToAsset(outfit.trim, outfit);
                }
                else
                {
                    EditorUtility.SetDirty(mesh);
                }
                outfit.rendererName = target;
                outfit.keys = data.palette.Select(d => d.key).ToArray();
                outfit.values = data.palette.Select(d => DyeColor(d.hex)).ToArray();
                EditorUtility.SetDirty(outfit);
                if (!outfit.Dress(root.GetComponent<HeroMotion>()))
                    throw new InvalidDataException("Invalid outfit " + hero);
                Debug.Log($"ERA_OUTFIT {hero} +{data.triangles.Length / 3} faces, {skin.bones.Length} bones, {outfit.mesh.blendShapeCount} shapes");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static BoneWeight Weight(Vertex v, int[] map)
        {
            int Bone(int i) => i < v.j.Length ? map[v.j[i]] : 0;
            float W(int i) => i < v.w.Length ? v.w[i] : 0f;
            if (v.j.Length != v.w.Length || v.w.Length > 4 || Mathf.Abs(v.w.Sum() - 1f) > .0001f)
                throw new InvalidDataException("Invalid garment weights");
            return new BoneWeight {
                boneIndex0 = Bone(0), boneIndex1 = Bone(1), boneIndex2 = Bone(2), boneIndex3 = Bone(3),
                weight0 = W(0), weight1 = W(1), weight2 = W(2), weight3 = W(3)
            };
        }

        static void Paint(Patch[] patches, Color[] colors)
        {
            foreach (var patch in patches)
            {
                if (string.IsNullOrEmpty(patch.hex)) continue;
                var color = DyeColor(patch.hex).linear;
                for (int i = patch.first; i < patch.first + patch.count; ++i) colors[i] = color;
            }
        }

        // Echo's imported body uses one vertex per triangle corner. Keep its
        // four morph channels and edit only the ranges marked by Blender.
        static void Tailor(Patch[] patches, Vector3[] vertices, Vector3[] normals)
        {
            foreach (var patch in patches)
            {
                if (string.IsNullOrEmpty(patch.edit)) continue;
                if (patch.count % 3 != 0 || patch.first + patch.count > vertices.Length)
                    throw new InvalidDataException("Mismatched surface " + patch.edit);
                for (int i = patch.first; i < patch.first + patch.count; ++i)
                {
                    if (patch.edit == "sash")
                    {
                        vertices[i].y = 1.04f + (vertices[i].y - 1.04f) * .55f;
                        vertices[i].z += .036f;
                    }
                    if (patch.edit == "lip") vertices[i].z -= .013f;
                    if (patch.edit == "socket") vertices[i].z -= .035f;
                    if (patch.edit == "nose")
                    {
                        vertices[i].z = .113f + (vertices[i].z - .126f) * .47f;
                        vertices[i].y = 1.914f + (vertices[i].y - 1.931f) * .72f;
                    }
                }
                for (int i = patch.first; i < patch.first + patch.count; i += 3)
                {
                    var n = Vector3.Cross(vertices[i + 1] - vertices[i], vertices[i + 2] - vertices[i]);
                    if (n.sqrMagnitude < 1e-18f) continue;
                    n /= n.magnitude;
                    if (Vector3.Dot(n, normals[i]) < 0) n = -n;
                    normals[i] = normals[i + 1] = normals[i + 2] = n;
                }
            }
        }

        static Mesh Merge(Garment data, SkinnedMeshRenderer skin, Transform root, float scale, Mesh result)
        {
            var src = skin.sharedMesh;
            var bind = src.bindposes;
            var bones = skin.bones;
            var map = data.bones.Select(key => Array.FindIndex(bones, b => b && b.name == key)).ToArray();
            if (map.Any(i => i < 0) || bind.Length != bones.Length || src.subMeshCount != skin.sharedMaterials.Length)
                throw new InvalidDataException("Incompatible skeleton or materials for " + data.hero);
            var toLocal = skin.transform.worldToLocalMatrix * root.localToWorldMatrix;
            var points = data.vertices.Select(v => toLocal.MultiplyPoint3x4(new Vector3(v.p[0], v.p[1], v.p[2]) * scale)).ToArray();
            var weights = data.vertices.Select(v => Weight(v, map)).ToArray();
            var tints = new Color[points.Length];
            Paint(data.sections, tints);
            var lids = new bool[points.Length];
            var finishes = new Vector2[points.Length];
            foreach (var part in data.sections)
            {
                bool lid = part.name.StartsWith("Blink /", StringComparison.Ordinal);
                bool gilt = part.hex == "C28D48" || part.hex == "F3CC7A";
                bool crystal = part.name.Contains("cabochon") || part.name.Contains("Iris");
                var finish = gilt ? new Vector2(.42f, .44f) : crystal ? new Vector2(.45f, .13f) : new Vector2(.22f, .01f);
                for (int j = part.first; j < part.first + part.count; j++)
                {
                    lids[j] = lid;
                    finishes[j] = finish;
                }
            }
            var vertices = src.vertices;
            var normals = src.normals;
            var colors = src.colors;
            var uv = src.uv;
            var surface = src.uv2;
            var joints = src.boneWeights;
            var tangents = src.tangents;
            int start = src.vertexCount, total = start + data.triangles.Length;
            var blink = new Vector3[total];
            var raise = toLocal.MultiplyVector(Vector3.forward * (.037f * scale));
            if (vertices.Length != start || joints.Length != start || normals.Length != start)
                throw new InvalidDataException("Invalid skin channels for " + data.hero);
            Paint(data.ranges, colors);
            Tailor(data.ranges, vertices, normals);
            Array.Resize(ref vertices, total);
            Array.Resize(ref normals, total);
            Array.Resize(ref colors, total);
            Array.Resize(ref surface, total);
            Array.Resize(ref joints, total);
            // Split the ornamental faces for the same flat planes as the archer.
            for (int i = 0; i < data.triangles.Length; i += 3)
            {
                int first = start + i;
                for (int k = 0; k < 3; k++)
                {
                    int j = data.triangles[i + (toLocal.determinant < 0 ? 2 - k : k)];
                    vertices[first + k] = points[j];
                    joints[first + k] = weights[j];
                    colors[first + k] = tints[j];
                    surface[first + k] = finishes[j];
                    if (lids[j]) blink[first + k] = raise;
                }
                var cross = Vector3.Cross(vertices[first + 1] - vertices[first], vertices[first + 2] - vertices[first]);
                if (!(cross.sqrMagnitude > 1e-20f)) throw new InvalidDataException("Degenerate trim " + i);
                normals[first] = normals[first + 1] = normals[first + 2] = cross / cross.magnitude;
            }
            // Write the native vertex buffers in place so successive bakes also
            // update the existing mesh subasset and keep its persistent file ID.
            if (!result) result = new Mesh();
            result.ClearBlendShapes();
            result.Clear(false);
            result.name = data.hero + " / travelling clothes";
            result.vertices = vertices;
            result.normals = normals;
            result.colors = colors;
            result.uv2 = surface;
            result.bindposes = bind;
            result.boneWeights = joints;
            result.subMeshCount = src.subMeshCount + 1;
            if (uv.Length > 0) { Array.Resize(ref uv, total); result.uv = uv; }
            if (tangents.Length > 0) { Array.Resize(ref tangents, total); result.tangents = tangents; }
            for (int i = 0; i < src.subMeshCount; ++i) result.SetTriangles(src.GetTriangles(i), i);
            result.SetTriangles(Enumerable.Range(start, total - start).ToArray(), src.subMeshCount);
            for (int i = 0; i < src.blendShapeCount; ++i)
            {
                for (int f = 0; f < src.GetBlendShapeFrameCount(i); ++f)
                {
                    var dv = new Vector3[start]; var dn = new Vector3[start]; var dt = new Vector3[start];
                    src.GetBlendShapeFrameVertices(i, f, dv, dn, dt);
                    if (src.GetBlendShapeName(i) == "CrouchClearance")
                    foreach (var patch in data.ranges)
                    {
                        if (patch.edit != "sash") continue;
                        for (int j = patch.first; j < patch.first + patch.count; j++)
                        {
                            float t = Mathf.Clamp01((1.04f - vertices[j].y) / .4f);
                            dv[j] += new Vector3(0, .185f * t * t, .142f * t);
                        }
                    }
                    Array.Resize(ref dv, total); Array.Resize(ref dn, total); Array.Resize(ref dt, total);
                    result.AddBlendShapeFrame(src.GetBlendShapeName(i), src.GetBlendShapeFrameWeight(i, f), dv, dn, dt);
                }
            }
            if (!blink.Any(v => v.sqrMagnitude > 0)) throw new InvalidDataException("Missing eyelids on " + data.hero);
            result.AddBlendShapeFrame("Blink", 100, blink, null, null);
            result.RecalculateBounds();
            return result;
        }
    }
}
