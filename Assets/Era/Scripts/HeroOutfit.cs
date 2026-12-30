using System;
using UnityEngine;

namespace Era
{
    // One shared skin per hero. Keep the existing renderer and skeleton so
    // animation, grip morphs and the camera's actor filters stay in sync.
    [PreferBinarySerialization]
    public sealed class HeroOutfit : ScriptableObject
    {
        public string rendererName;
        public Mesh mesh;
        public Material trim;
        public string[] keys;
        public Color[] values;

        public Color Tint(string key, Color fallback)
        {
            int i = Array.IndexOf(keys, key);
            return i < 0 ? fallback : values[i];
        }

        public bool Dress(HeroMotion hero)
        {
            foreach (var skin in hero.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name != rendererName) continue;
                if (skin.sharedMesh == mesh) { hero.BindEyelids(skin); return true; }
                var materials = skin.sharedMaterials;
                if (materials.Length + 1 != mesh.subMeshCount || skin.bones.Length != mesh.bindposes.Length)
                    break;
                Array.Resize(ref materials, materials.Length + 1);
                materials[materials.Length - 1] = trim;
                skin.sharedMesh = mesh;
                hero.BindEyelids(skin);
                skin.sharedMaterials = materials;
                var bone = skin.rootBone != null ? skin.rootBone : skin.transform;
                var bounds = skin.localBounds;
                var local = bone.worldToLocalMatrix * hero.transform.localToWorldMatrix;
                foreach (float x in new[] {-1f, 1f})
                    foreach (float y in new[] {-.2f, 2.8f})
                        foreach (float z in new[] {-1f, 1f})
                            bounds.Encapsulate(local.MultiplyPoint3x4(new Vector3(x, y, z)));
                skin.localBounds = bounds;
                return true;
            }
            Debug.LogError($"Cannot fit {name} outfit on {hero.name}", hero);
            return false;
        }
    }
}
