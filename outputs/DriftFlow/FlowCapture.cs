using UnityEditor;
using UnityEngine;
using ToyDash;
[InitializeOnLoad] static class DriftQA {
 static DriftQA(){EditorApplication.playModeStateChanged+=s=>{
 if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("switchqa",false)) EditorApplication.update+=Tick;};}
 public static void Run(){
 if(Application.companyName!="DriftVisualQA")throw new System.Exception("QA isolation");
 
 UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
 SessionState.SetBool("switchqa",true);EditorApplication.EnterPlaymode();}
 static int stage; static float until; static int firstFrame;
 static void Tick(){
 if(!EditorApplication.isPlaying || Time.time<until)return;
 try{
 var h=Object.FindFirstObjectByType<SheepHud>();var a=Object.FindFirstObjectByType<SheepArena>();
 if(stage==0){var cam=Camera.main;var cv=h.GetComponentInParent<Canvas>();if(!cv)cv=GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();cv.renderMode=RenderMode.ScreenSpaceCamera;cv.worldCamera=cam;cv.planeDistance=cam.nearClipPlane+.02f;cam.targetTexture=new RenderTexture(1280,720,24);Time.captureFramerate=20;h.StartRound();until=Time.time+.45f;stage++;return;}
 var r=a.Round;
 if(stage==1){r.LabSetDarkness(1000);r.Tick(35);stage++;firstFrame=Time.frameCount;return;}
 if(Time.frameCount==firstFrame)return;
 firstFrame=Time.frameCount;
 int n=stage-2;
 if(n<40 || n>=100 && n<140){
 var cam=Camera.main;var old=RenderTexture.active;var pic=new Texture2D(560,108,TextureFormat.RGB24,false);cam.Render();RenderTexture.active=cam.targetTexture;pic.ReadPixels(new Rect(360,0,560,108),0,0);pic.Apply();System.IO.File.WriteAllBytes("../clip/"+n+".png",pic.EncodeToPNG());Object.Destroy(pic);RenderTexture.active=old;
 }
 if(n==39){r.LabSetDarkness(3000);r.Tick(35);}
 if(n==139){Debug.Log("FLOW CAPTURE PASS");EditorApplication.Exit(0);return;}
 stage++;
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
 }}
