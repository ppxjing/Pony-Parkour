using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private static readonly Color[] ComboColors = {
            Color.white, new Color(1f,.76f,.14f), new Color(1f,.18f,.27f), new Color(.44f,.93f,1f)
        };
        private readonly Mesh[] fineryMeshes = new Mesh[7];
        private Material fineryMaterial;
        private readonly System.Collections.Generic.Dictionary<Material, Material> constellationFleece = new();

        private Material ViewerAppearance(Sheep sheep, Material original) =>
            WhiteDiscoFlock ? wildModelMaterial :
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
        private MaterialPropertyBlock woolTint;

        private void UpdateNamedLook(Sheep sheep)
        {
            int tier = ComboTier(sheep.NamedCount);
            if (sheep.DisplayedCount != sheep.NamedCount)
            {
                bool evolve = sheep.DisplayedCount == 0 || ComboTier(sheep.DisplayedCount) != tier;
                sheep.DisplayedCount = sheep.NamedCount;
                sheep.Badge = "×" + sheep.NamedCount;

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
            ApplyViewerTint(sheep, tier);
        }

        private void ApplyViewerTint(Sheep sheep, int tier)
        {
            if (tier != 1 || WhiteDiscoFlock)
            {
                sheep.Model.SetPropertyBlock(null);
                return;
            }
            woolTint ??= new MaterialPropertyBlock();
            woolTint.SetColor("_Color", new Color(1.3f,1.08f,.68f));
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

        private void DestroyNamedLooks()
        {
            foreach (var mesh in fineryMeshes) if (mesh) Destroy(mesh);
            if (fineryMaterial) Destroy(fineryMaterial);
            foreach (var material in constellationFleece.Values) Destroy(material);
        }
    }
}
