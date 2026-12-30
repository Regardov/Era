using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Era
{
    // Review the actual player prefabs and their normal animation passes in
    // isolation. The fixture supplies player states, not transforms on bones.
    [DefaultExecutionOrder(135)]
    public sealed class OutfitDiagnostics : MonoBehaviour
    {
        const int Layer = 25;
        static readonly Hero[] Heroes = { Hero.Ember, Hero.Echo, Hero.Lumen };
        enum View { Front, Back, Side, Crouch, Slide, Jump }
        static readonly int[] Frames = { 48, 12, 12, 20, 17, 26 };
        static readonly float[] Yaw = { -9, 172, -90, -44, -62, -53 };
        [Serializable] sealed class Sample
        {
            public string hero, view, lowestSurface;
            public float hips, knee, leftAnkle, rightAnkle, clearance;
            public Vector3 size;
        }
        [Serializable] sealed class Report
        {
            public bool ok;
            public string version;
            public int dressed, captures, errors;
            public Sample[] samples = new Sample[Heroes.Length * Frames.Length];
        }
        readonly Report report = new Report();
        readonly HeroMotion[] models = new HeroMotion[Heroes.Length];
        readonly PlayerState[] states = new PlayerState[Heroes.Length];
        FrameCapture capture;
        Mesh baked;
        Camera studio;
        string folder;
        int phase, frame;

        void Start()
        {
            Application.logMessageReceived += Observe;
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "--capture-folder");
            folder = at >= 0 && at + 1 < args.Length ? args[at + 1] : "Artifacts/Outfits";
            Directory.CreateDirectory(folder);
            report.version = Application.version;
            var app = GameApp.Instance;
            app.RunSeed = "7341";
            app.Solo();
            app.State.spawnTimer = app.LocalPlayer.invulnerability = 999;
            app.State.enemies.Clear();
            var environment = FindAnyObjectByType<WorldEnvironment>();
            if (environment != null) environment.gameObject.SetActive(false);
            Time.captureFramerate = 30;
            Application.targetFrameRate = 60;
            SetUpStudio();
            capture = new FrameCapture(null);
            baked = new Mesh();
            var factory = new VisualFactory();
            for (int i = 0; i < Heroes.Length; ++i)
            {
                var hero = Heroes[i];
                var model = models[i] = HeroMotion.Create(factory, null, hero, hero.ToString());
                foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.updateWhenOffscreen = true;
                var p = states[i] = new PlayerState { hero = hero, id = i + 1, chargingShrine = -1 };
                p.weapons[0] = (int)GameData.StarterWeapon(hero);
                var outfit = Resources.Load<HeroOutfit>("Outfits034/" + hero);
                int added = hero == Hero.Ember ? 2492 : hero == Hero.Echo ? 5214 : 1872;
                if (model.Outfitted && model.Hero == hero && outfit != null && outfit.mesh.GetBlendShapeIndex("Blink") >= 0 &&
                    outfit.mesh.GetIndexCount(outfit.mesh.subMeshCount - 1) == 3 * added) ++report.dressed;
                else Debug.LogError("Missing outfit on " + hero);
            }
        }

        static Light Lamp(string name, Vector3 angles, Color color, float intensity)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.cullingMask = 1 << Layer;
            lamp.transform.rotation = Quaternion.Euler(angles);
            lamp.color = color;
            lamp.intensity = intensity;
            return lamp;
        }

        void SetUpStudio()
        {
            foreach (var lamp in FindObjectsByType<Light>(FindObjectsSortMode.None))
                lamp.cullingMask &= ~(1 << Layer);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .58f, .63f);
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            var key = Lamp("Warm key", new Vector3(30, 147, 0), new Color(1, .95f, .86f), .94f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .58f;
            Lamp("Cool edge", new Vector3(27, -42, 0), new Color(.73f, .86f, 1), .73f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.layer = Layer;
            floor.transform.localScale = new Vector3(28, .1f, 20);
            floor.transform.position = Vector3.down * .07f;
            Destroy(floor.GetComponent<Collider>());
            floor.GetComponent<Renderer>().material.color = new Color(.44f, .49f, .50f);
            studio = new GameObject("Outfit studio").AddComponent<Camera>();
            studio.enabled = false;
            studio.cullingMask = 1 << Layer;
            studio.orthographic = true;
            studio.clearFlags = CameraClearFlags.SolidColor;
            studio.backgroundColor = new Color(.53f, .62f, .64f);
            studio.farClipPlane = 25;
        }

        void Update()
        {
            View view = (View)phase;
            float age = frame / 30f;
            float slideAge = age - .40f;
            float jumpAge = age - .53f;
            bool sliding = view == View.Slide && slideAge >= 0;
            bool jumping = view == View.Jump && jumpAge >= 0;
            for (int i = 0; i < models.Length; ++i)
            {
                var actor = models[i];
                var p = states[i];
                p.yaw = Yaw[phase];
                p.position = new Vector3((1 - i) * (view == View.Slide ? 1.88f : 1.55f),
                    jumping ? 4 * jumpAge - 6 * jumpAge * jumpAge : 0, 0);
                actor.transform.SetPositionAndRotation(p.position, Quaternion.Euler(0, p.yaw, 0));
                p.crouching = view == View.Crouch;
                p.slideTime = sliding ? GameData.SlideDuration - slideAge : 0;
                p.dashTime = sliding ? Mathf.Max(0, .19f - slideAge) : 0;
                p.grounded = !jumping;
                p.jumpSerial = jumping ? 1 : 0;
                p.verticalSpeed = jumping ? 10.8f - 30 * jumpAge : 0;
                p.velocity = actor.transform.forward * (view == View.Slide || view == View.Jump ? 7.8f : 0);
                if (actor.archer != null) actor.archer.Present(p);
                else if (actor.lumen != null) actor.lumen.Present(p);
                else actor.skeletal.Hero(p);
            }
        }

        void LateUpdate()
        {
            if (++frame < Frames[phase]) return;
            var view = (View)phase;
            var bounds = new Bounds();
            for (int i = 0; i < models.Length; ++i) Audit(i, view, ref bounds);
            // Equal world scale across the three models. Fit the camera to
            // posed vertices, since skinned bounds cover entire motion cycles.
            float y = .5f * bounds.max.y;
            studio.orthographicSize = Mathf.Max(y + .17f, (bounds.extents.x + .21f) * 9 / 16);
            Vector3 center = new Vector3(bounds.center.x, y, 0);
            studio.transform.position = center + new Vector3(0, .82f, 10);
            studio.transform.LookAt(center);
            capture.Save(Path.Combine(folder, view.ToString().ToLowerInvariant() + ".png"), studio, () => { });
            report.captures++;
            frame = 0;
            if (++phase < Frames.Length) return;
            enabled = false;
            report.ok = report.errors == 0 && report.dressed == Heroes.Length && report.captures == Frames.Length;
            File.WriteAllText(Path.Combine(folder, "outfits.json"), JsonUtility.ToJson(report, true));
            Application.Quit(report.ok ? 0 : 2);
        }

        void Audit(int i, View view, ref Bounds bounds)
        {
            var actor = models[i];
            var root = actor.transform;
            Transform Foot(bool left)
            {
                if (actor.archer != null) return left ? actor.archer.leftFoot : actor.archer.rightFoot;
                if (actor.lumen != null) return actor.lumen.Bone(left ? "Foot.L" : "Foot.R");
                return actor.skeletal.Bone(left ? "foot.l" : "foot.r");
            }
            var sample = report.samples[phase * Heroes.Length + i] = new Sample {
                hero = actor.Hero.ToString(), view = view.ToString(),
                hips = root.InverseTransformPoint(actor.hips.position).y,
                knee = root.InverseTransformPoint(actor.leftKnee.position).y,
                leftAnkle = root.InverseTransformPoint(Foot(true).position).y,
                rightAnkle = root.InverseTransformPoint(Foot(false).position).y
            };
            var box = new Bounds(actor.hips.position, Vector3.zero);
            bool valid = true;
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled) continue;
                // Normalize out the skin scale before TransformPoint. Checked
                // against bone.localToWorldMatrix * bindpose for the archer.
                baked.Clear();
                skin.BakeMesh(baked, true);
                float minimum=float.PositiveInfinity;
                foreach (var vertex in baked.vertices)
                {
                    Vector3 point = skin.transform.TransformPoint(vertex);
                    if (!ActorMotionMath.Finite(point) || (point - root.position).sqrMagnitude > 16) valid = false;
                    else
                    {
                        if(point.y<box.min.y)sample.lowestSurface=skin.name;
                        minimum=Mathf.Min(minimum,point.y-root.position.y);
                        box.Encapsulate(point);
                    }
                }
                if(minimum<-.04f)Debug.LogWarning($"ERA_LOW_SURFACE {sample.hero} {view} {skin.name} {minimum:F3}");
            }
            bounds.Encapsulate(box);
            sample.size = box.size;
            sample.clearance = box.min.y - root.position.y;
            if (!valid || box.size.y < .8f) Debug.LogError("Invalid skin on " + sample.hero + " / " + view);
            var idle = report.samples[i];
            if (view == View.Crouch && sample.hips > idle.hips - .14f ||
                view == View.Slide && Mathf.Abs(sample.hips - .43f) > .12f ||
                view == View.Jump && Mathf.Max(sample.leftAnkle, sample.rightAnkle) <= .21f)
                Debug.LogError("Traversal pose missing on " + sample.hero + " / " + view);
        }

        void Observe(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors++;
        }
        void OnDestroy()
        {
            Application.logMessageReceived -= Observe;
            capture?.Dispose();
            if (baked != null) Destroy(baked);
        }
    }
}
