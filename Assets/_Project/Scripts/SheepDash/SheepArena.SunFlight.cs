using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            public LineRenderer SunTrail, SunCore;
        }

        sealed class SunWave
        {
            public float Age, NextLaunch;
            public int Launched;
        }
        readonly System.Collections.Generic.List<SunWave> sunWaves = new();
        CatchPop sunTally;
        int sunCaught;
        readonly System.Collections.Generic.List<(Sheep animal,float rank)> sunCandidates = new(300);

        void TickSunWaves(Vector3 feet, float dt, bool canLaunch)
        {
            int gifts = Round.TakeSunGifts();
            for (int i = 0; i < gifts; i++) sunWaves.Add(new SunWave());
            for (int i = sunWaves.Count - 1; i >= 0; i--)
            {
                var wave = sunWaves[i];
                wave.Age += dt;
                if (canLaunch && wave.Age >= wave.NextLaunch) LaunchSunSheep(feet, wave);
                if (wave.Launched >= SheepRound.SkySheepLimit || wave.Age >= 2f) sunWaves.RemoveAt(i);
            }
        }

        void LaunchSunSheep(Vector3 feet, SunWave wave)
        {
            wave.NextLaunch = wave.Age + .065f;
            int due = Mathf.Min(SheepRound.SkySheepLimit, 1 + Mathf.FloorToInt(wave.Age * SheepRound.SkySheepLimit / 1.7f));
            sunCandidates.Clear();
            Vector3 right = view ? view.transform.right : Vector3.right;
            foreach (var s in flock)
            {
                if (s == king || s.Follows || s.MustSeparate || s.Trap != null ||
                    s.MagnetPull || s.BubbleBouncing || s.JumpDuration > 0 || s.HammerReserved ||
                    s.StarReserved || driftingFlock.ContainsKey(s) || !s.Agent.isOnNavMesh ||
                    s.Agent.isOnOffMeshLink || !s.Model || !s.Model.enabled) continue;
                var delta = s.Agent.transform.position - feet;
                float distance = delta.magnitude;
                if (distance < .8f) continue;
                float side = Vector3.Dot(delta,right);
                float rank = Mathf.Min(4f,Mathf.Abs(side)) - Mathf.Abs(distance-4.5f);
                if (distance <= 8f) rank += 24;
                if (view)
                {
                    var p = view.WorldToViewportPoint(s.Visual.position + Vector3.up*.3f);
                    if (p.z > 0 && p.x > .04f && p.x < .96f && p.y > .05f && p.y < .9f) rank += 16;
                }
                sunCandidates.Add((s,rank));
            }
            sunCandidates.Sort((a,b)=>b.rank.CompareTo(a.rank));
            for (int i=0;i<sunCandidates.Count && wave.Launched<due;i++)
                BeginSunFlight(sunCandidates[i].animal,feet,right,++wave.Launched);
            sunCandidates.Clear();
        }

        void BeginSunFlight(Sheep pick, Vector3 feet, Vector3 right, int launchIndex)
        {
            if (Round.Side == Polarity.Chase) ApplySheepAppearance(pick, false, false);
            // Reserve the real sheep. Its agent stays on the floor so an interrupted flight can resume safely.
            pick.MagnetPull = true;
            pick.Agent.isStopped = true;
            pick.JumpStart = pick.Visual.position;
            pick.JumpEnd = pick.Agent.nextPosition;
            pick.JumpElapsed = 0;
            pick.JumpDuration = .56f + .16f*pick.PathPhase;
            float sign = Vector3.Dot(pick.JumpStart-feet,right) < 0 ? -1 : 1;
            pick.JumpLift = Vector3.up*(.95f + .22f*(launchIndex%7)) + right*(sign*(.4f+pick.PathPhase));
            pick.SunTrail = SkyRibbon(pick.Agent.transform, .18f, new Color(1,.55f,.025f,.84f));
            pick.SunCore = SkyRibbon(pick.Agent.transform, .056f, new Color(1,1,.78f,1));
            pick.SunCore.sortingOrder = 1;
        }

        LineRenderer SkyRibbon(Transform parent, float width, Color color)
        {
            if (!haloMaterial) haloMaterial = new Material(Shader.Find("Sprites/Default"));
            var line = new GameObject("Sky trail").AddComponent<LineRenderer>();
            line.transform.SetParent(parent,false);
            line.sharedMaterial = haloMaterial;
            line.useWorldSpace = true;
            line.positionCount = 10;
            line.startWidth = 0;
            line.endWidth = width;
            line.startColor = new Color(color.r,color.g,color.b,0);
            line.endColor = color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void CancelSunFlight(Sheep s)
        {
            Destroy(s.SunTrail.gameObject);
            Destroy(s.SunCore.gameObject);
            s.SunTrail = s.SunCore = null;
            s.MagnetPull = false;
            s.JumpDuration = 0;
            s.Visual.localPosition = Vector3.zero;
            s.Visual.localScale = Vector3.one*s.VisualSize;
            s.Visual.localRotation = Quaternion.identity;
            s.NextPathUpdate = 0;
            if (s.Agent.isOnNavMesh) s.Agent.isStopped = SheepMovementHeld(s);
        }

        bool FlySunSheep(Sheep s, Vector3 feet, float dt)
        {
            s.JumpElapsed += dt;
            float t = Mathf.Clamp01(s.JumpElapsed/s.JumpDuration);
            Vector3 goal = feet + Vector3.up*.45f;
            Vector3 pos = JumpPosition(s.JumpStart,goal,t,s.JumpLift);
            s.Visual.position = pos;
            float arc = 4*t*(1-t);
            s.Visual.localScale = Vector3.one*(s.VisualSize*(1+.12f*arc)*(1-.72f*Mathf.SmoothStep(0,1,(t-.72f)/.28f)));
            Vector3 forward = Vector3.ProjectOnPlane(goal-s.JumpStart,Vector3.up);
            if (forward.sqrMagnitude > .001f)
                s.Visual.rotation = Quaternion.LookRotation(forward)*Quaternion.Euler(52*t-26,0,12*arc);
            for (int i=0;i<s.SunTrail.positionCount;i++)
            {
                float u = Mathf.Lerp(Mathf.Max(0,t-.42f),t,i/(s.SunTrail.positionCount-1f));
                Vector3 point = JumpPosition(s.JumpStart,goal,u,s.JumpLift) + Vector3.up*.24f;
                s.SunTrail.SetPosition(i,point);
                s.SunCore.SetPosition(i,point);
            }
            if (t < 1) return false;
            if (!Round.TryCollectSunSheep())
            {
                CancelSunFlight(s);
                return false;
            }
            // Keep a single running total instead of stacking a hundred labels.
            if (sunTally == null || !sunTally.Plus || Time.time - sunTally.Start >= PlusDuration)
            {
                sunCaught = 0;
                if (!giftCanvas) giftCanvas = GameObject.Find("Toy Dash Canvas");
                if (giftCanvas && view)
                {
                    sunTally = new CatchPop();
                    AttachCatchAmount(giftCanvas, sunTally, 1);
                    catchPops.Add(sunTally);
                }
            }
            if (sunTally != null && sunTally.Plus)
            {
                sunTally.Head = feet + Vector3.up*1.35f;
                sunTally.Start = Time.time;
                sunTally.PlusText.text = (++sunCaught).ToString("+0;-0;0");
            }
            if (actionTime - flockCatchTime >= .14f) ShowFlockCatch(feet);
            PlayCatchSound();
            RemoveGiftSheep(s);
            return true;
        }
    }
}
