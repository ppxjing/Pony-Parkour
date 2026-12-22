using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Transform likeChest, closedParcel, openParcel, revealedPrize, magnetRange;
        private Material magnetRangeMaterial, magnetPaint, fluxPaint;
        private Mesh horseshoe;
        private Texture2D fluxTexture;
        private float magnetStarted, magnetHit = float.NegativeInfinity;
        private float MagnetRadius => playerCapsule.bounds.extents.x + 2f;
        private readonly Transform[] equippedPrizes = new Transform[2];
        private readonly float[] prizeUntil = new float[2];
        private float chestAge;
        private readonly LineRenderer[] springSpeedLines = new LineRenderer[14];
        private float springTrailSide;
        private readonly Transform[] shoeFeet = new Transform[2];
        private readonly Transform[] shoeToes = new Transform[2];
        private Material springOrange, springSteel, springWhite, springRainbow;
        private Texture2D rainbowBands;
        private Mesh springSneaker, springCoil;
        private Material springPulse;
        private Transform springWave;
        private readonly TrailRenderer[] springTrails = new TrailRenderer[2];
        private float springWaveStart, springLift, springFallSpeed;
        private bool springInFlight;
        private int chestPrize;
        private int nextPairedPrize = -1;

        internal bool LikeChestPlaying => likeChest;
        internal string LikeChestMessage => chestAge < .85f ? "Like Mystery Box" :
            chestPrize == 0 ? "Banana Peel" : "Star Accelerator";

        internal void StartLikeChest(bool previewStar = false, bool previewBanana = false)
        {
            EnsureGiftMaterials();
            if (previewBanana) chestPrize = 0;
            else if (previewStar) chestPrize = 1;
            else if (nextPairedPrize < 0)
            {
                chestPrize = Random.Range(0, 2);
                nextPairedPrize = 1 - chestPrize;
            }
            else
            {
                chestPrize = nextPairedPrize;
                nextPairedPrize = -1;
            }
            chestAge = 0;
            likeChest = GiftRoot("Like Mystery Chest");
            PositionLikeChest();
            closedParcel = MakeLikeParcel("LikeParcelClosed", "Cardboard_Box_02");
            openParcel = MakeLikeParcel("LikeParcelOpen", "Cardboard_Box_01");
            openParcel.gameObject.SetActive(false);
        }

        // Follow the final camera heading and player pose, including jumps and turns.
        private void PositionLikeChest()
        {
            if (!likeChest) return;
            Vector3 forward = ViewForward();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Bounds body = playerCapsule.bounds;
            float size = Mathf.Min(body.size.y * .5f, .5f * GiftModelScale);
            float prizeSize = size * 1.8f;
            if (view)
            {
                // Leave room above the open lid for the prize and its particles.
                float depth = Mathf.Max(view.nearClipPlane, Vector3.Dot(body.center - view.transform.position, view.transform.forward));
                float visibleHeight = 2f * (view.orthographic ? view.orthographicSize :
                    depth * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad));
                // Keep the reveal readable as the camera pulls back with the flock.
                float shortSide = visibleHeight * Mathf.Min(1f, view.aspect);
                size = Mathf.Clamp(size, shortSide * .065f, shortSide * .10f);
                prizeSize = Mathf.Max(size * 1.8f, shortSide * .14f);
            }
            Vector3 anchor = player.FootPosition + right * (body.extents.x + Mathf.Max(size * .83f, prizeSize * .65f))
                + forward * (size * .45f) + Vector3.up * (size * .12f);
            if (view && ball && ball.gameObject.activeSelf && radius > body.extents.y)
            {
                // Move the whole reveal in front of the wool as the flock outgrows the player.
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(body.extents.y, body.size.y, radius));
                float front = view.WorldToViewportPoint(flockCenter).z - radius - sheepExtent;
                float depth = Mathf.Max(view.nearClipPlane * 2f, front * .75f);
                float shortSide = 2f * Mathf.Min(1f, view.aspect) * (view.orthographic ? view.orthographicSize :
                    depth * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad));
                anchor = Vector3.Lerp(anchor, view.ViewportToWorldPoint(new Vector3(.74f, .32f, depth)), blend);
                size = Mathf.Lerp(size, shortSide * .10f, blend);
                prizeSize = Mathf.Lerp(prizeSize, shortSide * .18f, blend);
            }
            float fall = Mathf.Clamp01(chestAge / .64f);
            likeChest.localScale = Vector3.one * size;
            likeChest.SetPositionAndRotation(anchor + Vector3.up * (size * 1.15f * (1f - fall * fall)),
                Quaternion.LookRotation(-forward));
            if (likeSparklePlane && view) likeSparklePlane.rotation = view.transform.rotation;
            if (!revealedPrize) return;

            Vector3 showcase = anchor + Vector3.up * (Mathf.SmoothStep(size * .55f, size + prizeSize * .65f, (chestAge - .85f) / .38f));
            float travel = Mathf.SmoothStep(0f, 1f, (chestAge - 2f) / .48f);
            Vector3 destination = body.center + Vector3.up * (body.extents.y + prizeSize * .35f);
            revealedPrize.position = Vector3.Lerp(showcase, destination, travel)
                + Vector3.up * (size * .42f * Mathf.Sin(travel * Mathf.PI));
            float turn = 32f * Mathf.Sin(chestAge * 4f);
            revealedPrize.rotation = Quaternion.LookRotation(forward) * Quaternion.Euler(0, turn, 0);
            revealedPrize.localScale = Vector3.one * Mathf.Lerp(size * .52f, prizeSize, Mathf.Clamp01((chestAge - .85f) / .25f))
                * Mathf.Lerp(1f, .7f, travel);
        }

        private Transform MakeLikeParcel(string resourceName, string modelName)
        {
            var prefab = Resources.Load<GameObject>("ToyDash/" + resourceName);
            var source = prefab ? prefab.GetComponent<MeshFilter>() : null;
            if (!source || !source.sharedMesh)
            {
                foreach (var candidate in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                {
                    if (!candidate.sharedMesh || candidate.sharedMesh.name != modelName ||
                        !candidate.TryGetComponent<MeshRenderer>(out var renderer) || renderer.isPartOfStaticBatch) continue;
                    source = candidate;
                    break;
                }
            }
            if (!source || !source.sharedMesh || !source.TryGetComponent<MeshRenderer>(out var paint) || !paint.sharedMaterial)
                return Mark(likeChest, PrimitiveType.Cube, Vector3.up * .45f, new Vector3(1f, .9f, 1f), giftGold);

            var parcel = new GameObject(resourceName).transform;
            parcel.SetParent(likeChest, false);
            parcel.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            parcel.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint.sharedMaterial;
            Bounds bounds = source.sharedMesh.bounds;
            float scale = 1f / Mathf.Max(bounds.size.x, bounds.size.z);
            parcel.localScale = Vector3.one * scale;
            parcel.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            return parcel;
        }

        internal void TickLikeChest()
        {
            UpdateMagnetRange();
            Vector3 head = playerCapsule.bounds.center + Vector3.up * (playerCapsule.bounds.extents.y + .46f);
            for (int i = 0; i < equippedPrizes.Length; i++)
            {
                var item = equippedPrizes[i];
                if (!item) continue;
                if (Time.time >= prizeUntil[i] && !(i == 1 && (player.SpringJumpActive || springInFlight)))
                {
                    Destroy(item.gameObject);
                    equippedPrizes[i] = null;
                    continue;
                }
                if (i == 1) continue;
                float pulse = Mathf.Clamp01(1f - (Time.time - magnetHit) * 4f);
                item.position = head + Vector3.up * (.04f * Mathf.Sin(Time.time * 5f) + .08f * pulse);
                item.rotation = Quaternion.LookRotation(ViewForward()) * Quaternion.Euler(-12, 18f * Mathf.Sin(Time.time * 3f), 9f);
                item.localScale = Vector3.one * ((.78f + pulse * .1f) * Mathf.SmoothStep(0,1,(magnetUntil-Time.time)*5));
                UpdatePoleArc(item);
            }

            if (!likeChest) return;
            chestAge += Time.deltaTime;
            if (chestAge < .85f) return;
            if (!revealedPrize)
            {
                if (closedParcel) closedParcel.gameObject.SetActive(false);
                if (openParcel) openParcel.gameObject.SetActive(true);
                revealedPrize = MakeLikePrize(chestPrize);
                if (chestPrize == 1) BeginLikeSparkles();
            }
            if (chestPrize == 1) UpdateLikeSparkles(chestAge - .85f);

            if (chestAge < 2.48f) return;
            Destroy(revealedPrize.gameObject);
            revealedPrize = null;
            if (chestPrize == 0) TriggerBananaSlip();
            else
            {
                starVfx ??= new StarGiftVfx(transform);
                BeginStarBoost(playerCapsule.bounds, fromChest: true);
            }
            Destroy(likeChest.gameObject);
            likeChest = null;
        }

        // One camera-facing mesh per arena, reused across queued boxes.
        private enum SparkleShape { Flash, Heart, Star }
        private Mesh likeSparkles;
        private Material likeSparkleInk;
        private Transform likeSparklePlane;
        private readonly System.Collections.Generic.List<Vector3> sparklePoints = new(768);
        private readonly System.Collections.Generic.List<Color32> sparkleColors = new(768);
        private readonly System.Collections.Generic.List<int> sparkleIndices = new(2048);

        private void BeginLikeSparkles()
        {
            if (!likeSparkles)
            {
                likeSparkles = new Mesh { name = "Like hearts and starlight" };
                likeSparkles.MarkDynamic();
                likeSparkleInk = new Material(lightImpact) { color = Color.white };
            }
            likeSparklePlane = new GameObject("Like sparkles").transform;
            likeSparklePlane.SetParent(likeChest, false);
            likeSparklePlane.localPosition = Vector3.up * .72f;
            likeSparklePlane.gameObject.AddComponent<MeshFilter>().sharedMesh = likeSparkles;
            var renderer = likeSparklePlane.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = likeSparkleInk;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void UpdateLikeSparkles(float age)
        {
            if (age >= 1.1f)
            {
                if (likeSparklePlane.gameObject.activeSelf) likeSparklePlane.gameObject.SetActive(false);
                return;
            }
            if (view) likeSparklePlane.rotation = view.transform.rotation;
            sparklePoints.Clear();
            sparkleColors.Clear();
            sparkleIndices.Clear();

            float flash = Mathf.Clamp01(age / .46f);
            if (flash < 1f)
                AddSparkle(Vector2.up * (.32f * flash), .38f + .82f * flash, 0,
                    new Color(1f, .76f, .24f, .92f * (1f - flash)), SparkleShape.Flash);

            // Paired outward arcs leave the rising prize clear in the middle.
            for (int i = 0; i < 16; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float seed = Mathf.Repeat(i * .618f, 1f);
                float t = (age - seed * .14f) / (.74f + .22f * seed);
                if (t <= 0f || t >= 1f) continue;
                float spread = t * (2f - t);
                var p = new Vector2(side * (.13f + (.58f + .76f * seed) * spread),
                    (.78f + (i / 2 % 4) * .47f) * spread - .72f * t * t);
                float fade = Mathf.SmoothStep(1f, 0f, (t - .56f) / .44f);
                float size = Mathf.SmoothStep(0f, 1f, t * 6f) * (.55f + .45f * fade);
                if (i % 4 < 2)
                {
                    float tilt = -side * (.36f + .22f * Mathf.Sin(t * 7f));
                    float radius = (.09f + .055f * seed) * size;
                    AddSparkle(p, radius * 1.16f, tilt, new Color(1f, .94f, .8f, fade), SparkleShape.Heart);
                    AddSparkle(p, radius, tilt, new Color(1f, .16f + .25f * seed, .4f, fade), SparkleShape.Heart);
                }
                else
                {
                    float radius = (.12f + .06f * Mathf.Sin(t * 13f + i)) * size;
                    AddSparkle(p, radius, t * side, new Color(1f, .69f, .08f, fade), SparkleShape.Star);
                    AddSparkle(p, radius * .62f, t * side, new Color(1f, 1f, .87f, fade), SparkleShape.Star);
                }
            }
            likeSparkles.Clear();
            likeSparkles.SetVertices(sparklePoints);
            likeSparkles.SetColors(sparkleColors);
            likeSparkles.SetTriangles(sparkleIndices, 0);
        }

        // Triangle fans for the soft flash, four-point clouds and curved hearts.
        private void AddSparkle(Vector2 center, float radius, float tilt, Color color, SparkleShape shape)
        {
            int segments = shape == SparkleShape.Heart ? 32 : shape == SparkleShape.Star ? 8 : 24;
            int start = sparklePoints.Count;
            sparklePoints.Add(center);
            sparkleColors.Add(color);
            float c = Mathf.Cos(tilt) * radius, s = Mathf.Sin(tilt) * radius;
            if (shape == SparkleShape.Flash) color.a = 0f;
            for (int j = 0; j < segments; j++)
            {
                float a = j * (2f * Mathf.PI / segments);
                float x = Mathf.Sin(a), y = Mathf.Cos(a);
                if (shape == SparkleShape.Heart)
                {
                    x = x * x * x;
                    y = (13f * y - 5f * Mathf.Cos(2f*a) - 2f * Mathf.Cos(3f*a) - Mathf.Cos(4f*a) + 2f) / 16f;
                }
                else if (shape == SparkleShape.Star && j % 2 != 0) { x *= .29f; y *= .29f; }
                sparklePoints.Add(center + new Vector2(c*x - s*y, s*x + c*y));
                sparkleColors.Add(color);
                sparkleIndices.Add(start);
                sparkleIndices.Add(start + 1 + j);
                sparkleIndices.Add(start + 1 + (j + 1) % segments);
            }
        }

        private Transform MakeLikePrize(int prize)
        {
            var model = GiftRoot(prize == 0 ? "Like Prize Banana" : "Like Prize Star");
            if (prize == 0)
            {
                var peel = Instantiate(Resources.Load<GameObject>("ToyDash/BananaPeel"), model);
                foreach (var collider in peel.GetComponentsInChildren<Collider>()) collider.enabled = false;
                var renderer = peel.GetComponentInChildren<Renderer>();
                peel.transform.localScale *= 1.2f / Mathf.Max(.01f, renderer.bounds.size.x, renderer.bounds.size.z);
                peel.transform.position += model.position - renderer.bounds.center;
                AddPeelOdor(peel.transform);
            }
            else if (!TryAddStarModel(model, player.GetInstanceID())) AddFlatStar(model.gameObject);
            return model;
        }

        private void EnsureSpringAssets()
        {
            if (springSneaker) return;
            springSneaker = MakeSneakerMesh(true);
            springCoil = BuildSpringCoil();
            springPulse = new Material(Resources.Load<Shader>("ToyDash/SpringPulse"));
            springOrange = GiftPaint(new Color(1f, .24f, .025f));
            springSteel = GiftPaint(new Color(.78f, .85f, .96f));
            springSteel.SetFloat("_Metallic", .72f);
            springWhite = new Material(lightImpact) { color = Color.white };
            rainbowBands = new Texture2D(1, 8, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            rainbowBands.SetPixels(new[] { new Color(.9f,.7f,1f,0f), new Color(.8f,.46f,1f), new Color(.32f,.62f,1f), Color.cyan,
                new Color(.48f,1f,.52f), new Color(1f,.93f,.35f), new Color(1f,.38f,.46f), new Color(1f,.78f,.78f,0f) });
            rainbowBands.Apply(false, true);
            springRainbow = new Material(springWhite) { mainTexture = rainbowBands };
        }

        private static Mesh BuildSpringCoil()
        {
            const int steps = 72, sides = 10;
            var vertices = new Vector3[(steps + 1) * sides];
            var triangles = new int[steps * sides * 6];
            int cursor = 0;
            for (int step = 0; step <= steps; step++)
            {
                float fraction = step / (float)steps;
                float angle = fraction * 6f * Mathf.PI;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                for (int side = 0; side < sides; side++)
                {
                    float around = side * 2f * Mathf.PI / sides;
                    int current = step * sides + side;
                    vertices[current] = radial * (.129f + .026f * Mathf.Cos(around)) +
                        Vector3.up * (.026f * Mathf.Sin(around) - .4f * fraction);
                    if (step == steps) continue;
                    int next = step * sides + (side + 1) % sides;
                    triangles[cursor++] = current;
                    triangles[cursor++] = next;
                    triangles[cursor++] = current + sides;
                    triangles[cursor++] = next;
                    triangles[cursor++] = next + sides;
                    triangles[cursor++] = current + sides;
                }
            }
            var mesh = new Mesh { name = "Spring helix", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void BuildSpringShoe(Transform shoe)
        {
            var coil = new GameObject("Coil").transform;
            coil.SetParent(shoe, false);
            coil.gameObject.AddComponent<MeshFilter>().sharedMesh = springCoil;
            coil.gameObject.AddComponent<MeshRenderer>().sharedMaterial = springSteel;
            var plate = Mark(coil, PrimitiveType.Cylinder, Vector3.down * .4f,
                new Vector3(.315f, .019f, .315f), springSteel);
            var trail = new GameObject("Rainbow").AddComponent<TrailRenderer>();
            trail.transform.SetParent(plate, false);
            trail.emitting = false;
            trail.sharedMaterial = springRainbow;
            trail.minVertexDistance = .065f;
            trail.numCornerVertices = 5;
            trail.startColor = Color.white;
            trail.endColor = new Color(1f, 1f, 1f, 0f);
            trail.endWidth = .025f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var upper = new GameObject("Star sneaker").transform;
            upper.SetParent(shoe, false);
            upper.localScale = Vector3.one * .16f;
            upper.localPosition = Vector3.forward * .03f;
            upper.gameObject.AddComponent<MeshFilter>().sharedMesh = springSneaker;
            upper.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                new[] { springOrange, springWhite, giftInk, giftGold };
        }

        private void FindShoeBones()
        {
            System.Array.Clear(shoeFeet, 0, shoeFeet.Length);
            System.Array.Clear(shoeToes, 0, shoeToes.Length);
            foreach (var bone in player.GetComponentsInChildren<Transform>())
            {
                if (bone.name.EndsWith("LeftFoot", System.StringComparison.OrdinalIgnoreCase)) shoeFeet[0] = bone;
                if (bone.name.EndsWith("RightFoot", System.StringComparison.OrdinalIgnoreCase)) shoeFeet[1] = bone;
                if (bone.name.EndsWith("LeftToeBase", System.StringComparison.OrdinalIgnoreCase)) shoeToes[0] = bone;
                if (bone.name.EndsWith("RightToeBase", System.StringComparison.OrdinalIgnoreCase)) shoeToes[1] = bone;
            }
        }

        private void SetSpringLift(float lift)
        {
            if (springLift != lift && player && player.GiftVisuals)
                player.GiftVisuals.position += Vector3.up * (lift - springLift);
            springLift = lift;
        }

        private void PlaySpringPulse(float scale)
        {
            if (!springWave)
            {
                springWave = Mark(transform, PrimitiveType.Quad, Vector3.zero, Vector3.one, springPulse);
                springWave.rotation = Quaternion.Euler(90f, 0f, 0f);
                springWave.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            springWave.position = player.FootPosition + Vector3.up * .055f;
            springWaveStart = Time.time;
            springWave.localScale = Vector3.one * (scale * 13f);
            springWave.gameObject.SetActive(true);
            springPulse.SetFloat("_Phase", 0f);
        }

        private void TickSpringShoes()
        {
            var pair = equippedPrizes[1];
            if (orbit)
            {
                float focus = pair ? (player.SpringJumpActive ? .64f : .85f) : 0f;
                orbit.SpringFocus = Mathf.MoveTowards(orbit.SpringFocus, focus, Time.deltaTime * 2.6f);
            }
            if (!pair && !springInFlight && springLift == 0f && (!springWave || !springWave.gameObject.activeSelf)) return;
            bool flying = pair && player.SpringJumpActive;
            float speed = player.SpringJumpSpeed;
            bool landed = springInFlight && !flying && player.IsGrounded;
            if ((flying && !springInFlight) || landed)
            {
                PlaySpringPulse(landed ? Mathf.Lerp(.32f, .62f, springFallSpeed / 18f) : .27f);
                if (!landed)
                {
                    springTrailSide = Mathf.Sign(Vector3.Dot(player.GiftFacing * Vector3.right, ViewRightForShoes()));
                    foreach (var ribbon in springTrails) ribbon.Clear();
                }
                springFallSpeed = 0f;
            }
            springInFlight = flying;
            if (flying) springFallSpeed = Mathf.Max(springFallSpeed, -speed);
            float elapsed = Time.time - springWaveStart;
            if (springWave && springWave.gameObject.activeSelf)
            {
                if (elapsed >= .5f) springWave.gameObject.SetActive(false);
                else springPulse.SetFloat("_Phase", elapsed * 2f);
            }
            UpdateSpringSpeedLines();
            if (!pair)
            {
                if (springLift != 0f) SetSpringLift(0f);
                return;
            }

            float stretch = flying ? 1.22f : .68f;
            if (springWave && elapsed < .28f)
            {
                float phase = elapsed / .28f;
                stretch = Mathf.Lerp(.32f, stretch, Mathf.SmoothStep(0f, 1f, phase * 2.5f))
                    + .23f * Mathf.Sin(phase * Mathf.PI);
            }
            SetSpringLift(.33f * stretch);
            FitSpringShoes(pair, 1f);
            for (int index = 0; index < 2; index++)
            {
                var coil = pair.GetChild(index).GetChild(0);
                float stride = player.IsGrounded ? Mathf.Clamp01((coil.position.y - player.FootPosition.y - springLift) * 5f) : 0f;
                coil.localScale = new Vector3(1f, stretch + stride * .32f, 1f);
                var trail = springTrails[index];
                bool rising = flying && speed > 0f;
                Vector3 nozzle = trail.transform.parent.position;
                if (rising)
                {
                    Vector3 right = ViewRightForShoes();
                    float side = index == 0 ? -springTrailSide : springTrailSide;
                    float separation = Vector3.Dot(nozzle - player.FootPosition, right) * side;
                    nozzle += right * (side * Mathf.Clamp(.265f - separation, 0f, .19f));
                }
                trail.transform.position = nozzle;
                trail.emitting = rising || player.IsGrounded;
                trail.time = flying ? .52f : .12f;
                trail.startWidth = flying ? .29f : .125f;
            }
        }

        private void FitSpringShoes(Transform pair, float blend)
        {
            for (int i = 0; i < 2; i++)
            {
                var shoe = pair.GetChild(i);
                Vector3 spread = Vector3.right * (i == 0 ? -.215f : .215f);
                Quaternion facing = player.GiftFacing;
                Vector3 fallback = player.FootPosition + facing * spread;
                Vector3 foot = shoeFeet[i] ? shoeFeet[i].position : fallback;
                Vector3 forward = shoeFeet[i] && shoeToes[i]
                    ? shoeToes[i].position - foot : facing * Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Quaternion pose = right.sqrMagnitude > .00001f
                    ? Quaternion.LookRotation(forward, Vector3.Cross(forward, right)) : facing;
                pose = Quaternion.Slerp(facing, pose, .35f);
                Vector3 fitted = foot + pose * new Vector3(0f, -.09f, .045f) + facing * spread * .31f;
                shoe.SetPositionAndRotation(Vector3.Lerp(pair.TransformPoint(spread), fitted, blend),
                    Quaternion.Slerp(pair.rotation, pose, blend));
            }
        }

        private void BuildMagnet(Transform model)
        {
            if (!horseshoe)
            {
                horseshoe = MakeHorseshoe();
                magnetPaint = new Material(Resources.Load<Shader>("ToyDash/MagnetEnamel"));
                fluxTexture = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int row = 0; row < 32; row++)
                {
                    float edge = Mathf.Abs(row / 15.5f - 1f);
                    Color tint = Color.Lerp(Color.white, new Color(.035f,.51f,1f), Mathf.SmoothStep(0,1,edge*3));
                    tint.a = Mathf.Pow(1-edge, 2);
                    fluxTexture.SetPixel(0, row, tint);
                }
                fluxTexture.Apply(false, true);
                fluxPaint = new Material(lightImpact) { color = Color.white, mainTexture = fluxTexture };
            }
            model.gameObject.AddComponent<MeshFilter>().sharedMesh = horseshoe;
            model.gameObject.AddComponent<MeshRenderer>().sharedMaterial = magnetPaint;
            var bolt = new GameObject("Pole arc").AddComponent<LineRenderer>();
            bolt.transform.SetParent(model, false);
            bolt.useWorldSpace = false;
            bolt.sharedMaterial = fluxPaint;
            bolt.widthCurve = new AnimationCurve(new Keyframe(0,.21f), new Keyframe(.2f,.083f),
                new Keyframe(.8f,.083f), new Keyframe(1,.21f));
            bolt.positionCount = 13;
            bolt.numCornerVertices = 3;
        }

        private static Mesh MakeHorseshoe()
        {
            const int sides = 24;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            var uv = new System.Collections.Generic.List<Vector2>();
            void Ring(float angle, float height, float size, float metal)
            {
                Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                Vector3 center = radial * .27f + Vector3.up * height;
                int first = vertices.Count;
                for (int side = 0; side < sides; side++)
                {
                    float phase = side * 2f * Mathf.PI / sides;
                    float Rounded(float value) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), .45f);
                    vertices.Add(center + size * (.105f * Rounded(Mathf.Cos(phase)) * radial +
                        .095f * Rounded(Mathf.Sin(phase)) * Vector3.forward));
                    uv.Add(new Vector2(metal,0));
                    if (first == 0) continue;
                    int current = first + side, next = first + (side + 1) % sides;
                    triangles.Add(current - sides); triangles.Add(current); triangles.Add(next);
                    triangles.Add(current - sides); triangles.Add(next); triangles.Add(next - sides);
                }
            }
            void Tip(float angle, bool reverse)
            {
                var rings = new (float height, float width, float metal)[] {
                    (-.34f,0,1),(-.34f,.88f,1),(-.329f,1.02f,1),(-.19f,1.02f,1),
                    (-.18f,.97f,1),(-.177f,.97f,0),(-.17f,1,0) };
                for (int index = 0; index < rings.Length; index++)
                {
                    var ring = rings[reverse ? rings.Length-1-index : index];
                    Ring(angle, ring.height, ring.width, ring.metal);
                }
            }
            Tip(0,false);
            for (int step = 0; step <= 40; step++) Ring(Mathf.PI * step / 40f, 0, 1, 0);
            Tip(Mathf.PI,true);
            var mesh = new Mesh { name = "Enamel horseshoe" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void UpdatePoleArc(Transform magnet)
        {
            var bolt = magnet.GetComponentInChildren<LineRenderer>();
            float tick = Mathf.Floor(Time.time * 24);
            for (int point = 0; point < bolt.positionCount; point++)
            {
                float progress = point / (bolt.positionCount - 1f);
                float sag = Mathf.Sin(progress * Mathf.PI) * (.085f + .05f * Mathf.Sin(tick * 3 + point * 16.7f));
                bolt.SetPosition(point, new Vector3(.54f * progress - .27f, -.335f - sag, 0));
            }
        }

        private void BeginMagnetPull(Sheep sheep, Vector3 start, Vector3 feet)
        {
            magnetHit = Time.time;
            sheep.JumpStart = start;
            if (fluxPaint)
            {
                var trail = GiftRoot("Magnetic wake").gameObject.AddComponent<TrailRenderer>();
                trail.transform.position = start + Vector3.up * (.35f * sheep.Size);
                trail.sharedMaterial = fluxPaint;
                trail.time = .24f;
                trail.minVertexDistance = .025f;
                trail.numCornerVertices = 4;
                trail.startWidth = .46f;
                trail.endWidth = .1f;
                trail.endColor = new Color(.2f,.7f,1f,0f);
                sheep.MagnetWake = trail;
                var link = new GameObject("Pole connection").AddComponent<LineRenderer>();
                link.transform.SetParent(trail.transform, false);
                link.sharedMaterial = fluxPaint;
                link.positionCount = 17;
                link.startWidth = .19f;
                link.endWidth = .09f;
                sheep.MagnetLink = link;
                UpdateMagnetLink(sheep);
                Destroy(trail.gameObject, .55f);
            }
            sheep.MagnetPull = true;
            sheep.JumpEnd = sheep.Agent.nextPosition;
            sheep.JumpElapsed = 0f;
            sheep.JumpDuration = Mathf.Clamp(Vector3.Distance(start, feet) / 9f, .14f, .24f);
            sheep.Agent.isStopped = true;
            sheep.Agent.updatePosition = false;
        }

        private void UpdateMagnetLink(Sheep sheep)
        {
            var magnet = equippedPrizes[0];
            var line = sheep.MagnetLink;
            if (!line) return;
            if (!magnet) { line.enabled = false; return; }
            Vector3 origin = sheep.MagnetWake.transform.position;
            float side = Mathf.Sign(magnet.InverseTransformPoint(sheep.JumpStart).x);
            Vector3 pole = magnet.TransformPoint(.27f * side, -.34f, 0f);
            Vector3 bend = magnet.right * (.38f * side) + Vector3.up * .25f;
            for (int point = 0; point < line.positionCount; point++)
            {
                float progress = point / (line.positionCount - 1f);
                float flicker = .045f * Mathf.Sin(point * 8f + Time.time * 85f);
                line.SetPosition(point, JumpPosition(origin, pole, progress, bend + Vector3.up * flicker));
            }
        }

        private void UpdateMagnetPull(Sheep sheep)
        {
            var agent = sheep.Agent;
            sheep.JumpElapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(sheep.JumpElapsed / sheep.JumpDuration);
            bool cancelled = Round.Side != Polarity.Catch || !sheep.Follows;
            Vector3 feet = player.FootPosition;
            if (!cancelled && progress < 1f)
            {
                Vector3 bend = Vector3.Cross(Vector3.up, feet - sheep.JumpStart) * .14f;
                agent.transform.position = JumpPosition(sheep.JumpStart, feet, progress, Vector3.up * .78f + bend);
                if (sheep.MagnetWake) sheep.MagnetWake.transform.position = agent.transform.position + Vector3.up * (.35f * sheep.Size);
                UpdateMagnetLink(sheep);
                return;
            }
            if (sheep.MagnetWake)
            {
                if (!cancelled) sheep.MagnetWake.AddPosition(feet + Vector3.up * .35f);
                sheep.MagnetWake.emitting = false;
                sheep.MagnetLink.enabled = false;
                sheep.MagnetLink = null;
                sheep.MagnetWake = null;
            }

            var filter = new UnityEngine.AI.NavMeshQueryFilter
            {
                agentTypeID = agent.agentTypeID,
                areaMask = agent.areaMask
            };
            bool landed = !cancelled && UnityEngine.AI.NavMesh.SamplePosition(feet, out var landing, 1.15f, filter) &&
                agent.Warp(landing.position);
            if (!landed) agent.Warp(sheep.JumpEnd);
            agent.updatePosition = true;
            if (agent.isOnNavMesh)
            {
                agent.transform.position = agent.nextPosition;
                agent.ResetPath();
                agent.isStopped = false;
            }
            sheep.MagnetPull = false;
            sheep.JumpDuration = 0f;
            sheep.NextPathUpdate = 0f;
            sheep.PreviousPosition = agent.transform.position;
            if (!cancelled)
            {
                BeginCatchLift(sheep);
                PlayContactFeedback(true, agent.transform.position);
            }
        }

        private bool IsInMagnetRange(Vector3 sheepPosition, float sheepSize)
        {
            Vector3 center = playerCapsule.bounds.center;
            Vector3 target = sheepPosition + Vector3.up * (.35f * sheepSize);
            float radius = MagnetRadius;
            return (target - center).sqrMagnitude <= radius * radius &&
                (!Physics.Linecast(center, target, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                 hit.collider.transform.IsChildOf(player.transform));
        }

        private void UpdateMagnetRange()
        {
            bool active = Round.Side == Polarity.Catch && Time.time < magnetUntil;
            if (orbit) orbit.MagnetFocus = Mathf.MoveTowards(orbit.MagnetFocus, active ? 1f : 0f, Time.deltaTime * 3f);
            if (active && !magnetRange)
            {
                var shader = Resources.Load<Shader>("ToyDash/MagnetRange");
                if (!shader) return;
                magnetRangeMaterial = new Material(shader);
                magnetRange = Mark(transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, magnetRangeMaterial);
                magnetRange.name = "Magnet Catch Range";
                magnetRange.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!magnetRange) return;
            magnetRange.gameObject.SetActive(active);
            if (!active) return;
            magnetRange.position = playerCapsule.bounds.center;
            float expansion = Mathf.SmoothStep(.12f, 1f, (Time.time - magnetStarted) * 4f);
            magnetRange.localScale = Vector3.one * (MagnetRadius * 2f * expansion);
            magnetRangeMaterial.SetFloat("_Pulse", Mathf.Clamp01((Time.time - magnetHit) * 2.4f));
            magnetRangeMaterial.SetFloat("_Fade", Mathf.Clamp01((magnetUntil - Time.time) * 4f));
        }

        private Vector3 ViewRightForShoes() => view ? view.transform.right : player.GiftFacing * Vector3.right;

        private void UpdateSpringSpeedLines()
        {
            float speed = player.SpringJumpSpeed;
            bool visible = springInFlight && Mathf.Abs(speed) > 2.8f;
            Vector3 center = playerCapsule.bounds.center;
            Vector3 direction = (player.PlanarVelocity + Vector3.up * speed).normalized;
            Vector3 lateral = Vector3.Cross(direction, ViewForward()).normalized;
            float length = Mathf.Clamp(Mathf.Abs(speed) * .18f, .6f, 3.1f);
            for (int i = 0; i < springSpeedLines.Length; i++)
            {
                var line = springSpeedLines[i];
                if (!line && visible)
                {
                    EnsureGiftMaterials();
                    line = GiftRoot("Spring Jump Speed Line").gameObject.AddComponent<LineRenderer>();
                    line.sharedMaterial = springWhite;
                    line.startWidth = .014f + .005f * (i % 3);
                    line.endWidth = 0f;
                    line.positionCount = 2;
                    springSpeedLines[i] = line;
                }
                if (!line) continue;
                line.enabled = visible;
                if (!visible) continue;
                line.startColor = speed > 0f ? new Color(1f, .95f, .68f) : new Color(.55f, .84f, 1f);
                line.endColor = new Color(1f, 1f, 1f, 0f);
                float phase = Mathf.Repeat(Time.time * (3.5f + i % 3) + i * .39f, 1f);
                float radius = .5f + (i / 2) * .155f + phase * .14f;
                Vector3 start = center + lateral * (i % 2 == 0 ? radius : -radius)
                    + direction * (1.1f - 2.3f * phase);
                line.SetPosition(0, start);
                line.SetPosition(1, start - direction * (length * (.72f + .15f * (i % 4))));
            }
        }

        internal void ResetLikeChest()
        {
            if (springLift != 0f) SetSpringLift(0f);
            springInFlight = false;
            springFallSpeed = 0f;
            springWaveStart = float.NegativeInfinity;
            if (orbit) orbit.SpringFocus = 0f;
            if (orbit) orbit.MagnetFocus = 0f;
            if (springWave) springWave.gameObject.SetActive(false);
            if (likeChest) Destroy(likeChest.gameObject);
            if (revealedPrize) Destroy(revealedPrize.gameObject);
            likeChest = revealedPrize = null;
            if (magnetRange) magnetRange.gameObject.SetActive(false);
            foreach (var line in springSpeedLines)
                if (line) line.enabled = false;
            for (int i = 0; i < equippedPrizes.Length; i++)
            {
                if (equippedPrizes[i]) Destroy(equippedPrizes[i].gameObject);
                equippedPrizes[i] = null;
                prizeUntil[i] = 0f;
            }
        }
    }
}

