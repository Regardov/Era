"""Run with Blender --background --factory-startup --disable-autoexec --python Tools/Review-Heroes.py."""
import json
import sys
from pathlib import Path

import bpy

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Artifacts/HeroReview"
sys.path.insert(0, str(ROOT / "ArtSource/CharacterFactory"))
from era_character_factory.qa import mesh_report, evaluated_bounds
from era_character_factory.render import review_views

SOURCES = {
    "Ember": "Archer/Archer_Animated.blend",
    "Echo": "Echo/ReleaseV29/Echo_Refined.blend",
    "Lumen": "AuraWeaver/ReleaseV12/AuraWeaver_Lumen_V12.blend",
}

OUT.mkdir(parents=True, exist_ok=True)
report = {}
for name, filename in SOURCES.items():
    # Open each reference read-only for this process. No save or export.
    bpy.ops.wm.open_mainfile(filepath=str(ROOT / "ArtSource/Characters" / filename), load_ui=False, use_scripts=False)
    objects = list(bpy.context.scene.objects)
    rig = max((ob for ob in objects if ob.type == "ARMATURE"), key=lambda ob: len(ob.data.bones))
    meshes = [ob for ob in objects if ob.type == "MESH" and not ob.hide_render and ob.find_armature() == rig]
    if not meshes:
        raise RuntimeError(f"No visible meshes for {rig.name}")
    rig.data.pose_position = "REST"
    bpy.context.view_layer.update()
    result = mesh_report(rig, meshes)
    weights = result["weights"]
    report[name] = {
        "blender": bpy.app.version_string, "source": filename, "rig": rig.name,
        "bones": len(rig.data.bones), "meshes": len(meshes),
        "vertices": sum(len(ob.data.vertices) for ob in meshes),
        "triangles": sum(len(p.vertices)-2 for ob in meshes for p in ob.data.polygons),
        "maxInfluences": max(w["max_influences"] for w in weights),
        "unweighted": sum(len(w["unweighted"]) for w in weights),
        "unnormalized": sum(len(w["non_normalized"]) for w in weights),
        "zeroArea": sum(m["zero_area_faces"] for m in result["meshes"]),
        "allFinite": all(m["finite"] for m in result["meshes"]),
        "bounds": evaluated_bounds(meshes),
        "actionsInSource": sorted(a.name for a in bpy.data.actions),
        "attachmentBones": sorted(b.name for b in rig.data.bones if any(part in b.name.lower()
            for part in ("hand", "socket", "bowroot", "grip", "staff", "weapon"))),
    }
    print("ERA_REVIEW", name, len(meshes), report[name]["triangles"], flush=True)
    (OUT / "heroes.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    review_views(rig, meshes, OUT, name, views=("front","side","back"), resolution=480)
