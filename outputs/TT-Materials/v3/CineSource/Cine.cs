using UnityEngine;
using Adventure.Player;
namespace ToyDash {
public sealed partial class SheepArena {
Transform girl; Animator ga; Sheep lamb; float unit; Light key,rim;
Vector3 center,fwd,side;
Vector3 Loc(float x,float y,float z)=>center+(fwd*x+Vector3.up*y+side*z)*unit;
static float Ease(float v,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
public void Shoot(Camera cam,float t,float angle){
 if(!girl){
 unit=player.transform.localScale.y;
 Debug.Log("CINE "+unit+" "+playerStart+" "+player.FootPosition);
 var source=player.GetComponentInChildren<ShepherdAnimator>();
 girl=source.transform.parent;
 ga=source.GetComponentInChildren<Animator>();source.enabled=false;
 player.enabled=false;enabled=false;
 foreach(var item in flock){item.Agent.enabled=false;item.Agent.gameObject.SetActive(false);}
 lamb=flock[0];lamb.Agent.gameObject.SetActive(true);
 key=new GameObject("key").AddComponent<Light>();rim=new GameObject("rim").AddComponent<Light>();
 foreach(var l in new[]{key,rim}){l.type=LightType.Point;l.range=unit*6;}
 cam.enabled=false;cam.nearClipPlane=unit*.04f;
 }
 center=playerStart-Vector3.up*.03f;
 fwd=Quaternion.Euler(0,angle,0)*Vector3.forward;side=Vector3.Cross(fwd,Vector3.up);
 float evil=Ease(t,3.35f,4.30f),jump=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-3.25f)/1.18f));
 float turn=Ease(t,2.73f,3.24f),flee=Ease(t,4.45f,4.98f);
 float gx=-.86f-2.65f*Mathf.Max(0,2.9f-t)-3.35f*Mathf.Max(0,t-4.77f);
 float sx=.55f-1.85f*Mathf.Max(0,2.75f-t)-3.52f*Mathf.Max(0,t-5.04f);
 float wt=Ease(t,3.37f,3.8f);
 key.transform.position=Loc(gx+.4f,2.5f,1.7f);key.color=Color.Lerp(new Color(1,.75f,.45f),new Color(.5f,.66f,1),wt);key.intensity=5.4f*unit*unit;
 rim.transform.position=Loc(sx,1.7f,-1.35f);rim.color=Color.Lerp(new Color(1,.86f,.5f),new Color(1,.04f,.19f),wt);rim.intensity=(4+8*jump)*unit*unit;
 if(t>=3.4f)Round.LabSetDarkness(3050);
 girl.SetPositionAndRotation(Loc(gx,0,0),Quaternion.AngleAxis(-180*flee,Vector3.up)*Quaternion.LookRotation(fwd));
 ga.speed=0;ga.Play(t<2.81f||t>4.6f?"Run":"Idle",0,(t*1.38f+.08f)%1);ga.Update(.001f);
 float reach=Ease(t,2.08f,2.60f)*(1-Ease(t,3,3.45f));
 girl.position+=fwd*.93f*unit*reach;
 girl.RotateAround(girl.position+Vector3.up*.65f*unit,side,-24*reach);
 foreach(Transform b in girl.GetComponentsInChildren<Transform>(true)){
 
 if((b.name.EndsWith("Arm")||b.name.EndsWith("UpperArm"))&&b.childCount>0){
 var d=b.GetChild(0).position-b.position;
 b.rotation=Quaternion.Slerp(b.rotation,Quaternion.FromToRotation(d,fwd-Vector3.up*.50f)*b.rotation,reach);
 }}
 foreach(var skin in girl.GetComponentsInChildren<SkinnedMeshRenderer>()){skin.updateWhenOffscreen=true;skin.enabled=false;skin.enabled=true;}
 var tr=lamb.Agent.transform;tr.SetPositionAndRotation(Loc(sx,jump*.54f,t>4.5f?-.16f*Ease(t,4.5f,5):0),Quaternion.AngleAxis(-180*turn,Vector3.up)*Quaternion.LookRotation(fwd));
 lamb.Visual.localPosition=Vector3.up*(-.045f+.034f*Mathf.Sin(t*12.88f)*Mathf.Sin(t*12.88f));lamb.Visual.localRotation=Quaternion.identity;lamb.Visual.localScale=Vector3.one*(1.06f+.72f*evil);
 lamb.Model.sharedMaterial=t<3.4f?wildModelMaterial:chaseModelMaterial;
 lamb.Animator.speed=0;lamb.Animator.Play("Run",0,(t<2.76f?t*2.2f:t<4.83f?.1f:t*2.05f)%1);lamb.Animator.Update(.001f);
 preyScaleWeight=evil;UpdatePreyHorns(lamb);
 float mid=(gx+sx)/2;
 Vector3 eye,aim;float lens=40;
 if(t<1.42f){eye=Loc(mid+1.05f,.85f,6.1f-t*1.15f);aim=Loc(mid,.73f,0);}
 else if(t<2.1f){eye=Loc(gx-1.85f,1.28f,1.44f);aim=Loc(sx-.70f,.66f,0);lens=40;}
 else if(t<2.71f){eye=Loc(mid+.05f,.72f,2.24f-(t-2.1f)*.68f);aim=Loc(mid+.18f,.74f,0);lens=49;}
 else if(t<4.48f){girl.position+=Vector3.up*100;eye=Loc(sx-1.84f-.54f*evil+.23f*turn,.39f-.09f*turn,.82f-.66f*turn);aim=Loc(sx,.39f+jump*.54f+evil*.27f,0);lens=35+evil*20;}
 else if(t<5.1f){tr.position+=Vector3.up*100;eye=Loc(gx+1.55f-(t-4.42f)*.49f,1.29f,.70f);aim=Loc(gx,1.21f,0);lens=33;}
 else if(t<6.75f){eye=Loc(mid-.72f,.72f,4.06f-(t-5.1f)*.45f);aim=Loc(mid,.76f,0);}
 else{eye=Loc(gx-3.2f+(t-6.75f)*.79f,.6f,2.24f);aim=Loc(gx+.25f,.78f,-.29f);}
 cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));cam.fieldOfView=lens;
 }
}}
