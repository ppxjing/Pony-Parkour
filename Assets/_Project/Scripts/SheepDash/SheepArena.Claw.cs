using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // The cabinet looks south. Its playable rectangle is centred 11.25 units ahead.
        Vector3 Station => ForestActive ? forestPond.position + new Vector3(.71f, 7.67f, 11.25f)
                                       : new Vector3(-2.29f, 7.82f, 17.25f);
        const float PlaySeconds = 15;
        const float GoldenAfter = 10f;
        const float Descent = .25f;
        static readonly float[] ClawEscapeAngles = { 0, 32, -32, 68, -68, 105, -105, 145, -145 };
        struct PrizePose
        {
            public Vector3 start, center;
            public Quaternion initial, tilt;
            public float size, phase;
        }
        PrizePose[] prizePoses = System.Array.Empty<PrizePose>();
        readonly System.Random pileRandom = new();
        const float GoldRadius=7.5f, NormalRadius=5f;
        float GrabRadius => Golden ? GoldRadius : NormalRadius;
        float GrabDuration => Golden ? 2.15f : .9f;
        ClawCabinet cabinet;
        Vector3 aimPoint, returnPoint;
        Quaternion returnRotation;
        readonly List<Transform> clawPrizes = new();
        readonly List<Sheep> clawLocks = new();
        readonly Dictionary<NavMeshAgent,float> clawAcceleration = new();
        const int NormalClawCap = 250;
        const int ClawMinimum = 400, ClawMaximum = 600;
        int clawRoundTarget;
        int pendingClawSheep;
        int clawGainFrame = -1;
        int credits, clawTotal, clawCombo, clawGain;
        bool usingClaw, closed, oldProjection;
        float cycle, oldFov, clawSeconds, entry, summary;
        CursorLockMode oldCursorLock;
        bool oldCursorVisible;
        ClawShow clawShow;
        int clawBest, clawStreak;
        AudioClip clawMotor, clawJackpot;
        bool goldenSpent, goldenInFlight;
        bool Golden => cycle>0 ? goldenInFlight :
            !goldenSpent && clawSeconds>0 && clawSeconds<=PlaySeconds-GoldenAfter;
        internal bool ClawActive => usingClaw;
        internal bool ClawPlaying => usingClaw && summary<=0;
        internal bool TryGetClawHud(out Vector2 center)
        {
            center = default;
            if (!ClawPlaying || !cabinet || !view) return false;
            var point = view.WorldToViewportPoint(cabinet.Grip.position);
            center = point;
            return point.z > 0;
        }

        bool autoEnterClaw;
        internal void QueueClaw()
        {
            credits++;
            autoEnterClaw = !usingClaw;
        }

        void BuildClaw()
        {
            cabinet = new GameObject("Claw Machine").AddComponent<ClawCabinet>();
            cabinet.transform.SetParent(transform,true);
            cabinet.transform.position=Station;
            cabinet.Build();
            clawMotor=MakeContactSound("Winch",340,95,.32f);
            clawJackpot=MakeContactSound("Jackpot",590,1620,.53f);
            ParkClaw();
        }

        void ParkClaw()
        {
            if(ForestActive && !usingClaw) { cabinet.gameObject.SetActive(false); return; }
            cabinet.Celebrate(0,Quaternion.identity,false);
            aimPoint=Station+Vector3.back*4;
            cabinet.Pose(aimPoint,0,0,false,false,0,Vector3.zero,0,0);
        }

        void EnterClaw()
        {
            usingClaw=true;
            cabinet.gameObject.SetActive(true);
            if(!clawShow) clawShow=ClawShow.Create(transform);
            clawShow.enabled=true;
            returnPoint=player.transform.position;
            returnRotation=player.transform.rotation;
            player.TeleportAndReset(Station+(Vector3.up*.06f+Vector3.forward*.49f)*GiftModelScale+
                (returnPoint-player.FootPosition),Quaternion.Euler(0,180,0));
            player.enabled=false;
            oldCursorLock=Cursor.lockState;
            oldCursorVisible=Cursor.visible;
            if(orbit) orbit.enabled=false;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            oldProjection=view.orthographic;
            oldFov=view.fieldOfView;
            view.orthographic=false;
            view.fieldOfView=46;
            if(king!=null && phase!=Ram.Follow) FinishDash(true);
            foreach(var sheep in flock) sheep.NextPathUpdate=0;
            aimPoint=new(-5,roomFloorY ?? .15f,8);
            // Stage the flock against the final aiming camera before the opening pan.
            entry=1;
            FrameClaw(0);
            FillClawField(true);
            entry=0;
            if(clawSeconds<=0)
            {
                LiveMetrics.Current?.Started(ToyGiftQueue.ClawSlot);
                clawSeconds=PlaySeconds;
                RollClawTarget();
                clawGain=clawTotal=clawBest=clawStreak=0;
                goldenSpent=false;
            }
            GiftCue(ToyGiftQueue.ClawSlot);
        }

        void ClearGrab()
        {
            foreach(var prize in clawPrizes) if(prize) Destroy(prize.gameObject);
            clawPrizes.Clear();
            clawLocks.Clear();
            pendingClawSheep=0;
            cycle=0;
            closed=false;
        }

        void ExitClaw()
        {
            if(!usingClaw) return;
            usingClaw=false;
            if(clawShow) clawShow.enabled=false;
            ClearGrab();
            summary=0;
            ParkClaw();
            view.orthographic=oldProjection;
            view.fieldOfView=oldFov;
            foreach(var pair in clawAcceleration)
                if(pair.Key) pair.Key.acceleration=pair.Value;
            clawAcceleration.Clear();
            foreach(var sheep in flock) sheep.NextPathUpdate=0;
            player.TeleportAndReset(returnPoint,returnRotation);
            player.enabled=Round.Status==RoundStatus.Playing;
            if(orbit) { orbit.enabled=player.enabled; orbit.SnapToTarget(); }
            if(player.enabled)
            {
                Cursor.lockState=oldCursorLock;
                Cursor.visible=oldCursorVisible;
            }
        }

        bool EligibleForClaw(Sheep sheep) => !sheep.Follows && sheep!=king && !sheep.Boosted &&
            sheep.Trap==null && !sheep.MagnetPull && !sheep.BubbleBouncing && !sheep.HammerReserved &&
            !sheep.StarReserved && !driftingFlock.ContainsKey(sheep) && sheep.Visual && sheep.Visual.gameObject.activeSelf;

        const int ClawFieldTarget=100;
        float nextClawFill;
        readonly List<Sheep> clawReserves=new();

        bool InClawField(Vector3 p)
        {
            if(p.x < -13 || p.x > 7 || p.z < -3 || p.z > 15 ||
                Mathf.Abs(p.y-(roomFloorY ?? .15f)) > .65f) return false;
            var v=view.WorldToViewportPoint(p+Vector3.up*.4f);
            return v.z>0 && v.x>.05f && v.x<.95f && v.y>.16f && v.y<.76f &&
                (v.y>.41f || Mathf.Abs(v.x-.5f)>.11f);
        }

        void FillClawField(bool opening)
        {
            nextClawFill=Time.time+.3f;
            clawReserves.Clear();
            int missing=ClawFieldTarget;
            foreach(var sheep in flock)
            {
                if(!EligibleForClaw(sheep) || driftingFlock.ContainsKey(sheep) ||
                    sheep.JumpDuration>0 || !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink) continue;
                var p=sheep.Agent.transform.position;
                if(InClawField(p))
                {
                    if(--missing==0) return;
                }
                else
                {
                    var v=view.WorldToViewportPoint(p);
                    if(!opening && v.z>0 && v.x>=0 && v.x<=1 && v.y>=0 && v.y<=1) continue;
                    clawReserves.Add(sheep);
                }
            }
            var filter=new NavMeshQueryFilter { agentTypeID=sheepPrefab.agentTypeID, areaMask=sheepPrefab.areaMask };
            int index=0;
            for(int i=0;i<320 && missing>0 && index<clawReserves.Count;i++)
            {
                var point=new Vector3(Random.Range(-12.8f,6.8f),roomFloorY ?? .15f,Random.Range(-2.8f,14.8f));
                if(!NavMesh.SamplePosition(point,out var hit,.65f,filter) || !InClawField(hit.position) ||
                    SpawnClearance(hit.position,Station)<.9f*.9f) continue;
                var sheep=clawReserves[index++];
                if(!sheep.Agent.Warp(hit.position)) continue;
                sheep.Agent.ResetPath();
                sheep.Agent.velocity=Vector3.zero;
                if(sheep.Trail) sheep.Trail.Clear();
                sheep.PreviousPosition=hit.position;
                sheep.NextPathUpdate=0;
                missing--;
            }
        }

        void RunFromAim(Sheep sheep, Vector3 position, Vector3 threat, bool cannon)
        {
            var agent=sheep.Agent;
            if(sheep.JumpDuration>0 || !agent.isOnNavMesh || agent.isOnOffMeshLink) return;

            var away=Vector3.ProjectOnPlane(position-threat,Vector3.up);
            float warning=cannon ? CannonDodgeRadius+1.5f : GrabRadius+1.5f;
            bool nearby=(!cannon || toyAimValid || toyFlight>0) && away.sqrMagnitude<warning*warning;
            // Interrupt a distant patrol when the reticle sweeps over it.
            float pending=sheep.NextPathUpdate-Time.time;
            if(pending>0 && (!nearby || pending<=.12f)) return;
            sheep.NextPathUpdate=Time.time+(nearby ? .10f : .30f);
            agent.isStopped=false;
            agent.autoBraking=false;
            agent.stoppingDistance=.05f;
            if(cannon)
            {
                // A centered shot can still land before a runner clears the blast.
                float pace=player.ArenaSpeedScale*CannonDodgeRadius/ToyDuration*(nearby ? .78f : .44f);
                agent.speed=pace*ActionGiftSpeed(sheep);
            }
            else
            {
                if(!clawAcceleration.TryGetValue(agent,out float normalAcceleration))
                    clawAcceleration.Add(agent,normalAcceleration=agent.acceleration);
                agent.acceleration=nearby ? normalAcceleration*2.2f : normalAcceleration;
                agent.speed=SheepRunSpeed*(nearby ? 1.38f : .87f)*ActionGiftSpeed(sheep);
            }
            if(!nearby && (agent.pathPending || (agent.hasPath && agent.remainingDistance>2 &&
                agent.velocity.sqrMagnitude>.25f))) return;

            // Keep distant runners circulating through the play area instead of fleeing to the walls.
            var filter=new NavMeshQueryFilter { agentTypeID=agent.agentTypeID, areaMask=agent.areaMask };
            var heading=nearby && away.sqrMagnitude>.01f ? away.normalized : agent.transform.forward;
            if(!nearby)
            {
                var center=new Vector3(-3,position.y,6);
                if((center-position).sqrMagnitude>100) heading=(center-position).normalized;
                heading=Quaternion.AngleAxis(Random.Range(-65f,65f),Vector3.up)*heading;
            }
            Vector3 best=position;
            float longest=.2f;
            // Scatter along different escape lines, then try the nearest open flank at a wall.
            if(nearby) heading=Quaternion.AngleAxis(((agent.GetInstanceID() & 31)-15.5f)*.75f,Vector3.up)*heading;
            foreach(float angle in ClawEscapeAngles)
            {
                var end=position+Quaternion.AngleAxis(angle,Vector3.up)*heading*6;
                if(NavMesh.Raycast(position,end,out var edge,filter)) end=edge.position;
                float length=Vector3.Distance(end,position);
                float value=length+Vector3.Dot(end-position,heading)*.7f;
                if(nearby && length<2.5f) value*=.35f;
                if(value<=longest) continue;
                longest=value;
                best=end;
                if(value>9) break;
            }
            if(best!=position) agent.SetDestination(best);
        }

        void AimClaw(Vector2 pointer)
        {
            var ray=view.ScreenPointToRay(pointer);
            float floor=roomFloorY ?? .15f;
            var ground=new Plane(Vector3.up,Vector3.up*floor);
            if(ground.Raycast(ray,out float floorDistance))
                aimPoint=ray.GetPoint(floorDistance);
            else
                aimPoint=ray.GetPoint(50);
            if(Physics.Raycast(ray,out var hit,60,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                && hit.point.z<=15 && !hit.collider.GetComponentInParent<NavMeshAgent>())
                aimPoint=hit.point;
            aimPoint.x=Mathf.Clamp(aimPoint.x,-13,7);
            aimPoint.z=Mathf.Clamp(aimPoint.z,-3,15);
            aimPoint.y=floor;
            var origin=new Vector3(aimPoint.x,12,aimPoint.z);
            if(Physics.Raycast(origin,Vector3.down,out var surface,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                && !surface.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>())
                aimPoint.y=surface.point.y;

            SelectClawSheep(Golden);
        }

        void SelectClawSheep(bool gold)
        {
            float radius=gold ? GoldRadius : NormalRadius;
            clawLocks.Clear();
            foreach(var sheep in flock)
            {
                if(!EligibleForClaw(sheep)) continue;
                float distance=(sheep.Agent.transform.position-aimPoint).sqrMagnitude;
                if(distance>radius*radius) continue;
                clawLocks.Add(sheep);
            }
            int limit=ClawTarget(clawTotal,clawLocks.Count,gold,int.MaxValue);
            if(clawLocks.Count>limit) clawLocks.RemoveRange(limit,clawLocks.Count-limit);
            cabinet.ClearHighlights();
            foreach(var sheep in clawLocks) cabinet.Highlight(sheep.Model,view.transform.rotation);
        }

        void RollClawTarget()
        {
            // Draw once per play, skipping the previous total without rerolling.
            int previous=clawRoundTarget;
            int roll=Random.Range(ClawMinimum,previous==0 ? ClawMaximum+1 : ClawMaximum);
            clawRoundTarget=previous!=0 && roll>=previous ? roll+1 : roll;
        }

        // The golden grab completes the round after all normal catches.
        int ClawTarget(int total,int locked,bool gold,int room)
        {
            int target=gold
                ? clawRoundTarget - total
                : Mathf.Min(locked,NormalClawCap-total);
            return Mathf.Clamp(target,0,Mathf.Min(room,ClawMaximum-total));
        }

        // Commit the selection on click. Only the detached visuals travel through the vortex.
        void StartGrab()
        {
            // Freeze the type at click time, even when the lift crosses the threshold.
            goldenInFlight=Golden || (!goldenSpent && clawSeconds<=0);
            goldenSpent|=goldenInFlight;
            cycle=.001f;
            cabinet.ClearHighlights();
            feedbackAudio.PlayOneShot(clawMotor,.33f);
            pendingClawSheep=ClawTarget(clawTotal,clawLocks.Count,goldenInFlight,int.MaxValue);
            if(prizePoses.Length<pendingClawSheep)
                System.Array.Resize(ref prizePoses,Mathf.NextPowerOfTwo(pendingClawSheep));
            clawGain=0;
            foreach(var sheep in clawLocks)
            {
                if(pendingClawSheep==0) break;
                if(EligibleForClaw(sheep)) CaptureClawSheep(sheep);
            }
            clawLocks.Clear();
            if(!goldenInFlight) pendingClawSheep=0;
            if(pendingClawSheep==0) FinishGrabSelection();
        }

        void CaptureClawSheep(Sheep sheep)
        {
            var prize=sheep.Visual;
            prize.SetParent(cabinet.Grip,true);
            prizePoses[clawPrizes.Count]=new PrizePose { start=prize.position, initial=prize.localRotation };
            clawPrizes.Add(prize);
            clawAcceleration.Remove(sheep.Agent);
            RemoveGiftSheep(sheep);
            // The detached prize no longer carries a viewer skin or a Prey role.
            ApplySheepAppearance(sheep, friendly: false, dark: false);
            if (sheep.Model) sheep.Model.SetPropertyBlock(null);
            if (sheep.Horns) sheep.Horns.enabled = false;
            Round.ApplyGiftDelta(ToyGiftQueue.ClawSlot, 1);
            clawTotal++;
            clawGain++;
            pendingClawSheep--;
        }

        void FillGoldenGrab()
        {
            // Spread supplemental spawns over frames. Every sheep gets a model and a flight.
            for(int i=0;i<16 && pendingClawSheep>0;i++)
            {
                var sheep=SpawnGiftSheep(aimPoint,Random.Range(1f,GoldRadius));
                if(sheep==null && groundSpawnSites.Count>0)
                    sheep=CreateSheep(groundSpawnSites[Random.Range(0,groundSpawnSites.Count)]);
                if(sheep==null) break;
                CaptureClawSheep(sheep);
            }
            if(pendingClawSheep==0) FinishGrabSelection();
        }

        void FinishGrabSelection()
        {
            PackPrizes();
            clawCombo=clawPrizes.Count==0 ? 0 : clawCombo+1;
            clawBest=Mathf.Max(clawBest,clawGain);
            clawStreak=Mathf.Max(clawStreak,clawCombo);
        }

        // Settle a compact pile once per grab. The random stream is independent of sheep AI.
        void PackPrizes()
        {
            int count=clawPrizes.Count;
            if(count==0) return;
            float Signed() => (float)pileRandom.NextDouble()*2-1;
            // Keep the volume of the bundle roughly constant for very dense grabs.
            float size=Mathf.Lerp(.99f,.76f,Mathf.InverseLerp(4,15,count))
                *Mathf.Pow(Mathf.Min(1f,15f/count),1f/3f);
            for(int i=0;i<count;i++)
            {
                ref var p=ref prizePoses[i];
                p.center=new Vector3(Signed()*.32f,Signed()*.25f,Signed()*.21f);
                p.size=size*(1+.09f*Signed());
                p.tilt=Quaternion.Euler(-12+Signed()*26,Signed()*57,Signed()*44);
                p.phase=Signed()*Mathf.PI;
            }

            // Large golden bundles use a spiral instead of quadratic pair separation.
            if(count>48)
            {
                int width=Mathf.CeilToInt(Mathf.Pow(count,1f/3f));
                for(int i=0;i<count;i++)
                {
                    float angle=i*2.399963f;
                    float radius=.52f*Mathf.Sqrt((i/width+.5f)/Mathf.Ceil((float)count/width));
                    prizePoses[i].center=new Vector3(Mathf.Cos(angle)*radius,
                        ((i%width+.5f)/width-.5f)*.68f,Mathf.Sin(angle)*radius);
                }
                return;
            }
            // Squeeze from the sides while keeping neighbouring bodies apart.
            for(int step=0;step<14;step++)
            {
                for(int i=0;i<count;i++)
                    prizePoses[i].center=Vector3.Scale(prizePoses[i].center,new(.91f,.87f,.81f));
                for(int i=0;i<count;i++)
                for(int j=0;j<i;j++)
                {
                    ref var a=ref prizePoses[i];
                    ref var b=ref prizePoses[j];
                    var delta=a.center-b.center;
                    float gap=.18f*(a.size+b.size);
                    float distance=delta.magnitude;
                    if(distance>=gap) continue;
                    var push=(distance>.0001f ? delta/distance : Vector3.right)*((gap-distance)*.5f);
                    a.center+=push;
                    b.center-=push;
                }
            }
        }

        void PullPrizes()
        {
            float pull=Mathf.SmoothStep(0,1,cycle/(Descent+.09f));
            var spin=Quaternion.AngleAxis(pull*105,Vector3.up);
            float lift=Mathf.Max(0,cycle-Descent);
            float swing=Mathf.Sin(lift*12)*Mathf.Exp(-lift*2.8f);
            for(int i=0;i<clawPrizes.Count;i++)
            {
                var prize=clawPrizes[i];
                var p=prizePoses[i];
                float wriggle=Mathf.Sin(cycle*9+p.phase);
                var rotation=Quaternion.Euler(0,swing*12,swing*15+wriggle*6)*p.tilt;
                var center=new Vector3(swing*.085f,-.75f+.022f*wriggle,.16f)+p.center;
                // Rotate about the body instead of the foot pivot.
                var slot=center-rotation*Vector3.up*(.16f*p.size);
                var start=aimPoint+spin*(p.start-aimPoint);
                prize.position=Vector3.Lerp(start,cabinet.Grip.TransformPoint(slot),pull)
                    +Vector3.up*(Mathf.Sin(pull*Mathf.PI)*.55f);
                prize.localRotation=Quaternion.Slerp(p.initial,rotation,pull);
                prize.localScale=Vector3.one*(IslandScale/GiftModelScale)*Mathf.Lerp(Golden ? 1/2.15f : 1,p.size,pull);
            }
        }
        void CloseGrab()
        {
            closed=true;
            feedbackAudio.PlayOneShot(clawPrizes.Count==0 ? feedbackAudio.Miss : Golden ? clawJackpot : feedbackAudio.Grip,.45f);
            if(clawPrizes.Count>0)
            {
                // Gold can credit sheep over many frames. Celebrate the completed grab once.
                clawGainFrame = Time.frameCount;
                FlyGiftSheep(view.WorldToScreenPoint(aimPoint + Vector3.up), false, clawGain);
                EmitActionBurst(aimPoint+Vector3.up,Golden ? Color.yellow : new Color(1,.12f,.46f),
                    Golden ? 18 : 9,Vector3.up,.076f,.32f);
            }
        }
        void FrameClaw(float reveal)
        {
            float t=Mathf.SmoothStep(0,1,entry);
            var behind=Station+Vector3.Lerp(new Vector3(0,2.5f,3.7f)*GiftModelScale,new Vector3(0,11.3f,4.65f)*Mathf.Sqrt(GiftModelScale),t);
            var angle=Quaternion.Euler(Mathf.Lerp(Mathf.Lerp(27,53,t),18,reveal),180,0);
            var close=cabinet.Grip.position-Vector3.up*(Golden ? 1.1f : .5f)*GiftModelScale
                -angle*Vector3.forward*(Golden ? 6.6f : 4.1f)*GiftModelScale;
            view.transform.SetPositionAndRotation(Vector3.Lerp(behind,close,reveal),angle);
        }

        void TickClaw()
        {
            if(!cabinet || !cabinet.Ready)
            {
                if(cabinet) Destroy(cabinet.gameObject);
                Destroy(clawMotor);
                Destroy(clawJackpot);

                ClearGrab();
                BuildClaw();
            }
            var keys=Keyboard.current;
            bool interact=!toySeated && !DiscoPlaying && (usingClaw || !ManualBubbleFlight) && keys!=null && keys.eKey.wasPressedThisFrame;
            if(!usingClaw)
            {
                interact = autoEnterClaw || (interact && !ConflictsWithGift(ToyGiftQueue.ClawSlot));
                if(!interact || credits==0 || !view) { ParkClaw(); return; }
                autoEnterClaw=false;
                EnterClaw();
            }
            else if(interact && cycle==0 && summary==0) { ExitClaw(); return; }

            float dt=Time.deltaTime;
            if(summary>0)
            {
                summary-=dt;
                if(summary<=0) ExitClaw();
                else PresentClaw();
                return;
            }
            entry=Mathf.Min(1,entry+dt);
            if(entry>=1) clawSeconds=Mathf.Max(0,clawSeconds-dt);
            Vector3 move=Vector3.zero;
            var mouse=Mouse.current;
            if(cycle==0 && entry>=1 && clawSeconds>0 && mouse!=null)
            {
                var previous=aimPoint;
                AimClaw(mouse.position.ReadValue());
                move=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(aimPoint-previous,Vector3.up)*5,1);
                if(mouse.leftButton.wasPressedThisFrame && view.pixelRect.Contains(mouse.position.ReadValue()))
                {
                    StartGrab();
                }
            }

            if(cycle==0 && entry>=1 && clawSeconds<=0 && !goldenSpent)
            {
                SelectClawSheep(true);
                StartGrab();
            }
            if(pendingClawSheep>0) FillGoldenGrab();
            if(cycle>0 && pendingClawSheep==0)
            {
                cycle+=dt;
                if(!closed && cycle>=Descent) CloseGrab();
                if(cycle>=GrabDuration)
                {
                    // Finish the gold animation before closing this gift, even on a miss.
                    if(goldenInFlight) clawSeconds=0;
                    ClearGrab();
                }
            }
            float drop=Mathf.SmoothStep(0,1,Mathf.Min(cycle/Descent,(.69f-cycle)/.35f));
            float squeeze=Mathf.SmoothStep(0,1,(cycle-.2f)/.13f);
            bool settling=cycle==0 && clawSeconds<=0 && goldenSpent;
            cabinet.Pose(aimPoint,drop,squeeze,!settling,Golden || (settling && goldenSpent),
                clawLocks.Count>0 ? 1f : 0f,move,GrabRadius,cycle);
            cabinet.Vortex(aimPoint,GrabRadius,cycle/.44f,Golden);
            float reveal=0;
            if(clawPrizes.Count>0 && pendingClawSheep==0)
            {
                PullPrizes();
                if(Golden) reveal=Mathf.SmoothStep(0,1,Mathf.Min((cycle-.4f)/.44f,(GrabDuration-cycle)/.34f));
            }
            FrameClaw(reveal);
            if(entry>=1 && !settling && !(cycle>0 && goldenInFlight) && Time.time>=nextClawFill)
                FillClawField(false);
            cabinet.Celebrate(clawPrizes.Count==0 ? 0 : (cycle-.4f)/(Golden ? 1.55f : .5f),
                view.transform.rotation,Golden);
            if(settling)
            {
                LiveMetrics.Current?.Done(ToyGiftQueue.ClawSlot, points: clawTotal);
                credits--;
#if UNITY_EDITOR
                LabApplied[ToyGiftQueue.ClawSlot]++;
#endif
                summary=ClawShow.ResultSeconds;
                clawCombo=0;
                feedbackAudio.PlayOneShot(clawTotal>0 ? clawJackpot : feedbackAudio.Miss,.3f);
            }
            PresentClaw();
        }

        void PresentClaw()
        {
            if(!clawShow) clawShow=ClawShow.Create(transform);
            clawShow.Present(new ClawShow.Frame {
                grip=view.WorldToViewportPoint(cabinet.Grip.position),
                total=clawTotal, combo=clawCombo, best=clawBest, streak=clawStreak,
                caught=clawGain, locked=ClawTarget(clawTotal,clawLocks.Count,Golden,int.MaxValue),
                seconds=clawSeconds, untilGold=clawSeconds-(PlaySeconds-GoldenAfter),
                impact=cycle-Descent, summary=summary, entry=entry,
                golden=Golden, aiming=cycle==0 && entry>=1
            });
        }

        void DrawClawHud()
        {
            if (DiscoPlaying) return;
            if(usingClaw)
            {
                bool visible=Round.Status==RoundStatus.Playing;
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
                visible &= !SheepHud.GiftPanelOpen;
#endif
                if(clawShow && clawShow.enabled!=visible) clawShow.enabled=visible;
                return;
            }
            if(Round.Status!=RoundStatus.Playing || vacuumRoot || credits==0)return;
            float size=24*Mathf.Clamp(Screen.width/1280f,.68f,2);
            var style=new GUIStyle(GUI.skin.label) {
                alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold, fontSize=Mathf.RoundToInt(size)
            };
            var rect=new Rect(0,Screen.height*.84f-size,Screen.width,size*2);
            string text=$"[E]   {GameLanguage.T("Sheep Grabber")}   × {credits}";
            style.normal.textColor=new Color(.14f,.035f,.015f);
            GUI.Label(rect,text,style);
            rect.y-=2;
            style.normal.textColor=new Color(1,.79f,.25f);
            GUI.Label(rect,text,style);
        }
    }
}


