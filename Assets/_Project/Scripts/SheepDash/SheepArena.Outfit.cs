using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        const float FollowerScale = .70f;
        const float WildRadius = .39f;
        Mesh followerMesh, mintHalo;
        Vector3 bonnetTopInBody;
        Material followerFabric, haloMaterial;

        private sealed partial class Sheep
        {
            public Mesh Undressed;
            public Transform Halo;
            public bool Dressed;
        }

        void LoadFollowerOutfit()
        {
            followerMesh = Resources.Load<Mesh>("ToyDash/FollowerBonnet");
            followerFabric = Resources.Load<Material>("ToyDash/FollowerPrint");
            if (!followerMesh || !followerFabric)
            {
                Debug.LogError("Missing follower resources. Run Tools/Toy Dash/Bake follower outfit.");
                return;
            }
            // FollowerBake uses Z up and binds the bonnet crown to bone 0 (body/root).
            Vector3 crown = Vector3.negativeInfinity;
            foreach (Vector3 vertex in followerMesh.vertices)
                if (vertex.z > crown.z) crown = vertex;
            bonnetTopInBody = followerMesh.bindposes[0].MultiplyPoint3x4(crown);
            haloMaterial = new Material(Shader.Find("Sprites/Default")) { enableInstancing = true };
            // Soft rim on a single horizontal strip, shared by all followers.
            const int n = 40;
            var vertices = new Vector3[n * 4];
            var colors = new Color[n * 4];
            var triangles = new int[n * 18];
            float[] radii = { .246f, .273f, .285f, .314f };
            for (int i = 0; i < n; ++i)
            {
                float a = i * Mathf.PI * 2 / n;
                for (int j = 0; j < 4; ++j)
                {
                    int p = i * 4 + j;
                    vertices[p] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radii[j];
                    colors[p] = j == 0 || j == 3 ? new Color(0,1,.7f,0) : new Color(.48f,1,.85f,.94f);
                    if (j == 3) continue;
                    int q = (p + 4) % vertices.Length, t = i * 18 + j * 6;
                    triangles[t] = p; triangles[t+1] = q; triangles[t+2] = p+1;
                    triangles[t+3] = q; triangles[t+4] = q+1; triangles[t+5] = p+1;
                }
            }
            mintHalo = new Mesh { name = "Follower mint halo", vertices = vertices, colors = colors, triangles = triangles };
        }

        void SetFollowerOutfit(Sheep s, bool on)
        {
            // A clone carries a separate model until it hands the sheep back.
            if (on && !s.Visual.gameObject.activeSelf) on = false;
            if (on == s.Dressed || !mintHalo || !(s.Model is SkinnedMeshRenderer skin)) return;
            if (!s.Halo)
            {
                s.Undressed = skin.sharedMesh;
                var halo = new GameObject("Follower halo", typeof(MeshFilter), typeof(MeshRenderer));
                s.Halo = halo.transform;
                s.Halo.SetParent(s.Agent.transform, false);
                s.Halo.localPosition = Vector3.up * .023f;
                halo.GetComponent<MeshFilter>().sharedMesh = mintHalo;
                var renderer = halo.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = haloMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            s.Dressed = on;
            s.Agent.radius = WildRadius * (on ? FollowerScale : 1f);
            skin.sharedMesh = on ? followerMesh : s.Undressed;
            var wool = ViewerAppearance(s, on ? teamModelMaterial :
                Round.Side == Polarity.Chase ? chaseModelMaterial : wildModelMaterial);
            skin.sharedMaterials = on ? new[] { wool, followerFabric } : new[] { wool };
            s.Halo.gameObject.SetActive(on);
            s.Halo.localScale = Vector3.one * s.VisualSize;
        }
    }
}
