#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ToyDash;

// Run in an isolated Unity project with GiftAudioMix and Resources/ToyDash/GiftAudio.
public static class GiftAudioCheck
{
    public static void Begin()
    {
        SessionState.SetBool("GiftAudioCheck", true);
        EditorApplication.EnterPlaymode();
    }

    static void Require(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!SessionState.GetBool("GiftAudioCheck", false)) return;
        SessionState.EraseBool("GiftAudioCheck");
        Run();
    }

    static void Run()
    {
        try
        {
            var host = new GameObject();
            if (!UnityEngine.Object.FindFirstObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            Debug.Log($"DSP {AudioSettings.dspTime} rate {AudioSettings.outputSampleRate}");
            var room = host.AddComponent<AudioSource>();
            room.volume = .55f;
            var mix = new GiftAudioMix(host);
            mix.Bind(room);
            var clips = Resources.LoadAll<AudioClip>("ToyDash/GiftAudio");
            Require(clips.Length == 27, "clip count");
            foreach (var c in clips)
            {
                var data = new float[c.samples];
                Require(c.GetData(data, 0), c.name);
                float peak = data.Max(x => Mathf.Abs(x));
                float rms = Mathf.Sqrt(data.Average(x => x*x));
                Debug.Log($"AUD {c.name} peak={peak:F3} rms={rms:F3}");
                Require(peak>.1f && peak<.96f && rms>.06f && rms<.18f, c.name);
            }
            var sources = host.GetComponents<AudioSource>();
            Require(sources.Length == 6, "voice count");
            var theme = sources[1];
            for (int i=0; i<26; i++)
            {
                mix.Reset();
                mix.Cue(i,false);
                bool native = i==4 || i==20 || i==21 || i==25;
                Require(sources.Count(v=>v.isPlaying)==(native?0:1),"slot "+i+" assigned="+sources.Count(v=>v.clip)+" playing="+sources.Count(v=>v.isPlaying));
            }
            mix.Reset();
            for (int i=0; i<128; i++) mix.Cue(1,false);
            Require(sources.Count(v=>v.isPlaying)==1,"repeat");
            for (int i=0; i<26; i++) mix.Cue(i,false);
            Require(theme.clip.name=="Foot" && sources.Count(v=>v.isPlaying)==5,"priority");
            mix.PlayOneShot(mix.Stomp,.4f,3);
            Require(sources.Any(v=>v.isPlaying && v.clip==mix.Stomp),"impact");
            mix.Tick(true,false,.1f);
            Require(!sources.Any(v=>v.isPlaying),"pause");
            mix.Tick(false,false,.1f);
            Require(theme.isPlaying && room.volume<.16f,"resume");
            mix.Tick(false,true,.1f);
            Require(!theme.isPlaying && room.volume<.05f,"stage");
            mix.Reset();
            Require(room.volume==.55f && !sources.Any(v=>v.isPlaying),"reset");
            Debug.Log("AUDIO PLAY PASS");
            EditorApplication.Exit(0);
        }
        catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
#endif


