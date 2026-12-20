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

        private void OnPreCull()
        {
            if (!lens) lens = GetComponent<Camera>();
            float sea = arena && arena.isActiveAndEnabled ? arena.DeepSeaBlend : 0f;
            if (material)
            {
                material.SetFloat("_DeepSea", sea);
                if (sea > 0 || flipAge < 1.55f)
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
            float kick = .075f * Mathf.SmoothStep(1,0,flipAge/.34f);
            if (kick <= 0 || zoomed) return;
            originalFov = lens.fieldOfView;
            lens.fieldOfView = originalFov * (1f - kick);
            zoomed = true;
        }

        private void OnPostRender()
        {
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
                // Reuse the glowing eyes in the tree line, outside the playable fence.
                var bounds = arena.PastureBounds;
                var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                if (!cube) return;
                properties.SetVector("_Center", cube.bounds.center);
                properties.SetVector("_Size", cube.bounds.size);
                for (int i = 0; i < 8; i++)
                {
                    var turn = Quaternion.Euler(0, 90 * (i / 2), 0);
                    var face = new GameObject("Forest eyes");
                    face.transform.SetParent(arena.transform, false);
                    face.transform.SetPositionAndRotation(bounds.center + turn * new Vector3(
                        (i % 2 == 0 ? -.48f : .32f) * bounds.extents.x,
                        1.8f + (i % 3) * .25f, bounds.extents.z + .65f), turn);
                    var shore = arena.IslandShore;
                    if (shore && shore.childCount > 0)
                    {
                        var bank = shore.GetChild(i * shore.childCount / 8);
                        face.transform.SetPositionAndRotation(bank.position + Vector3.down * 17.3f,
                            Quaternion.LookRotation(Vector3.Cross(bank.forward, Vector3.up)));
                    }
                    face.transform.localScale = new Vector3(2.1f, 2f, .1f);
                    face.AddComponent<MeshFilter>().sharedMesh = cube;
                    var glow = face.AddComponent<MeshRenderer>();
                    glow.sharedMaterial = faceMaterial;
                    glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            var round = arena.IntroRound ?? arena.Round;
            bool playing = round.Status != RoundStatus.Setup;
            float side = round.Side == Polarity.Chase ? 1 : 0;
            float target = !playing ? 0 : arena.DiscoPlaying ? 1 : round.NightProgress;
            flipAge = playing && arena.isActiveAndEnabled && !arena.DiscoPlaying
                && !arena.RocketViewActive ? arena.WorldFlipAge : 2f;
            if (material)
            {
                material.SetVector("_WorldFlip", new Vector4(flipAge, side, 0, 0));
                material.SetVector("_Renewal", new Vector4(round.RenewalAge / SheepRound.RenewalDuration,
                    round.RenewalSide == Polarity.Chase ? 1 : 0, 0, 0));
            }
            float next = started && (flipAge >= 1.55f || round.SwitchRemaining > 0)
                ? Mathf.MoveTowards(blend, target, Time.deltaTime / .65f) : target;
            started = playing;
            float night = Mathf.SmoothStep(0, 1, next);
            // Restore the camera sky even if the role hasn't changed since a material reset.
            if (sky && background && background.material != sky) background.material = sky;
            if (next == blend && (!sky || Mathf.Approximately(sky.GetFloat("_Night"), SkyBlend(night)))) return;
            blend = next;
            Apply(night);
        }

        // Twilight affects lighting only. Leave the eyes and gameplay at full strength.
        private float SkyBlend(float night) => arena && arena.ForestActive ? night * .54f : night;

        private void Apply(float night)
        {
            float light = SkyBlend(night);
            if (sky) sky.SetFloat("_Night", light);
            if (faceMaterial) faceMaterial.SetFloat("_Night", night);
            foreach (var face in faces)
                if (face && face.activeSelf != (night > 0)) face.SetActive(night > 0);
            if (material) material.SetFloat("_Night", light);
            if (sun) sun.color = Color.Lerp(originalSun, new Color(.69f,.43f,1f), light);
        }

        internal void SetDelivery(float amount)
        {
            if (material) material.SetFloat("_Delivery", amount);
        }

        internal void SetMidnight(float amount)
        {
            if (material) material.SetFloat("_Midnight", amount);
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
            if (material) Graphics.Blit(source, destination, material);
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
