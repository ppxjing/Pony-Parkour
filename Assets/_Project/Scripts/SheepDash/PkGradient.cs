using UnityEngine;
using UnityEngine.UI;
namespace ToyDash
{
    public sealed class PkGradient : MaskableGraphic
    {
        private float seam;
        public void SetDivider(float x)
        {
            if (seam == x) return;
            seam = x;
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
            Stop(-491,new Color32(49,157,255,255),true);
            Stop(Mathf.Lerp(-491,seam,.65f),new Color32(45,206,251,255));
            Stop(seam,new Color32(98,248,231,255));
            Stop(seam,new Color32(255,132,142,255),true);
            Stop(Mathf.Lerp(seam,491,.38f),new Color32(255,81,106,255));
            Stop(491,new Color32(226,43,104,255));
        }
    }

}
