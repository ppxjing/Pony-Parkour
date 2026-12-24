using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    internal sealed partial class DiscoStage
    {
        private readonly List<(Transform tile, int lane)> risers = new();
        private readonly Transform[] flyingStacks = new Transform[2], moons = new Transform[4];
        private Material mist, lasers;
        private Transform footRing;
        private ParticleSystem streamers;
        private int shower;
        private readonly System.Random wardrobe = new();
        private readonly List<Transform> guestWear = new();
        private readonly List<(Transform grip,Transform hoof,float sign)> batons = new();

        private void BuildDancerWear()
        {
            for(int i=0;i<dancers.Length;i++)
            {
                var dancer=dancers[i];
                if(!dancer) continue;
                AddHeadset(dancer,i==0?ice:pink,i==0);
                foreach(var (hoof,_,sign) in hooves)
                    if(hoof.IsChildOf(dancer) && sign==2*i-1)
                        AddBaton(dancer,hoof,-sign,i==0?pink:ice);
            }
        }

        internal void DressGuest(Transform visual, Transform left, Transform right)
        {
            if(guestWear.Count>=16 || wardrobe.Next(4)!=0) return;
            var root=Pivot(visual,"Party accessories",Vector3.zero);
            guestWear.Add(root);
            // Normalize the imported rig to the same units as the two stage dancers.
            var a=visual.InverseTransformPoint(left.position);
            var b=visual.InverseTransformPoint(right.position);
            float scale=Vector3.Distance(a,b)/3.775f;
            root.localScale=Vector3.one*scale;
            root.localPosition=(a+b)*.5f-new Vector3(-.08f,1.92f,.9f)*scale;
            var tint=wardrobe.Next(2)==0?ice:pink;
            int style=wardrobe.Next(3);
            if(style==0) AddBaton(root,right,1,tint);
            else AddHeadset(root,tint,style==1);
        }

        private void AddHeadset(Transform root, Material tint, bool shades)
        {
            if(shades)
            {
                Rod(root,tint,new(-1,10,7.45f),new(1,10,7.45f),.32f);
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*2.1f;
                    Rod(root,tint,new(side*3.8f,10,7.45f),new(side*4.6f,10,3.8f),.27f);
                    Oval(root,tint,new(x,10,7.45f),new(4,3,.64f));
                    Oval(root,dark,new(x,10,7.68f),new(3.4f,2.45f,.58f));
                    Rod(root,white,new(x-.48f,10,7.99f),new(x+.08f,10.66f,7.99f),.16f);
                }
                return;
            }
            for(int side=-1;side<=1;side+=2)
            {
                Oval(root,dark,new(side*6.4f,11,4),new(2.2f,4.8f,4));
                Oval(root,tint,new(side*7.1f,11,4),new(1.4f,4,3.45f));
                Rod(root,tint,new(side*6.4f,12,4),new(side*4.6f,16,4),.58f);
                Rod(root,tint,new(side*4.6f,16,4),new(0,17.6f,4),.58f);
            }
        }

        private void AddBaton(Transform root, Transform hoof, float sign, Material tint)
        {
            var grip=Pivot(root,"Glow stick",Vector3.zero);
            Rod(grip,dark,Vector3.zero,Vector3.up*1.2f,.8f);
            Rod(grip,tint,Vector3.up,Vector3.up*7.5f,.77f);
            Oval(grip,white,Vector3.up*7.5f,Vector3.one*.78f);
            batons.Add((grip,hoof,sign));
        }

        private void ClearPartyWear()
        {
            foreach(var root in guestWear)
                if(root) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            guestWear.Clear();
            batons.Clear();
        }

        private Transform BuildNote(Material ink)
        {
            var note = Pivot(platform,"Rising note",Vector3.zero);
            Oval(note,ink,new(-.17f,-.32f,0),new(.65f,.48f,.38f)).localRotation=Quaternion.Euler(0,0,22);
            Rod(note,ink,new(.08f,-.32f,0),new(.08f,.55f,0),.14f);
            Part(note,PrimitiveType.Cube,ink,new(.29f,.4f,0),new(.53f,.24f,.16f))
                .localRotation=Quaternion.Euler(0,0,-22);
            return note;
        }

        private void BuildParty()
        {
            for (int i=0;i<2;i++)
            {
                var stack=flyingStacks[i]=Pivot(platform,"Flying bass cabinet",Vector3.zero);
                Part(stack,PrimitiveType.Cube,dark,Vector3.zero,new(7,14.6f,4));
                Part(stack,PrimitiveType.Quad,panels[i],new(0,0,-2.04f),new(6.9f,14.5f,1));
                for (int side=-1;side<=1;side+=2)
                    Rod(stack,i==0?ice:pink,new(side*3.5f,-7,-2),new(side*3.5f,7,-2),.18f);
            }
            var facets=Neon(Color.white,4);
            for (int i=0;i<moons.Length;i++)
                moons[i]=Oval(platform,facets,Vector3.zero,Vector3.one*(i%2==0?4.6f:3.2f));

            var shader=Resources.Load<Shader>("ToyDash/PartyLights");
            if (shader && shader.isSupported)
            {
                mist=Paint(Color.white,0,shader);
                Part(platform,PrimitiveType.Quad,mist,new(0,.14f,0),new(154,154,1)).localRotation=Quaternion.Euler(90,0,0);
                lasers=Paint(Color.white,0,shader);
                lasers.SetFloat("_Mode",1);
                Part(platform,PrimitiveType.Quad,lasers,new(0,35,-5),new(175,40,1)).localRotation=Quaternion.Euler(-68,0,0);
                var halo=Paint(Color.white,0,shader);
                halo.SetFloat("_Mode",2);
                footRing=Part(transform,PrimitiveType.Quad,halo,Vector3.zero,Vector3.one);
            }
            BuildStreamers();
            BuildDancerWear();
        }

        private void BuildStreamers()
        {
            streamers=Pivot(platform,"Ribbon shower",Vector3.zero).gameObject.AddComponent<ParticleSystem>();
            streamers.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=streamers.main;
            main.loop=false;
            main.startSize3D=true;
            main.maxParticles=650;
            main.gravityModifier=2.6f;
            main.scalingMode=ParticleSystemScalingMode.Hierarchy;
            var shape=streamers.shape;
            shape.enabled=false;
            var emission=streamers.emission;
            emission.enabled=false;
            var spin=streamers.rotationOverLifetime;
            spin.enabled=true;
            spin.z=new ParticleSystem.MinMaxCurve(-9,9);
            var renderer=streamers.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=Paint(Color.white,0,Shader.Find("Sprites/Default"));
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            streamers.Play();
        }

        private void Shower()
        {
            // Local random stream so the show cannot affect gameplay draws.
            var rng=new System.Random(727+shower);
            float Range(float min,float max)=>Mathf.Lerp(min,max,(float)rng.NextDouble());
            for (int i=0;i<420;i++)
            {
                int side=i%2*2-1;
                bool glitter=i%3!=0;
                float size=Range(.15f,.43f);
                streamers.Emit(new ParticleSystem.EmitParams {
                    position=new(side*Range(21,48),Range(3,10),Range(-7,7)),
                    velocity=new(-side*Range(-10,24),Range(22,44),Range(-8,6)),
                    startColor=glitter?new Color(1,Range(.59f,1),.14f):i%2==0?ice.color:pink.color,
                    startLifetime=Range(1.9f,3.6f),
                    startSize3D=new(size,glitter?size:Range(.88f,2.4f),size),
                    rotation=Range(0,360)
                },1);
            }
        }

        private void AnimateParty()
        {
            foreach(var (grip,hoof,sign) in batons)
            {
                if(!grip || !hoof) continue;
                grip.position=hoof.position;
                grip.localRotation=Quaternion.Euler(38,0,-sign*(57+24*Sway));
            }
            float spin=age*1.25f;
            for (int i=0;i<moons.Length;i++)
            {
                float angle=spin+i*Mathf.PI*.5f;
                moons[i].localPosition=ball.localPosition+new Vector3(19*Mathf.Cos(angle),11*Mathf.Sin(angle),-2*Mathf.Sin(angle));
                moons[i].localRotation=Quaternion.Euler(12,age*119+i*90,18);
            }
            for (int i=0;i<2;i++)
            {
                int side=i*2-1;
                var stack=flyingStacks[i];
                stack.localPosition=new(side*40,25+1.7f*Mathf.Sin(age*2+i)+hit*.65f,5);
                stack.localRotation=Quaternion.Euler(5,side*19,-side*(11+3*Sway));
                stack.localScale=Vector3.one*(1+.095f*hit);
            }
            if (mist)
            {
                mist.SetVector("_Cue",SkyCue);
                mist.SetVector("_Beats",floorBeats);
                lasers.SetVector("_Cue",SkyCue);
                footRing.localRotation=Quaternion.Euler(0,age*126,0)*Quaternion.Euler(90,0,0);
            }
            foreach(var (tile,lane) in risers)
            {
                float height=.035f+(.26f+.34f*hit)*Mathf.Pow(.5f+.5f*Mathf.Cos(age*4*Mathf.PI-lane*1.57f),3);
                var scale=tile.localScale;
                scale.y=height;
                tile.localScale=scale;
                var pos=tile.localPosition;
                pos.y=height*.5f;
                tile.localPosition=pos;
            }
            if (shower<2 && age>=8+shower*ShowSeconds) { shower++; Shower(); }
        }
    }
}

