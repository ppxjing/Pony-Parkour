using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float CartonSize = 1.55f;
        private const float FlightTime = .84f;
        private const float LastArrival = .38f + (ParcelsPerGroup - 1) * .088f + FlightTime;
        private Transform gate, crook, castingArm, castingHand;
        private Light deliveryLight;
        private Material gatePaint, burstPaint, ribbonPaint, woolPaint;
        private ToyDashColorGrade deliveryGrade;
        private float gateAge, gateWidth;
        private MaterialPropertyBlock burstSettings;

        private Transform DeliveryQuad(Transform parent, Material paint, string label)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = label;
            quad.transform.SetParent(parent,false);
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            quad.GetComponent<Renderer>().sharedMaterial = paint;
            return quad.transform;
        }

        private LineRenderer DeliveryLine(Transform parent, int count, float width)
        {
            var line = new GameObject("Gold filament").AddComponent<LineRenderer>();
            line.transform.SetParent(parent,false);
            line.sharedMaterial = ribbonPaint;
            line.positionCount = count;
            line.startWidth = width;
            line.endWidth = .003f;
            line.startColor = new Color(1,.93f,.54f);
            line.endColor = new Color(1,.38f,.025f,0);
            return line;
        }

        private Vector3 BeginDelivery(Vector3 feet)
        {
            if (!gatePaint)
            {
                gatePaint = new Material(Resources.Load<Shader>("ToyDash/ParcelGate"));
                woolPaint = new Material(Resources.Load<Shader>("ToyDash/ParcelPuff"));
                burstPaint = new Material(gatePaint);
                burstPaint.SetFloat("_Burst",1);
                ribbonPaint = new Material(Shader.Find("Sprites/Default"));
            }
            if (!gate)
            {
                gate = DeliveryQuad(transform,gatePaint,"Express Gate");
                deliveryLight = gate.gameObject.AddComponent<Light>();
                deliveryLight.color = new Color(1,.54f,.12f);
                deliveryLight.range = 13;
                deliveryGrade = view.GetComponent<ToyDashColorGrade>();
                foreach (var bone in player.GetComponentsInChildren<Transform>())
                {
                    if (bone.name == "mixamorig_RightArm") castingArm = bone;
                    if (bone.name == "mixamorig_RightHand") castingHand = bone;
                }
                if (castingHand)
                {
                    var staff = DeliveryLine(transform,19,.048f);
                    crook = staff.transform;
                    staff.useWorldSpace = false;
                    staff.endWidth = staff.startWidth;
                    staff.endColor = new Color(1,.68f,.09f);
                    staff.SetPosition(0,Vector3.down*.62f);
                    for (int i=0; i<18; i++)
                    {
                        float a = i * 4.4f / 17;
                        staff.SetPosition(i+1,new Vector3(.16f*(1-Mathf.Cos(a)),.92f+.16f*Mathf.Sin(a),0));
                    }
                }
            }
            gateAge = 0;
            float depth = Vector3.Distance(view.transform.position,feet)+.8f;
            gate.position = view.ViewportToWorldPoint(new Vector3(.5f,.665f,depth));
            gate.rotation = view.transform.rotation;
            gateWidth = 2 * depth * Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f) * Mathf.Min(1.26f,view.aspect*.73f);
            gate.localScale = Vector3.zero;
            return gate.position;
        }

        private void TickDelivery()
        {
            if (!gate) return;
            gateAge += Time.deltaTime;
            float pulse = Mathf.SmoothStep(0,1,gateAge/.36f) * Mathf.SmoothStep(1,0,(gateAge-1.5f)/.64f);
            gate.localScale = new Vector3(1,.335f,1)* (gateWidth*pulse);
            gatePaint.SetFloat("_Phase",gateAge);
            deliveryLight.intensity = 1.6f*pulse;
            if (deliveryGrade) deliveryGrade.SetDelivery(pulse);
            if (crook && castingHand)
            {
                if (castingArm)
                {
                    Vector3 reach = castingHand.position-castingArm.position;
                    Vector3 aim = (gate.position-castingArm.position).normalized + Vector3.up*.7f;
                    castingArm.rotation = Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(reach,aim),pulse)*castingArm.rotation;
                }
                crook.SetPositionAndRotation(castingHand.position, Quaternion.LookRotation(ViewForward())*Quaternion.Euler(13,0,-15));
                crook.localScale = Vector3.one*pulse;
            }
            if (gateAge >= 2.14f) EndDelivery();
        }

        private void EndDelivery()
        {
            if (deliveryGrade) deliveryGrade.SetDelivery(0);
            if (gate) Destroy(gate.gameObject);
            if (crook) Destroy(crook.gameObject);
            gate = crook = null;
        }

        private static Vector3 DeliveryPath(Parcel box, float t)
        {
            return Vector3.Lerp(box.Origin,box.Floor,t) + (Vector3.up*1.6f+box.Bend)*(4f*t*(1-t));
        }

        private void AnimateDelivery(Parcel box, float t)
        {
            if (box.Age < box.Launch) return;
            if (!box.Landed)
            {
                if (!box.Root.gameObject.activeSelf) box.Root.gameObject.SetActive(true);
                box.Root.position = DeliveryPath(box,t);
                box.Root.rotation = box.Facing * Quaternion.Euler(25*(1-t),125*(1-t),-20*(1-t));
                box.Root.localScale = Vector3.one * Mathf.SmoothStep(.05f,CartonSize,t*t);
                for (int i=0; i<box.Ribbon.positionCount; i++)
                    box.Ribbon.SetPosition(i,DeliveryPath(box,Mathf.Max(0,t-i*.032f)));
                return;
            }
            if (!box.Impact) return;
            float age = box.Age-box.Launch-FlightTime;
            float squash = .22f*Mathf.Sin(Mathf.Clamp01(age/.21f)*Mathf.PI);
            box.Root.localScale = new Vector3(1+squash*.5f,1-squash,1+squash*.5f)*CartonSize;
            float phase = Mathf.Clamp01(age/.52f);
            box.Impact.localScale = Vector3.one * Mathf.Lerp(1.35f,4.2f,Mathf.Sqrt(phase));
            burstSettings ??= new MaterialPropertyBlock();
            burstSettings.SetFloat("_Phase",phase);
            box.Impact.GetComponent<Renderer>().SetPropertyBlock(burstSettings);
            if (phase >= 1) Destroy(box.Impact.gameObject);
        }

        private void LandingBurst(Parcel box)
        {
            Destroy(box.Ribbon.gameObject);
            box.Impact = DeliveryQuad(box.Root,burstPaint,"Delivery wave");
            box.Impact.localRotation = Quaternion.Euler(90,0,0);
            box.Impact.localPosition = Vector3.up*.045f;
            var dust = new GameObject("Wool puffs").AddComponent<ParticleSystem>();
            dust.transform.SetParent(box.Root,false);
            dust.transform.localPosition = Vector3.up*.08f;
            dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.duration = .55f;
            main.gravityModifier = 1.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = woolPaint;
            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
            dust.Play();
            for (int i=0;i<32;i++)
            {
                Vector3 axis = Quaternion.Euler(0,i*137.5f,0)*Vector3.forward;
                dust.Emit(new ParticleSystem.EmitParams {
                    position = box.Floor+axis*.83f+Vector3.up*.12f,
                    velocity = axis*Random.Range(1f,4f)+Vector3.up*Random.Range(1.4f,4f),
                    startSize = Random.Range(.19f,.54f), startLifetime = Random.Range(.28f,.58f),
                    startColor = i%4 == 0 ? new Color(1,.57f,.13f) : new Color(1,.92f,.8f,.91f),
                    rotation = i*33f
                },1);
            }
        }
    }
}
