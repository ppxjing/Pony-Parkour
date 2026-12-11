using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed class GiftDrop
        {
            public int Slot;
            public Sheep Target;
            public Transform Visual;
            public float LandsAt;
        }

        private readonly long[] actionWaiting = new long[Commands.Length];
        private readonly long[] actionDone = new long[Commands.Length];
        private readonly List<GiftDrop> fallingGifts = new();
        private const float ActionGiftVisualScale = 2.2f;
        private const float ActionGiftFallSeconds = .45f;
        private const int PillowCapacity = 16;
        private readonly Vector2[] pillowTargets = new Vector2[PillowCapacity];
        private readonly Transform[] giftPillows = new Transform[PillowCapacity];
        private readonly float[] pillowStarted = new float[PillowCapacity];
        private readonly float[] gustEnds = new float[8];
        private float actionTime, nextGust, lastGust = -10f;
        private int gustCombo, gustDirection;
        private Material hammerInk, handleInk, starInk;
        private sealed class TornadoVisual
        {
            public Transform Root;
            public LineRenderer[] Strands;
            public float Started, NextDust;
        }
        private readonly List<TornadoVisual> tornadoes = new();
        private Material tornadoInk;
        private Mesh starMesh;
        private GameObject starModel;
        private Material candyStar;
        private bool starLookedUp;
        private static readonly int StarMeshMin = Shader.PropertyToID("_ModelMin");
        private static readonly int StarMeshSize = Shader.PropertyToID("_ModelSize");
        private static readonly int StarPhase = Shader.PropertyToID("_Phase");
        private GameObject hammerModel;
        private Material hammerSurface;
        private bool hammerModelLookedUp;

        internal bool IsActionGift(int slot) => slot is HammerSlot or StarSlot or PillowSlot or TornadoSlot;
        internal long ActionGiftDone(int slot) => actionDone[slot];

        internal bool QueueActionGift(int slot)
        {
            if (!IsActionGift(slot)) return false;
            actionWaiting[slot]++;
            return true;
        }

        internal void ResetActionGifts(bool resetCounts = true)
        {
            if (!resetCounts && playerStar) actionWaiting[StarSlot]++;
            ClearPlayerStar();
            foreach (var peel in bananaRoots) if (peel) Destroy(peel.gameObject);
            bananaRoots.Clear();
            if (resetCounts)
            {
                System.Array.Clear(actionWaiting, 0, actionWaiting.Length);
                System.Array.Clear(actionDone, 0, actionDone.Length);
            }
            else
                foreach (var drop in fallingGifts) actionWaiting[drop.Slot]++;

            foreach (var drop in fallingGifts) Destroy(drop.Visual.gameObject);
            fallingGifts.Clear();
            foreach (var tornado in tornadoes)
                if (tornado.Root) Destroy(tornado.Root.gameObject);
            tornadoes.Clear();
            foreach (var sheep in flock)
            {
                sheep.HammerReserved = sheep.StarReserved = false;
                sheep.HammerUntil = sheep.StarUntil = sheep.NextStarTrail = 0;
                sheep.NextPathUpdate = 0;
            }
            ClearPillowPreview();
            System.Array.Clear(pillowStarted, 0, pillowStarted.Length);
            System.Array.Clear(gustEnds, 0, gustEnds.Length);
            actionTime = nextGust = 0;
            lastGust = -10f;
            gustCombo = gustDirection = 0;
            SetPillowVisible(false);
        }

        private readonly List<Transform> bananaRoots = new();

        internal void DropBanana(string sender, string avatar)
        {
            Vector3 feet = player.FootPosition;
            Vector3 forward = Vector3.ProjectOnPlane(player.GiftFacing * Vector3.forward, Vector3.up).normalized;
            Vector3 target = feet + forward * 4f;
            if (NavMesh.Raycast(feet, target, out var edge, NavMesh.AllAreas))
                target = edge.position - forward * .2f;
            if (NavMesh.SamplePosition(target, out var floor, 2f, NavMesh.AllAreas)) target = floor.position;
            var root = new GameObject("Banana Peel").transform;
            root.SetParent(transform, true);
            var model = Instantiate(Resources.Load<GameObject>("ToyDash/BananaPeel"), root);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var renderer = model.GetComponentInChildren<Renderer>();
            float width = playerCapsule.bounds.size.x * 5f;
            model.transform.localScale *= width / Mathf.Max(.01f, renderer.bounds.size.x, renderer.bounds.size.z);
            model.transform.position += root.position - new Vector3(renderer.bounds.center.x, renderer.bounds.min.y, renderer.bounds.center.z);
            var badge = new GameObject("Sender", typeof(TextMesh)).transform;
            badge.SetParent(root, false);
            badge.localPosition = Vector3.up * (renderer.bounds.size.y + .45f);
            var label = badge.GetComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter;
            label.characterSize = .12f;
            label.text = string.IsNullOrEmpty(sender) ? "★" : sender;
            bananaRoots.Add(root);
            if (System.Uri.TryCreate(avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                StartCoroutine(ShowBananaAvatar(badge, avatar));
            StartCoroutine(TrackBanana(root, badge, target, width));
        }

        private System.Collections.IEnumerator ShowBananaAvatar(Transform badge, string url)
        {
            using var request = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url);
            yield return request.SendWebRequest();
            if (!badge || request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            var texture = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
            var sprite = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height), Vector2.one * .5f, Mathf.Max(texture.width,texture.height) / .8f);
            var icon = new GameObject("Portrait", typeof(SpriteRenderer));
            icon.transform.SetParent(badge, false);
            icon.GetComponent<SpriteRenderer>().sprite = sprite;
            badge.GetComponent<TextMesh>().text = "";
            while (badge) yield return null;
            Destroy(sprite);
            Destroy(texture);
        }

        private System.Collections.IEnumerator TrackBanana(Transform root, Transform badge, Vector3 ground, float width)
        {
            float start = Time.time;
            while (root)
            {
                float fall = Mathf.Clamp01((Time.time - start) / .45f);
                root.position = ground + Vector3.up * (3f * (1f - fall * fall));
                if (view) badge.rotation = view.transform.rotation;
                Vector3 offset = player.FootPosition - ground;
                bool contact = fall >= 1f && Mathf.Abs(offset.y) < .3f &&
                    offset.x * offset.x + offset.z * offset.z < width * width * .25f;
                if (contact && player.enabled)
                {
                    player.StepOnGiftBanana();
                    badge.gameObject.SetActive(false);
                    float hitTime = Time.time;
                    while (root)
                    {
                        float flip = Mathf.Clamp01((Time.time - hitTime) / .35f);
                        root.rotation = Quaternion.AngleAxis(180f * flip, Vector3.right);
                        root.position = ground + Vector3.up * width * (.5f * Mathf.Sin(Mathf.PI * flip) + .35f * flip);
                        yield return null;
                        if (flip >= 1f) break;
                    }
                    if (root)
                    {
                        bananaRoots.Remove(root);
                        Destroy(root.gameObject);
                    }
                    yield break;
                }
                yield return null;
            }
        }

        private float ActionGiftSpeed(Sheep sheep) =>
            (sheep.HammerUntil > actionTime ? .5f : 1f) * (sheep.StarUntil > actionTime ? 1.3f : 1f);

        private void TickActionGifts(Vector3 feet)
        {
            actionTime += Time.deltaTime;
            for (int i = fallingGifts.Count - 1; i >= 0; i--)
            {
                var drop = fallingGifts[i];
                if (drop.Target.Agent)
                {
                    float fall = 1f - Mathf.Clamp01((drop.LandsAt - actionTime) / ActionGiftFallSeconds);
                    drop.Visual.position = drop.Target.Agent.transform.position + Vector3.up * (.65f + 2.4f * (1f - fall * fall));
                    drop.Visual.rotation = drop.Slot == HammerSlot
                        ? Quaternion.Euler(0, 20, Mathf.Lerp(-65, 12, fall))
                        : Quaternion.LookRotation(view ? view.transform.forward : Vector3.forward) * Quaternion.Euler(0, 0, fall * 160f);
                    if (actionTime < drop.LandsAt) continue;

                    bool hammer = drop.Slot == HammerSlot;
                    if (hammer)
                    {
                        drop.Target.HammerReserved = false;
                        drop.Target.HammerUntil = actionTime + 2f;
                    }
                    else
                    {
                        drop.Target.StarReserved = false;
                        drop.Target.StarUntil = actionTime + 3f;
                    }
                    drop.Target.NextPathUpdate = 0;
                    EmitActionBurst(drop.Visual.position, hammer ? new Color(1f, .38f, .52f) : StarTrailColor(actionTime, drop.Target.Agent.GetInstanceID()), 20, Vector3.up, .32f, .8f);
                    actionDone[drop.Slot]++;
                }
                else actionWaiting[drop.Slot]++;
                Destroy(drop.Visual.gameObject);
                fallingGifts.RemoveAt(i);
            }

            // Reserve the nearest eligible sheep for each queued gift, including multi-gifts.
            for (int i = 0; i < 16 && actionWaiting[HammerSlot] > 0 && fallingGifts.Count < 48; i++)
            {
                var target = NearestActionGiftSheep(feet, HammerSlot);
                if (target == null) break;
                StartHammer(target);
            }
            TickPlayerStar();
            TickPreviewPillow();
            TickPillows();
            TickTornadoes();
            if (actionWaiting[TornadoSlot] > 0 && actionTime >= nextGust)
            {
                int available = System.Array.FindIndex(gustEnds, end => end <= actionTime);
                if (available >= 0 && TryTornado(feet))
                {
                    gustEnds[available] = actionTime + 2f;
                    nextGust = actionTime + .18f;
                    actionWaiting[TornadoSlot]--;
                    actionDone[TornadoSlot]++;
                }
            }
        }

        private Sheep NearestActionGiftSheep(Vector3 feet, int slot)
        {
            Sheep nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var sheep in flock)
            {
                if (!sheep.Agent || sheep == king || sheep.Follows) continue;
                if (slot == HammerSlot ? sheep.HammerReserved || sheep.HammerUntil > actionTime :
                    sheep.StarReserved || sheep.StarUntil > actionTime) continue;
                float candidate = (sheep.Agent.transform.position - feet).sqrMagnitude;
                if (candidate >= distance) continue;
                distance = candidate;
                nearest = sheep;
            }
            return nearest;
        }

        private void StartHammer(Sheep sheep)
        {
            var root = new GameObject("Gift Hammer").transform;
            root.SetParent(transform, false);
            root.position = sheep.Agent.transform.position + Vector3.up * 3f;
            if (!TryAddHammerModel(root))
            {
                if (!hammerInk)
                {
                    hammerInk = new Material(redEye) { color = new Color(.8f, .24f, .45f) };
                    handleInk = new Material(redEye) { color = new Color(1f, .75f, .42f) };
                }
                Mark(root, PrimitiveType.Cube, Vector3.right * .23f, new Vector3(.8f, .35f, .45f), hammerInk);
                Mark(root, PrimitiveType.Cylinder, new Vector3(-.15f, .35f, 0f), new Vector3(.13f, .35f, .13f), handleInk);
            }
            root.localScale = Vector3.one * ActionGiftVisualScale;
            fallingGifts.Add(new GiftDrop { Slot = HammerSlot, Target = sheep, Visual = root, LandsAt = actionTime + ActionGiftFallSeconds });
            sheep.HammerReserved = true;
            actionWaiting[HammerSlot]--;
        }

        private bool TryAddHammerModel(Transform root)
        {
            if (!hammerModelLookedUp)
            {
                hammerModel = Resources.Load<GameObject>("ToyDash/GiftHammer/hammer");
                hammerSurface = Resources.Load<Material>("ToyDash/GiftHammer/HammerSurface");
                hammerModelLookedUp = true;
            }
            if (!hammerModel) return false;

            var model = Instantiate(hammerModel, root).transform;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(model.gameObject);
                return false;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 size = bounds.size;
            float longest = Mathf.Max(size.x, size.y, size.z);
            if (longest < .001f)
            {
                Destroy(model.gameObject);
                return false;
            }

            // Keep the shaft roughly horizontal at contact and the head toward the sheep.
            Vector3 shaft = size.y >= size.x && size.y >= size.z ? Vector3.up :
                size.x >= size.z ? Vector3.right : Vector3.forward;
            if (hammerSurface)
                foreach (var renderer in renderers) renderer.sharedMaterial = hammerSurface;

            Vector3 center = model.InverseTransformPoint(bounds.center);
            model.localRotation = Quaternion.FromToRotation(shaft, Vector3.left) * model.localRotation;
            model.localScale *= 1.12f / longest;
            model.localPosition += Vector3.left * .30f - root.InverseTransformPoint(model.TransformPoint(center));
            return true;
        }

        private Transform playerStar;
        private float starStarted, boostEnds;
        private TrailRenderer starTrail;
        private readonly Dictionary<Renderer, Material[]> originalStarMaterials = new();

        private void TickPlayerStar()
        {
            if (player.StarBoostActive && actionTime >= boostEnds) ClearPlayerStar();
            if (player.StarBoostActive) return;
            if (!playerStar)
            {
                if (actionWaiting[StarSlot] == 0) return;
                actionWaiting[StarSlot]--;
                playerStar = new GameObject("Gift Star").transform;
                playerStar.SetParent(player.transform, false);
                if (!TryAddStarModel(playerStar, player.GetInstanceID())) AddFlatStar(playerStar.gameObject);
                starStarted = actionTime;
            }

            float elapsed = actionTime - starStarted;
            float fall = Mathf.Clamp01((elapsed - .5f) / ActionGiftFallSeconds);
            var bounds = playerCapsule.bounds;
            playerStar.position = bounds.center + Vector3.up * (bounds.extents.y + 2f * (1f - fall * fall) - .3f * fall);
            playerStar.rotation = Quaternion.LookRotation(view ? view.transform.forward : Vector3.forward) *
                Quaternion.Euler(0, elapsed * 720f, 0);
            if (fall < 1f) return;

            Destroy(playerStar.gameObject);
            playerStar = null;
            player.StarBoostActive = true;
            boostEnds = actionTime + 1f;
            actionDone[StarSlot]++;
            if (candyStar)
                foreach (var renderer in player.GiftVisuals.GetComponentsInChildren<Renderer>())
                {
                    if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                    var materials = renderer.sharedMaterials;
                    originalStarMaterials.Add(renderer, materials);
                    var colors = new Material[materials.Length];
                    for (int i = 0; i < colors.Length; i++) colors[i] = candyStar;
                    renderer.sharedMaterials = colors;
                }

            var anchor = new GameObject("Star Trail").transform;
            anchor.SetParent(player.transform, false);
            anchor.position = bounds.center;
            starTrail = anchor.gameObject.AddComponent<TrailRenderer>();
            starTrail.sharedMaterial = feedbackBurst.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            starTrail.time = .28f;
            starTrail.startWidth = bounds.size.x * .7f;
            starTrail.endWidth = 0f;
            starTrail.startColor = StarTrailColor(actionTime, 0);
            starTrail.endColor = StarTrailColor(actionTime + .6f, 0);
        }

        private void ClearPlayerStar()
        {
            if (playerStar) Destroy(playerStar.gameObject);
            playerStar = null;
            if (player) player.StarBoostActive = false;
            if (starTrail) Destroy(starTrail.gameObject);
            foreach (var pair in originalStarMaterials)
                if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            originalStarMaterials.Clear();
        }
        private static Color StarTrailColor(float time, int seed)
        {
            float phase = Mathf.Repeat(time * .65f + seed * .127f, 1f) * 3f;
            var peach = new Color(1f, .37f, .50f);
            var lemon = new Color(1f, .88f, .25f);
            var mint = new Color(.23f, 1f, .85f);
            return phase < 1f ? Color.Lerp(peach, lemon, Mathf.SmoothStep(0f, 1f, phase)) : phase < 2f
                ? Color.Lerp(lemon, mint, Mathf.SmoothStep(0f, 1f, phase - 1f))
                : Color.Lerp(mint, peach, Mathf.SmoothStep(0f, 1f, phase - 2f));
        }

        private bool TryAddStarModel(Transform root, int seed)
        {
            if (!starLookedUp)
            {
                starModel = Resources.Load<GameObject>("ToyDash/GiftStar/star-pickup");
                candyStar = Resources.Load<Material>("ToyDash/GiftStar/CandyStar");
                starLookedUp = true;
            }
            if (!starModel || !candyStar) return false;
            var model = Instantiate(starModel, root).transform;
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
            {
                Destroy(model.gameObject);
                return false;
            }

            Bounds bounds = renderers[0].bounds;
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.sharedMaterial = candyStar;
                Bounds local = renderer.localBounds;
                properties.SetVector(StarMeshMin, local.min);
                properties.SetVector(StarMeshSize, local.size);
                properties.SetFloat(StarPhase, Mathf.Repeat(seed * .127f, 1f));
                renderer.SetPropertyBlock(properties);
            }
            float diameter = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (diameter < .001f)
            {
                Destroy(model.gameObject);
                return false;
            }
            Vector3 center = model.InverseTransformPoint(bounds.center);
            model.localScale *= 1.02f / diameter;
            model.localPosition -= root.InverseTransformPoint(model.TransformPoint(center));
            return true;
        }

        private void AddFlatStar(GameObject root)
        {
            if (!starMesh)
            {
                starInk = new Material(Shader.Find("Sprites/Default") ?? redEye.shader)
                {
                    color = new Color(1f, .81f, .18f)
                };
                var points = new Vector3[11];
                var triangles = new int[30];
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * Mathf.PI / 5f;
                    float radius = i % 2 == 0 ? .52f : .24f;
                    points[i + 1] = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                    triangles[3 * i] = 0;
                    triangles[3 * i + 1] = i + 1;
                    triangles[3 * i + 2] = (i + 1) % 10 + 1;
                }
                starMesh = new Mesh { name = "Gift Star", vertices = points, triangles = triangles };
                starMesh.RecalculateNormals();
            }

            root.AddComponent<MeshFilter>().sharedMesh = starMesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = starInk;
        }

        private void EmitActionBurst(Vector3 at, Color color, int count, Vector3 drift, float size = .16f, float lifetime = .55f)
        {
            for (int i = 0; i < count; i++)
            {
                feedbackBurst.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * .13f,
                    velocity = drift + Random.insideUnitSphere * 1.7f,
                    startColor = color,
                    startSize = size,
                    startLifetime = lifetime
                }, 1);
            }
        }

        private GameObject previewPillows;
        private Renderer pressingPillow;
        private float dropStarted;
        private bool pillowLanded;
        private Vector3 landingOffset;
        private float cageEnd;

        private void ClearPillowPreview()
        {
            if (player) player.PillowPressed = false;
            if (previewPillows)
            {
                previewPillows.SetActive(false);
                Destroy(previewPillows);
            }
            previewPillows = null;
            pressingPillow = null;
        }

        internal void PreviewPillow(bool cage)
        {
            ClearPillowPreview();
            var prefab = Resources.Load<GameObject>("ToyDashGiftPillow");
            if (!prefab || !player) return;
            previewPillows = new GameObject("Pillow Combo");
            previewPillows.transform.SetParent(transform, false);
            Vector3 center = player.FootPosition;
            float radius = 3f;
            if (cage)
            {
                float nearest = float.PositiveInfinity;
                Vector3 offset = Vector3.zero;
                foreach (var sheep in flock)
                {
                    if (!sheep.Agent || !sheep.Agent.gameObject.activeInHierarchy) continue;
                    Vector3 delta = Vector3.ProjectOnPlane(sheep.Agent.transform.position - center, Vector3.up);
                    if (delta.sqrMagnitude >= nearest) continue;
                    nearest = delta.sqrMagnitude;
                    offset = delta;
                }
                center += offset * .5f;
                radius += offset.magnitude * .5f;
                cageEnd = actionTime + 5f;
            }
            for (int i = 0; i < (cage ? 8 : 1); i++)
            {
                var pillow = Instantiate(prefab, previewPillows.transform).transform;
                var mesh = pillow.GetComponent<MeshFilter>().sharedMesh.bounds;
                float width = cage ? 2f * radius * Mathf.Tan(Mathf.PI / 8f) : 3f;
                pillow.localScale = new Vector3(width / mesh.size.x, (cage ? 1.8f : .55f) / mesh.size.y,
                    (cage ? .7f : 2.4f) / mesh.size.z);
                pillow.rotation = Quaternion.Euler(0, i * 45f, 0);
                var target = center + Vector3.up * (cage ? .9f : 1.35f);
                if (cage) target += pillow.forward * radius;
                pillow.position += target - pillow.TransformPoint(mesh.center);
                if (cage)
                {
                    var wall = pillow.gameObject.AddComponent<BoxCollider>();
                    wall.center = mesh.center;
                    wall.size = mesh.size;
                    var obstacle = pillow.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                    obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                    obstacle.center = mesh.center;
                    obstacle.size = mesh.size;
                    obstacle.carving = true;
                }
                else
                {
                    pressingPillow = pillow.GetComponent<Renderer>();
                    dropStarted = actionTime;
                    pillowLanded = false;
                    var body = player.GetComponent<CharacterController>().bounds;
                    float span = Mathf.Max(body.size.x, body.size.z, body.size.y) * 1.65f;
                    pillow.localScale = new Vector3(span / mesh.size.x, body.size.y * 1.1f / mesh.size.y,
                        span / mesh.size.z);
                    landingOffset = body.center - player.FootPosition - pillow.TransformVector(mesh.center);
                    pillow.position = player.FootPosition + landingOffset + Vector3.up * 7f;
                }
            }
        }

        private void TickPreviewPillow()
        {
            if (!previewPillows) return;
            if (pressingPillow)
            {
                if (!pillowLanded)
                {
                    float t = Mathf.Clamp01((actionTime - dropStarted) / .65f);
                    pressingPillow.transform.position = player.FootPosition + landingOffset + Vector3.up * (7f * (1f - t * t));
                    if (t < 1f) return;
                    pillowLanded = true;
                    player.PillowPressed = true;
                }
                var bounds = pressingPillow.bounds;
                var position = player.FootPosition;
                position.y = bounds.center.y;
                if (bounds.Contains(position)) return;
            }
            else if (actionTime < cageEnd) return;
            ClearPillowPreview();
        }

        internal void SetPillowVisible(bool playing)
        {
            if (playing) return;
            foreach (var pillow in giftPillows)
                if (pillow) pillow.gameObject.SetActive(false);
        }

        private void TickPillows()
        {
            if (!view) return;
            var camera = view.transform;
            for (int i = 0; i < giftPillows.Length; i++)
            {
                if (pillowStarted[i] > 0f && actionTime - pillowStarted[i] >= 3f)
                    pillowStarted[i] = 0f;

                if (pillowStarted[i] == 0f && actionWaiting[PillowSlot] > 0)
                {
                    if (!giftPillows[i])
                    {
                        var prefab = Resources.Load<GameObject>("ToyDashGiftPillow");
                        if (!prefab) return;
                        giftPillows[i] = Instantiate(prefab, transform).transform;
                    }
                    pillowTargets[i] = new Vector2(UnityEngine.Random.Range(-.75f, .75f),
                        UnityEngine.Random.Range(-.68f, .68f));
                    pillowStarted[i] = Mathf.Max(actionTime, Mathf.Epsilon);
                    actionWaiting[PillowSlot]--;
                    actionDone[PillowSlot]++;
                }
                Transform pillow = giftPillows[i];
                if (!pillow) continue;
                bool active = pillowStarted[i] > 0f;
                pillow.gameObject.SetActive(active);
                if (!active) continue;
                float elapsed = actionTime - pillowStarted[i];
                float side = Mathf.Sign(pillowTargets[i].x);
                float entry = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .32f));
                float exit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 2.75f) / .25f));
                float depth = view.nearClipPlane + .75f;
                float halfHeight = Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) * depth;
                float halfWidth = halfHeight * view.aspect;
                float flightDepth = Mathf.Lerp(depth * 4f, depth, entry);
                Vector3 center = camera.TransformPoint(new Vector3(pillowTargets[i].x * halfWidth,
                    halfHeight * (pillowTargets[i].y - 2f * exit), flightDepth));
                pillow.rotation = camera.rotation * Quaternion.Euler(90, 0, side * (8f + 18f * (1f - entry)));
                Bounds mesh = pillow.GetComponent<MeshFilter>().sharedMesh.bounds;
                float span = Mathf.Min(halfWidth * .64f, halfHeight * .78f);
                pillow.localScale = Vector3.one * (span / mesh.size.magnitude);
                pillow.position = center - pillow.TransformVector(mesh.center);
            }

        }

        private bool TryTornado(Vector3 feet)
        {
            Vector3 direction = Quaternion.Euler(0, (gustDirection * 137.5f) % 360, 0) * ViewForward();
            int combo = actionTime - lastGust < .75f ? gustCombo + 1 : 0;
            float height = Mathf.Min(3f, 1.5f + .75f * combo);
            if (!player.TryReceiveGiftGust(direction, height)) return false;

            gustCombo = Mathf.Min(combo, 2);
            gustDirection = (gustDirection + 1) % 720;
            lastGust = actionTime;
            CreateTornado(feet);

            foreach (var sheep in flock)
            {
                var agent = sheep.Agent;
                if (!agent || sheep == king || sheep.NameTag || (agent.transform.position - feet).sqrMagnitude > 6.25f ||
                    !agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.JumpDuration > 0f) continue;
                Vector3 start = agent.transform.position;
                Vector3 target = start + direction * 2.5f;
                if (agent.Raycast(target, out NavMeshHit edge))
                    target = Vector3.MoveTowards(edge.position, start, .4f);
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (!NavMesh.SamplePosition(target, out NavMeshHit landing, .5f, filter)) continue;
                Vector3 lift = Vector3.up * height;
                if (JumpArcIsClear(start, landing.position, lift))
                    BeginSheepJump(sheep, start, landing.position, direction, .68f, lift);
            }
            return true;
        }

        private void CreateTornado(Vector3 at)
        {
            if (!tornadoInk)
                tornadoInk = new Material(Shader.Find("Sprites/Default") ?? redEye.shader)
                    { color = Color.white };
            var root = new GameObject("Gift Tornado").transform;
            root.SetParent(transform, false);
            root.position = at;
            var tornado = new TornadoVisual { Root = root, Started = actionTime, Strands = new LineRenderer[4] };
            for (int i = 0; i < tornado.Strands.Length; i++)
            {
                var strand = new GameObject("Spiral wind " + i).AddComponent<LineRenderer>();
                strand.transform.SetParent(root, false);
                strand.useWorldSpace = false;
                strand.positionCount = 96;
                strand.sharedMaterial = tornadoInk;
                strand.widthMultiplier = .085f + i * .018f;
                strand.startColor = new Color(.60f, .91f, 1f, .9f);
                strand.endColor = new Color(.90f, .98f, 1f, .15f);
                tornado.Strands[i] = strand;
            }
            tornadoes.Add(tornado);
            DrawTornado(tornado, 0f);
        }

        private static void DrawTornado(TornadoVisual tornado, float age)
        {
            float fade = Mathf.Clamp01((2f - age) / .4f);
            tornado.Root.localScale = Vector3.one * Mathf.Min(1f, .25f + age * 7f) * fade;
            for (int s = 0; s < tornado.Strands.Length; s++)
            {
                var strand = tornado.Strands[s];
                for (int i = 0; i < strand.positionCount; i++)
                {
                    float t = i / (float)(strand.positionCount - 1);
                    float angle = t * Mathf.PI * 7f + age * 12f + s * Mathf.PI * .5f;
                    float radius = .18f + t * 1.3f;
                    strand.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, t * 3.5f,
                        Mathf.Sin(angle) * radius));
                }
            }
        }

        private void TickTornadoes()
        {
            for (int i = tornadoes.Count - 1; i >= 0; i--)
            {
                var tornado = tornadoes[i];
                float age = actionTime - tornado.Started;
                if (age >= 2f)
                {
                    Destroy(tornado.Root.gameObject);
                    tornadoes.RemoveAt(i);
                    continue;
                }
                DrawTornado(tornado, age);
                if (actionTime < tornado.NextDust) continue;
                tornado.NextDust = actionTime + .08f;
                float angle = age * 12f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                EmitActionBurst(tornado.Root.position + radial * .65f + Vector3.up * .2f,
                    new Color(.74f, .91f, 1f, .8f), 3, Vector3.Cross(Vector3.up, radial) * 2f + Vector3.up * 2f);
            }
        }

        private void DestroyActionGiftMaterials()
        {
            if (hammerInk) Destroy(hammerInk);
            if (handleInk) Destroy(handleInk);
            if (starInk) Destroy(starInk);
            if (starMesh) Destroy(starMesh);
            if (tornadoInk) Destroy(tornadoInk);
        }
    }
}

