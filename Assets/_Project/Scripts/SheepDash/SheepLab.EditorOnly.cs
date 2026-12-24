#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepRound
    {
        public void LabSetSheep(int count) => ChangeSheep((long)count - SheepCount);

        public void LabSetDarkness(int value)
        {
            Force(value > StartingBalanceLimit ? Polarity.Chase : Polarity.Catch);
        }
    }

    public sealed partial class ToyGiftQueue
    {
        public readonly long[] LabAccepted=new long[ToyGiftQueue.Commands.Length];
        public int LabDispatchAvailable(int budget, Func<int,bool> available) =>
            DispatchViewer(budget, null, canDispatch: available);
        public int LabPendingBatches
        {
            get
            {
                int count = 0;
                foreach (var lane in ready)
                {
                    if (lane.Cinema == null) count += lane.Queued;
                    else foreach (var group in lane.Cinema.Groups.Values) count += group.Count;
                }
                return count;
            }
        }
        public long LabWaiting
        {
            get
            {
                long sum = 0;
                foreach (long count in Pending) sum += count;
                return sum;
            }
        }
        public void LabClear()
        {
            LongestWait = 0;
            Array.Clear(Pending,0,Pending.Length);
            while (ready.Count > 0) ready.Dequeue().Clear();
            Array.Clear(LabAccepted,0,LabAccepted.Length);
            Array.Clear(Counts,0,Counts.Length);
        }
    }

    public sealed partial class SheepHud
    {
        public void LabCheckFlockIntros()
        {
            void Send(int slot, int count, string viewer)
            {
                if (!ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, viewer, null, viewer, true))
                    throw new Exception("Rejected flock gift");
            }
            void Finish(int slot, string viewer)
            {
                selectedShow = cinematicGifts.Group(slot).First;
                if (selectedShow == null || selectedShow.Value.slot != slot || selectedShow.Value.name != viewer)
                    throw new Exception("Wrong flock intro or sender");
                FinishGiftShow();
                if (presentedSlot >= 0 || activePushes[4].Count + activePushes[5].Count != 0)
                    throw new Exception("Milestone granted an extra push");
            }
            Send(5, 99, "A");
            Send(5, 1, "B");
            Send(6, 50, "A");
            Send(6, 50, "A");
            Send(12, 10, "B");
            if (cinematicGifts.Count != 0) throw new Exception("Combined separate gifts or converted tiers");
            Send(5, 100, "C");
            Send(6, 100, "D");
            arena = gameObject.AddComponent<SheepArena>();
            giftQueue.DispatchViewer(8, Schedule, pass: ToyGiftQueue.Pass.Cinema, onIntro: StageIntro);
            ReserveExclusive();
            if (reservedExclusive >= 0) throw new Exception("Flock intro reserved an unrelated exclusive gift");
            Send(11, 250, "E");
            Send(11, 50, "E");
            giftQueue.DispatchViewer(8, Schedule, pass: ToyGiftQueue.Pass.Cinema, onIntro: StageIntro);
            Send(15, 1, "F");
            Send(16, 1, "G");
            Finish(15, "C");
            Finish(16, "D");
            Finish(15, "E");
            Finish(15, "E");
            if (cinematicGifts.Count != 0) throw new Exception("Duplicate flock intro");
            var actual = new int[ToyGiftQueue.Commands.Length];
            giftQueue.Dispatch(1000, slot => actual[slot]++);
            if (actual[5]!=200 || actual[6]!=200 || actual[11]!=300 || actual[12]!=10 || actual[15]!=1 || actual[16]!=1)
                throw new Exception("Flock gift counts changed");

            // A second show must wait for the in-game effect, even after the movie ends.
            Send(ToyGiftQueue.CreatorSlot, 1, "Next");
            giftQueue.DispatchViewer(8, Schedule, pass: ToyGiftQueue.Pass.Cinema, onIntro: StageIntro);
            ExclusiveStarted(ToyGiftQueue.CreatorSlot);
            ReserveExclusive();
            if (reservedExclusive != ToyGiftQueue.CreatorSlot || plannedShow?.Value.name != "Next")
                throw new Exception("Next creator intro was not reserved immediately");
            arena.QueueSpectacleGift(17, "Train", null);
            ExclusiveStarted(17);
            ReserveExclusive();
            if (plannedShow != null || BlockReason(2) == null || BlockReason(ToyGiftQueue.ParcelSlot) == null)
                throw new Exception("Gift interrupted the train");
        }

        private readonly long[] executed = new long[ToyGiftQueue.Commands.Length], skipped = new long[ToyGiftQueue.Commands.Length];
        public static bool EffectsUnsupported(int slot) => string.IsNullOrEmpty(ToyGiftQueue.Effects[slot]);
        public long LabAccepted(int slot) => giftQueue.LabAccepted[slot];
        public int LabLikeRemainder => likeRemainder;
        public long LabLikeBoxes => pendingLikeBoxes + (arena.LikeChestPlaying ? 1 : 0);
        public long LabDone(int slot) => slot is ToyGiftQueue.PalmSlot or 3 or 20 or 22 or 23 or 24 ? arena.LabApplied[slot] : arena.IsSpectacleGift(slot) ? arena.SpectacleDone(slot) : slot == 2 ? arena.NamedSheepApplied : arena.IsActionGift(slot) ? arena.ActionGiftDone(slot) : executed[slot];
        public long LabSkipped(int slot) => skipped[slot];
        public long LabWaiting => giftQueue.LabWaiting;
        public long LabDispatched(int slot) => giftQueue.Counts[slot];
        public string LabBlocked(int slot) => blockedBy[slot];
        public int LabRetries => retryCount;
        public static int[] LabPanelSlots() => Array.ConvertAll(panelOrder, item => item.Slot);
        public bool LabShowsIdle => cinematicGifts.Count == 0 && !giftQueue.HasCinema && presentedSlot < 0 &&
            !CinematicPlaying && !arena.MiniGame && !arena.PremiumActive && !arena.LabRunningField &&
            !HudEffectsBusy(giftsOnly: true);
        public string LabSchedulingState =>
            $"game={Time.time:F1} sheep={arena.Round.SheepCount} hold={arena.HoldFieldStarts} " +
            $"reserve={reservedExclusive} counter={counterShow} presented={presentedSlot} video={currentVideo} " +
            $"premium={arena.PremiumActive} mini={arena.MiniGame} field={arena.LabScheduleField} " +
            $"hud={HudEffectsBusy(true)} push={HasActivePush(0)}/{HasActivePush(1)} dice={diceCount}";
        public double LabDispatchSeconds => giftQueue.LongestWait;
        public bool LabPreparedVideo => giftVideo && giftVideo.isPrepared && preparingVideo != null;
        public int LabBursts => PendingSlotMachines;
        public void LabClear()
        {
            StopGiftVideo();
            cinematicGifts.Clear();
            giftQueue.LabClear();
            ClearReceipts();
            nextRoundCredits.Clear();
            arena.ClearGiftControls();
            arena.StopDisco();
            ResetGiftScheduling();
            ResetPushFlights(false);
            arena.ResetActionGifts();
            arena.ResetProtectionBubble();
            arena.ResetNamedSheep();
            ResetAudienceEffects();
            arena.ResetSpectacleGifts();
            ResetSlotMachines();
            flash=0;

            Array.Clear(executed,0,executed.Length);
            Array.Clear(skipped,0,skipped.Length);
            RefreshGiftLabels();
        }
        public void LabRestart()
        {
            LabClear();
            if (arena.Round.Status == RoundStatus.Playing) arena.SetPaused(true);
            if (arena.Round.Status == RoundStatus.Paused) arena.EndRound();
            ending=false;
            BeginRound(0); // Keep lab scenarios at the neutral threshold.
        }
    }

    public sealed partial class SheepArena
    {
        public bool LabWolfRecovering => namedSheep.Count > 0 && namedSheep[0].Recoil > 0;
        public Vector3 LabWolfTarget => ball && ball.gameObject.activeInHierarchy ? ball.position : player.FootPosition;
        public bool LabHasNaming(string nickname, int count) =>
            namedSheep.Exists(s => s.NameTag && s.Nickname == nickname && s.NamedCount == count);

        public void LabCheckGiftBudgets()
        {
            var rain = new SheepRound();
            rain.TryStart(0);
            rain.ApplyGiftSheep(400 - rain.SheepCount);
            for (int i = 0; i < RainWaves; i++)
                rain.PenalizeGiftHit(BombWaveDamage(i));
            if (rain.SheepCount != 101) throw new InvalidOperationException("Bomb rain must remove 299 sheep");
            foreach (var (price,steps) in new[]{(299,10),(500,10),(20,6),(3000,20),(3000,60)})
            {
                int spread = steps==10 ? 50 : 0;
                for (int total=price-spread; total<=price+spread; total++)
                {
                    int sum=0;
                    for (int i=0;i<steps;i++) sum+=ToyGiftQueue.Share(total,i,steps);
                    if(sum!=total) throw new InvalidOperationException("Gift split mismatch");
                }
            }
            var charge = new SheepRound();
            charge.TryStart(0);
            int start = charge.SheepCount;
            if (AwardCharge(charge)!=299 || AwardCharge(charge)!=299 || charge.SheepCount!=start+598)
                throw new InvalidOperationException("Each charge must award exactly 299 sheep");
        }

        public void LabCheckBombRain(Camera camera)
        {
            view = camera;
            player = GiftRoot("Rain player").gameObject.AddComponent<Adventure.Player.ThirdPersonMotor>();
            feedbackBurst = gameObject.AddComponent<ParticleSystem>();
            var floor = gameObject.AddComponent<BoxCollider>();
            floor.center = Vector3.down * .5f;
            floor.size = new Vector3(80, 1, 80);
            Physics.SyncTransforms();
            var airborne = new Vector3(3, 4, 0);
            if (Vector3.Distance(RainHitPosition(airborne, true), Vector3.right * 3) > .01f ||
                RainHitPosition(airborne, false) != airborne ||
                RainHitPosition(Vector3.up * 6, true) != Vector3.up * 6)
                throw new InvalidOperationException("Rain launch height or horizontal dodge changed");
            var gift = new GiftEffect { Root = GiftRoot("Rain check") };
            BuildBombRain(gift);
            Vector3 locked = default;
            for (int frame = 0; frame <= 300; frame++)
            {
                float age = frame / 30f;
                var feet = new Vector3(age, frame == 0 ? 0 : 4, 0);
                gift.Age = age;
                bool armed = gift.Warning;
                int previous = gift.WavesDropped;
                TickBombRain(gift, feet);
                var bomb = gift.Bombs[0];
                if (!armed && gift.Warning)
                {
                    locked = bomb.Target;
                    if (Vector3.Distance(locked, Vector3.right * age) > .01f)
                        throw new InvalidOperationException("Airborne rain missed floor");
                }
                if (gift.Age != age || !gift.Root.gameObject.activeSelf || (armed && bomb.Target != locked))
                    throw new InvalidOperationException("Jump interrupted rain");
                if (gift.WavesDropped == previous) continue;
                float delay = age - (previous * RainInterval + RainWarning);
                if (delay < -.001f || delay > .034f || !bomb.Explosion[0].enabled)
                    throw new InvalidOperationException("Rain impact off schedule");
            }
            if (gift.WavesDropped != 10 || gift.Warning || gift.Bombs[0].Explosion[1].enabled ||
                RainDuration > 10f || RainDuration < 9 * RainInterval + RainWarning + RainBurstDuration)
                throw new InvalidOperationException("Rain must finish within ten seconds");

            Round.TryStart(0);
            Round.LabSetSheep(100);
            player.ScaleMovement(BaseArenaScale);
            player.LabSimulateBombLaunch(RainInterval);
            ball = GiftRoot("Rain radius probe");
            radius = MaxFlockRadius;
            gift.WavesDropped = 1;
            gift.Age = RainInterval;
            TickBombRain(gift, airborne);
            float expectedRadius = BlastRadius * MaxFlockRadius * 2f / GiftReferenceDiameter;
            if (!Mathf.Approximately(gift.WaveRadius, expectedRadius) ||
                !Mathf.Approximately(gift.Bombs[0].Guide.transform.lossyScale.x, 2.32f * expectedRadius))
                throw new InvalidOperationException("Full flock rain warning radius");
            // Shrink after the telegraph. The marked outer edge must still hit exactly once.
            radius = 1f;
            gift.Age = RainInterval + RainWarning + .001f;
            foreach (var bomb in gift.Bombs) bomb.Target = Vector3.right * (airborne.x + expectedRadius - .05f);
            TickBombRain(gift, airborne);
            if (Round.SheepCount != 100 - BombWaveDamage(1))
                throw new InvalidOperationException("Airborne follow-up must hit exactly once");
            DrawRainExplosion(gift, .12f);
            var layers = gift.Bombs[0].Explosion;
            var blast = layers[(int)BurstLayer.Blast].transform;
            if (blast.lossyScale.x < 4f * expectedRadius ||
                // The maximum flock diameter varies with the selected goal (10-15 metres).
                blast.position.y - gift.Bombs[0].Target.y < 1.2f * expectedRadius / BlastRadius ||
                !Mathf.Approximately(layers[(int)BurstLayer.Wave].transform.lossyScale.x, 2.4f * expectedRadius))
                throw new InvalidOperationException("Full flock rain burst or ground ring lost its locked scale");
            var impact = gift.Bombs[0].Target;
            gift.Age = gift.ImpactTime + .4f;
            TickBombRain(gift, airborne);
            if (!gift.Warning || !gift.Bombs[0].Guide.enabled || !layers[(int)BurstLayer.Blast].enabled ||
                blast.lossyScale.x < 4f * expectedRadius || Mathf.Abs(blast.position.x - impact.x) > .01f)
                throw new InvalidOperationException("Next rain warning interrupted or moved the previous blast");
            gift.Age = gift.ImpactTime + .7f;
            TickBombRain(gift, airborne);
            if (layers[(int)BurstLayer.Blast].enabled || !gift.Warning)
                throw new InvalidOperationException("Rain burst failed to fade before the next hit");
        }

        public void LabCheckPeelContact()
        {
            Round.TryStart(0);
            Round.LabSetSheep(10);
            ball = new GameObject("Peel contact probe").transform;
            ball.SetParent(transform);
            radius = 1f;
            ball.position = flockCenter = Vector3.up;
            var feet = Vector3.back * 1.4f;
            var edge = Vector3.forward * 1.45f;
            if (!TouchesPeel(feet, edge, .5f) || TouchesPeel(feet, Vector3.forward * 1.6f, .5f))
                throw new InvalidOperationException("Peel contact at flock edge");
            flockCenter += Vector3.up;
            if (TouchesPeel(feet, edge, .5f))
                throw new InvalidOperationException("Airborne flock hit peel");
            // A full ball covers the former four-unit landing even with a stationary player.
            radius = MaxFlockRadius;
            flockCenter = Vector3.up * radius + Vector3.forward * 2.8f;
            const float margin = 3f;
            if (!TouchesPeel(Vector3.zero, Vector3.forward * 4f, .5f))
                throw new InvalidOperationException("Large flock contact setup");
            for (int angle = 0; angle < 360; angle += 30)
            {
                var offset = Quaternion.Euler(0, angle, 0) * Vector3.forward * 4f;
                var landing = GiftOffset(Vector3.zero, offset, margin);
                if (!ClearOfFlock(landing, margin) || TouchesPeel(Vector3.zero, landing, .5f))
                    throw new InvalidOperationException("Gift landed inside large flock at " + angle);
            }
            radius = 1f;
            flockCenter = Vector3.up;
            Round.LabSetSheep(0);
            if (TouchesPeel(feet, edge, .5f) || !TouchesPeel(feet, feet, .5f))
                throw new InvalidOperationException("Peel contact without flock");
        }

        public void LabCheckNaming()
        {
            var test = new SheepRound();
            test.TryStart(0);
            var wolf = new Sheep { NamedCount = 2, DamageLeft = 2 * ToyGiftQueue.WolfPrice };
            test.LabSetSheep(0);
            var empty = new Sheep { DamageLeft = ToyGiftQueue.WolfPrice };
            for (int i = 1; i <= BitesPerWolf; i++)
            {
                if (!TryWolfBite(empty, test, 0) || test.SheepCount != 0 || empty.DamageLeft != 10-(i*10+2)/3)
                    throw new InvalidOperationException("Empty flock bite");
                empty.Recoil = 0;
            }
            test.LabSetSheep(50);
            for (int i = 0; i < 3; i++)
            {
                test.LabSetDarkness(i < 1 ? 0 : SheepRound.MeterMax);
                if (TryWolfBite(wolf, test, 4) || !TryWolfBite(wolf, test, 0) ||
                    TryWolfBite(wolf, test, 0) || test.SheepCount != 50 - ((i+1)*20+2)/3)
                    throw new InvalidOperationException("Named wolf contact or recovery");
                wolf.Recoil = 0;
            }
            if (TryWolfBite(wolf, test, 0) || wolf.DamageLeft != 0)
                throw new InvalidOperationException("Named wolf combo budget");

            test.LabSetSheep(500);
            var upgraded = new Sheep { NamedCount = 1, DamageLeft = ToyGiftQueue.WolfPrice };
            void VerifyBite(int expected)
            {
                upgraded.Recoil = 0;
                if (!TryWolfBite(upgraded,test,0) || upgraded.LastBite != expected)
                    throw new InvalidOperationException("Wolf upgrade damage");
            }
            VerifyBite(4);
            upgraded.NamedCount += 9;
            upgraded.DamageLeft += 9*ToyGiftQueue.WolfPrice;
            VerifyBite(24);
            upgraded.NamedCount += 10;
            upgraded.DamageLeft += 10*ToyGiftQueue.WolfPrice;
            foreach(int expected in new[]{43,43,43,43}) VerifyBite(expected);
            if (upgraded.DamageLeft != 0 || test.SheepCount != 300)
                throw new InvalidOperationException("Wolf upgrade double charge");
            upgraded.NamedCount = 50;
            if (upgraded.WolfTier != 2) throw new InvalidOperationException("Unexpected fourth tier");

            foreach (var (count, boost, name) in new[] {
                (1,15f,60f), (4,30f,105f), (5,40f,150f), (9,60f,210f),
                (10,75f,240f), (29,150f,525f), (30,150f,float.PositiveInfinity) })
            {
                var single = new Sheep();
                var batch = new Sheep();
                for (int i = 0; i < count; i++) RenewNaming(single, 1);
                RenewNaming(batch, count);
                if (single.BoostSeconds != boost || batch.BoostSeconds != boost ||
                    single.NameSeconds != name || batch.NameSeconds != name)
                    throw new InvalidOperationException("Naming duration " + count);
                if (NamedSheepScale(batch) != 3 || NamingExpired(batch, boost) ||
                    NamedSheepScale(batch) != 1 || batch.NamedCount != count ||
                    NamingExpired(batch, 10000) != (count < StarCount))
                    throw new InvalidOperationException("Naming expiry " + count);
            }
            var renewed = new Sheep();
            RenewNaming(renewed, 4);
            NamingExpired(renewed, 29);
            RenewNaming(renewed, 1);
            if (renewed.BoostSeconds != 40 || renewed.NameSeconds != 150)
                throw new InvalidOperationException("Naming tier upgrade");
            for (int i = 0; i < 50; i++)
            {
                var sheep = new Sheep { Viewer = "id:" + i };
                RenewNaming(sheep, i == 0 ? 30 : 1);
                namedSheep.Add(sheep);
            }
            if (NamingSlot("new") != namedSheep[0] || NamingSlot("id:42") != namedSheep[42])
                throw new InvalidOperationException("Naming cap or oldest slot");
            var first = NamingSlot("id:0");
            namedSheep.Remove(first);
            namedSheep.Add(first);
            if (NamingSlot("new").Viewer != "id:1") throw new InvalidOperationException("Naming renewal order");
            namedSheep.Clear();
        }

        public int LabFootScoreDelta { get; private set; }
        public int LabFollowers => followers;
        public float LabBallDiameter => radius * 2f;
        public float LabHeroSize { get; private set; } = 1f;
        public float LabSheepSize { get; private set; } = 1f;

        public void LabSetSizes(float hero, float sheep)
        {
            LabSheepSize = sheep;
            if (hero == LabHeroSize || !player || !player.RocketVisuals) return;
            player.LabResizeVisuals(hero / LabHeroSize);
            LabHeroSize = hero;
        }
        public int LabTotal => flock.Count;
        public int LabAttackers => flock.FindAll(s => s.CloseAttacker).Count;
        public bool LabApproach(bool royal)
        {
            if (royal && king==null) return false;
            foreach(var sheep in flock)
            {
                if (royal ? sheep!=king : sheep.Follows || sheep.MustSeparate) continue;
                if (sheep.JumpDuration>0 || !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink) continue;
                Vector3 pos=sheep.Agent.transform.position;
                if(royal) pos+=sheep.Visual.forward*3;
                player.TeleportAndReset(pos,player.transform.rotation);
                previousPlayerFeet=pos;
                return true;
            }
            return false;
        }

        internal bool LabRunningField => FieldBusy;
        public string LabScheduleField =>
            $"{FieldBusy} mask={LabMixMask} trains={LabTrainHits} flight={flockFlight:F1} " +
            $"shield={shieldSeconds:F1} drops={fallingGifts.Count} diceRuns={diceRuns.Count} gusts={tornadoes.Count}";
        public int LabPeels => bananaRoots.Count;
        public bool LabTrainHit => trainHasHit;
        public bool LabCoatedTrain => trainCoatings.Count > 0 && sightlineShader && sightlineShader.isSupported;
        public float LabCameraDistance => Vector3.Distance(view.transform.position, playerCapsule.bounds.center);
        public bool LabRocketView => orbit && orbit.RocketView;
        public bool LabBlockedView
        {
            get
            {
                var delta = playerCapsule.bounds.center - view.transform.position;
                foreach (var hit in Physics.RaycastAll(view.transform.position, delta.normalized, delta.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(player.transform) &&
                        !hit.collider.GetComponentInParent<Adventure.Player.CameraObstructionIgnore>()) return true;
                return false;
            }
        }
        public bool LabDuel => vacuumRoot;
        public int LabBoxesSent { get; private set; }
        public int LabPacked { get; private set; }
        public int LabEmptyBoxes { get; private set; }
        public void LabCheckPack()
        {
            int active = 0, frontRank = 0;
            foreach (var s in flock)
            {
                if (s.NightWhite && (s.Pursuing || s.CloseAttacker || s == king || (s.Wolf && s.Wolf.enabled) || s.Model.forceRenderingOff))
                    throw new InvalidOperationException("Night sheep took a wolf role");
                if (s.Pursuing) active++;
                if (s.CloseAttacker) frontRank++;
                if (s.CloseAttacker && !s.Pursuing || s.Pursuing && s.RecoverUntil > actionTime)
                    throw new InvalidOperationException("Invalid wolf pursuit state");
            }
            if (active > PackLimit || frontRank > selectedCloseLimit)
                throw new InvalidOperationException($"Pack overflow {active}/{frontRank}");
        }

        public int LabNightWhites => flock.FindAll(s => s.NightWhite).Count;

        public void LabTouchFlock(int n, bool nightWhite = false)
        {
            nextAttackSelection = 0;
            foreach (var sheep in flock)
            {
                if (sheep.NightWhite != nightWhite || sheep.LargeWolf || !sheep.Agent.isOnNavMesh) continue;
                if (!sheep.Agent.Warp(player.FootPosition)) continue;
                sheep.MustSeparate=false;
                sheep.PreviousPosition=player.FootPosition;
                if (--n==0) break;
            }
        }

        public int LabTrainHits => spectacle.Find(g => g.Slot == 17)?.TrainHits ?? 0;
        public bool LabTrainSheepAirborne => flock.Exists(s => s.BubbleBouncing &&
            s.JumpLift.y > 3f && s.Agent.transform.position.y > s.JumpStart.y + 2f);
        public int LabTrainPasses => spectacle.Find(g => g.Slot == 17)?.NextPass ?? 0;
        public int LabRunningTrains
        {
            get
            {
                var gift = spectacle.Find(g => g.Slot == 17);
                if (gift == null) return 0;
                int count = 0;
                foreach (var train in gift.Trains)
                    if (train != null && train.Engine.gameObject.activeInHierarchy &&
                        train.Lane.gameObject.activeInHierarchy) count++;
                return count;
            }
        }
        private Vector3 dodgeHeading;
        private int dodgePass;
        public void LabDodgeTrain(bool dodge)
        {
            var gift = spectacle.Find(g => g.Slot == 17);
            if (!dodge || gift == null || gift.NextPass == 0)
            {
                dodgePass = 0;
                player.TutorialMove = null;
                return;
            }
            var train = gift.Trains[gift.NextPass - 1];
            if (dodgePass != gift.NextPass)
            {
                dodgePass = gift.NextPass;
                var side = train.Lane.right;
                // Pick the closer rail edge unless furniture blocks that exit.
                float Clearance(Vector3 heading)
                {
                    float free = Physics.SphereCast(playerCapsule.bounds.center, playerCapsule.bounds.extents.x,
                        heading, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        ? hit.distance : 4f;
                    return free + Vector3.Dot(player.FootPosition - train.Lane.position, heading);
                }
                dodgeHeading = Clearance(side) > Clearance(-side) ? side : -side;
            }
            var right = dodgeHeading;
            var forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            player.TutorialMove = new Vector2(Vector3.Dot(right, Vector3.Cross(Vector3.up, forward)),
                Vector3.Dot(right, forward));
        }
        public int LabCloneActors()
        {
            int groups = 0, active = 0;
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 9) continue;
                groups++;
                if (gift.Launched != ClonesDue(gift.Age))
                    throw new InvalidOperationException("Unexpected clone launch count");
                foreach (var actor in gift.Actors) if (actor) active++;
            }
            if (groups != 2) throw new InvalidOperationException("Expected two clone groups");
            return active;
        }

        public int LabTrainCount
        {
            get
            {
                int count = 0;
                foreach (var gift in spectacle) if (gift.Slot == 17) count++;
                return count;
            }
        }
        public int LabMixMask =>
            (DryerStriking ? 1 : 0) | (spectacle.Exists(g => g.Slot == 17) ? 2 : 0) |
            (parcels.Count > 0 ? 4 : 0) | (BubbleCombo > 0 ? 8 : 0) |
            (spectacle.Exists(g => g.Slot == 9) ? 16 : 0) | (spectacle.Exists(g => g.Slot == 13) ? 32 : 0) |
            (couriers.Count > 0 ? 64 : 0) | (PalmsBusy ? 128 : 0) |
            ((previewPillows || Array.Exists(pillowStarted, t => t > 0)) ? 256 : 0) | (bananaRoots.Count > 0 ? 512 : 0);
        public string LabMixIssue()
        {
            if (!view || !player || !float.IsFinite(view.transform.position.sqrMagnitude) ||
                !float.IsFinite(player.FootPosition.sqrMagnitude) || !(view.fieldOfView > 0 && view.fieldOfView < 180))
                return "Invalid camera or player";
            if (!vacuumRoot && !usingClaw && (!player.enabled || !playerCapsule.enabled))
                return "Player control disabled";
            if (vacuumRoot && (dryerModel || TrainsBusy)) return "Duel overlap";
            if (parcels.Count > 3) return "Parcel capacity";
            foreach (var sheep in flock)
                if (sheep.Trap != null && (!parcels.Contains(sheep.Trap) || sheep.Follows || driftingFlock.ContainsKey(sheep)))
                    return "Orphaned or already credited parcel sheep";
            return LabIssue();
        }

        public string LabIssue()
        {
            int line=0, giants=0;
            foreach(var s in flock)
            {
                if (!s.Agent) return "羊对象已丢失";
                if (s.Follows) line++;
                if (s.Size==3) giants++;
                if (!(s.Agent.transform.position.sqrMagnitude < float.PositiveInfinity)) return "羊的位置异常";
            }
            if(line!=followers) return "跟随数量与队伍记录不一致";
            if(giants>1) return "场上出现多只羊王";
            if(Round.Status==RoundStatus.Playing && (Round.SheepCount>=SheepRound.MaxSheep) != (Round.SettlementRemaining>0)) return "结算倒计时与抓羊数量不符";
            return null;
        }
    }
}
#endif
