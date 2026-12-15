using UnityEngine;
using Adventure.Player;
namespace ToyDash {
public sealed partial class SheepArena {
Transform girl; Animator ga; float unit; Light key;
Vector3 center,fwd,side; GiftEffect squad;
Vector3 Loc(float x,float y,float z)=>center+(fwd*x+Vector3.up*y+side*z)*unit;
static float Ease(float v,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
public void Shoot(Camera cam,float time,float angle){
 if(!girl){
 unit=player.transform.localScale.y;
 Debug.Log("STARTSHOT "+unit+" "+playerStart);
 var source=player.GetComponentInChildren<ShepherdAnimator>();
 girl=source.transform.parent;
 ga=source.GetComponentInChildren<Animator>();source.enabled=false;
 player.enabled=false;enabled=false;
 foreach(var item in flock){item.Agent.enabled=false;item.Agent.gameObject.SetActive(false);}
 key=new GameObject("key").AddComponent<Light>();key.type=LightType.Point;key.range=unit*6;
 cam.enabled=false;cam.nearClipPlane=unit*.04f;
 squad=new GiftEffect{Root=new GameObject("Squad").transform};BuildClones(squad,playerStart);
 squad.Mirror=squad.Root.gameObject.AddComponent<MirrorBurst>();squad.Mirror.Setup(cam,squad.Actors,playerStart,false);
 }
 bool clones=time>=5;
 float t=clones?time-5:time;
 center=playerStart-Vector3.up*.03f;
 fwd=Quaternion.Euler(0,angle,0)*Vector3.forward;side=Vector3.Cross(fwd,Vector3.up);
 float catchT=clones?2.18f:3.68f;
 float ret=Ease(t,catchT,catchT+.86f);
 float gx=clones?-8+2.15f*t:-10.8f+3.1f*t;
 float wave=clones?.55f:1.28f;
 float Lane(float q)=>wave*Mathf.Sin(q*2.63f-.72f);
 float gz=Lane(t-.32f)*(clones?.55f:1);
 var run=fwd+side*(Lane(t-.22f)-Lane(t-.42f))*(clones?.95f:1.58f);
 var gp=Loc(gx,0,gz);
 girl.SetPositionAndRotation(gp,Quaternion.LookRotation(run));
 ga.speed=0;ga.Play("Run",0,(t*1.55f+.08f)%1);ga.Update(.001f);
 foreach(var skin in girl.GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=true;
 key.transform.position=gp+unit*(fwd+Vector3.up*2.9f+side);key.color=new Color(1,.84f,.62f);key.intensity=6*unit*unit;
 squad.Root.gameObject.SetActive(clones);
 Vector3 target=gp,focus=gp;
 for(int i=0;i<3;i++){
 var l=flock[i];l.Agent.gameObject.SetActive(true);
 float k=i==0?0:i==1?-1:1;
 float tm=catchT+.25f*Mathf.Abs(k)+.12f*k;
 float m=Ease(t,tm-.08f,tm+.16f), back=Ease(t,tm,tm+.89f);
 float gap=clones?3.2f+.5f*t:Mathf.Max(.48f,3.15f-.71f*t);
 float sx=gx+gap+(clones?-.65f:1.2f)*Mathf.Abs(k);
 float sz=Lane(t+.13f*k)+k*(clones?2:2.45f);
 float hop=Mathf.Sin(Mathf.PI*Ease(t,1.02f+.14f*k,1.62f+.14f*k));
 var sp=Loc(sx,.44f*hop,sz);
 var heading=Quaternion.LookRotation(fwd+side*(Lane(t+.13f*k+.05f)-Lane(t+.13f*k-.05f))*4);
 if(clones){
 var actor=squad.Actors[i];var anim=squad.CloneAnimations[i];
 float front=Ease(t,0,tm);
 var lane=Loc(gx+Mathf.Lerp(.2f, gap-.43f,front)-.65f*Mathf.Abs(k),0,Mathf.Lerp(gz,sz,Ease(t,0,1.55f)));
 var pos=Vector3.Lerp(lane,gp+fwd*.87f*unit+side*k*unit*1.48f,back)+Vector3.up*unit*.75f*Mathf.Sin(back*Mathf.PI);
 var dir=Quaternion.Slerp(Quaternion.LookRotation(sp-lane),Quaternion.LookRotation((gp-lane).normalized),m);
 actor.SetPositionAndRotation(pos,dir);
 if(anim){anim.enabled=false;var an=anim.GetComponentInChildren<Animator>();an.speed=0;an.Play("Run",0,(t*1.76f+.23f*i)%1);an.Update(.001f);if(m>.3f)anim.HoldSheep();}
 sp=Vector3.Lerp(sp,pos+(Vector3.up*.68f+actor.forward*.60f)*unit,m);
 if(i==0)focus=pos;
 }else if(i==0)sp=Vector3.Lerp(sp,gp+unit*(run.normalized*.56f+Vector3.up*.64f),m);
 l.Agent.transform.SetPositionAndRotation(sp,heading);
 l.Visual.localPosition=Vector3.up*(-.045f+.04f*Mathf.Abs(Mathf.Sin(t*13)));
 l.Visual.localRotation=Quaternion.identity;l.Visual.localScale=Vector3.one*1.08f;
 l.Model.sharedMaterial=wildModelMaterial;l.Animator.speed=0;l.Animator.Play("Run",0,(t*2.17f+i*.25f)%1);l.Animator.Update(.001f);
 if(i==0)target=sp;
 }
 Vector3 eye,aim;
 if(!clones){
 aim=Vector3.Lerp(gp,target,.43f)+Vector3.up*.72f*unit;
 float turn=Ease(t,1.66f,3.94f);
 eye=aim+unit*(side*(1.15f+2.85f*turn)-fwd*(4.2f-4.7f*turn)+Vector3.up*(2.35f-1.4f*turn));
 }else{
 aim=Vector3.Lerp(focus,target,.37f)+Vector3.up*.64f*unit;
 float turn=Ease(t,1.15f,2.77f);
 eye=aim+unit*(side*(1.4f+2.35f*turn)-fwd*(5.6f-3.8f*turn)+Vector3.up*(3.12f-2.16f*turn));
 }
 cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));cam.fieldOfView=clones?53:43;
 }
}}

