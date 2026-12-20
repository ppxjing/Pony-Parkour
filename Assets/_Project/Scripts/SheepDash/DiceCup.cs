using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // The cup is inverted, with a curved lip facing the dice.
    internal sealed class DiceCup : MaskableGraphic
    {
        public bool dark;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Color body=dark ? new Color(.43f,.19f,.68f) : new Color(.08f,.77f,.66f);
            Color gold=new Color(1,.73f,.23f);
            Color ink=new Color(.14f,.065f,.12f);
            void Band(float y,float r,float nextY,float nextR,Color tint)
            {
                int start=mesh.currentVertCount;
                for(int j=0;j<=32;j++)
                {
                    float x=j/16f-1;
                    float curve=Mathf.Sqrt(1-x*x);
                    float light=.47f+.46f*curve+.35f*Mathf.Exp(-32*(x+.36f)*(x+.36f));
                    Color shade=new Color(tint.r*light,tint.g*light,tint.b*light,1);
                    mesh.AddVert(new Vector3(x*r,y-curve*r*.22f),shade,Vector2.zero);
                    mesh.AddVert(new Vector3(x*nextR,nextY-curve*nextR*.22f),shade,Vector2.zero);
                    if(j==0) continue;
                    int k=start+j*2;
                    mesh.AddTriangle(k-2,k,k-1);
                    mesh.AddTriangle(k-1,k,k+1);
                }
            }
            Band(64,0,56,40,ink);
            Band(56,40,-50,57,ink);
            Band(55,37,-46,53,body);
            Band(55,38,46,39,gold);
            Band(41,40,39,40,gold);
            Band(-26,52,-29,53,gold);
            Band(-35,56,-47,56,gold);
            Band(-48,54,-48,0,ink);
            Band(25,0,3,19,gold);
            Band(3,19,-19,0,gold);
            Band(14,0,3,10,body);
            Band(3,10,-8,0,body);
        }
    }
}
