using HunterOrPrey;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        MapTheme theme;

        void LoadTheme()
        {
            if (!forestGrove || RoundMap.Current==MapId.Forest) return;
            var source=Resources.Load<MapTheme>("Maps/"+RoundMap.Current);
            if (!source)
            {
                Debug.LogError("Missing map prefab: "+RoundMap.Current);
                return;
            }
            theme=Instantiate(source,transform,false);
            theme.Apply(forestGrove);
        }

        private sealed partial class Sheep
        {
            public MeshRenderer PolarSkin;
            public MeshFilter PolarShape;
            public bool IsBear;
            public Vector3 PolarPosition;
            public float PolarStride;
        }

        // Preserve the skinned bounds used by scoring, names, contact, follower outfits and gifts.
        void SyncPolarSkin(Sheep s,bool night)
        {
            if (!s.PolarSkin)
            {
                s.PolarSkin=theme.Model(s.Visual,theme.prey);
                s.PolarShape=s.PolarSkin.GetComponent<MeshFilter>();
                s.PolarPosition=s.Visual.position;
                s.PolarStride=s.PathPhase*6.28f;
            }
            if (s.IsBear!=night)
            {
                s.IsBear=night;
                s.PolarShape.sharedMesh=night ? theme.predator : theme.prey;
                s.PolarSkin.name=s.PolarShape.sharedMesh.name;
            }
            s.Model.forceRenderingOff=true;
            if(s.Horns) s.Horns.forceRenderingOff=true;
            if(s.ChristmasWear) s.ChristmasWear.enabled=false;
            s.PolarSkin.enabled=s.Model.enabled && s.Model.gameObject.activeInHierarchy;
            if(!s.PolarSkin.enabled) return;
            float scale=night ? NightWolfScale*.395f*(s.LargeWolf ? GameBalance.LargeWolfScale : 1f)
                              : NormalSheepDepth*.91f;
            var t=s.PolarSkin.transform;
            t.localScale=Vector3.one*scale;
            var p=s.Visual.position;
            float distance=Vector3.Distance(p,s.PolarPosition);
            s.PolarPosition=p;
            if (Time.deltaTime<=0 || Round.Status==RoundStatus.Paused) return;
            float run=Mathf.Clamp01(distance/(Time.deltaTime*2.4f));
            s.PolarStride+=Mathf.Min(distance*5f,Time.deltaTime*16);
            float step=Mathf.Sin(s.PolarStride)*run;
            t.localPosition=Vector3.up*(Mathf.Abs(step)*scale*.088f);
            t.localRotation=night ? Quaternion.Euler(step*7,0,0) : Quaternion.Euler(run*13,0,step*12);
            bool carry=night && s.StoleSheep && IsRetreating(s) && !creatorActive;
            if(carry && !s.StolenSheep)
            {
                s.StolenSheep=theme.Model(t,theme.prey).transform;
                s.StolenSheep.localScale=Vector3.one*.32f;
                s.StolenSheep.localPosition=new Vector3(0,.38f,1.32f);
            }
            if(s.StolenSheep && s.StolenSheep.gameObject.activeSelf!=carry)
                s.StolenSheep.gameObject.SetActive(carry);
        }
    }
}
