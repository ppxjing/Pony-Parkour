using UnityEditor;
using UnityEngine;
using ToyDash;
[InitializeOnLoad] static class PKQA {
 static PKQA(){EditorApplication.playModeStateChanged+=s=>{
 if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("switchqa",false)) EditorApplication.update+=Tick;};}
 public static void Run(){
 if(Application.companyName!="MoodAxisQA")throw new System.Exception("QA isolation");
 
 Debug.Log("RULES FAILED "+SheepLabChecks.Rules(Debug.Log)); AssetDatabase.StartAssetEditing();try{foreach(var path in AssetDatabase.GetDependencies("Assets/_Project/Scenes/ToyDash_Playtest.unity")) if(path.EndsWith(".prefab")) AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}finally{AssetDatabase.StopAssetEditing();} UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
 SessionState.SetBool("switchqa",true);EditorApplication.EnterPlaymode();}
 static int stage, frame; static float capture; static float until;
 static void Tick(){
 if(!EditorApplication.isPlaying)return;
 try{
 var h=Object.FindFirstObjectByType<SheepHud>();var a=Object.FindFirstObjectByType<SheepArena>();
 if(stage==0){Debug.Log("QA h="+h+" a="+a+" cam="+Camera.main);var cam=Camera.main ?? Object.FindFirstObjectByType<Camera>();var cv=h.GetComponentInParent<Canvas>();if(!cv)cv=GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();cv.renderMode=RenderMode.ScreenSpaceCamera;cv.worldCamera=cam;cv.planeDistance=cam.nearClipPlane+.02f;cam.targetTexture=new RenderTexture(640,360,24);h.StartRound();until=Time.time+.45f;stage++;return;}
 var r=a.Round;
 if(stage>=2 && Time.time>=capture){capture=Time.time+.10f; var c=Camera.main ?? Object.FindFirstObjectByType<Camera>(); var prev=RenderTexture.active; c.Render(); RenderTexture.active=c.targetTexture; var tex=new Texture2D(640,360,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,640,360),0,0);tex.Apply();System.IO.File.WriteAllBytes("../../outputs/IdleBar/frames/"+(frame++).ToString("D4")+".png",tex.EncodeToPNG());Object.Destroy(tex);RenderTexture.active=prev;} if(Time.time<until)return; if(stage>=2){var pin=GameObject.Find("Gift PK/Pin").GetComponent<RectTransform>();float expected=(r.Darkness-2000)*.221f;Debug.Log("PIN "+stage+" "+pin.anchoredPosition.x+" expected "+expected);if(Mathf.Abs(pin.anchoredPosition.x-expected)>2)throw new System.Exception("pin direction");}
 Debug.Log($"SWITCH {stage} score={r.Score} darkness={r.Darkness} side={r.Side} remaining={r.SwitchRemaining} gap={r.RunGiftScore} feedback={r.SwitchFeedback}");
 if(stage>1){var cam=Camera.main ?? Object.FindFirstObjectByType<Camera>();var old=RenderTexture.active;var pic=new Texture2D(640,360,TextureFormat.RGB24,false);cam.Render();RenderTexture.active=cam.targetTexture;pic.ReadPixels(new Rect(0,0,640,360),0,0);pic.Apply();System.IO.File.WriteAllBytes("../../outputs/IdleBar/frame"+stage+".png",pic.EncodeToPNG());Object.Destroy(pic);RenderTexture.active=old;}
 until=Time.time+.45f;
 switch(stage++){
 case 1:until=Time.time+6;break;
 case 2:if(r.Darkness!=2000 || r.SwitchRemaining!=0 || r.Side!=Polarity.Catch)throw new System.Exception("Idle motion");foreach(var art in GameObject.Find("Gift PK").GetComponentsInChildren<UnityEngine.UI.RawImage>())if(art.name=="Arrow" && art.enabled)throw new System.Exception("Idle arrow");Debug.Log("IDLE PASS");h.ReceiveLiveGift("PurifyFlockS",1,"LUNA",null);h.ReceiveLiveGift("BlackenFlockS",1,"MAX",null);until=Time.time+1.5f;break;
 case 3:until=Time.time+1.8f;break;
 case 4:if(r.CatchGiftScore!=40||r.RunGiftScore!=40||r.Darkness!=2000)throw new System.Exception("pair "+r.CatchGiftScore+" "+r.RunGiftScore+" "+r.Darkness);r.Push(100,0);break;
 case 5:until=Time.time+2.27f;break;
 case 6:r.Push(0,100);until=Time.time+.17f;break;
 case 7:r.Push(850,0);until=Time.time+1.4f;break;
 case 8:until=Time.time+1.8f;break;
 case 9:if(r.Side!=Polarity.Chase)throw new System.Exception("No run");r.Push(0,1000);break;
 case 10:until=Time.time+2.8f;break;
 case 11:if(r.Side!=Polarity.Catch)throw new System.Exception("No catch");r.Push(0,12200);break;
 case 12:r.Push(320,0);break;
 case 13:h.ReceiveLiveComment("CATCH");break;
 case 14:if(r.CatchGiftScore!=13340 || r.RunGiftScore!=1310 || r.Darkness!=319)throw new System.Exception("comment scoring");h.LabRestart();break;
 case 15:r.LabSetDarkness(2000);if(r.CatchGiftScore!=0 ||r.RunGiftScore!=0)throw new System.Exception("reset");h.ReceiveLiveGift("PurifyFlockM",1,"MIA",null);h.ReceiveLiveGift("BlackenFlockM",1,"JAY",null);until=Time.time+2.6f;break;
 case 16:h.ReceiveLiveGift("PurifyFlockL",1,"LUNA",null);h.ReceiveLiveGift("BlackenFlockL",1,"MAX",null);until=Time.time+1.7f;break;
 case 17:until=Time.time+3.2f;break;
 case 18:r.LabSetDarkness(3550);until=Time.time+.5f;break;
 case 19:h.LabRestart();r.LabSetDarkness(1250);h.ReceiveLiveGift("BlackenFlockS",2,"MAX",null);until=Time.time+1.55f;break;
 case 20:if(r.Darkness<=1250 || r.Side!=Polarity.Catch)throw new System.Exception("run push");until=Time.time+1.6f;break;
 case 21:if(r.RunGiftScore!=80 || r.CatchGiftScore!=0 || r.Darkness!=1330)throw new System.Exception("80 run");r.LabSetDarkness(2750);h.ReceiveLiveGift("PurifyFlockM",1,"LUNA",null);until=Time.time+2.3f;break;
 case 22:if(r.Darkness>=2750 || r.Side!=Polarity.Chase)throw new System.Exception("catch push");h.LabRestart();h.ReceiveLiveGift("BlackenFlockS",2,"MAX",null);until=Time.time+1.8f;break;
 case 23:if(r.Side!=Polarity.Catch || r.SwitchRemaining<=0)throw new System.Exception("expected warning");until=Time.time+1.8f;break;
 case 24:if(r.Side!=Polarity.Chase || r.Darkness!=2080 || r.RunGiftScore!=80 || r.CatchGiftScore!=0)throw new System.Exception("expected prey at 80");Debug.Log("PK PASS");EditorApplication.Exit(0);return;
 }
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
 }}





