using UnityEngine;

namespace ToyDash
{
    // Slots follow ToyGiftQueue. Empty entries already have a synchronized native cue.
    internal sealed class GiftAudioMix
    {
        static readonly string[] cues = {
            "Hammer", "Star", "Sheep", "Bubble", null, "Light", "Dark", "DiceUp", "DiceDown",
            "Clones", "Gust", "LightM", "DarkM", null, "Meadow", "LightL", "DarkL",
            "Train", "Hand", "EarthMarch", null, null, "Vacuum", "Parcel", "Claw", null, "Hand", "LightM", "DarkM", "Creator"
        };
        readonly AudioClip[] clips = new AudioClip[cues.Length];
        readonly AudioSource[] voices = new AudioSource[4];
        AudioSource palmVoice;
        readonly int[] ranks = new int[4];
        readonly float[] levels = new float[4];
        readonly AudioSource theme, hit, rumble;
        readonly AudioClip marchCrash=Resources.Load<AudioClip>("ToyDash/Storm/Slam");
        internal void MarchImpact()
        {
            // Give the original kick its own voice so a simultaneous marching beat cannot suppress it.
            PlayHit(Stomp,1.38f);
            PlayOneShot(marchCrash,.46f,5,1.08f);
        }
        internal void EndMarchMusic()
        {
            if (theme.clip==clips[19]) theme.Stop();
        }
        float effects;
        internal float Music { get; private set; }
        internal readonly AudioClip Stomp, Unbox, Grip, Miss, Net;
        AudioSource room;
        float baseline, duck = 1;
        int themeRank;
        bool paused, pendingCreator;

        static AudioClip Load(string id)
        {
            var clip = Resources.Load<AudioClip>("ToyDash/GiftAudio/" + id);
            if (!clip) Debug.LogWarning("Missing gift audio " + id);
            return clip;
        }

        internal GiftAudioMix(GameObject host)
        {
            for (int i=0; i<cues.Length; i++)
                if (cues[i]!=null) clips[i]=Load(cues[i]);
            Stomp=Load("Stomp");
            Unbox=Load("Unbox");
            Grip=Load("Grip");
            Miss=Load("Miss");
            Net=Load("Net");
            hit=host.AddComponent<AudioSource>();
            hit.playOnAwake=false;
            hit.priority=64;
            rumble=host.AddComponent<AudioSource>();
            rumble.playOnAwake=false;
            rumble.priority=72;
            rumble.clip=Resources.Load<AudioClip>("ToyDash/Storm/Thunder");
            theme=host.AddComponent<AudioSource>();
            theme.playOnAwake=false;
            theme.priority=48;
            ApplySettings();
            for (int i=0; i<voices.Length; i++)
            {
                voices[i]=host.AddComponent<AudioSource>();
                voices[i].playOnAwake=false;
            }
        }

        // Keep damage audible even when all gift voices are busy.
        internal void PlayHit(AudioClip clip, float pitch = 1f)
        {
            if (!clip || paused || effects<=0) return;
            hit.pitch=pitch;
            hit.clip=clip;
            hit.Play();
        }

        internal void StartRumble()
        {
            if (paused || effects<=0) return;
            if (rumble.clip && !rumble.isPlaying)
            {
                rumble.pitch = .67f;
                rumble.Play();
            }
        }

        internal void QuakePulse(int wave)
        {
            PlayHit(Stomp, .63f + .06f * (wave % 3));
        }

        internal void EndQuake() => rumble.Stop();

        internal void ApplySettings()
        {
            baseline=Music=HunterOrPrey.HunterSettings.Music;
            effects=HunterOrPrey.HunterSettings.Effects;
            hit.volume=.62f*effects;
            rumble.volume=.58f*effects;
            theme.volume=.48f*Music;
            if(room) room.volume=baseline*duck*(1f-FootHush);
        }

        internal void Bind(AudioSource music)
        {
            room=music;
            if (room) baseline=room.volume;
        }

