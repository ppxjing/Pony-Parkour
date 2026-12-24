using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Material wolfFireInk, wolfBoltInk, wolfDuskInk;
        private static readonly int WolfElement = Shader.PropertyToID("_WolfElement");

        private bool CircleFlock(Sheep wolf, Vector3 target, float reach, bool hasBall, float dt,
            out float speed, out float pitch)
        {
            var root = wolf.Visual;
            speed = 12;
            pitch = 0;
            if (wolf.VisualTier != 1)
            {
                var delta = root.position-target;
                wolf.FireAngle = Mathf.Atan2(delta.x,delta.z);
                wolf.Recoil = wolf.Strike = wolf.WolfImpact = 0;
                wolf.PursuitTime = -.8f;
            }
            float orbit = reach + 1.42f * WorldGiftScale + Mathf.Max(0f, radius - reach);
            float distance;
            if (wolf.Recoil > 0)
            {
                wolf.Recoil = Mathf.Max(0,wolf.Recoil-dt);
                float u = Mathf.InverseLerp(.53f,0,wolf.Recoil);
                wolf.FireAngle += dt*u*2.4f;
                distance = Mathf.Lerp(reach,orbit,Mathf.SmoothStep(0,1,u));
                if (u < .15f) { speed = 0; pitch = 16; }
                if (wolf.DamageLeft == 0)
                {
                    root.localScale = Vector3.one*(4.83f*WolfModelScale*Mathf.SmoothStep(0,1,wolf.Recoil/.31f));
                    if (wolf.Recoil == 0) { RemoveGiftWolf(wolf); return false; }
                }
            }
            else
            {
                wolf.PursuitTime += dt;
                float dive = Mathf.InverseLerp(.99f,1.34f,wolf.PursuitTime);
                wolf.FireAngle += dt*2.68f*(1-dive);
                distance = Mathf.Lerp(orbit,reach,dive*dive);
                if (dive >= .95f) { speed = 0; pitch = 17; }
            }
            var dir = new Vector3(Mathf.Sin(wolf.FireAngle),0,Mathf.Cos(wolf.FireAngle));
            root.position = Vector3.MoveTowards(root.position,target+dir*distance,dt*18*WorldGiftScale);
            if (wolf.Recoil <= 0 && wolf.PursuitTime >= 1.34f)
                ResolveWolfContact(wolf,root.position,target,dir,reach,1.5f * WolfModelScale,hasBall);
            return true;
        }

        private void IgniteWolf(Sheep wolf)
        {
            wolf.Fire = CreateEmberTrail(wolf.Visual);
        }

        ParticleSystem CreateEmberTrail(Transform parent)
        {
            if (!wolfFireInk) wolfFireInk = new Material(Resources.Load<Shader>("ToyDash/WolfElement"));
            var obj = new GameObject("Ember footprints");
            obj.transform.SetParent(parent,false);
            var fire = obj.AddComponent<ParticleSystem>();
            fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fire.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.22f,.48f);
            main.startSpeed = 0;
            main.maxParticles = 240;
            var shape = fire.shape; shape.enabled = false;
            var emission = fire.emission; emission.enabled = false;
            var size = fire.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,1,1,0));
            var renderer = fire.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = wolfFireInk;
            renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            fire.Play();
            return fire;
        }

        // The attackers share a damage budget, but each takes its own approach, contact and retreat.
        private bool StormHunt(Sheep wolf, Vector3 target, Vector3 forward, float reach, bool hasBall,
            float dt, out float speed, out float pitch)
        {
            if (wolf.Echoes == null)
            {
                wolf.Strike = wolf.Recoil = wolf.WolfImpact = 0;
                wolf.StormPositions = new Vector3[2];
            }
            if (wolf.Recoil > 0)
            {
                wolf.Recoil = Mathf.Max(0,wolf.Recoil-dt);
                if (wolf.Recoil == 0)
                {
                    if (wolf.DamageLeft == 0)
                    {
                        RemoveGiftWolf(wolf);
                        speed = pitch = 0;
                        return false;
                    }
                    wolf.StormAttacker = (wolf.StormAttacker+1)%3;
                    wolf.Strike = 0;
                }
            }
            int attacker = wolf.StormAttacker;
            bool king = attacker == 2;
            float charge = king ? .76f : .53f;
            bool descending = wolf.StormAge < .82f;
            if (descending) wolf.Strike = -dt;
            bool recovering = wolf.Recoil > 0;
            if (!recovering) wolf.Strike = Mathf.Min(charge,wolf.Strike+dt);
            float rush = Mathf.InverseLerp(.24f,charge,wolf.Strike);
            float retreat = Mathf.InverseLerp(WolfRetreat*.82f,0,wolf.Recoil);
            float lunge = recovering ? 1-Mathf.SmoothStep(0,1,retreat) : rush*rush;
            var right = Vector3.Cross(Vector3.up,forward).normalized;
            var center = target + forward*(reach + 2.1f * WorldGiftScale);
            if (descending) center += Vector3.up*(4.2f*(1-Mathf.SmoothStep(0,1,wolf.StormAge/.82f)));
            var from = king ? (forward + right*wolf.Flank*.76f).normalized : right*(attacker==0 ? -1 : 1);
            float size = (king ? 2 : 1.28f) * WolfModelScale;
            float flankReach = reach - .72f*WolfModelScale*(hasBall ? 1.32f * WorldGiftScale : 1.04f);
            float biteRange = king ? reach : flankReach;
            var impact = recovering ? wolf.Launch : target + from*biteRange;
            speed = king ? 11 : 0;
            pitch = king ? Mathf.Lerp(-12,19,lunge) : 0;
            var root = wolf.Visual;
            if (wolf.Echoes == null) root.position = center;
            root.position = king ? Vector3.Lerp(center,impact,lunge) + Vector3.up*(5.2f*lunge*(1-lunge))
                : Vector3.MoveTowards(root.position,center,dt*13);
            for (int i=0;i<2;i++)
            {
                var flank = target + right*((i==0 ? -1 : 1)*(flankReach + 1.85f * WorldGiftScale))
                    + forward*1.75f + Vector3.up*(.69f+.22f*Mathf.Sin(wolf.StormAge*6+i*3));
                wolf.StormPositions[i] = i == attacker ? Vector3.Lerp(flank,impact,lunge) : flank;
            }
            if (!recovering && wolf.Strike >= charge)
            {
                var origin = king ? root.position : wolf.StormPositions[attacker];
                ResolveWolfContact(wolf,origin,target,from,biteRange,size,hasBall);
            }
            if (wolf.DamageLeft == 0)
                root.localScale = Vector3.one * (6.44f * WolfModelScale * Mathf.SmoothStep(.001f,1,wolf.Recoil/.26f));
            return true;
        }

        private void EnsureBoltMaterial()
        {
            if (wolfBoltInk) return;
            wolfBoltInk = new Material(Resources.Load<Shader>("ToyDash/WolfElement")) { name = "Storm ribbon" };
            wolfBoltInk.SetFloat("_Arc",1);
        }

        private void SummonStorm(Sheep wolf)
        {
            if (wolf.Fire) Destroy(wolf.Fire.gameObject);
            EnsureBoltMaterial();
            wolf.Echoes = new MeshRenderer[2];
            for (int i=0;i<2;i++)
            {
                var echo = new GameObject("Thunder phantom", typeof(MeshFilter), typeof(MeshRenderer));
                echo.transform.SetParent(wolf.Visual,false);
                echo.GetComponent<MeshFilter>().sharedMesh = wolfMesh;
                var renderer = wolf.Echoes[i] = echo.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = wolfMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!wolfDuskInk)
            {
                wolfDuskInk = new Material(wolfBoltInk) { renderQueue = 2950 };
                wolfDuskInk.SetFloat("_Arc",2);
            }
            var sky = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sky.name = "Thunder dusk";
            sky.transform.SetParent(wolf.Visual,false);
            Destroy(sky.GetComponent<Collider>());
            wolf.Dusk = sky.GetComponent<Renderer>();
            wolf.Dusk.sharedMaterial = wolfDuskInk;
            wolf.Dusk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wolf.Dusk.allowOcclusionWhenDynamic = false;
            wolf.Arcs = new LineRenderer[15];
            for (int i=0;i<wolf.Arcs.Length;i++)
            {
                var arc = wolf.Arcs[i] = new GameObject("Fork lightning").AddComponent<LineRenderer>();
                arc.transform.SetParent(wolf.Visual,false);
                arc.sharedMaterial = wolfBoltInk;
                arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                arc.useWorldSpace = true;
                arc.positionCount = 16;
                arc.numCornerVertices = 2;
            }
        }

        private static void WolfLightning(LineRenderer arc, Vector3 start, Vector3 end, float width, float phase)
        {
            arc.startWidth = width;
            arc.endWidth = width*.46f;
            for(int i=0;i<arc.positionCount;i++)
            {
                float t = i/(float)(arc.positionCount-1);
                float a = i*83.3f+phase*7.31f;
                Vector3 noise = new Vector3(Mathf.Sin(a),Mathf.Sin(a*2.7f),Mathf.Cos(a*1.37f));
                arc.SetPosition(i, Vector3.Lerp(start,end,t)+noise*(Mathf.Sin(t*Mathf.PI)*width*.82f));
            }
        }

        private void UpdateWolfElements(Sheep wolf, Vector3 target, Vector4 pose, float dt)
        {
            int tier = wolf.WolfTier;
            wolfHighlight.SetFloat(WolfElement,tier);
            if (tier == 0) return;
            var root = wolf.Visual;
            if (wolf.VisualTier != tier)
            {
                wolf.VisualTier = tier;
                wolf.StormAge = 0;
                if (tier == 1) IgniteWolf(wolf);
                else SummonStorm(wolf);
                EmitActionBurst(root.position+Vector3.up, tier==1 ? new Color(1,.43f,.03f) : Color.cyan, 26, Vector3.up, .25f,.5f);
            }
            wolf.StormAge += dt;
            if (tier == 1)
            {
                wolf.Trail.widthMultiplier = .88f;
                wolf.Trail.time = .32f;
                // Local mantle flames and a world-space trail deposited along the ground.
                int count = Mathf.Clamp(Mathf.CeilToInt(dt*145),2,10);
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(root.position,wolf.WolfPosition)/.22f),1,8);
                if (wolf.StormAge <= dt) wolf.WolfPosition = root.position;
                for (int j=1;j<=steps;j++)
                {
                    var foot = Vector3.Lerp(wolf.WolfPosition,root.position,j/(float)steps);
                    foot.y = target.y+.39f;
                    wolf.Fire.Emit(new ParticleSystem.EmitParams {
                        position=foot, velocity=Vector3.up*.22f, startLifetime=.79f,
                        startSize=1.18f*Mathf.Min(1,root.localScale.x)
                    },1);
                }
                wolf.WolfPosition = root.position;
                for(int i=0;i<count;i++)
                {
                    float u = Mathf.Repeat(wolf.StormAge*4.5f + i*.618f,1);
                    var p = root.TransformPoint(new Vector3(.075f*Mathf.Sin(u*19),.27f,.16f-.5f*u));
                    if (i==0) p=root.TransformPoint(new Vector3(.08f,.34f,.10f));
                    wolf.Fire.Emit(new ParticleSystem.EmitParams {
                        position=p,velocity=Vector3.up*(1.2f+u)-root.forward*.65f,
                        startSize=(.69f+u*.54f)*Mathf.Min(1,root.localScale.x)
                    },1);
                }
                return;
            }

            wolf.Trail.emitting = false;
            var forward = ViewForward();
            var right = Vector3.Cross(Vector3.up,forward);
            float phase = Mathf.Floor(wolf.StormAge*19);
            float fade = Mathf.Clamp01(root.localScale.x/(6.44f * WolfModelScale));
            // Only one veil, even if several viewers summon storms together.
            bool lead = true;
            foreach (var other in namedSheep)
            {
                if (other == wolf) break;
                if (other.Dusk) { lead = false; break; }
            }
            wolf.Dusk.enabled = lead;
            float storm = Mathf.SmoothStep(0,1,wolf.StormAge/.27f)*fade;
            if (lead) wolfDuskInk.SetFloat("_Dusk",storm*(.85f-.21f*wolf.WolfImpact/.36f));
            for (int j=0;j<10;j++)
            {
                var bolt = wolf.Arcs[5+j];
                float beat = wolf.StormAge*1.55f+j*.273f;
                float life = Mathf.Repeat(beat,1);
                bolt.enabled = lead && life < (wolf.StormAge < .85f ? .64f : .32f);
                if (!bolt.enabled) continue;
                float sign = j%2 == 0 ? 1 : -1;
                float seed = j*17.3f+Mathf.Floor(beat)*5.7f;
                var ground = target + right*sign*(2.65f+j*.57f+.65f*Mathf.Sin(seed))
                    + forward*(3.8f+2.7f*Mathf.Cos(seed));
                var sky = ground + Vector3.up*9 + right*sign*(1.6f+Mathf.Sin(seed));
                float width = (.36f+.35f*Mathf.Abs(Mathf.Sin(seed)))*fade;
                WolfLightning(bolt,sky,Vector3.Lerp(sky,ground,Mathf.Clamp01(life*16)),width*(1-life),phase+j);
            }
            var shoulder = root.TransformPoint(new Vector3(0,.32f,.1f));
            for(int i=0;i<2;i++)
            {
                var echo = wolf.Echoes[i];
                float sign = i==0 ? -1 : 1;
                var point = wolf.StormPositions[i];
                echo.transform.SetPositionAndRotation(point,Quaternion.LookRotation(target-point));
                echo.transform.localScale = Vector3.one*.64f;
                var ghost = pose;
                ghost.w = wolf.StormAttacker == i && wolf.Recoil > 0
                    ? Mathf.Clamp01(1-(WolfRetreat-wolf.Recoil)/.36f) : 0;
                ghost.x = ghost.y = WolfFrame(Running,ghost.w > 0 ? wolfClips[Running].duration*.31f : wolf.StormAge*1.8f+i*.28f);
                wolfHighlight.SetVector(WolfPoseId,ghost);
                wolfHighlight.SetFloat(WolfElement,3+i);
                echo.SetPropertyBlock(wolfHighlight);
                WolfLightning(wolf.Arcs[i],shoulder,point+Vector3.up*.85f,.35f*fade,phase+i);
                WolfLightning(wolf.Arcs[i+2],root.TransformPoint(new Vector3(.1f*sign,.22f,-.37f)),
                    root.TransformPoint(new Vector3(.065f*sign,.34f,.26f)),.32f*fade,phase+7*i);
            }
            wolfHighlight.SetVector(WolfPoseId,pose);
            wolfHighlight.SetFloat(WolfElement,tier);
            bool flash = wolf.StormAge < .23f || wolf.WolfImpact > .18f;
            wolf.Arcs[4].enabled = flash;
            if (flash)
            {
                var at = wolf.WolfImpact > .18f ? target + Vector3.up*.55f : shoulder;
                // Keep the sponsor readable and show which side delivered the bite.
                float side = wolf.StormAttacker == 0 ? -1 : wolf.StormAttacker == 1 ? 1 : wolf.Flank;
                WolfLightning(wolf.Arcs[4],at+Vector3.up*3.95f+right*(3.1f*side),at,.58f,phase);
            }
        }
    }
}
