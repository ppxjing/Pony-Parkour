using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // The round remains in setup. StartRound disposes of this temporary flock.
        internal bool IntroMoved { get; private set; }
        internal bool IntroCaught => caught;
        private bool caught, angry;
        private Vector3 introForward, introRight, introOrigin;
        private SleepingQuilt quilt;
        private float musicLevel;
        internal SheepRound IntroRound { get; private set; }
        private float warningElapsed;
        internal static AudioClip IntroTone(float a,float b,float seconds) =>
            MakeContactSound("Ranch phone",a,b,seconds);

        internal void PrepareIntro()
        {
            IntroRound = new SheepRound();
            IntroRound.TryStart(0);
            player.TeleportAndReset(playerStart,playerFacing);
            orbit.RestorePlayerControl();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            introForward = ViewForward();
            introRight = Vector3.Cross(Vector3.up,introForward);
            quilt = FindFirstObjectByType<SleepingQuilt>();
            if (roomMusic) musicLevel = roomMusic.volume;
            for (int i=0;i<6;i++)
            {
                var sheep = CreateSheep(player.FootPosition);
                sheep.Traversal.enabled = false;
                sheep.Agent.enabled = false;
                if (sheep.Animator) sheep.Animator.speed = 0;
            }
            ArrangeIntro();
        }

        private void ArrangeIntro()
        {
            introOrigin = player.FootPosition;
            for (int i=0;i<flock.Count;i++)
            {
                Vector3 p = introOrigin + introForward*(i==0 ? 1.65f : 2.5f+i*.43f)
                    + introRight*(i==0 ? 0 : (i%2==0 ? 1 : -1)*(.85f+i*.32f));
                var tr = flock[i].Agent.transform;
                tr.SetPositionAndRotation(p, Quaternion.LookRotation(introForward));
                flock[i].PreviousPosition = p;
            }
            previousPlayerFeet = introOrigin;
        }

        private bool introStation, introHit, introHolding, introPractice;
        private float introWaterStart, introWaterHit = -1f;
        internal bool IntroWaterDone => introWaterHit >= 0 && Time.time-introWaterHit >= .85f;

        // Run after locomotion and the camera, just like the live arm override.
        private void TickIntroWater()
        {
            PoseWaterGun(introHolding);
            if (!introPractice || introWaterHit >= 0 || Time.time-introWaterStart < .32f) return;
            TryFireWaterGun();
        }

        private void StartWaterPractice()
        {
            introWaterStart=Time.time;
            // Pick a clear lane and hold the attacker still while the player learns to aim.
            var feet=player.FootPosition;
            var forward=ViewForward();
            var sheep=flock[0];
            sheep.Agent.enabled=false;
            for(int i=0;i<12;i++)
            {
                var facing=Quaternion.Euler(0,30*i,0)*forward;
                var point=feet+facing*2.8f+Vector3.Cross(Vector3.up,facing)*.56f;
                if(Physics.Linecast(feet+Vector3.up*.85f,point+Vector3.up*.6f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                sheep.Agent.transform.SetPositionAndRotation(point,Quaternion.LookRotation(-facing));
                break;
            }
            var center=sheep.Model.bounds.center;
            var toward=Vector3.ProjectOnPlane(center-feet,Vector3.up).normalized;
            orbit.FaceIntroPoint(center-Vector3.Cross(Vector3.up,toward)*.56f,false,true);
        }
        private float chaseAge, hitAge;
        // Leave time to read the sprint prompt even after an immediate hit.
        internal bool IntroHitComplete => introHit && chaseAge>=3f && hitAge>=1.5f;
        internal bool IntroToyReady => toyBase && toyView && toyBall && toyTrail;
        internal bool IntroAtToy => toyNear && player.IsGrounded;
        internal bool IntroSeated => toySeated;
        internal bool IntroShotDone => IntroRound.ToyAmmo<SheepRound.CannonCapacity && toyFlight<=0 &&
            (toyImpact==null || !toyImpact.Root.gameObject.activeSelf);
        internal Vector3 IntroStationMarker => view.WorldToViewportPoint(toyBase.position+Vector3.up*1.65f);

        private void PracticeMovement(float t)
        {
            bool station=t>=41.8f && t<46.5f && IntroToyReady;
            bool arrived=station && !introStation;
            if(introStation && !station) ResetToyStation();
            introStation=station;
            bool practice=t>=11 && t<21.5f;
            bool shooting=t>=35.5f && t<36;
            bool begin=shooting && !introPractice;
            introPractice=shooting;
            introHolding=angry && t<38;
            bool control=practice || t>=29.5f && t<34 || station || shooting;
            orbit.IntroApproach=t>=38 && t<46.5f && !toySeated;
            orbit.enabled=control;
            if(IntroToyReady && (t>=38 && t<41.8f || arrived))
                orbit.FaceIntroPoint(toyBase.position+Vector3.up*.55f,false,arrived);
            player.enabled=control && !toySeated;
            player.TutorialMove=shooting ? Vector2.zero : (Vector2?)null;
            if(begin) StartWaterPractice();
            if(!practice) return;
            Vector3 offset=Vector3.ProjectOnPlane(player.FootPosition-playerStart,Vector3.up);
            var input=movementInput.Move;
            if(input.sqrMagnitude>.01f && offset.sqrMagnitude>=.16f) IntroMoved=true;
            var forward=ViewForward();
            var requested=Vector3.Cross(Vector3.up,forward)*input.x+forward*input.y;
            if(offset.sqrMagnitude>9 && Vector3.Dot(requested,offset)>0)
                player.TutorialMove=Vector2.zero;
        }

        private void MoveCannonPracticeSheep()
        {
            GeometryUtility.CalculateFrustumPlanes(view,spawnViewPlanes);
            foreach (var sheep in flock)
            {
                var agent=sheep.Agent;
                if (!agent.enabled)
                {
                    var filter=new NavMeshQueryFilter { agentTypeID=agent.agentTypeID, areaMask=agent.areaMask };
                    if (!NavMesh.SamplePosition(agent.transform.position,out var start,2,filter)) continue;
                    agent.transform.position=start.position;
                    agent.enabled=true;
                    sheep.PreviousPosition=start.position;
                }
                var at=agent.transform.position;
                RunFromAim(sheep,at,CannonThreat,true);
                AnimateSheep(sheep,false,true,true,SheepWalkSpeed,CannonThreat);
                sheep.PreviousPosition=at;
            }
        }

        private void FaceIntroFlock()
        {
            if(flock.Count==0) return;
            Vector3 center=Vector3.zero;
            foreach(var sheep in flock) center+=sheep.Agent.transform.position;
            center/=flock.Count;
            Vector3 nearest=flock[0].Agent.transform.position;
            foreach(var sheep in flock)
            {
                var p=sheep.Agent.transform.position;
                if((p-center).sqrMagnitude<(nearest-center).sqrMagnitude) nearest=p;
            }
            orbit.FaceIntroPoint(nearest,true,true);
        }

        private void StageCatch(Vector3 feet)
        {
            for(int i=0;i<flock.Count;i++)
            {
                var sheep=flock[i];
                var pos=sheep.Agent.transform.position;
                if(!IsTouching(sheep,pos,feet,playerCapsule.bounds.size.y,playerCapsule.bounds.extents.x)) continue;
                if(!IntroRound.TryCatch()) break;
                flock[i]=flock[0];
                flock[0]=sheep;
                ShowContactFlash(pos,0);
                SpawnCatchPop(sheep);
                JoinFollowerChain(sheep);
                if(!sheep.Dressed && sheep.Model) sheep.Model.sharedMaterial=ViewerAppearance(sheep,teamModelMaterial);
                PlayContactFeedback(true,pos,false);
                caught=true;
                break;
            }
        }

        private void StartIntroChase(Vector3 feet)
        {
            angry=true;
            WorldFlipAge=0;
            if(roomMusic) SelectRoomMusic(true);
            followers=0;
            foreach(var sheep in flock)
            {
                sheep.Follows=false;
                SetFollowerOutfit(sheep,false);
                if(sheep.Model) sheep.Model.sharedMaterial=chaseModelMaterial;
                if(sheep.Animator)
                {
                    sheep.Animator.speed=1;
                    sheep.Animator.Play(ShakeState,0,0);
                    sheep.AnimState=ShakeState;
                }
                var agent=sheep.Agent;
                var filter=new NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
                if(NavMesh.SamplePosition(agent.transform.position,out var hit,2,filter))
                {
                    agent.transform.position=hit.position;
                    agent.enabled=true;
                }
            }
            ReleaseFlipShockwave(feet);
        }

        private void ChaseInIntro(Vector3 feet)
        {
            float dt=Time.deltaTime;
            chaseAge+=dt;
            if(introHit) hitAge+=dt;
            preyScaleWeight=Mathf.SmoothStep(0,1,chaseAge/RoleScaleSeconds);
            for(int i=0;i<flock.Count;i++)
            {
                var sheep=flock[i];
                var agent=sheep.Agent;
                var tr=agent.transform;
                sheep.ApplyRoleScale(preyScaleWeight,dt);
                UpdatePreyHorns(sheep);
                UpdatePursuitJump(sheep);
                if(sheep.JumpDuration>0 || chaseAge<.65f)
                {
                    sheep.PreviousPosition=tr.position;
                    continue;
                }
                if(agent.enabled) agent.enabled=false;
                if(sheep.Animator && sheep.AnimState!=RunState)
                {
                    sheep.Animator.Play(RunState);
                    sheep.AnimState=RunState;
                }
                // One attacker closes the gap. Keep the others spread out of the camera.
                bool rush=i==0 && chaseAge>=5;
                var goal=feet;
                if(i!=0 || introHit)
                    goal+=Quaternion.Euler(0,60*i,0)*introForward*(2.6f+.28f*i);
                if(!rush) goal.y=introOrigin.y;
                float speed=rush ? Mathf.Max(player.SprintSpeed*2,Vector3.Distance(feet,tr.position)*5) : i==0 ? 3.5f : 2.2f;
                tr.position=Vector3.MoveTowards(tr.position,goal,speed*dt);
                var toward=Vector3.ProjectOnPlane(feet-tr.position,Vector3.up);
                if(toward.sqrMagnitude>.0001f) tr.rotation=Quaternion.LookRotation(toward);
                if(!introHit && IsTouching(sheep,tr.position,feet,playerCapsule.bounds.size.y,playerCapsule.bounds.extents.x)
                    && IntroRound.TryTakeHit())
                {
                    sheep.WolfImpact = .36f;
                    introHit=true;
                    Vector3 dir=toward.sqrMagnitude>.0001f ? toward.normalized : player.transform.forward;
                    LastDamage=1;
                    player.TryReceiveSheepImpact(dir*7+Vector3.up*4.3f,.25f,0);
                    PlayContactFeedback(false,tr.position,false);
                    ShowContactFlash(tr.position,LastDamage);
                }
                sheep.PreviousPosition=tr.position;
            }
        }

        internal void ShowIntroScene(float t)
        {
            PracticeMovement(t);
            Vector3 feet=player.FootPosition;
            if(t>=17 && !caught) StageCatch(feet);
            if(caught && !angry)
            {
                var lead=flock[0];
                var heading=player.PlanarVelocity.sqrMagnitude>.02f ? player.PlanarVelocity.normalized : introForward;
                var tail=lead.Agent.transform;
                var goal=feet-heading*.84f+introRight*.27f;
                goal.y=introOrigin.y;
                tail.position=Vector3.MoveTowards(tail.position,goal,Time.deltaTime*player.SprintSpeed);
                tail.rotation=Quaternion.LookRotation(heading);
                lead.ApplyRoleScale(0,Time.deltaTime);
                if(lead.Animator) lead.Animator.speed=t<23.5f ? 1 : 0;
            }
            if(t>=29.5f && !angry)
            {
                var delta=SheepRound.RunThreshold-IntroRound.Darkness;
                if(delta>0) IntroRound.ApplyPressure(delta,0);
                float elapsed=SheepRound.WarningSeconds*Mathf.InverseLerp(29.5f,31.5f,t);
                IntroRound.Tick(elapsed-warningElapsed);
                warningElapsed=elapsed;
                if(IntroRound.Side==Polarity.Chase) StartIntroChase(feet);
            }
            if(angry)
            {
                WorldFlipAge=Mathf.Min(2,WorldFlipAge+Time.deltaTime);
                introHolding=t<38;
                if(t<34) ChaseInIntro(feet);
                else if (!toySeated) foreach(var sheep in flock) if(sheep.Animator) sheep.Animator.speed=0;
            }
            previousPlayerFeet=feet;
            UpdateFollowerFeedback();
            if(t>=55.5f && quilt)
            {
                var focus=quilt.transform.TransformPoint(-1.95f,1.23f,.48f);
                view.transform.position=focus+new Vector3(-3,2.6f,2);
                view.transform.LookAt(focus);
                if(roomMusic) roomMusic.volume=musicLevel*.25f;
            }
        }

        internal void CloseIntro()
        {
            introHolding=introPractice=false;
            HideWaterGun();
            orbit.IntroApproach=false;
            introStation=false;
            ResetToyStation();
            HideFollowerFeedback();
            IntroRound=null;
            player.TutorialMove = null;
            player.TutorialJump = false;
            if (toyBall) toyBall.gameObject.SetActive(false);
            if (toyView) toyView.gameObject.SetActive(false);
            if (toyModel) toyModel.gameObject.SetActive(true);
            if (toyBase) UpdateToyBeacon(false);
            if (angry && roomMusic) SelectRoomMusic(false);
            if (roomMusic) roomMusic.volume = musicLevel;
            view.fieldOfView = BaseFov;
            feedbackBurst.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal void RestoreIntroCamera() => orbit.RestorePlayerControl();
    }
}
