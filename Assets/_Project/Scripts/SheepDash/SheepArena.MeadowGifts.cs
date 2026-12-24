using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        const float DiceStride = .135f, DiceTravel = .78f;
        internal sealed class DiceTicket
        {
            internal int slot, remaining, points;
            internal void Finish(bool cancel)
            {
                if (remaining<=0) return;
                if (!cancel && --remaining>0) return;
                remaining=0;
                LiveMetrics.Current?.Done(slot,points:points,interrupted:cancel,tag:this);
            }
        }
        sealed class DiceRunner
        {
            internal DiceTicket ticket;
            public Transform root;
            public Animator animator;
            public float start, nextSpark;
            public bool incoming, reserved;
            public int row, track;
            public float travel, scale;
        }

        readonly List<DiceRunner> diceRuns = new();
        readonly Stack<DiceRunner> idleDiceSheep = new();
        Material diceCoat;
        int reservedDepartures;

        internal bool DiceLaneReady => view && sheepModel && ball;

        // Includes staggered starts and the last outgoing sheep's entire trip offscreen.
        internal bool DiceRunBusy(int side, int track)
        {
            foreach (var run in diceRuns)
                if (run.incoming == (side==0) && run.track == track) return true;
            return false;
        }

        internal int QueueDiceRun(int delta,int track=0,DiceTicket ticket=null)
        {
            bool incoming = delta > 0;
            // Play the full roll. Only sheep available at resolution can be charged.
            int count = incoming ? Round.PreviewSheepDelta(delta) : -delta;
            int loss = incoming ? 0 : Mathf.Clamp(Round.SheepCount - reservedDepartures, 0, count);
            reservedDepartures += loss;
            if (ticket!=null)
            {
                ticket.remaining=Mathf.Max(1,count);
                ticket.points=incoming ? count : -loss;
                if(count==0) ticket.Finish(false);
            }
            // Each trip moves one sheep. Spread large gifts over parallel lanes.
            int lanes=Mathf.Clamp((count+6)/7,2,6);
            float stride=lanes==2 ? DiceStride : .075f/lanes;
            for (int i=0; i<count; i++)
                diceRuns.Add(new DiceRunner {
                    ticket=ticket, start=actionTime+i*stride,
                    reserved=i<loss,
                    row=i%lanes+(track-1)*lanes, track=track, incoming=incoming,
                    travel=lanes==2 ? DiceTravel : .55f, scale=2.6f/(lanes+.6f)
                });
            return incoming ? count : -loss;
        }

        void EquipDiceRunner(DiceRunner run)
        {
            if (idleDiceSheep.Count>0)
            {
                var cached=idleDiceSheep.Pop();
                run.root=cached.root;
                run.animator=cached.animator;
                run.root.gameObject.SetActive(true);
            }
            else
            {
                var pivot=run.root=new GameObject("Dice runner").transform;
                pivot.SetParent(transform,false);
                var model=Instantiate(sheepModel,pivot,false);
                var body=model.GetComponentInChildren<Renderer>();
                var bounds=body.bounds;
                float scale=1/Mathf.Max(.001f,bounds.size.z);
                model.transform.localPosition+=(pivot.position-bounds.center)*scale;
                model.transform.localScale*=scale;
                if (!diceCoat)
                    diceCoat=new Material(Resources.Load<Shader>("ToyDash/DiceRunner")) { mainTexture=wildModelMaterial.mainTexture };
                body.sharedMaterial=diceCoat;
                if (sheepAnimator)
                {
                    var anim=model.GetComponentInChildren<Animator>();
                    if (!anim) anim=model.AddComponent<Animator>();
                    anim.runtimeAnimatorController=sheepAnimator;
                    anim.applyRootMotion=false;
                    anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    run.animator=anim;
                }
            }
            var props=new MaterialPropertyBlock();
            props.SetColor("_Glow",DiceTint(run.incoming));
            run.root.GetComponentInChildren<Renderer>().SetPropertyBlock(props);
            if (run.animator)
            {
                run.animator.speed=1.5f;
                run.animator.Play(RunState,0,(run.row&1)*.5f);
            }
        }

        static Color DiceTint(bool incoming) => incoming ? new Color(.1f,1,.68f) : new Color(1,.22f,.48f);

        void ClearDiceRuns()
        {
            foreach (var run in diceRuns)
            {
                run.ticket?.Finish(true);
                if (run.root) DisposeCourierObject(run.root.gameObject);
            }
            diceRuns.Clear();
            while (idleDiceSheep.Count>0) DisposeCourierObject(idleDiceSheep.Pop().root.gameObject);
            reservedDepartures=0;
        }

        void TickDiceRuns()
        {
            if (diceRuns.Count==0 || !view) return;
            var cam=view.transform;
            Vector3 center=radius>0 && ball ? ball.position : playerCapsule.bounds.center;
            var target=view.WorldToViewportPoint(center);
            float depth=Mathf.Max(view.nearClipPlane+.4f,target.z*.65f);
            float height=Vector3.Distance(view.ViewportToWorldPoint(new(.5f,0,depth)),view.ViewportToWorldPoint(new(.5f,1,depth)));
            float width=height*view.aspect;
            bool arrived=false, left=false;
            float baseSize=Mathf.Min(.105f*height,.15f*width);
            float edge=radius>0 ? Mathf.Min(.19f,Mathf.Abs(view.WorldToViewportPoint(center+cam.right*radius).x-target.x)*.78f) : 0;
            for(int i=diceRuns.Count-1;i>=0;i--)
            {
                var run=diceRuns[i];
                float age=actionTime-run.start;
                if(age<0) continue;
                bool add=run.incoming;
                float size=baseSize*run.scale;
                float t=Mathf.Clamp01(age/run.travel);
                if(run.reserved)
                {
                    run.reserved=false;
                    reservedDepartures--;
                    if(Round.ApplyGiftDelta(8, -1,run.ticket))
                    {
                        suppressWolfBurst=true;
                        left=true;
                    }
                }
                if(!run.root) EquipDiceRunner(run);
                float away=add ? 1-t : t;
                float x=Mathf.Lerp(target.x+(add ? -edge : edge),add ? -.15f : 1.15f,away);
                float hop=Mathf.Abs(Mathf.Sin(t*Mathf.PI*4));
                float y=target.y+size/height*((run.row+.5f)*.95f*Mathf.SmoothStep(0,1,away/.25f)+.24f*hop);
                var pos=view.ViewportToWorldPoint(new(x,y,depth));
                run.root.SetPositionAndRotation(pos,cam.rotation*Quaternion.Euler(7*Mathf.Sin(t*25),107,0));
                run.root.localScale=Vector3.one*(size*Mathf.SmoothStep(0,1,away/.13f));
                if (feedbackBurst && age>=run.nextSpark)
                {
                    run.nextSpark=age+.028f;
                    var spark=new ParticleSystem.EmitParams {
                        position=pos-cam.right*size*.33f+cam.up*Random.Range(-.28f,.24f)*size,
                        velocity=(-cam.right+cam.up*Random.Range(-.2f,1f))*size,
                        startLifetime=.23f,startColor=DiceTint(add),startSize=size*Random.Range(.16f,.34f)
                    };
                    feedbackBurst.Emit(spark,1);
                }
                if(t<1) continue;
                if(add)
                {
                    Round.ApplyGiftDelta(7, 1,run.ticket);
                    arrived=true;
                }
                run.root.gameObject.SetActive(false);
                idleDiceSheep.Push(run);
                run.ticket?.Finish(false);
                diceRuns.RemoveAt(i);
            }
            if(left) SlamFlock(1,center+cam.right*radius*.82f);
            if(arrived) SlamFlock(-1,center-cam.right*radius*.82f);
        }

