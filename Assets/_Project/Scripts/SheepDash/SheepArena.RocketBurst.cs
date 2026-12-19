using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Material rocketBurstInk;
        private AudioClip rocketThump, rocketBoom;
        private MaterialPropertyBlock burstProperties;
        private static readonly int RocketBeat = Shader.PropertyToID("_Beat");
        internal float RocketPunch { get; private set; }

        private enum BurstLayer { Flash, Blast, Wave, Ribbon }

        private Renderer[] CreateBurstLayers(Transform root)
        {
            if (!rocketBurstInk)
            {
                burstProperties = new MaterialPropertyBlock();
                rocketBurstInk = new Material(Resources.Load<Shader>("ToyDash/RocketBurst"));
                rocketThump = RocketSound(false);
                rocketBoom = RocketSound(true);
            }
            var layers = new Renderer[3];
            for (int i = 0; i < layers.Length; i++)
            {
                Transform layer = Mark(root,PrimitiveType.Quad,Vector3.zero,Vector3.one,rocketBurstInk);
                layer.name = ((BurstLayer)i).ToString();
                var renderer = layer.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.enabled = false;
                layers[i] = renderer;
            }
            return layers;
        }

        private void BuildRocketBurst(GiftEffect gift)
        {
            gift.BurstLayers = CreateBurstLayers(gift.Root);
            gift.RocketTrail.sharedMaterial = rocketBurstInk;
            gift.RocketTrail.widthMultiplier = 1;
            gift.RocketTrail.startWidth = .13f;
            gift.RocketTrail.endWidth = .36f;
            gift.RocketTrail.loop = false;
        }

        private void DrawRocketBurst(GiftEffect gift, float elapsed, bool finale, float radius)
        {
            float hitAge = elapsed-.18f;
            float power = finale ? 1.3f : 1;
            float impact = gift.RocketLanded ? Mathf.Clamp01(1-hitAge/.19f) : 0;
            RocketPunch = Mathf.Max(Mathf.Clamp01(1-elapsed/.11f),impact)*power;
            if (gift.RocketTrail.enabled)
            {
                burstProperties.SetVector(RocketBeat,new Vector4(elapsed/.32f,(float)BurstLayer.Ribbon,0,0));
                gift.RocketTrail.SetPropertyBlock(burstProperties);
            }
            for (int i = 0; i < gift.BurstLayers.Length; i++)
            {
                var layer = gift.BurstLayers[i];
                bool flash = i == (int)BurstLayer.Flash;
                bool ground = i == (int)BurstLayer.Wave;
                float age = flash ? elapsed/.14f : hitAge/(ground ? .34f : .39f);
                layer.enabled = gift.FiredAt >= 0 && age >= 0 && age < 1;
                if (!layer.enabled) continue;
                Vector3 position = flash ? gift.Muzzle : gift.Landing;
                float distance = Vector3.Distance(position,view.transform.position);
                float diameter;
                if (ground)
                {
                    diameter = radius*2.4f;
                    position.y += .055f;
                }
                else
                {
                    // Pull the flash just in front of the contact surface, including vertical walls.
                    position = Vector3.MoveTowards(position,view.transform.position,Mathf.Min(distance*.1f,.33f));
                    diameter = flash ? .88f : Mathf.Min(7.4f,distance*1.32f);
                    if (!flash) position += Vector3.up*(diameter*(.047f+.09f*age));
                }
                layer.transform.SetPositionAndRotation(position,ground ? Quaternion.Euler(90,0,0) : view.transform.rotation);
                layer.transform.localScale = Vector3.one*(diameter*power*(.69f+.31f*Mathf.SmoothStep(0,1,age*4)));
                burstProperties.SetVector(RocketBeat,new Vector4(age,i,gift.Applied ? 1 : 0,finale ? 1 : 0));
                layer.SetPropertyBlock(burstProperties);
            }
        }

        private static AudioClip RocketSound(bool impact)
        {
            const int rate = 44100;
            float duration = impact ? .58f : .26f;
            float[] samples = new float[Mathf.CeilToInt(rate*duration)];
            var noise = new System.Random(147);
            float rumble = 0, phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i/(float)rate;
                float hiss = (float)noise.NextDouble()*2-1;
                rumble = Mathf.Lerp(rumble,hiss,impact ? .048f : .16f);
                float hz = impact ? 48+104*Mathf.Exp(-31*t) : 83+275*Mathf.Exp(-48*t);
                phase += 2*Mathf.PI*hz/rate;
                float body = (.56f*Mathf.Sin(phase)+.2f*Mathf.Sin(phase*1.97f))*Mathf.Exp(-(impact ? 9 : 21)*t);
                float snap = .39f*hiss*Mathf.Exp(-72*t)+rumble*1.75f*Mathf.Exp(-(impact ? 6 : 15)*t);
                float envelope = Mathf.Min(1,t*750)*Mathf.Clamp01((duration-t)*30);
                samples[i] = Mathf.Clamp(body+snap,-.95f,.95f)*envelope;
            }
            var clip = AudioClip.Create(impact ? "Ram impact" : "Ram launch",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }
    }
}
