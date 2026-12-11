using UnityEngine;

namespace HunterOrPrey
{
    [DisallowMultipleComponent]
    public sealed class HunterMenuAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource clickSource;
        [SerializeField] private AudioClip bubbleClip;
        [SerializeField, Range(0, 1)] private float clickVolume = .65f;

        public void PlayBubbleClick()
        {
            if (clickSource && bubbleClip) clickSource.PlayOneShot(bubbleClip, clickVolume);
        }
    }
}
