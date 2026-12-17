using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        Material arenaInk;
        Transform arenaDial;
        readonly Transform[] sweepers = new Transform[4];
        ParticleSystem sparks;
        Light flashLamp;
        float hitPulse;

        void BuildVacuumStage()
        {
            vacuumLineMaterial = new Material(Shader.Find("Sprites/Default"));
            arenaInk = new Material(Resources.Load<Shader>("ToyDash/VacuumRing"));
            arenaDial = VacuumPart(vacuumRoot, PrimitiveType.Quad, Vector3.one, Vector3.zero, Color.white);
            arenaDial.localRotation = Quaternion.Euler(90,0,0);
            arenaDial.GetComponent<Renderer>().sharedMaterial = arenaInk;

            var burst = new GameObject("Contact sparks");
            burst.transform.SetParent(vacuumRoot,false);
            sparks = burst.AddComponent<ParticleSystem>();
            sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.21f,.62f);
            main.maxParticles = 1100;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f*discSize,8.7f*discSize);
            main.startSize = new ParticleSystem.MinMaxCurve(.028f*discSize,.085f*discSize);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1,.43f,.02f),Color.yellow);
            main.gravityModifier = .62f;
            var emission = sparks.emission;
            emission.enabled = false;
            burst.transform.localRotation = Quaternion.Euler(-90,0,0);
            var shape = sparks.shape;
            shape.angle = 77;
            shape.radius = .04f;
            var renderer = burst.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = vacuumLineMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3.5f;
            renderer.velocityScale = .038f;
            flashLamp = burst.AddComponent<Light>();
            flashLamp.color = new Color(1,.64f,.18f);
            flashLamp.range = discSize*2;
            flashLamp.intensity = 0;
        }

        void DetailDisc(Transform body, Color color, int first)
        {
            var ivory = new Color(.93f,.97f,1);
            Transform Piece(Transform parent, PrimitiveType type, Vector3 size, Vector3 pos, Color tint)
                => VacuumPart(parent,type,size*discSize,pos*discSize,tint);
            Piece(body,PrimitiveType.Cylinder,new(.91f,.015f,.91f),new(0,.284f,0),Color.Lerp(color,Color.white,.16f));
            Piece(body,PrimitiveType.Cylinder,new(.22f,.009f,.22f),new(0,.343f,-.26f),ivory);
            for (int j=-4;j<=4;j++)
            {
                var turn = Quaternion.Euler(0,j*7,0);
                var led = Piece(body,PrimitiveType.Cube,new(.063f,.033f,.018f),turn*new Vector3(0,.132f,.5f),ivory);
                led.localRotation = turn;
                led.GetComponent<Renderer>().sharedMaterial = vacuumLineMaterial;
            }
            for (int i=0;i<2;i++)
            {
                float side = i*2-1;
                var brush = Piece(body,PrimitiveType.Cylinder,new(.1f,.023f,.1f),new(side*.335f,.04f,.29f),Color.black);
                brush.name = "Brush motor";
                var hub = new GameObject("Side brush").transform;
                hub.SetParent(body,false);
                hub.position = brush.position;
                sweepers[first+i] = hub;
                for (int j=0;j<3;j++)
                {
                    var turn = Quaternion.Euler(0,120*j,0);
                    Piece(hub,PrimitiveType.Cube,new(.052f,.02f,.17f),turn*Vector3.forward*.1f,Color.gray).localRotation = turn;
                }
                var tail = new GameObject("Light ribbon").transform;
                tail.SetParent(body,false);
                tail.localPosition = new Vector3(side*.29f,.065f,-.31f)*discSize;
                var trail = tail.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial = vacuumLineMaterial;
                trail.time = .21f;
                trail.minVertexDistance = discSize*.025f;
                trail.startWidth = .077f*discSize;
                trail.endWidth = 0;
                trail.startColor = Color.Lerp(color,Color.white,.4f);
                trail.endColor = new Color(color.r,color.g,color.b,0);
            }
            var lamp = new GameObject("Spot").AddComponent<Light>();
            lamp.transform.SetParent(body,false);
            lamp.transform.localPosition = Vector3.up*discSize*2.5f;
            lamp.transform.localRotation = Quaternion.Euler(90,0,0);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 56;
            lamp.intensity = 2.3f;
            lamp.range = 4*discSize;
            lamp.color = Color.Lerp(color,Color.white,.36f);
        }

        void VacuumImpact(Vector3 point,float strength)
        {
            cheerAge = 0;
            if (crowdCheer) feedbackAudio.PlayOneShot(crowdCheer,vacuumSeconds<=3 ? .55f : strength>.99f ? .4f : .26f);
            hitPulse = strength;
            sparks.transform.position = point+Vector3.up*discSize*.42f;
            sparks.Emit(Mathf.RoundToInt(160*strength));
            feedbackAudio.PlayOneShot(crash,.24f+strength*.22f,2,Mathf.Lerp(1.18f,.82f,strength));
        }

        const float ResultCardTime = 2.45f, ResultTail = 1.65f;
        float VerdictHold => timedOut ? ResultCardTime+.55f : .48f;
        const float BlastDuration = 1.04f;
        const float KnockoutDuration = .855f+BlastDuration+ResultTail;
        Material blastInk;
        AudioClip vacuumBoom;
        Vector3 blastPoint;
        bool launched, landed;
        LineRenderer impactWave;
        readonly Transform[] knockoutStars = new Transform[9];

        void LaunchVacuum()
        {
            launched = true;
            if (rider) rider.VacuumWin = winner == hostDisc;
            VacuumImpact(exitPoint,1.45f);
            if (loser==viewerDisc)
                for(int i=0;i<8;i+=2) ShedArmor(i);
            foreach (var trail in loser.GetComponentsInChildren<TrailRenderer>())
            {
                trail.time = .38f;
                trail.startWidth = .16f*discSize;
                trail.startColor = loser == hostDisc ? new Color(.18f,.94f,1) : new Color(1,.55f,.06f);
            }
            impactWave = new GameObject("Knockout wave").AddComponent<LineRenderer>();
            impactWave.transform.SetParent(vacuumRoot,false);
            impactWave.sharedMaterial = vacuumLineMaterial;
            impactWave.useWorldSpace = false;
            impactWave.loop = true;
            impactWave.positionCount = 64;
            for (int i=0;i<64;i++)
                impactWave.SetPosition(i,Quaternion.Euler(0,i*360f/64,0)*Vector3.forward);
            for (int i=0;i<knockoutStars.Length;i++)
            {
                var star = new GameObject("Impact star").AddComponent<LineRenderer>();
                star.transform.SetParent(vacuumRoot,false);
                star.useWorldSpace = false;
                star.sharedMaterial = vacuumLineMaterial;
                star.loop = true;
                star.numCornerVertices = 3;
                star.positionCount = 10;
                star.widthMultiplier = .037f*discSize;
                star.startColor = star.endColor = i%3 == 0 ? Color.white : new Color(1,.75f,.07f);
                for (int j=0;j<10;j++)
                    star.SetPosition(j,Quaternion.Euler(0,0,j*36)*Vector3.up*discSize*(j%2==0 ? .125f : .053f));
                knockoutStars[i] = star.transform;
            }
        }

        void AnimateKnockout(float dt)
        {
            float elapsed = KnockoutDuration-vacuumResultTime;
            if (elapsed < 0) return;
            if (!launched) LaunchVacuum();
            // Brief contact hold, then a high tumbling arc and one short rebound.
            float flight = Mathf.Clamp01((elapsed-.075f)/.78f);
            float bounce = Mathf.Clamp01((elapsed-.855f)/.34f);
            float height = 9.6f*flight*(1-flight)+1.36f*bounce*(1-bounce);
            // Land just outside the ring, before the bedroom ramp. Overshoot only while airborne.
            float travel = Mathf.Max(0,arenaRadius+discSize*.2f-Vector3.Distance(exitPoint,vacuumRoot.position));
            float arc = Mathf.Sin(flight*Mathf.PI)*discSize*.65f;
            var axis = Vector3.Cross(Vector3.up,exitDirection);
            loser.position = exitPoint+exitDirection*(travel*flight+arc+.06f*discSize*bounce)+Vector3.up*(height*discSize);
            loser.rotation = Quaternion.AngleAxis(720*flight+24*Mathf.Sin(bounce*Mathf.PI),axis)*exitRotation;
            winner.Rotate(0,dt*320,0);
            if (!landed && flight>=1)
            {
                landed = true;
                blastPoint = exitPoint+exitDirection*travel+Vector3.up*(discSize*.2f);
                VacuumImpact(exitPoint+exitDirection*travel,1.25f);
                if (vacuumBoom) feedbackAudio.PlayOneShot(vacuumBoom,.86f,2);
                HideForVacuum(loser);
                if (loser == hostDisc) HideForVacuum(player.transform);
            }
            float wave = Mathf.Clamp01((landed ? elapsed-.855f : elapsed)/.39f);
            impactWave.transform.position = (landed ? exitPoint+exitDirection*travel : exitPoint)+Vector3.up*.06f;
            impactWave.transform.localScale = Vector3.one*discSize*(.28f+1.6f*wave);
            impactWave.widthMultiplier = discSize*.105f*(1-wave);
            impactWave.startColor = impactWave.endColor = new Color(1,.69f,.12f,1-wave);
            for (int i=0;i<knockoutStars.Length;i++)
            {
                var star = knockoutStars[i];
                float angle = 360f*i/knockoutStars.Length+elapsed*165;
                var radial = Quaternion.AngleAxis(angle,view.transform.forward)*view.transform.right;
                float radius = .69f+.45f*Mathf.Sin(flight*Mathf.PI)+.16f*(i%3);
                star.position = loser.position+Vector3.up*.4f*discSize+radial*radius*discSize;
                star.rotation = view.transform.rotation*Quaternion.Euler(0,0,angle*2);
                star.localScale = Vector3.one*Mathf.Clamp01((vacuumResultTime-BlastDuration-ResultTail)*6);
            }
            if (loser == hostDisc)
            {
                float lift = Mathf.Sin(flight*Mathf.PI);
                player.transform.SetPositionAndRotation(hostDisc.position+riderOffset+Vector3.up*discSize*(.3f+.58f*lift),
                    Quaternion.AngleAxis(-62*lift,axis)*exitRotation);
            }
            else SeatRider(Mathf.Abs(Mathf.Sin(flight*Mathf.PI*2))*.46f);
        }

        readonly Transform[] cheeringSheep = new Transform[38];
        float cheerAge;

        void BuildCheeringSection()
        {
            cheerAge = 1;
            if (!sheepModel || !wildModelMaterial) return;
            // Cosmetic copies only. The live flock retains its AI and score state.
            for (int i=0;i<cheeringSheep.Length;i++)
            {
                var seat = new GameObject("Duel fan").transform;
                seat.SetParent(vacuumRoot,false);
                var model = Instantiate(sheepModel,seat,false);
                var wool = model.GetComponentInChildren<Renderer>();
                if (!wool) continue;
                wool.sharedMaterial = wildModelMaterial;
                var bounds = wool.bounds;
                float size = discSize*(.84f+.09f*Mathf.Sin(i*7));
                float scale = size/Mathf.Max(.001f,bounds.size.y);
                model.transform.localScale *= scale;
                model.transform.localPosition = seat.InverseTransformVector(seat.position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z))*scale;
                var animator = model.GetComponentInChildren<Animator>();
                if (animator) animator.enabled = false;
                float angle = (i+.5f)*360/cheeringSheep.Length;
                var radial = Quaternion.Euler(0,angle,0)*Vector3.forward;
                seat.localPosition = radial*(arenaRadius+discSize*1.18f);
                seat.localRotation = Quaternion.LookRotation(-radial);
                if (i%2 == 0)
                {
                    Color team = radial.x < 0 ? new Color(.04f,.55f,1) : new Color(1,.29f,.025f);
                    VacuumPart(seat,PrimitiveType.Cube,new Vector3(.045f,.98f,.045f)*discSize,
                        new Vector3(.45f,.67f,0)*discSize,Color.white);
                    VacuumPart(seat,PrimitiveType.Cube,new Vector3(.43f,.33f,.05f)*discSize,
                        new Vector3(.65f,1,0)*discSize,team);
                }
                cheeringSheep[i] = seat;
                if (i == 0 && SystemInfo.supportsInstancing)
                    vacuumRoot.gameObject.AddComponent<VacuumStands>().Build(view,seat,wool,discSize,arenaRadius);
            }
        }

        void CheerForDuel(float dt)
        {
            cheerAge += dt;
            float launch = timedOut ? 0 : VerdictHold;
            float celebration = vacuumResult == null ? -1 : VerdictHold+(timedOut ? 0 : KnockoutDuration)-vacuumResultTime;
            if (vacuumRoot.TryGetComponent<VacuumStands>(out var stands))
                stands.SetBeat(duelAge,cheerAge,celebration,launch);
            float entry = Mathf.SmoothStep(0,1,(duelAge-.27f)/.42f);
            for (int i=0;i<cheeringSheep.Length;i++)
            {
                var seat = cheeringSheep[i];
                if (!seat) continue;
                float phase = duelAge*9+i*.82f;
                float wave = Mathf.Clamp01((cheerAge-.035f*(i%4))/.48f);
                float leap = 4*wave*(1-wave);
                float hop = Mathf.Max(0,Mathf.Sin(phase))*.14f+leap*.54f;
                float pitch = -leap*17, roll = Mathf.Sin(phase)*10;
                VacuumStands.Celebrate(i,0,celebration,launch,ref hop,ref pitch,ref roll,out float squash);
                var pos = seat.localPosition;
                pos.y = discSize*(.04f+hop);
                seat.localPosition = pos;
                seat.localScale = new Vector3(1+squash*.5f,1-squash,1+squash*.5f)*entry;
                seat.localRotation = Quaternion.LookRotation(new Vector3(-pos.x,0,-pos.z))*Quaternion.Euler(pitch,0,roll);
            }
        }

        void ShowStage(float dt)
        {
            float unfold = Mathf.SmoothStep(.04f,1,duelAge/.7f);
            UpdateInferno(unfold,dt);
            CheerForDuel(dt);
            arenaDial.localScale = Vector3.one*(arenaRadius*2.4f*unfold);
            arenaInk.SetFloat("_Power",Mathf.Clamp01(duelAge*4)*Mathf.Clamp01(vacuumResultTime*4));
            arenaInk.SetFloat("_Age",duelAge);
            arenaInk.SetVector("_Guides",new Vector4(
                duelAge>=VacuumStart && vacuumResult == null && ShowEdgeDistance(hostMargin) ? 1 : 0,
                duelAge>=VacuumStart && vacuumResult == null && ShowEdgeDistance(viewerMargin) ? 1 : 0));
            arenaInk.SetVector("_Host",new Vector4(hostDisc.localPosition.x,hostDisc.localPosition.z)/arenaRadius);
            arenaInk.SetVector("_Viewer",new Vector4(viewerDisc.localPosition.x,viewerDisc.localPosition.z)/arenaRadius);
            foreach (var brush in sweepers) brush.Rotate(0,dt*880,0);
            flashLamp.intensity = hitPulse*5;
            hitPulse = Mathf.MoveTowards(hitPulse,0,dt*5);
            float halfAngle = view.fieldOfView*Mathf.Deg2Rad*.5f;
            float fit = Mathf.Atan(Mathf.Tan(halfAngle)*Mathf.Min(1,view.aspect));
            float distance = arenaRadius*1.235f/Mathf.Sin(fit);
            float elapsed = KnockoutDuration-vacuumResultTime;
            float finish = loser ? Mathf.SmoothStep(0,1,elapsed/.32f) : 0;
            Vector3 focus = vacuumRoot.position;
            if (loser)
                focus = Vector3.Lerp(focus,Vector3.Lerp(loser.position,winner.position,.19f)+Vector3.up*.35f*discSize,finish);
            if (firstDuel && duelAge<MovePromptAt)
            {
                float close = 1-Mathf.SmoothStep(0,1,(duelAge-.65f)/(MovePromptAt-.65f));
                focus = Vector3.Lerp(focus,hostDisc.position+Vector3.up*.55f*discSize,close);
                distance *= 1-.64f*close;
            }
            var offset = new Vector3(0,1,-.77f-.16f*finish).normalized;
            view.transform.position = focus+vacuumRoot.rotation*offset*distance*(1-.39f*finish);
            view.transform.LookAt(focus);
            view.transform.position += view.transform.right*(Mathf.Sin(duelAge*114)*discSize*(loser ? .105f : .045f)*hitPulse);
        }
    }
}
