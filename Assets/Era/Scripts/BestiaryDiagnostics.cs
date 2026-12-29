using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Era
{
    // Capture the same factories used by ArenaView, including generic Warden.
    public sealed class BestiaryDiagnostics : MonoBehaviour
    {
        [Serializable] sealed class Report
        {
            public bool ok;
            public string version;
            public int actors, pages, sections, errors;
        }
        readonly Report report = new Report();
        const int Layer = 25;
        void Observe(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors++;
        }
        void OnDestroy() => Application.logMessageReceived -= Observe;

        IEnumerator Start()
        {
            Application.logMessageReceived += Observe;
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "--capture-folder");
            string folder = at >= 0 && at + 1 < args.Length ? args[at + 1] : "Artifacts/Bestiary";
            Directory.CreateDirectory(folder);
            report.version = Application.version;
            I18n.Language = GameLanguage.Russian;
            var app = GameApp.Instance;
            app.RunSeed = "7341";
            app.Solo();
            app.State.spawnTimer = 999;
            app.LocalPlayer.invulnerability = 999;
            var env = FindAnyObjectByType<WorldEnvironment>();
            if (env != null) env.gameObject.SetActive(false);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.56f, .6f, .66f);
            var key = new GameObject("Studio key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(38, 148, 0);
            key.intensity = 1.04f;
            key.cullingMask = 1 << Layer;
            var camera = new GameObject("Bestiary camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << Layer;
            camera.orthographic = true;
            camera.orthographicSize = 2.8f;
            camera.transform.position = new Vector3(0, 3.45f, 14f);
            camera.transform.LookAt(new Vector3(0, 1.48f, 0));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.53f, .62f, .64f);
            var font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            var capture = new FrameCapture(font);
            var factory = new VisualFactory();
            var posed = new Mesh();
            for (int page = 0; page < 6; page++)
            {
                var stage = new GameObject("Bestiary studio");
                int count = page == 5 ? 3 : 4;
                var names = new string[count];
                var cast = new CreatureMotion[count];
                for (int i = 0; i < count; i++)
                {
                    int number = page * 4 + i;
                    bool boss = number >= 16;
                    var kind = (EnemyKind)number;
                    int realm = number - 15;
                    names[i] = boss ? CampaignData.BossName(realm) : EnemyCatalog.Name(kind);
                    var actor = cast[i] = boss ? BossArt.Create(factory, stage.transform, realm)
                        : CreatureMotion.Create(factory, stage.transform, kind);
                    actor.transform.rotation = Quaternion.Euler(0, i % 2 == 0 ? 14 : -14, 0);
                    foreach (var t in actor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                    int sections = 0;
                    foreach (var mesh in actor.GetComponentsInChildren<MeshFilter>())
                        if (mesh.name.StartsWith("Regalia / ", StringComparison.Ordinal) && mesh.sharedMesh.vertexCount > 0) sections++;
                    if (sections == 0) Debug.LogError("No Blender sections on " + names[i]);
                    report.sections += sections;
                    report.actors++;
                }
                yield return new WaitForSecondsRealtime(.32f);
                for (int i = 0; i < count; i++)
                {
                    var actor = cast[i];
                    var bounds = new Bounds();
                    bool first = true;
                    foreach (var r in actor.GetComponentsInChildren<Renderer>())
                    {
                        if (!r.enabled || r is LineRenderer || r is ParticleSystemRenderer) continue;
                        // A skinned renderer's culling box includes the entire attack.
                        // Frame the actual pose, including the fitted head ornaments.
                        if (r is SkinnedMeshRenderer skin)
                        {
                            skin.BakeMesh(posed, true);
                            foreach (var vertex in posed.vertices)
                            {
                                var point = skin.transform.TransformPoint(vertex);
                                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                                else bounds.Encapsulate(point);
                            }
                        }
                        else if (r is MeshRenderer)
                        {
                            if (first) { bounds = r.bounds; first = false; }
                            else bounds.Encapsulate(r.bounds);
                        }
                    }
                    if (first || bounds.size.y < .01f || !ActorMotionMath.Finite(bounds.center))
                    {
                        Debug.LogError("Invalid bounds on " + names[i]);
                        continue;
                    }
                    float scale = Mathf.Min(3.54f / bounds.size.y, (9.1f / count) / bounds.size.x);
                    actor.transform.localScale *= scale;
                    actor.transform.position = new Vector3((.5f * (count - 1) - i) * 9.95f / count,
                        1.5f, 0) - bounds.center * scale;
                }
                yield return null;
                capture.Save(Path.Combine(folder, "bestiary-" + (page + 1) + ".png"), camera, () =>
                {
                    capture.Rect(new Rect(0, 790, 1600, 110), new Color(.08f,.12f,.14f));
                    for (int i = 0; i < count; i++)
                        capture.Text(names[i], new Rect(i * 1600f / count, 807, 1600f / count, 70), 24,
                            new Color(1,.92f,.72f), true, TextAnchor.MiddleCenter);
                });
                report.pages++;
                Destroy(stage);
                yield return null;
            }
            capture.Dispose();
            Destroy(posed);
            Destroy(font);
            report.ok = report.errors == 0 && report.actors == 23 && report.pages == 6;
            File.WriteAllText(Path.Combine(folder, "bestiary.json"), JsonUtility.ToJson(report, true));
            Application.Quit(report.ok ? 0 : 2);
        }
    }
}
