using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float PullSeconds = .84f, LaunchSeconds = .92f, ShieldDuration = 3f;
        private float nextParcelChime, shieldSeconds;
        private Transform parcelShield;
        private Material parcelFlow, shieldPaint, parcelGlow;
        private static readonly Color GoldParcel = new(1,.54f,.045f);
        private static readonly Color IceParcel = new(.025f,.78f,1);
        private Color ParcelTint => Round.Side == Polarity.Chase ? GoldParcel : IceParcel;

        private void PullIntoParcel(Parcel box)
        {
            box.NextPull = box.GroundAge + .16f;
            Sheep best = null;
            float radius = box.Flights.Count == 0 ? 13f : 7f;
            float nearest = radius * radius;
            foreach (var s in flock)
            {
                if (s == king || s.HammerReserved || s.StarReserved || s.Follows || s.Trap != null || s.MagnetPull || s.BubbleBouncing ||
                    !s.Agent || !s.Agent.isOnNavMesh || s.Agent.isOnOffMeshLink || s.JumpDuration > 0 ||
                    !s.Visual || driftingFlock.ContainsKey(s)) continue;
                Vector3 delta = s.Agent.transform.position - box.Floor;
                if (Mathf.Abs(delta.y)>2.5f || delta.sqrMagnitude >= nearest) continue;
                nearest = delta.sqrMagnitude;
                best = s;
            }
            if (best == null) return;
            best.Trap = box;
            best.Agent.isStopped = true;
            box.Root.name = "Occupied Parcel Trap";
            box.LastPull = box.Age;
            box.NextPull = box.GroundAge + .39f;
            var flight = new ParcelFlight { Animal = best, From = best.Visual.position,
                To = box.Floor + Vector3.up*.37f, Start = box.Age };
            box.Flights.Add(flight);
            StartParcelTrail(box,flight,false);
        }

        private void TryOpenParcel()
        {
            if (closestParcel == null || usingClaw || Keyboard.current == null ||
                !Keyboard.current.eKey.wasPressedThisFrame) return;
            if (Round.Side == Polarity.Chase) StartParcelShield();
            foreach (var box in parcels)
            {
                if (box.Batch != closestParcel.Batch) continue;
                float delay = Vector3.Distance(box.Floor,closestParcel.Floor)*.042f;
                box.Trigger = Mathf.Max(box.Age + delay,box.LastPull + PullSeconds);
            }
            GiftRipple(player.FootPosition,ParcelTint);
            closestParcel = null;
        }

        private void DispatchParcel(Parcel box)
        {
            box.Open = true;
            if (box.Flights.Count > 0)
            {
                if(!parcelGlow) parcelGlow=new Material(Resources.Load<Shader>("ToyDash/ParcelSpark"));
                box.Spark=DeliveryQuad(transform,parcelGlow,"Express starburst");
                box.Spark.position=box.Floor+Vector3.up*1.33f;
                box.Spark.localScale=Vector3.one*4.5f;
            }
            if (box.Flights.Count == 0) return;
            if (feedbackAudio != null && parcelClock >= nextParcelChime)
            {
                feedbackAudio.PlayOneShot(feedbackAudio.Unbox,.32f);
                nextParcelChime = parcelClock + .11f;
            }
            for(int i=box.Flights.Count-1;i>=0;i--)
            {
                var f = box.Flights[i];
                var s = f.Animal;
                if (Round.Side == Polarity.Catch)
                {
                    if (!Round.TryCatch()) continue;
                    box.Points++;
                    s.Agent.Warp(box.Floor);
                    ReleaseParcelSheep(s);
                    JoinFollowerChain(s);
                    flock.Remove(s);
                    flock.Add(s);
                    ShowContactFlash(box.Floor+Vector3.up*(1.4f+.4f*i),0);
                    continue;
                }
                Vector3 outward = Vector3.ProjectOnPlane(box.Floor-player.FootPosition,Vector3.up).normalized;
                if(outward.sqrMagnitude < .1f) outward = box.Facing*Vector3.forward;
                outward = Quaternion.Euler(0,(i-(box.Flights.Count-1)*.5f)*32,0)*outward;
                var filter = new NavMeshQueryFilter { agentTypeID=s.Agent.agentTypeID, areaMask=s.Agent.areaMask };
                f.From = box.Floor + Vector3.up*.58f;
                f.To = box.Floor;
                for(int range=9;range>=2;range--)
                    if(NavMesh.SamplePosition(box.Floor+outward*range,out var hit,1.8f,filter) &&
                        Mathf.Abs(hit.position.y-box.Floor.y)<1.6f) { f.To=hit.position; break; }
                f.Start = box.Age + .115f*i;
                f.Settled = false;
                StartParcelTrail(box,f,true);
            }
        }

        private void AnimateFolds(Parcel box)
        {
            if(box.Spark)
            {
                if(box.SinceTrigger>.68f) Destroy(box.Spark.gameObject);
                else
                {
                    if(view) box.Spark.rotation=view.transform.rotation;
                    burstSettings ??= new MaterialPropertyBlock();
                    burstSettings.SetColor("_Tint",box.Points>0?IceParcel:GoldParcel);
                    burstSettings.SetFloat("_Phase",box.SinceTrigger/.68f);
                    box.Spark.GetComponent<Renderer>().SetPropertyBlock(burstSettings);
                }
            }
            float elapsed = box.Age - box.LastPull;
            float pop = box.Open ? box.SinceTrigger : box.GroundAge;
            float open = box.Open ? 1 : 1-Mathf.SmoothStep(0,1,(elapsed-PullSeconds)/.22f);
            if(!box.Open && box.Flights.Count==0) open=1;
            float shake = !box.Open && box.Flights.Count>0 && open==0 ?
                Mathf.Sin(30*elapsed)*Mathf.Pow(Mathf.Max(0,Mathf.Cos(4*elapsed)),4) : 0;
            box.Root.rotation = box.Facing * Quaternion.Euler(0,0,shake*6);
            for(int i=0;i<4;i++)
            {
                float t = Mathf.Clamp01((pop-.024f*(i%2))/.25f);
                float angle = Mathf.SmoothStep(0,135,t)+24*Mathf.Sin(t*Mathf.PI);
                box.Flaps[i].localRotation = Quaternion.Euler(0,i*90,0)*Quaternion.AngleAxis(angle*open+Mathf.Abs(shake)*9,Vector3.right);
            }
            float left = box.Open ? 2.65f-pop : 8-box.GroundAge;
            if(box.Open || left < .32f)
            {
                float scale = Mathf.SmoothStep(0,1,left/.32f);
                if(box.Open && box.Flights.Count==0) scale *= Mathf.SmoothStep(1,0,(pop-.2f)/.42f);
                float bounce = Mathf.Sin(Mathf.Clamp01(pop/.35f)*Mathf.PI);
                box.Root.localScale = new Vector3(1+ .12f*bounce,1-.18f*bounce,1+.12f*bounce)*CartonSize*scale;
            }
        }

        private void StartParcelTrail(Parcel box, ParcelFlight f, bool launch)
        {
            if(!parcelFlow) parcelFlow = new Material(Resources.Load<Shader>("ToyDash/ParcelFlow"));
            f.Trail = DeliveryLine(box.Root,24,.56f);
            f.Trail.sharedMaterial = parcelFlow;
            f.Trail.startColor = launch ? GoldParcel : ParcelTint;
            if(!launch && Round.Side==Polarity.Chase) f.Trail.startWidth=.14f;
            f.Trail.endColor = f.Trail.startColor;
            f.Trail.endWidth = .012f;
            f.Trail.enabled = false;
        }

        private static Vector3 ParcelPath(ParcelFlight f, float t, bool launch)
        {
            // Final vertical dive clears the flaps even on long approaches.
            float travel = launch ? t : Mathf.SmoothStep(0,1,t*1.25f);
            float arch = 4*t*(1-t);
            Vector3 side = Vector3.Cross(Vector3.up,f.To-f.From).normalized;
            return Vector3.Lerp(f.From,f.To,travel) + Vector3.up*(arch*(launch?3.15f:2.45f))
                + side*(arch*(launch?.28f:.75f));
        }

        private void TickParcelFlights(Parcel box)
        {
            for(int i=box.Flights.Count-1;i>=0;i--)
            {
                var f = box.Flights[i];
                var s = f.Animal;
                float age = box.Age-f.Start;
                if(age<0) continue;
                if(f.Settled)
                {
                    if(box.Open && age > LaunchSeconds+1.25f) ReleaseParcelSheep(s);
                    else if(box.Open)
                        s.Visual.localRotation=Quaternion.Euler(0,0,75+Mathf.Sin(age*17)*7);
                    continue;
                }
                float t = Mathf.Clamp01(age/(box.Open?LaunchSeconds:PullSeconds));
                if(t>=1)
                {
                    Destroy(f.Trail.gameObject);
                    f.Trail=null;
                    f.Settled=true;
                    if(!box.Open)
                    {
                        s.Visual.gameObject.SetActive(false);
                        GiftRipple(box.Floor+Vector3.up,ParcelTint,true);
                    }
                    else
                    {
                        s.Agent.Warp(f.To);
                        s.Agent.isStopped=true;
                        s.Visual.localPosition=Vector3.zero;
                        s.Visual.localRotation=Quaternion.Euler(0,0,75);
                        s.Visual.localScale=Vector3.one*s.VisualSize;
                        GiftRipple(f.To,GoldParcel);
                    }
                    continue;
                }
                s.Visual.gameObject.SetActive(true);
                Vector3 pos = ParcelPath(f,t,box.Open);
                Vector3 dir = ParcelPath(f,t+.005f,box.Open)-pos;
                Quaternion facing = Quaternion.LookRotation(dir.normalized);
                s.Visual.SetPositionAndRotation(pos,facing*Quaternion.Euler(0,0,box.Open?360*t:25*Mathf.Sin(6*t)));
                float size = box.Open ? Mathf.SmoothStep(.46f,1.22f,t*4) : Mathf.SmoothStep(1.25f,.38f,(t-.75f)*4);
                s.Visual.localScale=Vector3.one*(s.VisualSize*size);
                f.Trail.enabled=true;
                for(int j=0;j<f.Trail.positionCount;j++)
                    f.Trail.SetPosition(j,ParcelPath(f,Mathf.Max(0,t-j*.018f),box.Open)+Vector3.up*.25f);
            }
        }

        private void StartParcelShield()
        {
            shieldSeconds=ShieldDuration;
            if(parcelShield) return;
            if(!shieldPaint) shieldPaint=new Material(Resources.Load<Shader>("ToyDash/ParcelShield"));
            var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name="Express honeycomb shield";
            sphere.GetComponent<Collider>().enabled=false;
            var surface=sphere.GetComponent<Renderer>();
            surface.sharedMaterial=shieldPaint;
            surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            parcelShield=sphere.transform;
            parcelShield.SetParent(transform,false);
            TickParcelShield();
        }

        private void TickParcelShield()
        {
            if(!parcelShield) return;
            shieldSeconds=Mathf.Max(0,shieldSeconds-Time.deltaTime);
            if(shieldSeconds<=0)
            {
                Destroy(parcelShield.gameObject);
                parcelShield=null;
                return;
            }
            float age=ShieldDuration-shieldSeconds;
            float pulse=Mathf.Sin(Mathf.Clamp01(age/.32f)*Mathf.PI);
            parcelShield.position=player.FootPosition+Vector3.up*.62f;
            parcelShield.localScale=Vector3.one*(2.85f+.24f*pulse);
            shieldPaint.SetFloat("_Power",Mathf.SmoothStep(0,1,shieldSeconds/.38f)*(1+.5f*pulse));
        }
    }
}

