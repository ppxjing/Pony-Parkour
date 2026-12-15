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
 if(stage>=2 && Time.time>=capture){capture=Time.time+.10f; var c=Camera.main ?? Object.FindFirstObjectByType<Camera>(); var prev=RenderTexture.active; c.Render(); RenderTexture.active=c.targetTexture; var tex=new Texture2D(640,360,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,640,360),0,0);tex.Apply();System.IO.File.WriteAllBytes("../../outputs/ScoreAxis/frames/"+(frame++).ToString("D4")+".png",tex.EncodeToPNG());Object.Destroy(tex);RenderTexture.active=prev;} if(Time.time<until)return; if(stage>=2){var pin=GameObject.Find("Gift PK/Pin").GetComponent<RectTransform>();float expected=Mathf.Clamp(r.RunTotal-r.CatchTotal,-2000,2000)*.221f;Debug.Log("PIN "+stage+" "+pin.anchoredPosition.x+" expected "+expected);if(Mathf.Abs(pin.anchoredPosition.x-expected)>.01f)throw new System.Exception("pin direction");}
 Debug.Log($"SWITCH {stage} score={r.Score} darkness={r.Darkness} side={r.Side} remaining={r.SwitchRemaining} scores={r.CatchTotal}/{r.RunTotal} feedback={r.SwitchFeedback}");
 if(stage>1){var cam=Camera.main ?? Object.FindFirstObjectByType<Camera>();var old=RenderTexture.active;var pic=new Texture2D(640,360,TextureFormat.RGB24,false);cam.Render();RenderTexture.active=cam.targetTexture;pic.ReadPixels(new Rect(0,0,640,360),0,0);pic.Apply();System.IO.File.WriteAllBytes("../../outputs/ScoreAxis/frame"+stage+".png",pic.EncodeToPNG());Object.Destroy(pic);RenderTexture.active=old;}
 until=Time.time+.45f;
 switch(stage++){
 case 1:break;
 case 2:h.ReceiveLiveGift("PurifyFlockS",2,"LUNA",null);until=Time.time+3.3f;break;
 case 3:if(r.CatchTotal!=80)throw new System.Exception("left");r.Push(0,920);break;
 case 4:r.Push(1000,0);break;
 case 5:h.ReceiveLiveComment("RUN");break;
 case 6:if(r.RunLead!=1 || r.SwitchRemaining<=0)throw new System.Exception("chat");h.ReceiveLiveComment("CATCH");break;
 case 7:if(r.SwitchRemaining!=0)throw new System.Exception("cancel");until=Time.time+.8f;break;
 case 8:r.Push(1000,0);until=Time.time+1.3f;break;
 case 9:until=Time.time+2.2f;break;
 case 10:if(r.Side!=Polarity.Chase)throw new System.Exception("mode");r.Push(2000,0);break;
 case 11:r.Push(0,1000);break;
 case 12:r.Push(0,500);break;
 case 13:r.Push(0,1500);break;
 case 14:r.Push(0,2000);until=Time.time+3.4f;break;
 case 15:if(r.Side!=Polarity.Catch)throw new System.Exception("catch");r.Push(0,1000);break;
 case 16:r.Push(2000,0);break;
 case 17:h.LabRestart();h.ReceiveLiveGift("BlackenFlockS",2,"MAX",null);until=Time.time+3.5f;break;
 case 18:if(r.RunTotal!=80 || r.CatchTotal!=0 || r.Side!=Polarity.Chase)throw new System.Exception("80");Debug.Log("PK PASS");EditorApplication.Exit(0);return;
 }
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
 }}
