using System.Collections.Generic;
using UnityEngine;

public enum HitWeight { Normal, Heavy, Kill }

public static class HitSound
{
    public static bool Enabled = true;

    private const int PoolSize = 16;

    private static HitSoundSet[] sets;
    private static HitSoundRunner runner;
    private static AudioSource[] pool;
    private static int poolIndex;
    private static readonly Dictionary<HitSoundSet.Layer, int> lastClip = new Dictionary<HitSoundSet.Layer, int>();

    private static float windowStart = -10f;
    private static int hitsInWindow;

    public static void Play(Vector3 position, HitWeight weight)
    {
        if (!Enabled) return;

        HitSoundSet set = GetSet();
        if (set == null || set.layers == null) return;

        float now = Time.unscaledTime;
        if (now - windowStart > set.window)
        {
            windowStart = now;
            hitsInWindow = 0;
        }
        if (hitsInWindow >= set.maxHitsPerWindow) return;
        float groupVolume = hitsInWindow == 0 ? 1f : set.extraHitVolume;
        hitsInWindow++;

        EnsurePool();

        int w = (int)weight;
        float weightPitch = set.weightPitch[w];
        float weightVolume = set.weightVolume[w];
        float sharedPitch = Random.Range(0.97f, 1.03f);

        foreach (var layer in set.layers)
        {
            if (layer == null || layer.clips == null || layer.clips.Length == 0) continue;
            if (weight == HitWeight.Normal && !layer.onNormal) continue;
            if (weight == HitWeight.Heavy && !layer.onHeavy) continue;
            if (weight == HitWeight.Kill && !layer.onKill) continue;

            AudioClip clip = PickClip(layer);
            if (clip == null) continue;

            AudioSource source = pool[poolIndex];
            poolIndex = (poolIndex + 1) % PoolSize;

            source.Stop();
            source.clip = clip;
            source.transform.position = position;
            source.spatialBlend = set.spatialBlend;
            source.minDistance = set.minDistance;
            source.maxDistance = set.maxDistance;
            source.pitch = Random.Range(layer.pitch.x, layer.pitch.y) * weightPitch * sharedPitch;
            source.volume = Random.Range(layer.volume.x, layer.volume.y) * weightVolume * groupVolume;

            if (layer.delay > 0f) source.PlayScheduled(AudioSettings.dspTime + layer.delay);
            else source.Play();
        }
    }

    private static HitSoundSet GetSet()
    {
        if (sets == null) sets = Resources.LoadAll<HitSoundSet>("HitSounds");
        if (sets.Length == 0) return null;

        CharacterInfo current = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.GetCharacter() : null;
        HitSoundSet fallback = null;

        foreach (var candidate in sets)
        {
            if (candidate == null) continue;
            if (current != null && candidate.character == current) return candidate;
            if (candidate.character == null && fallback == null) fallback = candidate;
        }

        return fallback != null ? fallback : sets[0];
    }

    private static AudioClip PickClip(HitSoundSet.Layer layer)
    {
        int count = layer.clips.Length;
        int index = Random.Range(0, count);

        if (count > 1 && lastClip.TryGetValue(layer, out int last) && index == last)
            index = (index + 1 + Random.Range(0, count - 1)) % count;

        lastClip[layer] = index;
        return layer.clips[index];
    }

    private static void EnsurePool()
    {
        if (runner != null) return;

        var go = new GameObject("[HitSound]");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        runner = go.AddComponent<HitSoundRunner>();

        var group = Audio_Manager.Instance != null ? Audio_Manager.Instance.SFXGroup : null;
        pool = new AudioSource[PoolSize];

        for (int i = 0; i < PoolSize; i++)
        {
            var child = new GameObject("Voice " + i);
            child.transform.SetParent(go.transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.outputAudioMixerGroup = group;
            pool[i] = source;
        }
    }

    private class HitSoundRunner : MonoBehaviour
    {
        private void Update()
        {
            if (pool == null || pool[0].outputAudioMixerGroup != null || Audio_Manager.Instance == null) return;

            var group = Audio_Manager.Instance.SFXGroup;
            foreach (var source in pool) source.outputAudioMixerGroup = group;
        }
    }
}
