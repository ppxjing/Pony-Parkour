using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private static readonly Color[] ComboColors = {
            Color.white, new Color(1f,.76f,.14f), new Color(1f,.18f,.27f), new Color(.44f,.93f,1f)
        };
        private readonly Mesh[] fineryMeshes = new Mesh[5];
        private readonly Texture2D[] frames = new Texture2D[4];
        private Material fineryMaterial;
        private readonly System.Collections.Generic.Dictionary<Material, Material> constellationFleece = new();

        private Material ViewerAppearance(Sheep sheep, Material original) =>
            ComboTier(sheep.NamedCount) == 3 ? ConstellationWool(original) : original;

        private Material ConstellationWool(Material original)
        {
            if (!original) return null;
            if (constellationFleece.TryGetValue(original, out var copy)) return copy;
            copy = new Material(Resources.Load<Shader>("ToyDash/ConstellationFleece"))
            {
                mainTexture = original.mainTexture,
                color = original.color
            };
            constellationFleece.Add(original, copy);
            return copy;
        }
        private GUIStyle comboText;
        private MaterialPropertyBlock woolTint;

        private static float ComboPulse(Sheep sheep) =>
            Mathf.Sin(Mathf.Clamp01((Time.time - sheep.LastCombo) / .29f) * Mathf.PI);

        private void UpdateNamedLook(Sheep sheep)
        {
            int tier = ComboTier(sheep.NamedCount);
            if (sheep.DisplayedCount != sheep.NamedCount)
            {
                bool evolve = sheep.DisplayedCount == 0 || ComboTier(sheep.DisplayedCount) != tier;
                sheep.DisplayedCount = sheep.NamedCount;

                sheep.LastCombo = Time.time;
                if (evolve)
                {
                    DressViewerSheep(sheep, tier);
                    sheep.FlashRing = AddFinery(sheep.NameTag, 4);
                    sheep.FlashStart = Time.time;
                }
                if (feedbackBurst)
                    EmitActionBurst(sheep.Agent.transform.position + Vector3.up * .35f, ComboColors[tier],
                        evolve ? 18 : 4, Vector3.up * .8f, evolve ? .15f : .08f, .42f);
            }
            if (sheep.FlashRing)
            {
                float t = Mathf.Clamp01((Time.time - sheep.FlashStart) / .57f);
                sheep.FlashRing.localPosition = Vector3.up * (.04f + .64f * t);
                sheep.FlashRing.localRotation = Quaternion.Euler(8f, 145f * t, 0f);
                sheep.FlashRing.localScale = Vector3.one * (1.15f * Mathf.Sin(Mathf.PI * t));
                if (t >= 1f)
                {
                    Destroy(sheep.FlashRing.gameObject);
                    sheep.FlashRing = null;
                }
            }
            int remaining = RemainingCombo(sheep, Time.time);
            if (remaining != sheep.RemainingCount)
            {
                sheep.RemainingCount = remaining;
                sheep.Badge = "×" + remaining;
            }
            if (tier == 3)
                sheep.Orbit.localRotation = Quaternion.Euler(12, Time.time * 155f, 0);
            if (tier == 0 || Time.time < sheep.LastStep || sheep.Agent.velocity.sqrMagnitude < .1f) return;
            sheep.LastStep = Time.time + .15f;
            var root = sheep.Agent.transform;
            var foot = root.position - root.forward * .2f;
            if (tier == 2)
            {
                if (feedbackBurst)
                    for (int side = -1; side <= 1; side += 2)
                        feedbackBurst.Emit(new ParticleSystem.EmitParams {
                            position = foot + root.right * (.08f * side) + Vector3.up * .035f,
                            velocity = Vector3.zero, startColor = ComboColors[1], startSize = .115f, startLifetime = .45f
                        }, 1);
            }
            else if (feedbackBurst)
                EmitActionBurst(foot, ComboColors[tier], 2, Vector3.up, .08f, .32f);
        }

        private void DressViewerSheep(Sheep sheep, int tier)
        {
            if (!fineryMaterial) fineryMaterial = new Material(Resources.Load<Shader>("ToyDash/EnamelFinery"));
            foreach (Transform old in sheep.NameTag)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            AddFinery(sheep.NameTag, tier);
            if (tier == 3)
            {
                sheep.Orbit = AddFinery(sheep.NameTag, 4);
                sheep.Orbit.localPosition = Vector3.up * .25f;
            }
            if (!sheep.Model) return;
            woolTint ??= new MaterialPropertyBlock();
            woolTint.Clear();
            if (tier == 1) woolTint.SetColor("_Color", new Color(1.3f,1.08f,.68f));

            sheep.Model.SetPropertyBlock(woolTint);
        }

        private Transform AddFinery(Transform parent, int tier)
        {
            if (!fineryMeshes[tier]) fineryMeshes[tier] = new SheepFinery().Build(tier);
            var part = new GameObject(fineryMeshes[tier].name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = fineryMeshes[tier];
            part.GetComponent<MeshRenderer>().sharedMaterial = fineryMaterial;
            return part.transform;
        }

        private void DrawNamedBadge(Sheep sheep, Rect portrait, float unit)
        {
            int tier = ComboTier(sheep.NamedCount);
            var color = ComboColors[tier];
            if (!frames[tier]) frames[tier] = Resources.Load<Texture2D>("ToyDash/SheepFrame" + tier);
            GUI.DrawTexture(portrait, sheep.Portrait ? sheep.Portrait : defaultViewerPortrait,
                ScaleMode.ScaleAndCrop, true, 0, Color.white, 0, 12*unit);
            var frame = new Rect(portrait.center - Vector2.one * (48*unit), Vector2.one * (96*unit));
            GUI.DrawTexture(frame, frames[tier]);
            comboText ??= new GUIStyle(GUIStyle.none) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float finalSeconds = Mathf.Clamp01((sheep.NamingExpiresAt - Time.time) / NamingBaseSeconds);
            float fontSize = Mathf.Lerp(14, 20, finalSeconds) * (1 + .22f * ComboPulse(sheep));
            comboText.fontSize = Mathf.Max(11, Mathf.RoundToInt(unit * fontSize));
            comboText.normal.textColor = Color.white;
            var content = new GUIContent(sheep.Badge);
            float width = comboText.CalcSize(content).x + 14*unit;
            float height = comboText.fontSize + 9*unit;
            // Keep the crest clear, mirroring the counter at the right screen edge.
            float left = portrait.xMax - 9f * unit;
            if (left + width > Screen.width)
                left = portrait.xMin + 9f * unit - width;
            var badge = new Rect(Mathf.Max(0, left), Mathf.Max(0,portrait.y-height*.44f),width,height);
            GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,height*.5f);
            float edge = Mathf.Max(1f,unit*1.6f);
            var inset = new Rect(badge.x+edge,badge.y+edge,width-2*edge,height-2*edge);
            GUI.DrawTexture(inset,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.17f,.075f,.205f),0,height*.5f);
            GUI.Label(badge,content,comboText);
        }

        private void DestroyNamedLooks()
        {
            foreach (var mesh in fineryMeshes) if (mesh) Destroy(mesh);
            if (fineryMaterial) Destroy(fineryMaterial);
            foreach (var material in constellationFleece.Values) Destroy(material);
        }
    }
}
