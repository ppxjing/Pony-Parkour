using UnityEngine;

using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float DryerStart = .8f, DryerStop = DryerStart + 5f, DryerExit = DryerStop + .5f;
        private Transform dryerModel, dryerOutlet, dryerRotor;
        private Material dryerWind;
        private AudioSource dryerSound;
        private const int FieldStart = 19;
        private const int FieldBands = 18;
        private const int FeatherStart = FieldStart + FieldBands;
        private readonly LineRenderer[] dryerLines = new LineRenderer[FeatherStart + 16];
        private float dryerAge, dryerPulse;
        private int dryerDirection = -1;
        private int WindAxis => dryerDirection % 2 == 0 ? 0 : 2;
        private int CrossAxis => 2 - WindAxis;
        private float DryerSign => dryerDirection < 2 ? 1f : -1f;
        private Vector3 WindAxisVector => WindAxis == 0 ? Vector3.right : Vector3.forward;
        private Vector3 DryerTiltAxis => Vector3.Cross(WindAxisVector * DryerSign, Vector3.up);
        private int dryerBudget, dryerWave, dryerLost;
        private float dryerScreenSide;
        private Quaternion dryerLean = Quaternion.identity;
        private float WindStrength => dryerModel ? Mathf.SmoothStep(0,1,(dryerAge-DryerStart)/.18f) *
            Mathf.SmoothStep(0,1,(DryerStop-dryerAge)/.35f) : 0;

        private void Update()
        {
            // Remove last frame's cosmetic lean before the motor turns the character.
            if (dryerLean == Quaternion.identity || !player || !player.GiftVisuals || Time.deltaTime <= 0) return;
            player.GiftVisuals.rotation = Quaternion.Inverse(dryerLean) * player.GiftVisuals.rotation;
            dryerLean = Quaternion.identity;
        }

        internal void PauseDryer(bool paused)
        {
            if (!dryerSound) return;
            if (paused) dryerSound.Pause();
            else dryerSound.UnPause();
        }
        private float DryerFocus => dryerModel ? Mathf.SmoothStep(0,1,dryerAge/.48f) *
            Mathf.SmoothStep(0,1,(DryerExit-dryerAge)/.5f) : 0;

        private float? carriedDryerAge;

        private void BuildDryer()
        {
            dryerAge = carriedDryerAge ?? 0f;
            if (!carriedDryerAge.HasValue) dryerDirection = (dryerDirection + 1) % 4;
            carriedDryerAge = null;
            dryerPulse = 0;
            if (dryerAge == 0) dryerBudget = dryerWave = dryerLost = 0;
            dryerModel = GiftRoot("Giant hair dryer");
            var body = Instantiate(Resources.Load<GameObject>("ToyDash/SalonDryer"), dryerModel, false).transform;
            dryerOutlet = body.Find("Outlet");
            dryerRotor = body.Find("Rotor");
            // Use authored landmarks so FBX axis conversions cannot reverse the jet.
            var basis = Quaternion.LookRotation(dryerOutlet.position - body.position, body.Find("Top").position - body.position);
            body.rotation = dryerModel.rotation * Quaternion.Inverse(basis);
            body.localScale *= 3.35f / Vector3.Distance(body.position, dryerOutlet.position);
            // Wind framing snaps the orbit yaw to 0 or 180.
            dryerScreenSide = view && view.transform.right.x < 0 ? DryerSign : -DryerSign;
            if (orbit) orbit.WindAlongDepth = WindAxis == 2;
            dryerSound = dryerModel.gameObject.AddComponent<AudioSource>();
            dryerSound.clip = Resources.Load<AudioClip>("ToyDash/DryerMotor");
            dryerSound.volume = .42f * HunterOrPrey.HunterSettings.Effects;
            dryerSound.Play();
            if (!dryerWind) dryerWind = new Material(Resources.Load<Shader>("ToyDash/DryerWind"));
            for (int i = 0; i < dryerLines.Length; i++)
            {
                var line = new GameObject(i == 0 ? "Pressure wave" : "Slipstream").AddComponent<LineRenderer>();
                line.transform.SetParent(dryerModel,false);
                line.sharedMaterial = dryerWind;
                line.useWorldSpace = true;
                line.positionCount = i == 0 ? 56 : i >= FeatherStart ? 7 : i <= 5 ? 60 : 32;
                line.loop = i == 0;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.widthCurve = i == 0 ? AnimationCurve.Constant(0,1,1) :
                    new AnimationCurve(new Keyframe(0,0),new Keyframe(.42f,1),new Keyframe(1,0));
                dryerLines[i] = line;
            }
        }

        private void ClearDryer(bool keepProgress = false)
        {
            // Round end removes the model before the next round resets action gifts.
            if (!keepProgress) carriedDryerAge = null;
            else if (dryerModel)
            {
                carriedDryerAge = dryerAge;
                actionWaiting[HairDryerSlot]++;
            }
            if (dryerModel)
            {
                // Restore hidden shell members too, including sheep removed by the final gust.
                for (int i=0; i<wool.Length; i++)
                    if (wool[i]) wool[i].localRotation = Quaternion.Inverse(inversePose[i]);
                Destroy(dryerModel.gameObject);
            }
            dryerModel = null;
            dryerSound = null;
            if (player && player.GiftVisuals)
                player.GiftVisuals.rotation = Quaternion.Inverse(dryerLean) * player.GiftVisuals.rotation;
            dryerLean = Quaternion.identity;
            dryerPulse = 0;
            if (orbit) orbit.WindFocus = 0;
        }

        private void TickHairDryer(float dt)
        {
            if (dt <= 0 || !roomFloorY.HasValue || usingClaw) return;
            if (!dryerModel)
            {
                if (actionWaiting[HairDryerSlot] == 0) return;
                bool resuming = carriedDryerAge.HasValue;
                BuildDryer();
                actionWaiting[HairDryerSlot]--;
                if (!resuming) GiftStarted?.Invoke(HairDryerSlot, 1);
            }
            float previous = dryerAge;
            dryerAge += dt;
            float wind = dryerAge - DryerStart;
            float active = Mathf.Max(0, Mathf.Min(dryerAge,DryerStop) - Mathf.Max(previous,DryerStart));
            if (orbit) orbit.WindFocus = DryerFocus;
            if (active > 0)
            {
                if (previous < DryerStart && orbit) orbit.ShakeForStomp();
                ScatterFlock(previous, wind, active);
            }
            if (dryerAge >= DryerExit)
            {
                ClearDryer();
                LiveMetrics.Current?.Done(HairDryerSlot, points: -dryerLost);
                actionDone[HairDryerSlot]++;
                return;
            }

            float arrive = Mathf.SmoothStep(1,0,dryerAge/.4f);
            float leave = Mathf.SmoothStep(0,1,(dryerAge-DryerStop)/.5f);
            float speed = Mathf.SmoothStep(0,1,(dryerAge-.32f)/.48f) * (1-leave);
            float recoil = Mathf.Max(0,1-Mathf.Abs(wind-.09f)*10);
            FrameDryer(arrive,leave,recoil);
            dryerRotor.Rotate(dryerModel.forward, 1260f*speed*dt, Space.World);
            DrawDryerWind(wind,speed);
        }

        internal bool TryGetDryerHud(out Vector2 center, out bool vertical, out float remaining)
        {
            vertical = WindAxis == 2;
            remaining = DryerExit - dryerAge;
            center = default;
            if (!dryerModel || !view) return false;
            Vector3 point = view.WorldToViewportPoint(dryerModel.position);
            center = point;
            return point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1;
        }

        private void FrameDryer(float arrive, float leave, float recoil)
        {
            if (!view) return;
            // The orbit camera has already shortened its boom for furniture this frame.
            // Keep the body inside the HUD margins even at the shortest camera distance.
            bool vertical = WindAxis == 2;
            float travel = .025f*recoil + .38f*(arrive+leave);
            if (!vertical && dryerScreenSide < 0) travel += .12f*(arrive+leave);
            float x = vertical ? .57f : .5f + dryerScreenSide * ((dryerScreenSide < 0 ? .18f : .29f) + travel);
            float y = (vertical ? .50f + dryerScreenSide*(.245f+travel) : .39f + .62f*(arrive+leave))
                + .009f*Mathf.Sin(6*dryerAge);
            float depth = Mathf.Clamp(view.WorldToViewportPoint(player.FootPosition).z*.7f, 1f, 10f);
            float halfHeight = Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float scalePerMeter = halfHeight*Mathf.Min(.098f, .067f*view.aspect);
            if (!vertical && dryerScreenSide < 0) scalePerMeter *= .76f;
            // Test the whole silhouette, including the lower grip, against scenery.
            Ray ray = view.ViewportPointToRay(new Vector3(x,y,0));
            float radius = scalePerMeter*depth*4.4f;
            float cosine = Vector3.Dot(ray.direction,view.transform.forward);
            if (Physics.SphereCast(ray, radius, out var hit, depth/cosine, view.cullingMask, QueryTriggerInteraction.Ignore))
                depth = Mathf.Min(depth, hit.distance*cosine);
            // A sphere cast misses obstacles already touching the starting sphere.
            if (Physics.Raycast(ray, out var wall, depth/cosine, view.cullingMask, QueryTriggerInteraction.Ignore))
                depth = wall.distance*cosine*.72f;
            depth = Mathf.Max(depth, view.nearClipPlane*2.5f, .65f);
            dryerModel.localScale = Vector3.one*(depth*scalePerMeter);
            dryerModel.position = view.ViewportToWorldPoint(new Vector3(x,y,depth));
            Vector3 aim = vertical
                ? -view.transform.up*dryerScreenSide - view.transform.right*.21f + view.transform.forward*.28f
                : -view.transform.right*dryerScreenSide + view.transform.up*.32f + view.transform.forward*.16f;
            dryerModel.rotation = Quaternion.LookRotation(aim, vertical ? view.transform.right : view.transform.up)
                * Quaternion.Euler(22*arrive-35*leave,0,45*arrive-60*leave);
        }

        private void DrawDryerWind(float time, float speed)
        {
            Vector3 mouth = dryerOutlet.position;
            Vector3 axis = dryerModel.forward;
            Vector3 side = dryerModel.right;
            Vector3 up = dryerModel.up;
            float scale = dryerModel.localScale.x;
            var ring = dryerLines[0];
            ring.enabled = time >= -.46f && time < .65f;
            if (ring.enabled)
            {
                float t = Mathf.Clamp01(time/.65f);
                float radius = Mathf.Sqrt(speed)*(1.08f+4.6f*t);
                ring.widthMultiplier = (.55f+t*.95f)*scale;
                ring.startColor = ring.endColor = new Color(.12f,.9f,1,speed*(1-t));
                for (int j = 0; j < ring.positionCount; j++)
                {
                    float a = j*Mathf.PI*2/ring.positionCount;
                    ring.SetPosition(j,mouth+scale*(axis*(.42f+14*t)+(side*Mathf.Cos(a)+up*Mathf.Sin(a))*radius));
                }
            }
            DrawRoomWind(time, speed);
            for (int i = 1; i < FieldStart; i++)
            {
                LineRenderer line = dryerLines[i];
                float phase = Mathf.Repeat(time*(1.2f+i%4*.15f)+i*.618f,1);
                float start = i <= 5 ? 0 : phase*.85f;
                float end = Mathf.Min(i <= 5 ? 1 : start+.26f, time*2.8f);
                line.enabled = end > start && speed > 0;
                if (!line.enabled) continue;
                float alpha = speed*(i <= 5 ? .82f : Mathf.Sin(phase*Mathf.PI));
                line.startColor = line.endColor = new Color(.32f,.91f,1,alpha);
                line.widthMultiplier = (i <= 5 ? 1.15f : .46f)*scale;
                for (int j = 0; j < line.positionCount; j++)
                {
                    float t = Mathf.Lerp(start,end,(float)j/(line.positionCount-1));
                    float a = i*2.4f+t*3.4f-time*3;
                    float spread = 3.4f*(1-Mathf.Exp(-5*t));
                    Vector3 point = mouth+scale*(axis*(t*19)+side*(spread*Mathf.Cos(a))
                        +up*(spread*.65f*Mathf.Sin(a)-1.35f*Mathf.Sin(t*2.8f)));
                    float floor = roomFloorY.Value+.24f*scale;
                    float height = point.y-floor;
                    point.y = Mathf.Lerp(point.y, floor+.5f*(height+Mathf.Sqrt(height*height+.8f*scale*scale)),
                        Mathf.SmoothStep(0,1,t*4));
                    if (ball && ball.gameObject.activeSelf) point += (ball.position - mouth - axis*scale*19f)*t*t;
                    line.SetPosition(j,point);
                }
            }
            for (int i = FeatherStart; i < dryerLines.Length; i++)
            {
                var feather = dryerLines[i];
                float phase = Mathf.Repeat(time*(.69f+i%4*.08f)+i*.618f,1);
                if (i < FeatherStart + 6 && dryerPulse > 0)
                {
                    // Curl six tapered gusts out from the impact instead of billboard particles.
                    feather.enabled = true;
                    float a = (i - FeatherStart) * Mathf.PI / 3;
                    feather.widthMultiplier = .24f * dryerPulse;
                    feather.startColor = feather.endColor = new Color(.6f,.95f,1,dryerPulse);
                    for (int j = 0; j < feather.positionCount; j++)
                    {
                        float u = j / 6f;
                        float r = radius*.7f + (1-dryerPulse)*1.8f + u*.94f;
                        float theta = a + u*.65f;
                        feather.SetPosition(j, (ball ? ball.position : player.FootPosition) + Vector3.up*.1f
                            + r*(DryerTiltAxis*Mathf.Cos(theta)+Vector3.up*Mathf.Sin(theta))
                            - WindAxisVector*DryerSign*(.2f+u*u));
                    }
                    continue;
                }
                feather.enabled = time > phase && time < 5f;
                if (!feather.enabled) continue;
                float angle = i*2.4f+time*6;
                Vector3 center = mouth+scale*(axis*(phase*17)+side*(Mathf.Sin(i*4f)*phase*5)
                    +up*(Mathf.Sin(angle)*.64f-phase*1.25f));
                Vector3 drift = axis*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                feather.widthMultiplier = .34f*scale;
                feather.startColor = feather.endColor = new Color(1,.95f,.83f,Mathf.Sin(phase*Mathf.PI));
                for (int j = 0; j < feather.positionCount; j++)
                {
                    float x = j/6f-.5f;
                    feather.SetPosition(j,center+scale*(drift*(x*.86f)+up*(x*x*.52f)));
                }
            }
        }

        // Anchor the crosswind to the floor, independent of the camera-following nozzle.
        private void DrawRoomWind(float time, float speed)
        {
            float strength = speed * Mathf.SmoothStep(0,1,time/.32f);
            for (int i = 0; i < FieldBands; i++)
            {
                var band = dryerLines[FieldStart+i];
                band.enabled = strength > 0;
                if (!band.enabled) continue;
                float lane = (i+.5f)/FieldBands;
                float cross = Mathf.Lerp(roomBounds.min[CrossAxis], roomBounds.max[CrossAxis], lane);
                bool low = i%3 == 0;
                float height = low ? .45f : 1.8f+Mathf.Repeat(i*1.73f,4f);
                float pulse = .75f+.25f*Mathf.Sin(time*5+i*2.4f);
                band.widthMultiplier = low ? 1.1f : 2.8f;
                band.startColor = band.endColor = new Color(.56f,.94f,1,
                    strength*pulse*(low ? .5f : .29f));
                for (int j = 0; j < band.positionCount; j++)
                {
                    float t = (float)j/(band.positionCount-1);
                    float x = roomBounds.center[WindAxis]+DryerSign*(2*t-1)*roomBounds.extents[WindAxis];
                    float wave = DryerSign*x*.42f-time*7+i*2.4f;
                    float y = roomFloorY.Value+height+Mathf.Sin(wave)*(low ? .22f : .75f);
                    Vector3 point = Vector3.up * y;
                    point[WindAxis] = x;
                    point[CrossAxis] = cross + .55f*Mathf.Cos(wave);
                    band.SetPosition(j,point);
                }
            }
        }

        private const int DryerLimit = 30, DryerWaves = 10;
        private readonly LooseWool[] airborne = new LooseWool[DryerLimit];

        // Rock around the ground contact without feeding the offset into player movement.
        private void RockFlockInWind()
        {
            if (!dryerModel || !view || dryerAge <= DryerStart) return;
            float t = dryerAge - DryerStart;
            float tail = Mathf.Max(0, dryerAge - DryerStop);
            float envelope = Mathf.SmoothStep(0,1,t/.17f) * Mathf.SmoothStep(1,0,tail/.5f);
            // Rapid reversals with slower, irregular gusts and a short settling tail.
            float phase = t * 9f * 2f * Mathf.PI + .65f*Mathf.Sin(t*13f) + .31f*Mathf.Sin(t*21f);
            float gust = envelope * (.82f + .12f*Mathf.Sin(t*11f) + .06f*Mathf.Sin(t*17f));
            float swing = (.105f*Mathf.Sin(phase) + .021f*Mathf.Sin(t*87f)) * gust;
            var right = Vector3.ProjectOnPlane(view.transform.right,Vector3.up).normalized;
            // Nearby sheep flutter together, with a phase delay across the shell.
            Vector3 localRight = ball.InverseTransformDirection(right);
            Vector3 localUp = ball.InverseTransformDirection(Vector3.up);
            Vector3 axis = Vector3.Cross(localUp,localRight);
            for (int i=0; i<visibleWool; i++)
            {
                float height = Vector3.Dot(surface[i],localUp);
                float delay = 5f*Vector3.Dot(surface[i],localRight)*dryerScreenSide + 3f*height;
                float ripple = Mathf.Sin(t*76f + delay + .55f*Mathf.Sin(i*1.7f) + .45f*Mathf.Sin(t*18f));
                float flutter = (12f*ripple + 4f*Mathf.Sin(t*89f + i*2.4f))*gust;
                wool[i].localRotation = Quaternion.AngleAxis(flutter*Mathf.SmoothStep(0,1,(height+.8f)*2f),axis)
                    * Quaternion.Inverse(inversePose[i]);
            }
            float angle = -dryerScreenSide*swing;
            palmSquash.rotation = Quaternion.AngleAxis(angle*Mathf.Rad2Deg, Vector3.Cross(Vector3.up,right));
            // Compress slightly on each gust, then restore the contact height as the ball tips.
            float squeeze = .045f*dryerPulse*envelope;
            palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                new Vector3(1+squeeze*.5f,1-squeeze,1+squeeze*.5f));
            palmSquash.position += Vector3.up*(radius*(1-Mathf.Cos(angle)));
        }

        private void ScatterFlock(float previous, float wind, float dt)
        {
            if (player.GiftVisuals && !player.IsSlipping)
            {
                dryerLean = Quaternion.AngleAxis(WindStrength*(21+4*Mathf.Sin(15*dryerAge)),DryerTiltAxis);
                player.GiftVisuals.rotation = dryerLean * player.GiftVisuals.rotation;
            }
            dryerPulse = Mathf.MoveTowards(dryerPulse,0,dt*3);
            if (previous < DryerStart)
                dryerBudget = Mathf.Min(DryerLimit, Mathf.Max(0, Round.SheepCount));

            while (dryerWave < DryerWaves && wind >= dryerWave*((DryerStop-DryerStart)/DryerWaves))
            {
                int from = Mathf.CeilToInt(dryerBudget*dryerWave/(float)DryerWaves);
                dryerWave++;
                int amount = Mathf.Min(Mathf.CeilToInt(dryerBudget*dryerWave/(float)DryerWaves)-from,
                    Mathf.Max(0, Round.SheepCount));
                if (amount <= 0 || !ball || !ball.gameObject.activeSelf) continue;
                Round.PenalizeGiftHit(amount);
                suppressWolfBurst = true;
                dryerPulse = 1;
                // Follow the on-screen nozzle even while the orbit camera is turning.
                Vector3 windDir = WindAxisVector * DryerSign;
                if (view)
                {
                    var axis = WindAxis == 0 ? view.transform.right : view.transform.forward;
                    var flat = Vector3.ProjectOnPlane(axis, Vector3.up);
                    if (flat.sqrMagnitude > .001f) windDir = -dryerScreenSide * flat.normalized;
                }
                for (int i=0; i<amount; i++)
                {
                    ref var bit = ref airborne[dryerLost++];
                    if (!bit.Part) bit.Part = ShellPart(transform);
                    // Spread each trio across the crown, with the middle sheep rising highest.
                    float lane = i - (amount-1)*.5f;
                    var across = Vector3.Cross(windDir,Vector3.up);
                    var outward = (Vector3.up + windDir*Random.Range(.12f,.36f)
                        + across*(lane*.55f + Random.Range(-.08f,.08f))).normalized;
                    bit.Origin = ball.position + outward*radius;
                    bit.Part.rotation = Quaternion.FromToRotation(Vector3.up,outward)
                        * Quaternion.LookRotation(windDir);
                    // Gravity is 18 units/s². Compensate for the lower starting points on large balls.
                    float rise = radius*(1f-outward.y) + Random.Range(.60f,.80f) - .16f*Mathf.Abs(lane);
                    bit.Travel = windDir*Random.Range(4.5f,6f) + across*(lane*.32f)
                        + Vector3.up*Mathf.Sqrt(36f*rise);
                    bit.Age = 0;
                    bit.Part.position = bit.Origin;
                    bit.Part.localScale = Vector3.one*unitSize;
                    bit.Part.gameObject.SetActive(true);
                }
            }
        }

        private void TickAirborneSheep(float dt)
        {
            if (!roomFloorY.HasValue) return;
            for (int i=0; i<airborne.Length; i++)
            {
                ref var bit = ref airborne[i];
                if (!bit.Part || !bit.Part.gameObject.activeSelf) continue;
                bit.Age += dt;
                var pos = bit.Origin + bit.Travel*bit.Age - Vector3.up*(9f*bit.Age*bit.Age);
                pos.x = Mathf.Clamp(pos.x,roomBounds.min.x,roomBounds.max.x);
                pos.z = Mathf.Clamp(pos.z,roomBounds.min.z,roomBounds.max.z);
                bit.Part.position = pos;
                bit.Part.Rotate(Vector3.Cross(bit.Travel, Vector3.up).normalized, (220+i%5*57)*dt, Space.World);
                if (pos.y <= roomFloorY.Value + sheepExtent*.65f && bit.Age > .34f)
                    bit.Part.gameObject.SetActive(false);
            }
        }
    }
}
