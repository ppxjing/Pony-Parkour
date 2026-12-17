using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Transform sprayer, sprayerHand, waterMuzzle, waterJet;
        private Animator sprayerRig;
        private AnimationClip sprayerPose;
        private Material waterFlash;
        private AudioClip waterShot, waterHit;
        private SheepHud waterHud;
        private const float WaterShotInterval = .18f;
        private float lastWaterShot = float.NegativeInfinity;
        private float movementSpread, shotSpread;
        private float waterHitTime = float.NegativeInfinity;
        private const float MaxShotSpread = 6.5f;
        private int waterTriggerFrame = -2;

        // Half-angle in degrees. The sight and the projectile sample the same cone.
        private float WaterSpread => Mathf.Min(8f, movementSpread + shotSpread);

        private void RecoverWaterAim(float dt)
        {
            float speed = Mathf.Clamp01(player.PlanarVelocity.magnitude / Mathf.Max(.1f, player.MoveSpeed));
            float moving = player.IsGrounded ? speed * (player.IsSprinting ? 1.65f : .85f) : 2.2f;
            movementSpread = Mathf.MoveTowards(movementSpread, moving,
                dt * (moving > movementSpread ? 16f : 8f));
            // Sustained fire keeps the full bloom between shots. Release to steady the gun.
            if (waterTriggerFrame == Time.frameCount-1 && Mouse.current?.leftButton.isPressed == true &&
                (!introPractice || introWaterHit < 0)) return;
            float recovery = Mathf.Clamp(Time.time - lastWaterShot - .09f, 0f, dt);
            shotSpread = Mathf.MoveTowards(shotSpread, 0f, recovery * 10f);
        }

        private Ray WaterAimRay()
        {
            var ray = view.ViewportPointToRay(new Vector3(.5f,.5f,0));
            if (WaterSpread <= 0) return ray;
            Vector2 offset = Random.insideUnitCircle * Mathf.Tan(WaterSpread * Mathf.Deg2Rad);
            ray.direction = (ray.direction + view.transform.right * offset.x + view.transform.up * offset.y).normalized;
            return ray;
        }

        private void HideWaterGun()
        {
            lastWaterShot = float.NegativeInfinity;
            waterTriggerFrame = -2;
            waterHitTime = float.NegativeInfinity;
            movementSpread = shotSpread = 0;
            if (orbit) orbit.WaterAim = false;
            if (player) player.SetWaterAim(false);
            if (sprayer && sprayer.gameObject.activeSelf) sprayer.gameObject.SetActive(false);
        }

        private void PoseWaterGun(bool equipped)
        {
            if (!equipped) { HideWaterGun(); return; }
            if (!sprayerHand)
            {
                var rider = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
                if (!rider) return;
                sprayerRig = rider.GetComponentInChildren<Animator>();
                if (!sprayerRig) return;
                foreach (var bone in sprayerRig.GetComponentsInChildren<Transform>())
                    if (bone.name == "mixamorig_RightHand") { sprayerHand = bone; break; }
                if (!sprayerHand) return;
            }
            if (!sprayer)
            {
                sprayerPose = Resources.Load<AnimationClip>("ToyDash/CloudSprayerHold");
                sprayer = Instantiate(Resources.Load<GameObject>("ToyDash/CloudSprayer"),transform).transform;
                waterMuzzle = sprayer.Find("Grip/Muzzle");
                EnsureGiftMaterials();
                waterFlash = new Material(lightImpact) { color = Color.white };
                waterJet = Mark(transform,PrimitiveType.Sphere,Vector3.zero,Vector3.one,lightImpact);
                waterJet.gameObject.SetActive(false);
                waterShot = WaterSound(false);
                waterHit = WaterSound(true);
            }
            // Only the right arm and fingers have curves. Keep the locomotion on the other bones.
            bool aiming = (Round.Status == RoundStatus.Playing || introHolding) && view && orbit;
            player.SetWaterAim(aiming);
            if (orbit) orbit.WaterAim = aiming;
            sprayerPose.SampleAnimation(sprayerRig.gameObject,0);
            if (player.WaterAiming)
            {
                // Rotate the posed arm as a unit, keeping the fingers wrapped around the grip.
                var arm = sprayerHand.parent.parent;
                var barrel = sprayerHand.rotation * waterMuzzle.parent.localRotation * waterMuzzle.localRotation * Vector3.forward;
                var correction = Quaternion.FromToRotation(barrel,view.transform.forward);
                arm.rotation = correction * arm.rotation;
            }
            PoseWaterRecoil(Time.time-lastWaterShot);
            sprayer.gameObject.SetActive(true);
            sprayer.localScale = sprayerHand.lossyScale / transform.lossyScale.x;
            RecoverWaterAim(Time.deltaTime);
        }

        private void PoseWaterRecoil(float age)
        {
            // The hold clip restores these joints each frame, even mid-stride.
            if (age < WaterShotInterval && player.WaterAiming)
            {
                const float peak = .035f;
                float kick = age < peak ? Mathf.SmoothStep(.55f,1f,age/peak)
                    : Mathf.SmoothStep(1f,0f,(age-peak)/(WaterShotInterval-peak));
                Vector3 axis = view.transform.right;
                var elbow = sprayerHand.parent;
                elbow.parent.Rotate(axis, 12f*kick, Space.World);
                elbow.Rotate(axis, -21f*kick, Space.World);
                sprayerHand.Rotate(axis, -4f*kick, Space.World);
            }
            // Follow the hand outside the character hierarchy so shadow clones don't inherit the gun.
            sprayer.SetPositionAndRotation(sprayerHand.position,sprayerHand.rotation);
        }

        private static AudioClip WaterSound(bool hit)
        {
            // A short pump chirp and a lower, bubbling impact under a burst of spray.
            var clip = hit ? MakeContactSound("Splash",180,640,.24f) : MakeContactSound("Squirt",1150,330,.15f);
            var samples = new float[clip.samples];
            clip.GetData(samples,0);
            var noise = new System.Random(hit ? 13 : 7);
            float filtered=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/samples.Length;
                filtered=Mathf.Lerp(filtered,(float)noise.NextDouble()*2-1,hit ? .32f : .65f);
                float spray=filtered*Mathf.Min(1,t*75)*(1-t);
                float bubble=hit ? Mathf.Sin(210*t+85*t*t)*Mathf.Sin(Mathf.PI*t)*.24f : 0;
                samples[i]=samples[i]*.72f+spray*.55f+bubble;
            }
            clip.SetData(samples,0);
            return clip;
        }

        private void TickWaterGun(bool prey)
        {
            PoseWaterGun(prey && player.enabled && !toySeated && !usingClaw && !dryerModel &&
                !disco && !ParcelFreezesFlock && !player.RocketEquipped && !TryGetBlasterState(out _,out _));
            TryFireWaterGun();
        }

        private void TryFireWaterGun()
        {
            if (!sprayer || !sprayer.gameObject.activeSelf || !view || !orbit || !orbit.RocketClickAllowed ||
                Mouse.current == null) return;
            var trigger = Mouse.current.leftButton;
            // Require a fresh press after a menu, cursor capture or weapon switch.
            if (!trigger.wasPressedThisFrame && (!trigger.isPressed || waterTriggerFrame != Time.frameCount-1)) return;
            waterTriggerFrame = Time.frameCount;
            if (Time.time-lastWaterShot < WaterShotInterval) return;
            FireWaterGun(WaterAimRay());
        }

        private float WaterRange(Ray ray,float limit)
        {
            int count = Physics.RaycastNonAlloc(ray,sightHits,limit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i=0;i<count;i++)
            {
                var hit = sightHits[i];
                if (hit.collider != playerCapsule && !hit.transform.IsChildOf(player.transform))
                    limit = Mathf.Min(limit,hit.distance);
            }
            return limit;
        }

        private void FireWaterGun(Ray ray)
        {
            float distance = WaterRange(ray,70);
            Sheep target = null;
            foreach (var sheep in flock)
            {
                if (!sheep.Model || !sheep.Visual.gameObject.activeInHierarchy || sheep.Boosted ||
                    sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing ||
                    driftingFlock.ContainsKey(sheep) || clawLocks.Contains(sheep)) continue;
                var bounds = sheep.Model.bounds;
                bounds.Expand(.09f);
                if (!bounds.IntersectRay(ray,out float enter) || enter >= distance) continue;
                distance = enter;
                target = sheep;
            }
            Vector3 from = waterMuzzle.position, delta = ray.GetPoint(distance)-from;
            var jet = new Ray(from,delta.normalized);
            float reach = WaterRange(jet,delta.magnitude);
            Vector3 at = jet.GetPoint(reach);
            // Resolve the shot before moving the barrel. Misses kick just like hits.
            lastWaterShot = Time.time;
            shotSpread = Mathf.Min(MaxShotSpread,shotSpread + .95f + .12f * shotSpread);
            orbit.KickWaterAim(.72f + .28f * Mathf.Min(shotSpread,2.35f));
            PoseWaterRecoil(0);
            feedbackAudio.PlayOneShot(waterShot,.45f);
            StartCoroutine(SprayWater(waterMuzzle.position,at));
            if (target == null || reach+.01f < delta.magnitude) return;

            waterHitTime = Time.time;
            var screen = view.WorldToScreenPoint(target.Model.bounds.center);
            var visual = target.Visual;
            visual.SetParent(transform,true);
            if (target.Animator) target.Animator.enabled = false;
            RemoveGiftSheep(target);
            var round=IntroRound ?? Round;
            round.ClearDarkSheep(1);
            round.ApplyPressure(0,SheepRound.WaterGunPoints);
            if (introPractice) introWaterHit=Time.time;
            ShowWeaponPressure(screen,SheepRound.WaterGunPoints);
            feedbackAudio.PlayOneShot(waterHit,.58f,2);
            StartCoroutine(FlipWaterSheep(visual,target.Model,jet.direction));
        }

        private void ShowWeaponPressure(Vector3 screen,int points)
        {
            if (!waterHud) waterHud = FindFirstObjectByType<SheepHud>();
            if (waterHud) waterHud.ShowWeaponPressure(screen,points);
        }

        private IEnumerator SprayWater(Vector3 from,Vector3 at)
        {
            Vector3 path = at-from;
            waterJet.gameObject.SetActive(true);
            if (path.sqrMagnitude>.0001f) waterJet.forward = path.normalized;
            for (int i=0;i<22;i++)
            {
                var drop = new ParticleSystem.EmitParams {
                    position=at, velocity=Random.onUnitSphere*Random.Range(1.4f,4f)+Vector3.up*1.3f,
                    startColor=i%3==0 ? Color.white : new Color(.12f,.8f,1),
                    startSize=Random.Range(.05f,.16f),startLifetime=Random.Range(.18f,.38f)
                };
                feedbackBurst.Emit(drop,1);
            }
            for(float t=0;t<1;t+=Time.deltaTime/.11f)
            {
                float width=.047f*(1-t);
                waterJet.position=Vector3.Lerp(from,at,.5f+.5f*t);
                waterJet.localScale=new Vector3(width,width,path.magnitude*(1-t));
                yield return null;
            }
            waterJet.gameObject.SetActive(false);
        }

        private IEnumerator FlipWaterSheep(Transform visual,Renderer model,Vector3 direction)
        {
            var start=visual.position;
            var rotation=visual.rotation;
            var scale=visual.localScale;
            var center=model.bounds.center;
            var axis=Vector3.Cross(Vector3.up,direction).normalized;
            if (axis.sqrMagnitude<.1f) axis=Vector3.right;
            model.SetPropertyBlock(null);
            model.sharedMaterial=waterFlash;
            for(float t=0;visual && t<1;t+=Time.deltaTime/.65f)
            {
                if(t>.17f && model.sharedMaterial==waterFlash) model.sharedMaterial=wildModelMaterial;
                var spin=Quaternion.AngleAxis(Mathf.SmoothStep(0,180,t/.63f),axis);
                float shrink=1-Mathf.SmoothStep(0,1,(t-.73f)/.27f);
                visual.localScale=scale*shrink;
                visual.SetPositionAndRotation(center+spin*(start-center)*shrink+
                    Vector3.up*(.92f*Mathf.Sin(t*Mathf.PI))+Vector3.ProjectOnPlane(direction,Vector3.up)*t*.6f,
                    spin*rotation);
                yield return null;
            }
            if(visual) Destroy(visual.gameObject);
        }

        private void DrawWaterSight()
        {
            if (Event.current.type!=EventType.Repaint || !view || !sprayer || !sprayer.gameObject.activeSelf ||
                (Round.Status!=RoundStatus.Playing && !introPractice)) return;
            Color saved=GUI.color;
            var center=new Vector2(Screen.width,Screen.height)*.5f;
            float scale=Mathf.Clamp(Screen.height/900f,.85f,2.5f);
            float focalPixels=.5f*view.pixelHeight/Mathf.Tan(.5f*view.fieldOfView*Mathf.Deg2Rad);
            float gap=Mathf.Max(4f*scale,focalPixels*Mathf.Tan(WaterSpread*Mathf.Deg2Rad));
            float hit=Mathf.Clamp01(1f-(Time.time-waterHitTime)/.16f);
            Color ink=Color.Lerp(Color.white,new Color(.15f,1f,.94f),hit);
            void Stroke(Vector2 p,Vector2 half)
            {
                var border=half+Vector2.one*scale;
                GUI.color=new Color(.04f,.15f,.24f,.9f);
                GUI.DrawTexture(new Rect(p-border,2*border),Texture2D.whiteTexture);
                GUI.color=ink;
                GUI.DrawTexture(new Rect(p-half,2*half),Texture2D.whiteTexture);
            }
            Stroke(center,Vector2.one*(1.25f*scale));
            for(int i=0;i<4;i++)
            {
                Vector2 d=i%2==0 ? Vector2.right : Vector2.up;
                float length=(3f+hit+3f*shotSpread/MaxShotSpread)*scale;
                var p=center+d*((i<2 ? 1 : -1)*(gap+length));
                Stroke(p,Vector2.one*scale+(length-scale)*d);
            }
            GUI.color=saved;
        }
    }
}