        internal void Cue(int slot, bool stage)
        {
            var clip=clips[slot];
            if (!clip) return;
            // The gift panel closes in Update, before LateUpdate resumes the mix.
            // Keep this one-shot theme request until the first unpaused audio tick.
            if (paused)
            {
                if (slot == ToyGiftQueue.CreatorSlot && !stage && Music > 0) pendingCreator = true;
                return;
            }
            int rank=slot switch {
                ToyGiftQueue.CreatorSlot => 5, 19 or 24 => 4, 17 or 23 => 3, 13 or 14 => 2, _ => 0
            };
            if (rank==0) { PlayOneShot(clip,.42f, palm:slot==ToyGiftQueue.PalmSlot); return; }
            if (stage || (slot!=19 && (Music<=0 || (theme.isPlaying && themeRank>=rank)))) return;
            themeRank=rank;
            theme.clip=clip;
            theme.Play();
        }

        internal void StopPalm()
        {
            if (palmVoice) palmVoice.Stop();
            palmVoice=null;
        }

        // Owner Hand shares the clip, so track the palm by voice, not by clip.
        internal void PlayOneShot(AudioClip clip, float gain, int rank=1, float pitch=1, bool palm=false)
        {
            if (!clip || paused || effects<=0) return;
            if (palm) StopPalm();
            int pick=-1, lowest=rank;
            for (int i=0; i<voices.Length; i++)
            {
                var v=voices[i];
                if (!v.isPlaying) { pick=i; lowest=-1; continue; }
                if (!palm && v!=palmVoice && v.clip==clip && v.time<.095f) return;
                if (ranks[i]<lowest) { lowest=ranks[i]; pick=i; }
            }
            if (pick<0) return;
            var source=voices[pick];
            if (palm || source==palmVoice) palmVoice=palm ? source : null;
            ranks[pick]=rank;
            levels[pick]=Mathf.Min(.46f,gain);
            source.volume=levels[pick]*effects;
            source.priority=140-25*rank;
            source.pitch=pitch;
            source.clip=clip;
            source.Play();
        }

        internal float FootHush;
        internal void Tick(bool hold, bool stage, float dt, bool sahurDrums = false)
        {
            if (paused!=hold)
            {
                paused=hold;
                foreach(var v in voices) { if (hold) v.Pause(); else v.UnPause(); }
                if (hold) hit.Pause(); else hit.UnPause();
                if (hold) rumble.Pause(); else rumble.UnPause();
                if (hold) theme.Pause(); else theme.UnPause();
            }
            if (hold) return;
            if (pendingCreator)
            {
                pendingCreator = false;
                Cue(ToyGiftQueue.CreatorSlot, stage);
            }
            if (stage) theme.Stop();
            int active=0;
            foreach(var v in voices) if (v.isPlaying) active++;
            float headroom=(stage ? .64f : theme.isPlaying ? .78f : 1f)/Mathf.Sqrt(Mathf.Max(1,active));
            for (int i=0;i<voices.Length;i++)
                voices[i].volume=levels[i]*headroom*effects;
            float target=stage ? .08f : theme.isPlaying ? .26f : active>=3 ? .65f : 1;
            // Leave the original drum transients clear even during a busy gift queue.
            if (sahurDrums) target=Mathf.Min(target,.16f);
            theme.volume=Mathf.MoveTowards(theme.volume,(sahurDrums ? .10f : .48f)*Music,dt*3);
            duck=Mathf.MoveTowards(duck,target,dt*(target<duck ? 10 : 2));
            if (room) room.volume=baseline*duck*(1f-FootHush);
        }

        internal void Reset()
        {
            hit.Stop();
            rumble.Stop();
            foreach(var v in voices) v.Stop();
            palmVoice=null;
            theme.Stop();
            paused=pendingCreator=false;
            FootHush=0;
            duck=1;
            if (room) room.volume=baseline;
        }
    }
}
