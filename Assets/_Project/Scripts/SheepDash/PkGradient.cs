using UnityEngine;
using UnityEngine.UI;
namespace ToyDash
{
    public sealed class PkGradient : MaskableGraphic
    {
        public const float HalfWidth = 491f;
        public const float Travel = 430f; // Keep the pin clear of the end portraits.
        // One point moves a quarter of the painted bar. Full lead reaches the safe limit.
        private static readonly double Exponent = System.Math.Log(2.0 * Travel / HalfWidth)
            / System.Math.Log(SheepRound.PointerLimit);

        public static float DividerX(SheepRound round)
        {
            long lead = round.PointerLead;
            double gap = System.Math.Abs(lead) / (double)SheepRound.PointerLimit;
            return (float)(System.Math.Sign(lead) * Travel * System.Math.Pow(gap, Exponent));
        }

        private float seam;
        private readonly System.Collections.Generic.List<RawImage> ticks = new();

        protected override void Awake()
        {
            base.Awake();
            if (!transform.parent) return;
            foreach (Transform child in transform.parent)
                if (child.name == "Tick" && child.TryGetComponent<RawImage>(out var tick))
                    ticks.Add(tick);
            UpdateTicks();
        }

        private void UpdateTicks()
        {
            foreach (var tick in ticks)
            {
                float value = tick.rectTransform.anchoredPosition.x < seam ? 0f : 1f;
                tick.color = new Color(value, value, value, tick.color.a);
            }
        }

        public void SetDivider(float x)
        {
            if (seam == x) return;
            seam = x;
            UpdateTicks();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Stop(float x, Color32 color, bool start=false)
            {
                int n=vh.currentVertCount;
                vh.AddVert(new Vector3(x,-18),color,Vector2.zero);
                vh.AddVert(new Vector3(x,18),color,Vector2.zero);
                if(start) return;
                vh.AddTriangle(n-2,n-1,n);
                vh.AddTriangle(n,n-1,n+1);
            }
            Stop(-HalfWidth,new Color32(255,255,255,255),true);
            Stop(Mathf.Lerp(-HalfWidth,seam,.52f),new Color32(240,244,255,255));
            Stop(seam,new Color32(210,219,239,255));
            Stop(seam,new Color32(184,111,255,255),true);
            Stop(Mathf.Lerp(seam,HalfWidth,.52f),new Color32(139,65,232,255));
            Stop(HalfWidth,new Color32(101,43,191,255));
        }
    }

}
