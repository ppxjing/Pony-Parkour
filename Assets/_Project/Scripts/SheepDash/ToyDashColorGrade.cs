using UnityEngine;

namespace ToyDash
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ToyDashColorGrade : MonoBehaviour
    {
        private Material material, sky;
        private Skybox background;
        private MirrorBurst mirror;
        private float previousMirrorPulse;

        internal void PlayMirrorPulse(MirrorBurst burst)
        {
            previousMirrorPulse = MirrorPulse();
            mirror = burst;
        }

        private float MirrorPulse()
        {
            if (!mirror) return 0;
            float t = mirror.Age;
            // Separate overlapping mirror flashes without changing the gameplay framing.
            if (previousMirrorPulse <= 0)
                return Mathf.SmoothStep(0, 1, t / .23f) * Mathf.SmoothStep(1, 0, (t - .51f) / .85f);
            float dip = previousMirrorPulse * .65f;
            if (t < .10f) return Mathf.SmoothStep(previousMirrorPulse, dip, t / .10f);
            return Mathf.SmoothStep(dip, 1, (t - .10f) / .18f) * Mathf.SmoothStep(1, 0, (t - .51f) / .85f);
        }

        Camera lens;
        float originalFov;
        bool zoomed;
        bool addedDepth;
        private float flipAge = 2f;
        private bool skyActive;
        private float skyKick;
        private int waveSequence = -1;
        private bool duskLighting;
        private Color savedSun, savedSky, savedEquator, savedGround;

        // Scope the room light to this camera so other gifts never cache a tinted baseline.
        private void RenderFootDusk(float sea)
        {
            Vector4 dusk = arena && arena.isActiveAndEnabled && !arena.DiscoPlaying
                ? arena.FootDusk : Vector4.zero;
            dusk.x *= 1f - sea;
            if (sky) sky.SetVector("_FootDusk", dusk);
            if (material) material.SetVector("_FootDusk", dusk);
            if (dusk.x <= 0 || duskLighting) return;
            duskLighting = true;
            savedSky = RenderSettings.ambientSkyColor;
            savedEquator = RenderSettings.ambientEquatorColor;
            savedGround = RenderSettings.ambientGroundColor;
            float light = 1f - .28f * dusk.z + .44f * dusk.y;
            RenderSettings.ambientSkyColor = Color.Lerp(savedSky, new Color(.81f,.45f,.53f) * light, dusk.x);
            RenderSettings.ambientEquatorColor = Color.Lerp(savedEquator, new Color(.76f,.39f,.28f) * light, dusk.x);
            RenderSettings.ambientGroundColor = Color.Lerp(savedGround, new Color(.36f,.19f,.29f) * light, dusk.x);
            if (!sun) return;
            savedSun = sun.color;
            sun.color = Color.Lerp(savedSun, new Color(1f,.62f,.33f) * light, dusk.x);
        }

        private void OnPreCull()
        {
            if (!lens) lens = GetComponent<Camera>();
            // The stage can end after LateUpdate. Match the terrain on this very frame.
            if (sky && arena)
            {
                sky.SetVector("_Disco", arena.DiscoSky);
                sky.SetFloat("_Forest", arena.ForestActive && !arena.DiscoPlaying ? 1f : 0f);
            }
            float sea = arena && arena.isActiveAndEnabled ? arena.DeepSeaBlend : 0f;
            RenderFootDusk(sea);
            if (material)
            {
                material.SetFloat("_DeepSea", sea);
                if (sea > 0)
                    material.SetFloat("_SeaFocus", Mathf.Max(6f, Vector3.Distance(lens.transform.position, arena.OceanCenter)));
                Vector4 lava = arena && arena.isActiveAndEnabled ? arena.VolcanoLight : Vector4.zero;
                material.SetVector("_Volcano", lava);
                float forestNight = arena && arena.ForestActive && !arena.DiscoPlaying
                    ? Mathf.SmoothStep(0, 1, blend) * (1 - sea) : 0f;
                material.SetFloat("_ForestNight", forestNight);
                material.SetFloat("_CreatorOverview", arena ? Mathf.Max(arena.CreatorOverview,arena.MarchOverview) : 0);
                if (lava.x > 0 || sea > 0 || flipAge < 1.55f || forestNight > 0 || skyActive)
                {
                    addedDepth = (lens.depthTextureMode & DepthTextureMode.Depth) == 0;
                    lens.depthTextureMode |= DepthTextureMode.Depth;
                    float height = Mathf.Tan(lens.fieldOfView * Mathf.Deg2Rad * .5f);
                    material.SetVector("_SeaFrustum", new Vector4(height * lens.aspect, height, 0, 0));
                    material.SetMatrix("_SeaCamera", lens.cameraToWorldMatrix);
                }
            }
            float pulse = MirrorPulse();
            if (material) material.SetFloat("_Mirror", pulse * .52f);
            float kick = skyKick + .075f * Mathf.SmoothStep(1,0,flipAge/.34f);
            if (Mathf.Abs(kick) < .0001f || zoomed) return;
            originalFov = lens.fieldOfView;
            lens.fieldOfView = originalFov * (1f - kick);
            zoomed = true;
        }

        private void OnPostRender()
        {
            if (duskLighting)
            {
                if (sun) sun.color = savedSun;
                RenderSettings.ambientSkyColor = savedSky;
                RenderSettings.ambientEquatorColor = savedEquator;
                RenderSettings.ambientGroundColor = savedGround;
                duskLighting = false;
            }
            if (addedDepth && lens) lens.depthTextureMode &= ~DepthTextureMode.Depth;
            addedDepth = false;
            if (zoomed && lens) lens.fieldOfView = originalFov;
            zoomed = false;
        }
        private void OnDisable() => OnPostRender();

        private Light sun;
        private GameplayLighting lighting;
        private Color originalSun;
        private SheepArena arena;
        private float blend;
        private bool started;

        private static Material Load(string path)
        {
            var shader = Resources.Load<Shader>("ToyDash/" + path);
            return shader && shader.isSupported
                ? new Material(shader) { hideFlags = HideFlags.HideAndDontSave } : null;
        }

        private void Start()
        {
            arena = FindFirstObjectByType<SheepArena>();
            material = Load("ColorGrade");
            if (material)
            {
                material.SetFloat("_Saturation", 1.14f);
                material.SetVector("_WorldFlip",new Vector4(2,0,0,0));
            }
            if (!arena) return;
            sky = Load("BedroomSky");
            if (sky)
            {
                background = GetComponent<Skybox>();
                if (!background) background = gameObject.AddComponent<Skybox>();
                background.material = sky;
            }
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.gameObject.scene == arena.gameObject.scene &&
                    light.type == LightType.Directional && light.name == "Sun_Light")
                {
                    sun = light;
                    lighting = sun.GetComponentInParent<GameplayLighting>();
                    originalSun = sun.color;
                    break;
                }
            AddFaces();
            Apply(0);
        }

        private readonly System.Collections.Generic.List<GameObject> faces = new();
        private Material faceMaterial;

        private void AddFaces()
        {
            faceMaterial = Load("Mischief");
            if (!faceMaterial) return;
            var properties = new MaterialPropertyBlock();
            if (arena.ForestActive)
            {
                var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                if (!quad) return;
                // One anchor per spruce, independent of the currently visible LOD.
                foreach (var group in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
                {
                    if (group.gameObject.scene != arena.gameObject.scene ||
                        !group.name.StartsWith("P_tdFF_spruce_", System.StringComparison.OrdinalIgnoreCase)) continue;
                    var tree = group.transform;
                    var pos = tree.position;
                    float seed = Mathf.Repeat(pos.x * .371f + pos.z * .713f, 1f);
                    if (seed > .38f) continue;
                    var face = new GameObject("Forest eyes") { layer = tree.gameObject.layer };
                    face.transform.SetParent(tree, false);
                    face.transform.localPosition = Vector3.up * (group.size * (.31f + seed * .38f));
                    face.transform.localScale = Vector3.one * (group.size * .46f);
                    face.AddComponent<MeshFilter>().sharedMesh = quad;
                    var glow = face.AddComponent<MeshRenderer>();
                    glow.sharedMaterial = faceMaterial;
                    glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    glow.receiveShadows = false;
                    properties.SetFloat("_Tree", 1f + seed);
                    glow.SetPropertyBlock(properties);
                    face.SetActive(false);
                    faces.Add(face);
                }
                return;
            }
            foreach (var target in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                bool pillow = target.name.Contains("Pillow_01") && target.sharedMaterial && target.sharedMaterial.name.StartsWith("CheckpointFrame");
                if (!pillow && !target.name.Contains("Cardboard_Box_01") &&
                    !(target.name.Contains("Cardboard_Box_02") && target.bounds.center.y < 2f)) continue;
                Mesh mesh;
                if (target.isPartOfStaticBatch)
                {
                    if (!target.TryGetComponent<MeshCollider>(out var collider)) continue;
                    mesh = collider.sharedMesh;
                }
                else
                {
                    if (!target.TryGetComponent<MeshFilter>(out var filter)) continue;
                    mesh = filter.sharedMesh;
                }
                if (!mesh) continue;
                var bounds = mesh.bounds;
                if (bounds.size.sqrMagnitude == 0) continue;
                var face = new GameObject("Chase expression") { layer = target.gameObject.layer };
                face.transform.SetParent(target.transform, false);
                face.AddComponent<MeshFilter>().sharedMesh = mesh;
                var overlay = face.AddComponent<MeshRenderer>();
                overlay.sharedMaterial = faceMaterial;
                overlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlay.receiveShadows = false;
                properties.SetVector("_Center", bounds.center);
                properties.SetVector("_Size", bounds.size);
                properties.SetFloat("_Pillow", pillow ? 1 : 0);
                overlay.SetPropertyBlock(properties);
                face.SetActive(false);
                faces.Add(face);
            }
        }


        private void LateUpdate()
        {
            if (!arena) return;
            if (material) material.SetFloat("_Vacuum",0);
            if (material) material.SetVector("_Storm",arena.StormLight);
            if (sky) sky.SetVector("_Storm",arena.StormLight);
            var round = arena.Round;
            bool playing = round.Status != RoundStatus.Setup;
            float side = round.Side == Polarity.Chase ? 1 : 0;
            float target = playing ? round.NightProgress : 0;
            flipAge = playing && arena.isActiveAndEnabled && !arena.DiscoPlaying
                && !arena.RocketViewActive ? arena.WorldFlipAge : 2f;
            if (material)
            {
                material.SetVector("_WorldFlip", new Vector4(flipAge, side, 0, 0));
                skyActive = (round.RenewalAge < SheepRound.RenewalDuration || round.FlockGiftAge < 1.22f) &&
                    (round.Status == RoundStatus.Playing || round.Status == RoundStatus.Paused);
                float hit = skyActive ? Mathf.Clamp01(round.RenewalAge / .46f) : 0;
                skyKick = arena.RocketViewActive || arena.DiscoPlaying ? 0 :
                    Mathf.Sin(hit * Mathf.PI) * (round.RenewalSide == Polarity.Chase ? .032f : -.038f);
                if (skyActive && waveSequence != round.FlockGiftSequence)
                {
                    waveSequence = round.FlockGiftSequence;
                    var waveOrigin = arena.PlayerMotor ? arena.PlayerMotor.FootPosition : arena.transform.position;
                    material.SetVector("_WaveOrigin", new Vector4(waveOrigin.x, waveOrigin.y, waveOrigin.z, 1));
                }
                material.SetVector("_Renewal", new Vector4(skyActive ? round.RenewalAge / SheepRound.RenewalDuration : 1,
                    round.RenewalSide == Polarity.Chase ? 1 : 0, skyActive ? round.FlockGiftAge : 2, skyActive ? 1 : 0));
            }
            float next = started && (flipAge >= 1.55f || round.SwitchRemaining > 0)
                ? Mathf.MoveTowards(blend, target, Time.deltaTime / .65f) : target;
            started = playing;
            float night = Mathf.SmoothStep(0, 1, next);
            // Restore the camera sky even if the role hasn't changed since a material reset.
            if (sky && background && background.material != sky) background.material = sky;
            if (next == blend && (!sky || Mathf.Approximately(sky.GetFloat("_Night"), night))) return;
            blend = next;
            Apply(night);
        }

        private void Apply(float night)
        {
            if (sky) sky.SetFloat("_Night", night);
            if (faceMaterial) faceMaterial.SetFloat("_Night", night);
            foreach (var face in faces)
                if (face && face.activeSelf != (night > 0)) face.SetActive(night > 0);
            if (material) material.SetFloat("_Night", night);
            if (sun) sun.color = Color.Lerp(originalSun, arena.ForestActive
                ? new Color(.45f,.57f,.76f) : new Color(.69f,.43f,1f), night);
        }

        internal void SetDelivery(float amount)
        {
            if (material) material.SetFloat("_Delivery", amount);
        }

        private float strikeTime = -10f;
        private Vector3 strikePoint;

        internal void TrainStrike(Vector3 point)
        {
            strikeTime = Time.time;
            strikePoint = point;
        }

        internal void SetMidnight(float amount, float age = 0)
        {
            if (amount <= 0) strikeTime = -10f;
            if (!material) return;
            material.SetFloat("_Midnight", amount);
            material.SetFloat("_TrainFlash", Mathf.Clamp01(1-Mathf.Abs(age-.24f)/.12f));
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material)
            {
                bool custom = lighting && lighting.isActiveAndEnabled;
                material.SetFloat("_Exposure", custom ? lighting.exposure : 1f);
                material.SetFloat("_ShadowLift", custom ? lighting.shadowLift : 1f);
            }
            if (material) material.SetFloat("_RocketPunch",arena && arena.RocketViewActive ? arena.RocketPunch : 0);
            if (material) material.SetVector("_SheepContact", arena && arena.isActiveAndEnabled && flipAge > .48f ? arena.ContactScreen : Vector4.zero);
            if (material)
            {
                float elapsed = Time.time - strikeTime;
                Vector3 center = elapsed < .34f ? lens.WorldToViewportPoint(strikePoint) : Vector3.zero;
                material.SetVector("_TrainHit", new Vector4(center.x,center.y,elapsed,center.z > 0 ? 1 : 0));
                Graphics.Blit(source, destination, material);
            }
            else Graphics.Blit(source, destination);
        }

        private void OnDestroy()
        {
            if (sun) sun.color = originalSun;
            foreach (var face in faces) if (face) Destroy(face);
            if (faceMaterial) Destroy(faceMaterial);
            if (sky) Destroy(sky);
            if (material) Destroy(material);
        }
    }
}
