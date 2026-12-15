using UnityEngine;
using UnityEngine.UI;
namespace ToyDash
{
    public sealed class PkGradient : MaskableGraphic
    {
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
            Stop(-491,new Color32(213,213,213,255),true);
            Stop(Mathf.Lerp(-491,seam,.65f),new Color32(241,241,241,255));
            Stop(seam,new Color32(255,255,255,255));
            Stop(seam,new Color32(52,52,52,255),true);
            Stop(Mathf.Lerp(seam,491,.38f),new Color32(29,29,29,255));
            Stop(491,new Color32(9,9,9,255));
        }
    }

}
