using UnityEditor;
using UnityEngine;
using ToyDash;
[InitializeOnLoad] static class DriftQA {
 static DriftQA(){EditorApplication.playModeStateChanged+=s=>{
 if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("switchqa",false)) EditorApplication.update+=Tick;};}
 public static void Run(){
 if(Application.companyName!="DriftVisualQA")throw new System.Exception("QA isolation");
 
 AssetDatabase.StartAssetEditing();try{foreach(var path in AssetDatabase.GetDependencies("Assets/_Project/Scenes/ToyDash_Playtest.unity")) if(path.EndsWith(".prefab")) AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}finally{AssetDatabase.StopAssetEditing();} UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
 SessionState.SetBool("switchqa",true);EditorApplication.EnterPlaymode();}
 static int stage; static float until;
 static void Tick(){
 if(!EditorApplication.isPlaying || Time.time<until)return;
 try{
 var h=Object.FindFirstObjectByType<SheepHud>();var a=Object.FindFirstObjectByType<SheepArena>();
 if(stage==0){Debug.Log("QA h="+h+" a="+a+" cam="+Camera.main);var cam=Camera.main ?? Object.FindFirstObjectByType<Camera>();var cv=h.GetComponentInParent<Canvas>();if(!cv)cv=GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();cv.renderMode=RenderMode.ScreenSpaceCamera;cv.worldCamera=cam;cv.planeDistance=cam.nearClipPlane+.02f;cam.targetTexture=new RenderTexture(1280,720,24);h.StartRound();until=Time.time+.45f;stage++;return;}
 var r=a.Round;
 Debug.Log($"SWITCH {stage} score={r.Score} darkness={r.Darkness} side={r.Side} remaining={r.SwitchRemaining} gap={r.PointsToSave} feedback={r.SwitchFeedback}");
 if(stage>1){var cam=Camera.main ?? Object.FindFirstObjectByType<Camera>();var old=RenderTexture.active;var pic=new Texture2D(1280,720,TextureFormat.RGB24,false);cam.Render();RenderTexture.active=cam.targetTexture;pic.ReadPixels(new Rect(0,0,1280,720),0,0);pic.Apply();System.IO.File.WriteAllBytes("../frame"+stage+".png",pic.EncodeToPNG());Object.Destroy(pic);RenderTexture.active=old;}
 until=Time.time+.45f;
 switch(stage++){
 case 1:r.LabSetDarkness(1000);r.Tick(14);break;
 case 2:r.Tick(18);break;
 case 3:until=Time.time+.20f;break;
 case 4:r.LabSetDarkness(2000);break;
 case 5:r.Tick(33);break;
 case 6:r.LabSetDarkness(3000);r.Tick(33);until=Time.time+2.9f;break;
 case 7:r.LabSetDarkness(3850);break;
 case 8:r.LabSetDarkness(2080);break;
 case 9:r.LabSetDarkness(3600);break; case 10:r.LabSetDarkness(2100);r.Tick(18);break; case 11:Debug.Log("DRIFT PASS"); EditorApplication.Exit(0);return;
 }
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
 }}



