using Adventure.Player;
using UnityEngine;

namespace ToyDash
{
    public sealed class SleepingQuilt : MonoBehaviour
    {
        const int Columns = 80, Rows = 48;
        const float Amplitude = .19f;
        Mesh surface, support;
        Material fabric;
        Texture2D pattern;
        Vector3[] rest, points;
        float[] weights;
        ThirdPersonMotor walker;
        SheepRound round;
        float phase;
        SheepArena arena;
        readonly TextMesh[] letters = new TextMesh[3];
        readonly TextMesh[] shadows = new TextMesh[3];

        public static SleepingQuilt Install(ThirdPersonMotor player, SheepRound game, SheepArena owner = null)
        {
            var deck = GameObject.Find("Bed_Deck_And_Skirt");
            if (!deck) return null;
            var existing = deck.GetComponentInChildren<SleepingQuilt>();
            if (existing) return existing;
            var head = deck.transform.Find("Bed_Deck_2");
            var foot = deck.transform.Find("Bed_Deck_1");
            if (!head || !foot) return null;
            var bed = head.GetComponent<MeshCollider>().bounds;
            bed.Encapsulate(foot.GetComponent<MeshCollider>().bounds);
            var root = new GameObject("Sleeping owner - quilt");
            root.transform.SetParent(deck.transform, false);
            root.transform.position = new Vector3(bed.max.x - .14f, bed.max.y, bed.center.z + .22f);
            var quilt = root.AddComponent<SleepingQuilt>();
            quilt.walker = player;
            quilt.arena = owner;
            quilt.round = game;
            quilt.Build(bed.size.x * .76f, bed.size.z * .92f);

            // Only the fixed pillows under the duvet. Leave the loose foot pillows and gifts alone.
            var furniture = GameObject.Find("Bed_Grp");
            if (!furniture) return quilt;
            foreach (Transform pillow in furniture.transform)
            {
                if (!pillow.name.StartsWith("Pillow_")) continue;
                var local = root.transform.InverseTransformPoint(pillow.position);
                if (local.x < 0 && local.x > -bed.size.x*.76f && Mathf.Abs(local.z) < bed.extents.z)
                    pillow.gameObject.SetActive(false);
            }
            return quilt;
        }

        static float Bell(float x, float z) => Mathf.Exp(-x*x-z*z);
        static float Fade(float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(x));

        void Build(float length, float width)
        {
            int stride = Columns+1;
            rest = new Vector3[stride*(Rows+1)];
            weights = new float[rest.Length];
            var uv = new Vector2[rest.Length];
            var triangles = new int[Columns*Rows*6];
            int k = 0;
            for (int j=0; j<=Rows; j++)
            for (int i=0; i<=Columns; i++)
            {
                int index = j*stride+i;
                float u = (float)i/Columns, v = (float)j/Rows;
                float x = u*length, z = (v-.5f)*width;
                float edge = Mathf.Min(Mathf.Min(x,length-x), width*.5f-Mathf.Abs(z));
                float hem = Fade(edge/.52f);
                float tuck = Fade(edge/2.35f);
                float chest = Bell((x-4.65f)/2.15f,(z-.15f)/1.65f);
                float head = Bell((x-1.95f)/1.52f,(z-.48f)/1.55f);
                float legs = Bell((x-8.8f)/3.2f,(z+.3f)/1.65f);
                float folds = .033f*Mathf.Sin(4*z+.7f*x)+.024f*Mathf.Sin(3*x+z);
                float loft = 0.9f*head + 0.96f*chest + .53f*legs;
                float height = -.025f + .18f*hem + tuck*(loft+folds);
                rest[index] = new Vector3(-x,height,z);
                weights[index] = tuck*(chest+.12f*head);
                uv[index] = new Vector2(u,v);
                if (i==Columns || j==Rows) continue;
                triangles[k++]=index; triangles[k++]=index+1; triangles[k++]=index+stride;
                triangles[k++]=index+1; triangles[k++]=index+stride+1; triangles[k++]=index+stride;
            }

            support = new Mesh { name="Quilt support", vertices=rest, triangles=triangles };
            points = (Vector3[])rest.Clone();
            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            gameObject.AddComponent<MeshCollider>().sharedMesh = support;
            // The collider never moves or recooks. Cloth settles to its surface under the player.
            surface = Instantiate(support);
            surface.MarkDynamic();
            surface.uv = uv;
            surface.RecalculateNormals();
            gameObject.AddComponent<MeshFilter>().sharedMesh = surface;
            pattern = Weave();
            fabric = new Material(Shader.Find("Standard")) { mainTexture = pattern };
            fabric.SetFloat("_Glossiness",.08f);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = fabric;
            for (int i=0; i<letters.Length; i++)
            {
                string glyph = i == 0 ? "Z" : "z";
                letters[i] = MakeGlyph(transform, glyph);
                shadows[i] = MakeGlyph(letters[i].transform, glyph);
                shadows[i].transform.localPosition = new Vector3(.045f,-.055f,.015f);
                letters[i].GetComponent<Renderer>().sortingOrder = 1;
                letters[i].gameObject.SetActive(false);
            }
        }

