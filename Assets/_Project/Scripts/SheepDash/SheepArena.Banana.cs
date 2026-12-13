using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly List<Transform> bananaRoots = new();
        private const float PeelFallSeconds = .45f, PeelBounceSeconds = .32f;
        private float bananaLandingUntil;

        internal void DropBanana(string sender, string avatar)
        {
            Vector3 feet = player.FootPosition;
            Vector3 forward = Vector3.ProjectOnPlane(player.GiftFacing * Vector3.forward, Vector3.up).normalized;
            Vector3 target = feet + forward * 4f;
            // A ray starting off the baked surface can report a hit at the player's feet.
            if (NavMesh.SamplePosition(feet, out var source, 1.5f, NavMesh.AllAreas) &&
                NavMesh.Raycast(source.position, target, out var edge, NavMesh.AllAreas) &&
                Vector3.Dot(edge.position - feet, forward) > 2.5f)
                target = edge.position - forward * .2f;
            if (NavMesh.SamplePosition(target, out var floor, 1.5f, NavMesh.AllAreas) &&
                Vector3.Dot(floor.position - feet, forward) > 2.3f)
                target = floor.position;
            var root = new GameObject("Banana Peel").transform;
            root.SetParent(transform, true);
            var model = Instantiate(Resources.Load<GameObject>("ToyDash/BananaPeel"), root);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var renderer = model.GetComponentInChildren<Renderer>();
            if (!peelSurface)
            {
                peelSurface = new Material(renderer.sharedMaterial);
                peelSurface.EnableKeyword("_EMISSION");
                peelSurface.SetColor("_EmissionColor", new Color(.24f, .105f, .004f));
                peelSurface.SetFloat("_GlossMapScale", .68f);
            }
            renderer.sharedMaterial = peelSurface;
            float width = playerCapsule.bounds.size.x * 5f;
            model.transform.localScale *= width / Mathf.Max(.01f, renderer.bounds.size.x, renderer.bounds.size.z);
            model.transform.position += root.position - new Vector3(renderer.bounds.center.x, renderer.bounds.min.y, renderer.bounds.center.z);
            var badge = new GameObject("Sender", typeof(TextMesh)).transform;
            badge.SetParent(root, false);
            badge.localPosition = Vector3.up * (renderer.bounds.size.y + .45f);
            var label = badge.GetComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 48;
            label.characterSize = .065f;
            label.text = string.IsNullOrWhiteSpace(sender) ? "★" : System.Globalization.StringInfo.GetNextTextElement(sender);
            bananaRoots.Add(root);
            bananaLandingUntil = Time.time + PeelFallSeconds + PeelBounceSeconds;
            if (System.Uri.TryCreate(avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                StartCoroutine(ShowBananaAvatar(badge, avatar));
            StartCoroutine(TrackBanana(root, model.transform, badge, target, width));
        }

        private System.Collections.IEnumerator ShowBananaAvatar(Transform badge, string url)
        {
            using var request = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url);
            yield return request.SendWebRequest();
            if (!badge || request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            var texture = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
            var sprite = RoundPortrait(texture);
            var icon = new GameObject("Portrait", typeof(SpriteRenderer));
            icon.transform.SetParent(badge, false);
            icon.GetComponent<SpriteRenderer>().sprite = sprite;
            icon.transform.localPosition = Vector3.back * .015f;
            badge.GetComponent<TextMesh>().text = "";
            while (badge) yield return null;
            Destroy(sprite);
            Destroy(texture);
        }

        private Material bananaInk, peelSurface, peelGloss, glintInk;
        private Mesh glintMesh;

        private Transform AddPeelGlints(Transform model)
        {
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            if (!glintMesh)
            {
                peelGloss = new Material(Resources.Load<Shader>("ToyDash/PeelGloss"));
                var bounds = mesh.bounds;
                var center = bounds.center;
                peelGloss.SetVector("_PeelBounds", new Vector4(center.x, center.y, center.z,
                    1f / Mathf.Max(bounds.size.x, bounds.size.z)));
                glintInk = new Material(Resources.Load<Shader>("ToyDash/PeelGlints"));
                glintMesh = BuildGlintMesh(mesh);
            }
            model.GetComponent<MeshRenderer>().sharedMaterials = new[] { peelSurface, peelGloss };
            var glints = new GameObject("Peel highlights", typeof(MeshFilter), typeof(MeshRenderer));
            glints.transform.SetParent(model, false);
            glints.GetComponent<MeshFilter>().sharedMesh = glintMesh;
            var renderer = glints.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = glintInk;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return glints.transform;
        }

        // Spread the highlights over the actual peel, starting at the stem.
        // Each quad expands in camera space, so its centre follows the squash animation.
        private static Mesh BuildGlintMesh(Mesh peel)
        {
            const int count = 7;
            var points = peel.vertices;
            var vertices = new Vector3[count * 4];
            var corners = new Vector2[count * 4];
            var timing = new Vector2[count * 4];
            var indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int first = 4 * i;
                float best = float.NegativeInfinity;
                foreach (var point in points)
                {
                    float score = i == 0 ? point.y : float.PositiveInfinity;
                    for (int j = 0; j < first; j += 4)
                        score = Mathf.Min(score, (point - vertices[j]).sqrMagnitude);
                    if (score <= best) continue;
                    best = score;
                    vertices[first] = point;
                }
                for (int k = 0; k < 4; k++)
                {
                    vertices[first + k] = vertices[first];
                    corners[first + k] = new Vector2(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1);
                    timing[first + k] = new Vector2(i * 3f / count, i % 3 == 0 ? .31f : .22f);
                }
                int t = 6 * i;
                indices[t] = indices[t + 3] = first;
                indices[t + 1] = first + 1;
                indices[t + 2] = indices[t + 4] = first + 2;
                indices[t + 5] = first + 3;
            }
            return new Mesh { name = "Banana glints", vertices = vertices, uv = corners,
                uv2 = timing, triangles = indices, bounds = peel.bounds };
        }
        private AudioClip peelWhistle, peelBounce, peelChime;
        private float nextPeelWhistle;
        private Transform bananaReaction;
        private static readonly Color PeelGold = new(1f, .61f, .045f);
        private static readonly Color PeelLight = new(1f, .96f, .63f);

        private static Sprite RoundPortrait(Texture2D image)
        {
            int size = Mathf.Min(image.width, image.height);
            var rect = new Rect((image.width - size) / 2, (image.height - size) / 2, size, size);
            var sprite = Sprite.Create(image, rect, Vector2.one * .5f, size / .78f, 0, SpriteMeshType.FullRect);
            const int sides = 40;
            var vertices = new Vector2[sides + 1];
            var triangles = new ushort[sides * 3];
            vertices[0] = Vector2.one * (.5f * size);
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                vertices[i + 1] = vertices[0] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (.499f * size);
                triangles[i * 3 + 1] = (ushort)(1 + (i + 1) % sides);
                triangles[i * 3 + 2] = (ushort)(1 + i);
            }
            sprite.OverrideGeometry(vertices, triangles);
            return sprite;
        }

        private LineRenderer PeelLine(Transform parent, int count, float width, float tip)
        {
            if (!bananaInk)
            {
                bananaInk = new Material(Resources.Load<Shader>("ToyDash/GiftStar/StarSilk"));
                bananaInk.SetFloat("_Shape", 1f);
            }
            var line = new GameObject("Gold stroke").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.useWorldSpace = false;
            line.sharedMaterial = bananaInk;
            line.positionCount = count;
            line.startColor = PeelGold;
            line.endColor = PeelLight;
            line.startWidth = width * 2.6f;
            line.endWidth = tip * 2.6f;
            line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private static Vector3 PeelDirection(float turns)
        {
            float angle = turns * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        private LineRenderer PeelRing(Transform parent, float radius, float width)
        {
            var ring = PeelLine(parent, 48, width, width);
            ring.loop = true;
            for (int i = 0; i < 48; i++) ring.SetPosition(i, PeelDirection(i / 48f) * radius);
            return ring;
        }

        private ParticleSystem peelPuffs;
        private Texture2D puffTexture;
        private Material puffMaterial;

        private void PreparePeelPuffs()
        {
            if (peelPuffs) return;
            const int size = 64;
            puffTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            puffTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var uv = new Vector2(x + .5f, y + .5f) * (2f / size) - Vector2.one;
                float fade = 1f - Mathf.SmoothStep(0, 1, (uv.magnitude - .52f) / .47f);
                float light = .88f + .12f * uv.y;
                puffTexture.SetPixel(x, y, new Color(light, light, light, fade));
            }
            puffTexture.Apply(false, true);
            puffMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = puffTexture };
            peelPuffs = Instantiate(feedbackBurst, transform);
            peelPuffs.name = "Banana dust";
            peelPuffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = puffMaterial;
            var sizeOverLife = peelPuffs.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0, .6f), new Keyframe(.24f, 1), new Keyframe(1, 0)));
        }

        private void PeelDust(Vector3 point, float radius)
        {
            PreparePeelPuffs();
            for (int i = 0; i < 22; i++)
            {
                Vector3 direction = Quaternion.Euler(90, 0, 0) * PeelDirection(i / 22f);
                peelPuffs.Emit(new ParticleSystem.EmitParams
                {
                    position = point + direction * radius + Vector3.up * .07f,
                    velocity = direction * Random.Range(.6f, 1.4f) + Vector3.up * Random.Range(.4f, 1.1f),
                    startSize = Random.Range(.24f, .43f),
                    startColor = new Color(1f, .9f, .7f, .85f),
                    startLifetime = Random.Range(.22f, .42f)
                }, 1);
            }
        }

        private IEnumerator TrackBanana(Transform root, Transform model, Transform badge, Vector3 ground, float width)
        {
            float start = Time.time;
            if (!peelWhistle)
            {
                peelWhistle = MakeContactSound("Peel whistle", 1050, 260, .45f);
                peelBounce = MakeContactSound("Peel spring", 190, 1250, .34f);
                peelChime = MakeContactSound("Dizzy stars", 1420, 1750, .21f);
            }
            if (feedbackAudio != null && start >= nextPeelWhistle)
            {
                feedbackAudio.PlayOneShot(peelWhistle, .16f);
                nextPeelWhistle = start + .2f;
            }
            Vector3 badgeRest = badge.localPosition;
            Vector3 scale = model.localScale;
            Vector3 pivot = model.localPosition;
            PeelRing(badge, .4f, .075f);
            PeelRing(badge, .45f, .018f);
            var warning = new GameObject("Landing marker").transform;
            warning.SetParent(root, false);
            for (int i = 0; i < 20; i++)
            {
                var dash = PeelLine(warning, 2, .045f, .045f);
                dash.SetPosition(0, PeelDirection(i / 20f) * (width * .5f));
                dash.SetPosition(1, PeelDirection((i + .58f) / 20f) * (width * .5f));
            }
            var streaks = new GameObject("Drop streaks").transform;
            streaks.SetParent(root, false);
            for (int i = 0; i < 7; i++)
            {
                var streak = PeelLine(streaks, 2, .05f, 0f);
                streak.transform.localPosition = Quaternion.Euler(90, 0, 0) * PeelDirection(i / 7f) * width * .28f;
                streak.SetPosition(1, Vector3.up * (1.4f + i % 3 * .42f));
            }
            var shine = AddPeelGlints(model);
            bool landed = false;
            while (root)
            {
                float age = Time.time - start;
                float fall = Mathf.Clamp01(age / PeelFallSeconds);
                if (!landed)
                {
                    root.position = ground + Vector3.up * (3f * (1f - fall * fall));
                    warning.position = ground + Vector3.up * .045f;
                    warning.rotation = Quaternion.Euler(90, fall * 50, 0);
                    if (fall >= 1f)
                    {
                        landed = true;
                        Destroy(warning.gameObject);
                        Destroy(streaks.gameObject);
                        PeelDust(ground, width * .38f);
                    }
                }
                float bounce = Mathf.Clamp01((age - PeelFallSeconds) / PeelBounceSeconds);
                float squash = landed ? Mathf.Cos(bounce * Mathf.PI * 2f) * (1f - bounce) * (1f - bounce) : 0;
                var stretch = new Vector3(1 + .18f * squash, 1 - .42f * squash, 1 + .18f * squash);
                model.localScale = Vector3.Scale(scale, stretch);
                model.localPosition = Vector3.Scale(pivot, stretch);
                badge.localPosition = badgeRest + Vector3.up * (.06f * Mathf.Sin(age * 3f));
                if (view) badge.rotation = view.transform.rotation;
                Vector3 offset = player.FootPosition - ground;
                if (landed && player.enabled && !player.Swimming && !player.BananaAirborne &&
                    Mathf.Abs(offset.y) < .3f && offset.x * offset.x + offset.z * offset.z < width * width * .25f)
                    break;
                yield return null;
            }
            if (!root) yield break;
            GiftRipple(player.FootPosition, new Color(1,.76f,.04f));
            player.StepOnGiftBanana();
            if (feedbackAudio != null) feedbackAudio.PlayOneShot(peelBounce, .36f);
            badge.gameObject.SetActive(false);
            shine.gameObject.SetActive(false);
            if (bananaReaction) Destroy(bananaReaction.gameObject);
            bananaReaction = new GameObject("Banana reaction").transform;
            bananaReaction.SetParent(transform, true);
            StartCoroutine(AnimateBananaReaction(bananaReaction));
            float hit = Time.time;
            while (root)
            {
                float t = Mathf.Clamp01((Time.time - hit) / .35f);
                root.rotation = Quaternion.AngleAxis(180f * t, Vector3.right);
                root.position = ground + Vector3.up * width * (.5f * Mathf.Sin(Mathf.PI * t) + .35f * t);
                root.localScale = Vector3.one * (1f - Mathf.SmoothStep(0, 1, (t - .62f) / .38f));
                if (t >= 1f) break;
                yield return null;
            }
            if (!root) yield break;
            PeelDust(root.position, .08f);
            bananaRoots.Remove(root);
            Destroy(root.gameObject);
        }

        private IEnumerator AnimateBananaReaction(Transform effect)
        {
            float height = playerCapsule.bounds.size.y;
            Vector3 origin = player.FootPosition + Vector3.up * .14f;
            PeelDust(origin, .1f);
            var flash = new GameObject("Slip impact").transform;
            flash.SetParent(effect, false);
            flash.position = origin;
            if (view) flash.rotation = view.transform.rotation;
            for (int i = 0; i < 13; i++)
            {
                var ray = PeelLine(flash, 2, .15f, 0f);
                Vector3 direction = PeelDirection(i / 26f);
                ray.SetPosition(0, direction * .1f);
                ray.SetPosition(1, direction * height * (i % 2 == 0 ? .86f : .46f));
            }
            var arc = PeelLine(effect, 32, .004f, .095f);
            float start = Time.time;
            while (effect && player.BananaAirborne)
            {
                float t = Mathf.Clamp01((Time.time - start) / .19f);
                flash.localScale = Vector3.one * Mathf.Sin(Mathf.PI * t);
                arc.transform.position = playerCapsule.bounds.center;
                if (view) arc.transform.rotation = view.transform.rotation;
                float progress = player.BananaFlip;
                arc.endWidth = .26f * Mathf.Sin(progress * Mathf.PI);
                for (int i = 0; i < 32; i++)
                {
                    float angle = progress - Mathf.Min(progress, .53f) * (1f - i / 31f);
                    arc.SetPosition(i, PeelDirection(.75f - angle) * height * .64f);
                }
                yield return null;
            }
            if (!effect) yield break;
            Destroy(flash.gameObject);
            Destroy(arc.gameObject);
            if (player.BananaSlowRemaining > 0f)
            {
                PeelDust(player.FootPosition, .28f);
                if (feedbackAudio != null)
                {
                    feedbackAudio.PlayOneShot(peelBounce, .28f, 2, .68f);
                    feedbackAudio.PlayOneShot(peelChime, .15f);
                }
                var orbit = PeelRing(effect, .65f, .023f);
                orbit.transform.localRotation = Quaternion.Euler(76, 0, 0);
                var stars = new Transform[3];
                for (int i = 0; i < stars.Length; i++)
                {
                    stars[i] = new GameObject("Dizzy star").transform;
                    stars[i].SetParent(effect, false);
                    AddFlatStar(stars[i].gameObject);
                }
                while (effect && player.BananaSlowRemaining > 0f)
                {
                    float remaining = player.BananaSlowRemaining;
                    effect.position = player.FootPosition + Vector3.up * (height + .36f);
                    if (view) effect.rotation = view.transform.rotation;
                    effect.localScale = Vector3.one * Mathf.SmoothStep(0, 1, remaining / .16f);
                    for (int i = 0; i < stars.Length; i++)
                    {
                        float turn = i / 3f + remaining * 1.5f;
                        stars[i].localPosition = orbit.transform.localRotation * PeelDirection(turn) * .65f;
                        stars[i].localScale = Vector3.one * .34f;
                        stars[i].localRotation = Quaternion.Euler(0, 0, turn * 180);
                    }
                    yield return null;
                }
            }
            if (effect) Destroy(effect.gameObject);
        }
    }
}
