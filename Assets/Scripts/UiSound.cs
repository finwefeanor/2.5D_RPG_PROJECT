// ============================================================
//  UiSound.cs  -  Assets/Scripts/
//  One sound at the same loudness wherever the camera is (pickups,
//  the treasure chest), for objects that disappear while it plays.
// ============================================================
using UnityEngine;

public static class UiSound
{
    public static void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        var go = new GameObject("Sound: " + clip.name);
        AudioSource source = go.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.PlayOneShot(clip, volume);
        Object.Destroy(go, clip.length + 0.1f);
    }
}