        static TextMesh MakeGlyph(Transform parent, string glyph)
        {
            var text = new GameObject(glyph).AddComponent<TextMesh>();
            text.transform.SetParent(parent, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<Renderer>().sharedMaterial = text.font.material;
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 80;
            text.characterSize = .125f;
            text.fontStyle = FontStyle.Bold;
            text.text = glyph;
            return text;
        }

        void DriftLetters()
        {
            var camera = Camera.main;
            float beat = Mathf.Repeat(phase / (2*Mathf.PI) - .4f, 1f) * 4.2f;
            for (int i=0; i<letters.Length; i++)
            {
                float t = (beat - i*.45f)/2.05f;
                var letter = letters[i];
                bool visible = camera && t>0 && t<1 && round?.IsComplete != true && !(arena && arena.DiscoPlaying);
                if (letter.gameObject.activeSelf != visible) letter.gameObject.SetActive(visible);
                if (!visible) continue;
                float alpha = Fade(t*6)*Fade((1-t)*4);
                letter.color = new Color(1,.96f,.72f,alpha);
                shadows[i].color = new Color(.07f,.14f,.29f,alpha);
                var view = camera.transform;
                var origin = transform.TransformPoint(-1.95f,1.62f+2.25f*t,.48f);
                letter.transform.position = origin + view.right*(.75f*t+.14f*Mathf.Sin(t*7));
                letter.transform.rotation = view.rotation * Quaternion.Euler(0,0,12*Mathf.Sin(t*6+i));
                letter.transform.localScale = Vector3.one * (.48f+.61f*t);
            }
        }

        static Texture2D Weave()
        {
            var tex = new Texture2D(512,256,TextureFormat.RGB24,true) { wrapMode=TextureWrapMode.Clamp };
            var pixels = new Color32[512*256];
            for (int y=0; y<256; y++)
            for (int x=0; x<512; x++)
            {
                int border = Mathf.Min(Mathf.Min(x,511-x),Mathf.Min(y,255-y));
                int bands = (x/32 + y/32)%2;
                Color32 tint = bands==0 ? new Color32(102,165,207,255) : new Color32(115,181,219,255);
                if (x%32==0 || y%32==0) tint = new Color32(90,148,195,255);
                if (border<6 || x<31) tint = new Color32(61,111,171,255);
                if (border==6 || border==7 || (x>=26 && x<=29)) tint = new Color32(255,210,121,255);
                if (border>10 && x>35 && bands==0 && Mathf.Abs(x%32-16)+Mathf.Abs(y%32-16)<4)
                    tint = new Color32(255,241,190,255);
                pixels[y*512+x]=tint;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        // Match the rendered triangles, including breathing and compression under the player.
        internal float FootOffset(Vector3 position)
        {
            Vector3 p = transform.InverseTransformPoint(position);
            // Exclude the floor underneath and platforms above the bed.
            if (p.y < -.25f || p.y > 1.6f || p.x > 0 || p.x < rest[Columns].x ||
                p.z < rest[0].z || p.z > rest[rest.Length-1].z) return 0f;

            float u = p.x / rest[Columns].x * Columns;
            float v = (p.z - rest[0].z) / (rest[rest.Length-1].z - rest[0].z) * Rows;
            int i = Mathf.Min((int)u, Columns-1), j = Mathf.Min((int)v, Rows-1);
            float x = u-i, z = v-j;
            int a = j*(Columns+1)+i, c = a+Columns+1;
            float y = x+z <= 1f
                ? points[a].y*(1f-x-z) + points[a+1].y*x + points[c].y*z
                : points[c+1].y*(x+z-1f) + points[c].y*(1f-x) + points[a+1].y*(1f-z);
            return transform.TransformPoint(p.x, Mathf.Max(0f,y), p.z).y - position.y;
        }

        void LateUpdate()
        {
            if (round != null && round.Status == RoundStatus.Paused) return;
            phase += Time.deltaTime * (2*Mathf.PI/4.2f);
            DriftLetters();
            float rise = Amplitude * (.5f-.5f*Mathf.Cos(phase+.18f*Mathf.Sin(phase)));
            Vector3 feet = walker && walker.enabled ? transform.InverseTransformPoint(walker.FootPosition) : Vector3.up*100;
            for (int i=0; i<points.Length; i++)
            {
                var p = rest[i];
                float relief = Fade(((p-feet).sqrMagnitude-.16f)/1.5f);
                p.y += rise*weights[i]*relief;
                points[i]=p;
            }
            surface.vertices=points;
            surface.RecalculateNormals();
        }

        void OnDestroy()
        {
            Destroy(surface);
            Destroy(support);
            Destroy(pattern);
            Destroy(fabric);
        }
    }
}
