using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    // One prefab per destination. All maps use the scene's original colliders and baked navigation.
    public sealed class MapTheme : MonoBehaviour
    {
        public Material ground, palette;
        public Color foliage, rock;
        public Mesh tree, accent, landmark, prey, predator;
        readonly Dictionary<Material,Material> recolors = new();
        readonly List<Matrix4x4[]> backdrop = new();

        public void Apply(Transform grove)
        {
            var terrain=Terrain.activeTerrain;
            if (terrain)
            {
                terrain.drawInstanced=false;
                terrain.materialTemplate=ground;
                terrain.basemapDistance=1000;
                terrain.drawTreesAndFoliage=false;
                var data=terrain.terrainData;
                var batch=new List<Matrix4x4>();
                int n=0;
                foreach(var item in data.treeInstances)
                {
                    // Thin the decorative perimeter only. No terrain data is edited.
                    if (n++%3!=0) continue;
                    var pos=terrain.transform.position+Vector3.Scale(item.position,data.size);
                    batch.Add(Matrix4x4.TRS(pos,Quaternion.Euler(0,item.rotation*Mathf.Rad2Deg,0),
                        Vector3.one*item.heightScale*1.14f));
                    if(batch.Count==1023) { backdrop.Add(batch.ToArray()); batch.Clear(); }
                }
                if(batch.Count>0) backdrop.Add(batch.ToArray());
            }

            int slot=0;
            foreach(var lod in grove.GetComponentsInChildren<LODGroup>())
            {
                if (!lod.name.StartsWith("P_tdFF_spruce_",System.StringComparison.OrdinalIgnoreCase)) continue;
                // Stay parented to the original transform so gifts can move or hide the props.
                var anchor=lod.transform;
                int index=slot++;
                Mesh shape=index%9==0 ? landmark : index%3==1 ? accent : tree;
                float h=Mathf.Clamp(lod.size*anchor.lossyScale.y,3.2f,6.4f);
                lod.enabled=false;
                foreach(var old in lod.GetComponentsInChildren<MeshRenderer>(true)) old.enabled=false;
                var model=Model(anchor,shape);
                var t=model.transform;
                t.rotation=Quaternion.Euler(0,shape==landmark ? 180+Mathf.Sin(index)*23 : index*137.5f,0);
                t.localScale=Vector3.one*(h/(4.6f*anchor.lossyScale.y));
            }
            var meadow=GameObject.Find("Forest Meadow");
            if(meadow)
                foreach(var r in meadow.GetComponentsInChildren<MeshRenderer>(true)) Tint(r);
        }

        void Tint(MeshRenderer r)
        {
            var source=r.sharedMaterial;
            if(!source) return;
            string id=source.name;
            if (id.Contains("Mushroom") || id.Contains("Crystal_Nodes"))
            {
                // Small, non-blocking details use the same positions as the meadow ground cover.
                var point=r.bounds.center;
                point.y=r.bounds.min.y;
                r.enabled=false;
                var decoration=Model(transform,accent).transform;
                decoration.position=point;
                decoration.rotation=Quaternion.Euler(0,point.x*83,0);
                decoration.localScale=Vector3.one*(.14f+.045f*Mathf.Sin(point.z*2));
                return;
            }
            bool plant=id.Contains("Bush") || id.Contains("Grass") || id.Contains("Clover");
            if(!plant && !id.Contains("MagicFountain") && !id.Contains("Rock") && !id.Contains("Pebble") && !id.Contains("Stonefence")) return;
            if(!recolors.TryGetValue(source,out var mat))
            {
                mat=new Material(palette) { color=plant ? foliage : rock, mainTexture=source.mainTexture };
                mat.SetFloat("_Style",plant ? 2 : 1);
                recolors.Add(source,mat);
            }
            r.sharedMaterial=mat;
        }

        public MeshRenderer Model(Transform parent,Mesh shape)
        {
            var go=new GameObject(shape.name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=shape;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=palette;
            return renderer;
        }

        void LateUpdate()
        {
            foreach(var batch in backdrop)
                Graphics.RenderMeshInstanced(new RenderParams(palette) {
                    shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.Off
                },tree,0,batch);
        }

        void OnDestroy()
        {
            foreach(var mat in recolors.Values) Destroy(mat);
        }
    }
}