#if UNITY_EDITOR
        public bool LabDiceRunning(int side,int row) => DiceRunBusy(side,row);

        void CheckDiceRuns(string folder,Texture2D frame,RenderTexture rt)
        {
            sheepAnimator=UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/ToyDashSheep/Sheep.controller");
            feedbackBurst = new GameObject("Dice sparks").AddComponent<ParticleSystem>();
            feedbackBurst.transform.SetParent(transform,false);
            feedbackBurst.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var emission=feedbackBurst.emission;
            emission.enabled=false;
            var ink=new Material(Resources.Load<Shader>("ToyDash/GiftStar/StarSilk"));
            ink.SetFloat("_Shape",3);
            feedbackBurst.GetComponent<ParticleSystemRenderer>().sharedMaterial=ink;
            foreach(int delta in new[]{6,-6,45,-45,750,-750})
            {
                float start=actionTime;
                int initial=Round.SheepCount;
                int expected=Mathf.Abs(delta);
                QueueDiceRun(delta);
                var seen=new HashSet<DiceRunner>();
                bool compressed=false, rebound=false;
                for(int tick=0;tick<=125+expected;tick++)
                {
                    actionTime=start+tick/60f;
                    TickDiceRuns();
                    feedbackBurst.Simulate(1f/60,false,false,false);
                    palmSquash.localScale=Vector3.one;
                    palmSquash.rotation=Quaternion.identity;
                    ApplyCourierSlam();
                    compressed |= palmSquash.localScale.y<.8f;
                    rebound |= palmSquash.localScale.y>1.05f;
                    foreach(var run in diceRuns)
                    {
                        if(run.root && run.root.gameObject.activeSelf) seen.Add(run);
                        if(run.animator) run.animator.Update(1f/60);
                    }
                    if(Round.SheepCount!=initial+(delta>0 ? expected-diceRuns.Count : -seen.Count))
                        throw new System.Exception("Dice settlement out of sync "+delta+" tick "+tick);
                    if(diceRuns.Count==0 && rebound && tick>52) break;
                    if(tick!=37 && tick!=52) continue;
                    view.Render();
                    RenderTexture.active=rt;
                    frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
                    frame.Apply();
                    System.IO.File.WriteAllBytes(folder+(delta>0?"DiceIn":"DiceOut")+(expected==6?"":expected+"-")+tick+".png",frame.EncodeToPNG());
                }
                if(!compressed || !rebound || diceRuns.Count!=0 || seen.Count!=expected || reservedDepartures!=0 || Round.SheepCount!=initial+delta)
                    throw new System.Exception("Dice runner count, cleanup or rebound failed "+delta);
            }
            Round.ApplyGiftSheep(3-Round.SheepCount);
            if(QueueDiceRun(-6)!=-3 || QueueDiceRun(-6,1)!=0 || diceRuns.Count!=12)
                throw new System.Exception("Dice loss exceeded available sheep");
            TickDiceRuns();
            Round.ApplyGiftSheep(-2);
            radius=0;
            ball.gameObject.SetActive(false);
            playerCapsule=gameObject.AddComponent<CharacterController>();
            playerCapsule.center=ball.position-transform.position;
            if(QueueDiceRun(-6,2)!=0) throw new System.Exception("Empty roll charged sheep");
            var outgoing=new HashSet<DiceRunner>();
            for(int tick=1;tick<=95;tick++)
            {
                actionTime+=1f/60;
                TickDiceRuns();
                foreach(var run in diceRuns)
                    if(run.root && run.root.gameObject.activeSelf) outgoing.Add(run);
                if(tick==37)
                {
                    view.Render();
                    RenderTexture.active=rt;
                    frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
                    frame.Apply();
                    System.IO.File.WriteAllBytes(folder+"DiceOutEmpty.png",frame.EncodeToPNG());
                    Round.ApplyGiftSheep(2);
                }
                if(tick==85 && !DiceRunBusy(1,2)) throw new System.Exception("Empty roll ended early");
            }
            if(outgoing.Count!=18 || Round.SheepCount!=2 || reservedDepartures!=0 || diceRuns.Count!=0)
                throw new System.Exception("Dice loss failed to drain");
            DestroyImmediate(ink);
            ClearDiceRuns();
        }
#endif
    }
}
