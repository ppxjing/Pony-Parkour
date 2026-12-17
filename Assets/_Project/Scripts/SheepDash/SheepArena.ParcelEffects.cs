using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float PullSeconds = .84f, LaunchSeconds = .72f, ShieldDuration = DropDelay + FlightTime + DispatchDelay + 3f;
        private float nextParcelChime, shieldSeconds;
        private Transform parcelShield;
        private Material parcelFlow, shieldPaint, parcelGlow;
        private static readonly Color GoldParcel = new(1,.54f,.045f);
        private static readonly Color IceParcel = new(.025f,.78f,1);
        private Color ParcelTint => Round.Side == Polarity.Chase ? GoldParcel : IceParcel;

        private void PullIntoParcel(Parcel box)
        {
            Sheep best = null;
            const float radius = 32f;
            float nearest = float.PositiveInfinity;
            Vector3 center = Round.Side == Polarity.Chase ? player.FootPosition : box.Floor;
            foreach (var s in flock)
            {
                if (s == king || s.HammerReserved || s.StarReserved || s.Follows || s.Trap != null || s.MagnetPull || s.BubbleBouncing ||
                    !s.Agent || !s.Agent.isOnNavMesh || s.Agent.isOnOffMeshLink || s.JumpDuration > 0 ||
                    !s.Visual || !s.Visual.gameObject.activeSelf || clawLocks.Contains(s)) continue;
                Vector3 delta = s.Agent.transform.position - center;
                // Compare floors even when the full-flock bubble lifts the sheep and player.
                if (driftingFlock.TryGetValue(s, out var drift))
                    delta.y = s.Agent.transform.position.y - (s.Agent.baseOffset - drift.Ground) - box.Floor.y;
                if (Mathf.Abs(delta.y)>2.5f || delta.sqrMagnitude > radius*radius) continue;
                float distance = delta.sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                best = s;
            }
            bool supplemental = best == null;
            if (supplemental)
            {
                best = SpawnGiftSheep(box.Floor, Random.Range(3f, 8f));
                // Temporary sheep belong to this box alone and never displace the live flock.
                if (best != null) flock.Remove(best);
            }
            if (best == null) { box.NextPull = box.GroundAge + .16f; return; }
            // Hand off only the selected sheep. Its visual starts at its airborne position.
            Vector3 origin = best.Visual.position;
            best.Trap = box;
            if (driftingFlock.Remove(best, out var airborne))
                best.Agent.baseOffset = airborne.Ground;
            best.Agent.isStopped = true;
            box.Root.name = "Occupied Parcel Trap";
            box.LastPull = box.Age;
            box.NextPull += PullInterval;
            var flight = new ParcelFlight {
                Animal = best, Supplemental = supplemental, From = origin, To = box.Floor + Vector3.up*.55f,
                Start = box.Age, ArcOffset = box.Flights.Count%2==0 ? 1.2f : -1.2f
            };
            box.Flights.Add(flight);
            StartParcelTrail(box,flight,false);
        }

        private static void ScoreParcel(SheepRound round, Parcel box)
        {
            if (box.Open || box.Packed != ParcelCapacity) return;
            box.Open = true;
            int before = round.SheepCount;
            round.ApplyGiftSheep(box.Packed);
            box.Points = round.SheepCount - before;
            box.ScoreTime = box.Age;
        }

        private void DeliverParcelSheep(Sheep s)
        {
            if (Round.Side != Polarity.Catch)
            {
                ReleaseParcelSheep(s);
                return;
            }
            var filter = new NavMeshQueryFilter { agentTypeID=s.Agent.agentTypeID, areaMask=s.Agent.areaMask };
            if (NavMesh.SamplePosition(player.FootPosition,out var hit,2f,filter)) s.Agent.Warp(hit.position);
            ReleaseParcelSheep(s);
            JoinFollowerChain(s);
            flock.Remove(s);
            flock.Add(s);
            ShowContactFlash(player.FootPosition+Vector3.up*.85f,0);
        }

        private void DispatchParcel(Parcel box, bool returnToGate)
        {
            if (box.Open) return;
            ScoreParcel(Round, box);
            if (view) FlyGiftSheep(view.WorldToScreenPoint(box.Floor + Vector3.up), false, box.Points);
#if UNITY_EDITOR
            LabBoxesSent++;
            LabPacked += box.Packed;
            if (box.Packed == 0) LabEmptyBoxes++;
#endif
            box.Trigger = box.Age;
            box.ReturnToGate = returnToGate;
            if (returnToGate)
            {
                box.ExitGate = DeliveryQuad(transform,gatePaint,"Express return gate");
                box.ExitGate.position = box.Floor + Vector3.up*5.6f;
                box.ExitGate.localScale = Vector3.zero;
            }
            GiftRipple(box.Floor,ParcelTint);
            if (orbit) orbit.ShakeForStomp();
            if (box.Flights.Count > 0)
            {
                if(!parcelGlow) parcelGlow=new Material(Resources.Load<Shader>("ToyDash/ParcelSpark"));
                box.Spark=DeliveryQuad(transform,parcelGlow,"Express starburst");
                box.Spark.position=box.Floor+Vector3.up*1.33f;
                box.Spark.localScale=Vector3.one*5.6f;
                box.Wave=DeliveryQuad(transform,parcelGlow,"Express pulse");
                box.Wave.rotation=Quaternion.Euler(90,0,0);
                box.Wave.position=box.Floor+Vector3.up*.12f;
            }
            if (box.Flights.Count == 0) return;
            if (feedbackAudio != null && parcelClock >= nextParcelChime)
            {
                feedbackAudio.PlayOneShot(feedbackAudio.Unbox,.76f);
                nextParcelChime = parcelClock + .11f;
            }
            if (returnToGate) return;
            for(int i=0;i<box.Flights.Count;i++)
            {
                var f = box.Flights[i];
                f.Animal.Visual.gameObject.SetActive(false);
                f.From = box.Floor + Vector3.up*2.5f + box.Facing*Vector3.right*((i%3-1)*.64f);
                f.Start = box.Age + .12f + i*ParcelLaunchInterval;
                f.Settled = false;
                StartParcelTrail(box,f,true);
            }
        }

        private void ReturnParcelFlock(Parcel box)
        {
            // Prevent the first pursuit tick from immediately recycling the returned sheep.
            nextPursuitReposition = Time.time + 1.25f;
            // Reuse the room's validated spawn sites without changing the flock or score.
            var feet = player.FootPosition;
            foreach (var flight in box.Flights)
            {
                if (flight.Supplemental) continue;
                SetParcelFrozen(flight.Animal,false);
                var agent = flight.Animal.Agent;
                int start = Random.Range(0,groundSpawnSites.Count);
                for (int i=0;i<groundSpawnSites.Count;i++)
                {
                    Vector3 site = groundSpawnSites[(start+i)%groundSpawnSites.Count];
                    if ((site-feet).sqrMagnitude < 18*18 || SpawnClearance(site,feet)<.49f) continue;
                    if (!agent.Warp(site)) continue;
                    agent.ResetPath();
                    break;
                }
            }
        }

        private void AnimateFolds(Parcel box)
        {
            if(box.Spark)
            {
                if(box.SinceTrigger>.78f)
                {
                    Destroy(box.Spark.gameObject);
                    Destroy(box.Wave.gameObject);
                }
                else
                {
                    if(view) box.Spark.rotation=view.transform.rotation;
                    burstSettings ??= new MaterialPropertyBlock();
                    burstSettings.SetColor("_Tint",box.ReturnToGate?GoldParcel:IceParcel);
                    burstSettings.SetFloat("_Pulse",0);
                    burstSettings.SetFloat("_Phase",box.SinceTrigger/.78f);
                    box.Spark.GetComponent<Renderer>().SetPropertyBlock(burstSettings);
                    float t=Mathf.Clamp01(box.SinceTrigger/.78f);
                    float radius=box.ReturnToGate ? 1+8*(1-(1-t)*(1-t)) : Mathf.Lerp(7f,.7f,t*t);
                    box.Wave.localScale=Vector3.one*(radius*2.2f);
                    burstSettings.SetFloat("_Pulse",1);
                    box.Wave.GetComponent<Renderer>().SetPropertyBlock(burstSettings);
                }
            }
            float elapsed = box.Age - box.LastPull;
            float pop = box.Open ? box.SinceTrigger : box.GroundAge;
            float open = box.ReturnToGate ? 0 : box.Open ? 1 : 1-Mathf.SmoothStep(0,1,(elapsed-PullSeconds)/.22f);
            if(!box.Open && (box.GroundAge<CollectionTime || box.Flights.Count<ParcelCapacity)) open=1;
            if(box.ReturnToGate)
            {
                float rise = Mathf.Clamp01((pop-.32f)/1.16f);
                box.ExitGate.rotation = view.transform.rotation;
                gatePaint.SetFloat("_Phase",pop);
                box.ExitGate.localScale = new Vector3(1,.42f,1) *
                    (8f*Mathf.SmoothStep(0,1,pop/.36f)*Mathf.SmoothStep(1,0,(pop-1.48f)/.55f));
                box.Root.position = box.Floor + Vector3.up*(5.6f*rise*rise);
                box.Root.localScale = Vector3.one*CartonSize*Mathf.SmoothStep(1,0,(rise-.42f)/.58f);
                box.Root.rotation = box.Facing*Quaternion.Euler(0,260*rise*rise,0);
                for (int i=0;i<4;i++) box.Flaps[i].localRotation = Quaternion.Euler(0,i*90,0);
                foreach (var f in box.Flights) f.Animal.Visual.gameObject.SetActive(false);
                return;
            }
            float shake = !box.Open && box.Flights.Count>0 && open==0 ?
                Mathf.Sin(30*elapsed)*Mathf.Pow(Mathf.Max(0,Mathf.Cos(4*elapsed)),4) : 0;
            box.Root.rotation = box.Facing * Quaternion.Euler(0,0,shake*6);
            for(int i=0;i<4;i++)
            {
                float t = Mathf.Clamp01((pop-.024f*(i%2))/.25f);
                float angle = Mathf.SmoothStep(0,135,t)+24*Mathf.Sin(t*Mathf.PI);
                box.Flaps[i].localRotation = Quaternion.Euler(0,i*90,0)*Quaternion.AngleAxis(angle*open+Mathf.Abs(shake)*9,Vector3.right);
            }
            if(box.Open)
            {
                float scale = Mathf.SmoothStep(0,1,(DispatchTime-pop)/.32f);
                if(box.Flights.Count==0)
                    scale *= Mathf.SmoothStep(1,0,(box.Age-box.ScoreTime-.13f)/.35f);
                float bounce = Mathf.Sin(Mathf.Clamp01(pop/.35f)*Mathf.PI);
                box.Root.localScale = new Vector3(1+.24f*bounce,1-.31f*bounce,1+.24f*bounce)*CartonSize*scale;
            }
        }

        private void StartParcelTrail(Parcel box, ParcelFlight f, bool launch)
        {
            if(!parcelFlow) parcelFlow = new Material(Resources.Load<Shader>("ToyDash/ParcelFlow"));
            f.Trail = DeliveryLine(box.Root,24,launch ? .22f : .32f);
            f.Trail.sharedMaterial = parcelFlow;
            f.Trail.startColor = ParcelTint;
            f.Trail.endColor = f.Trail.startColor;
            f.Trail.endWidth = .012f;
            f.Trail.enabled = false;
        }

        private static Vector3 ParcelPath(ParcelFlight f, float t, bool launch)
        {
            Vector3 side = Vector3.Cross(Vector3.up,f.To-f.From).normalized;
            float arch = 4*t*(1-t);
            if (launch)
                return Vector3.Lerp(f.From,f.To,t) + (Vector3.up*1.55f + side*.28f)*arch;

            // Clear the open flaps, then dive through the middle of the opening.
            float approach = Mathf.Clamp01(t/.68f);
            float travel = Mathf.SmoothStep(0,1,approach);
            Vector3 mouth = f.To + Vector3.up*4.15f;
            float dive = Mathf.Max(0,(t-.68f)/.32f);
            return Vector3.Lerp(f.From,mouth,travel) + (Vector3.up*1.7f + side*f.ArcOffset)*
                (4*approach*(1-approach)) - Vector3.up*(4.15f*dive*dive);
        }

        private void TickParcelFlights(Parcel box)
        {
            if (box.ReturnToGate) return;
            for(int i=box.Flights.Count-1;i>=0;i--)
            {
                var f = box.Flights[i];
                var s = f.Animal;
                float age = box.Age-f.Start;
                if(age<0) continue;
                if(f.Settled) continue;
                if(box.Open) f.To = player.FootPosition + Vector3.up*.68f;
                float t = Mathf.Clamp01(age/(box.Open?LaunchSeconds:PullSeconds));
                if(t>=1)
                {
                    Destroy(f.Trail.gameObject);
                    f.Trail=null;
                    f.Settled=true;
                    if(box.Open && f.Supplemental) ReleaseParcelSheep(s);
                    else if(box.Open) DeliverParcelSheep(s);
                    else
                    {
                        box.Packed++;
                        s.Visual.gameObject.SetActive(false);
                        GiftRipple(box.Floor+Vector3.up*1.15f,ParcelTint,true);
                    }
                    continue;
                }
                s.Visual.gameObject.SetActive(true);
                Vector3 pos = ParcelPath(f,t,box.Open);
                Vector3 dir = ParcelPath(f,t+.005f,box.Open)-pos;
                s.Visual.SetPositionAndRotation(pos,Quaternion.LookRotation(dir)*Quaternion.Euler(0,0,25*Mathf.Sin(6*t)));
                float size = Mathf.SmoothStep(1.55f,.38f,(t-.75f)*4);
                s.Visual.localScale=Vector3.one*(s.VisualSize*size);
                f.Trail.enabled=true;
                for(int j=0;j<f.Trail.positionCount;j++)
                    f.Trail.SetPosition(j,ParcelPath(f,Mathf.Max(0,t-j*.018f),box.Open)+Vector3.up*.25f);
            }
        }

        private void StartParcelShield()
        {
            // Protect the shepherdess throughout packing, then leave the usual escape window.
            shieldSeconds = ShieldDuration;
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

