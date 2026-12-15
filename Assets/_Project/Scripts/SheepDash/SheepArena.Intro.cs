using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // The round remains in setup. StartRound disposes of this temporary flock.
        private bool practiced, jumped, staged, caught, angry, dropped, previewHit;
        private Vector3 introForward, introRight, introOrigin;
        private SleepingQuilt quilt;
        private float musicLevel;
        internal SheepRound IntroRound { get; private set; }
        private readonly Vector3[] turnFrom = new Vector3[6];
        private Vector3 chaseOrigin;
        private bool turning, fired;
        private float warningElapsed;
        private float escapeSign;
        internal static AudioClip IntroTone(float a,float b,float seconds) =>
            MakeContactSound("Ranch phone",a,b,seconds);

        internal void PrepareIntro()
        {
            IntroRound = new SheepRound();
            IntroRound.TryStart(1000);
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

        private void PracticeMovement(float t)
        {
            bool practice = t>=11 && t<17;
            if (practice && (movementInput.Move.sqrMagnitude>.01f || movementInput.JumpPressed))
                practiced = true;
            if (t>=17 && !staged)
            {
                staged = true;
                if (!player.IsGrounded || Vector3.Distance(player.FootPosition,playerStart)>3)
                    player.TeleportAndReset(playerStart,playerFacing);
                ArrangeIntro();
            }
            bool escaping = t>=31.5f && t<38;
            player.enabled = t>=11 && t<24 || escaping;
            player.TutorialMove = null;
            if (practice && !practiced && t>=15)
            {
                player.TutorialMove = Vector2.up*.24f;
                if (!jumped) player.TutorialJump = jumped = true;
            }
            // Limit practice to the starting clearing. Never drive through a wall or off the set.
            var offset = Vector3.ProjectOnPlane(player.FootPosition-playerStart,Vector3.up);
            var input = movementInput.Move;
            var requested = introRight*input.x + introForward*input.y;
            if (offset.sqrMagnitude>9 && Vector3.Dot(requested,offset)>0)
                player.TutorialMove = Vector2.zero;
            if (t>=21 && t<24)
                player.TutorialMove = t<23 && offset.sqrMagnitude<9 ? Vector2.up*.16f : Vector2.zero;
            if (escaping && input.sqrMagnitude<.01f)
            {
                // Run back across the clearing, leaving the pursuer in view.
                player.TutorialMove = t<37 && offset.sqrMagnitude<16
                    ? Vector2.right * escapeSign * (t<34 ? .09f : .16f) : Vector2.zero;
            }
            if (t>=37 && t<38) player.TutorialMove = Vector2.zero;
        }

        private void StageCatch(float t, Vector3 feet)
        {
            if (!staged || caught) return;
            for (int i=0;i<flock.Count;i++)
            {
                var sheep=flock[i];
                var tr=sheep.Agent.transform;
                if (i==0 && t>=20.25f)
                {
                    var goal=feet+introForward*.18f;
                    tr.position=Vector3.Lerp(tr.position,goal,Mathf.Clamp01(Time.deltaTime/Mathf.Max(.001f,21-t)));
                    if (t>=21) tr.position=goal;
                    if (sheep.Animator) sheep.Animator.speed=1;
                }
                bool touch=IsTouching(sheep,tr.position,feet,playerCapsule.bounds.size.y,
                    playerCapsule.bounds.extents.x);
                sheep.PreviousPosition=tr.position;
                if (!touch && !(t>=21 && i==0)) continue;
                if (!IntroRound.TryCatch()) break;
                flock[i]=flock[0];
                flock[0]=sheep;
                sheep.Follows=true;
                if (sheep.Model) sheep.Model.sharedMaterial=teamModelMaterial;
                SetFollowerOutfit(sheep,true);
                caught=true;
                PlayContactFeedback(true,tr.position);
                break;
            }
            previousPlayerFeet=feet;
        }

        internal void ShowIntroScene(float t)
        {
            PracticeMovement(t);
            Vector3 feet = player.FootPosition;
            StageCatch(t,feet);
            var lead = flock[0];
            var tail = lead.Agent.transform;
            if (caught)
            {
                var heading=player.PlanarVelocity.sqrMagnitude>.02f ? player.PlanarVelocity.normalized : introForward;
                var goal = feet-heading*.84f+introRight*.27f;
                goal.y=introOrigin.y;
                if (t>=34) goal = chaseOrigin+introForward*Mathf.Min(4,(t-34)*2);
                tail.position = Vector3.MoveTowards(tail.position,goal,Time.deltaTime*player.SprintSpeed);
                tail.rotation = Quaternion.LookRotation(t>=34 ? introForward : heading);
                lead.ApplyRoleScale(0,Time.deltaTime);
                if (lead.Animator) lead.Animator.speed = t<24 || t>=31.5f && t<36 ? 1 : 0;
            }
            if(t>=26 && !turning)
            {
                turning=true;
                chaseOrigin=feet;
                escapeSign=Vector3.Dot(chaseOrigin-playerStart,introRight)>0 ? -1 : 1;
                for(int i=1;i<flock.Count;i++) turnFrom[i]=flock[i].Agent.transform.position;
            }
            if (turning && !angry)
            {
                // Drive the same threshold and warning as gameplay, on the shorter call timeline.
                long desired=(long)Mathf.Lerp(1000,SheepRound.RunThreshold,Mathf.InverseLerp(26,29.5f,t));
                if(desired>IntroRound.Darkness) IntroRound.ApplyPressure(desired-IntroRound.Darkness,0);
                float elapsed=SheepRound.WarningSeconds*Mathf.InverseLerp(29.5f,31.5f,t);
                IntroRound.Tick(elapsed-warningElapsed);
                warningElapsed=elapsed;
            }
            if (IntroRound.Side==Polarity.Chase && !angry)
            {
                angry = true;
                if (roomMusic) SelectRoomMusic(true);
                for (int i=1;i<flock.Count;i++)
                {
                    var sheep = flock[i];
                    if (sheep.Model) sheep.Model.sharedMaterial = chaseModelMaterial;
                    if (sheep.Animator) { sheep.Animator.speed = 1; sheep.Animator.Play(ShakeState,0,0); }
                }
            }
            if (t>=26 && t<40.5f)
            {
                for (int i=1;i<flock.Count;i++)
                {
                    var sheep=flock[i];
                    var tr = sheep.Agent.transform;
                    float side = (i%2==0 ? 1 : -1);
                    Vector3 start = chaseOrigin + introForward*(2+i*.45f)+introRight*(side*(1+i*.38f));
                    tr.position=Vector3.Lerp(turnFrom[i],start,Mathf.SmoothStep(0,1,(t-26)/1.5f));
                    if(angry)
                    {
                        float growth=Mathf.SmoothStep(0,1,(t-31.5f)/.45f);
                        sheep.ApplyRoleScale(growth,Time.deltaTime);
                        preyScaleWeight=growth;
                        UpdatePreyHorns(sheep);
                        preyScaleWeight=0;
                        if(sheep.Animator && t>=31.8f && sheep.AnimState!=RunState)
                        {
                            sheep.Animator.Play(RunState);
                            sheep.AnimState=RunState;
                        }
                        if(sheep.Animator) sheep.Animator.speed=t<37 ? 1 : 0;
                        float sign=escapeSign;
                        Vector3 behind=feet-introRight*sign;
                        Vector3 end = i==1 ? feet-introRight*sign*(.18f+Mathf.Clamp(t-34,0,1.5f))
                            : behind+introForward*(.45f+i*.42f)+introRight*side*.86f;
                        if(i==1) start=Vector3.Lerp(start,behind-introRight*sign*1.4f,Mathf.InverseLerp(31.8f,33,t));
                        tr.position=Vector3.Lerp(start,end,Mathf.InverseLerp(i==1?33:31.8f,34,t));
                        tr.position=new Vector3(tr.position.x,introOrigin.y,tr.position.z);
                    }
                    var toward=Vector3.ProjectOnPlane(feet-tr.position,Vector3.up);
                    if(toward.sqrMagnitude>.0001f)
                        tr.rotation = Quaternion.Slerp(Quaternion.LookRotation(introForward),
                            Quaternion.LookRotation(toward),Mathf.InverseLerp(27.5f,29,t));
                }
            }
            if (t>=34 && !dropped && IntroRound.TryTakeHit())
            {
                dropped = true;
                lead.Follows=false;
                SetFollowerOutfit(lead,false);
                if (lead.Model) lead.Model.sharedMaterial = wildModelMaterial;
                PlayContactFeedback(false,feet);
            }

            if (toyView) toyView.gameObject.SetActive(t>=44 && t<46.5f);
            if (toyModel) toyModel.gameObject.SetActive(t<44 || t>=46.5f);
            if (toyBase) UpdateToyBeacon(t>=40.5f && t<44);
            if (t>=52 && quilt)
            {
                var focus = quilt.transform.TransformPoint(-1.95f,1.23f,.48f);
                view.transform.position = focus + new Vector3(-3,2.6f,2);
                view.transform.LookAt(focus);
                if (roomMusic) roomMusic.volume = musicLevel*.25f;
            }
            else if (t>=40.5f && t<44 && toyBase)
            {
                var focus = toyBase.position+Vector3.up*.55f;
                var direction = (playerStart-toyBase.position).normalized;
                direction.y = .48f;
                view.transform.position = focus + direction.normalized*Mathf.SmoothStep(8,2.8f,(t-40.5f)/3);
                view.transform.LookAt(focus);
            }
            else if (t>=44 && t<46.5f && toyView)
            {
                var target = flock[2].Agent.transform;
                target.position = introOrigin + introForward*1.5f;
                view.transform.position = toyBase.position+Vector3.up*1.5f;
                view.transform.LookAt(target.position+Vector3.up*.36f);
                toyEntry=Mathf.Clamp01((t-44)*4);
                PoseToyView();
                if(t>=44.74f && !fired)
                {
                    fired=IntroRound.UseToyShot();
                    toyTrail.Clear();
                    toyBall.gameObject.SetActive(true);
                }
                float progress=Mathf.InverseLerp(44.74f,45.2f,t);
                toyBall.position=Vector3.Lerp(view.transform.position+view.transform.forward*.7f-view.transform.up*.15f,
                    target.position+Vector3.up*.36f,progress);
                if (t>=45.2f && !previewHit)
                {
                    previewHit = true;
                    toyBall.gameObject.SetActive(false);
                    IntroRound.ClearDarkSheep(1);
                    PlayContactFeedback(true,target.position);
                    target.gameObject.SetActive(false);
                }
            }
            else
            {
                if(toyBall) toyBall.gameObject.SetActive(false);
                orbit.SnapToTarget();
                if (t>=5.5f && t<11)
                {
                    view.fieldOfView = BaseFov+12*Mathf.Sin((t-5.5f)*Mathf.PI/5.5f);
                    view.transform.RotateAround(feet,Vector3.up,14*Mathf.Sin((t-5.5f)*Mathf.PI*2/5.5f));
                }
                else view.fieldOfView = BaseFov;
                if (t>=21.5f && t<40.5f)
                    view.transform.RotateAround(feet,Vector3.up,32*Mathf.Clamp01((t-21.5f)*2)*
                        (1-Mathf.InverseLerp(29.5f,31.5f,t)));
            }
        }

        internal void CloseIntro()
        {
            IntroRound=null;
            player.TutorialMove = null;
            player.TutorialJump = false;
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
