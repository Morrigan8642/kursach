using System.Collections.Generic;
using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Zero-dependency procedural sci-fi audio synthesizer for Command Desk MR.
    /// Generates crisp sound effects at runtime (lasers, cannons, sniper, rockets, explosions,
    /// portal alarm, countdown ticks, building placement, refund chime, UI clicks) with rate limiting.
    /// </summary>
    public class SfxManager : MonoBehaviour
    {
        static SfxManager instance;

        const int SampleRate = 22050;

        AudioSource uiSource;
        AudioSource[] worldSources;
        int nextWorldSource;

        AudioClip clipCannon;
        AudioClip clipLaser;
        AudioClip clipMarine;
        AudioClip clipSniper;
        AudioClip clipRocket;
        AudioClip clipExplosion;
        AudioClip clipPortalAlarm;
        AudioClip clipCountdownTick;
        AudioClip clipBuildPlace;
        AudioClip clipSellRefund;
        AudioClip clipUiClick;

        readonly Dictionary<string, float> nextPlayTime = new();

        static SfxManager EnsureInstance()
        {
            if (instance != null) return instance;
            var go = new GameObject("CommandDeskSfxManager");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SfxManager>();
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0f;

            worldSources = new AudioSource[10];
            for (int i = 0; i < worldSources.Length; i++)
            {
                var child = new GameObject($"WorldSfx_{i}");
                child.transform.SetParent(transform, false);
                var src = child.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0.65f;
                src.minDistance = 0.5f;
                src.maxDistance = 6f;
                worldSources[i] = src;
            }

            GenerateClips();
        }

        void GenerateClips()
        {
            clipCannon = MakeSweepClip("SfxCannon", 0.16f, 260f, 75f, 0.35f, addNoise: 0.25f);
            clipMarine = MakeSweepClip("SfxMarine", 0.09f, 920f, 340f, 0.22f, addNoise: 0.08f);
            clipLaser = MakeLaserHumClip("SfxLaser", 0.28f, 680f, 0.14f);
            clipSniper = MakeSweepClip("SfxSniper", 0.20f, 1550f, 180f, 0.34f, addNoise: 0.32f);
            clipRocket = MakeSweepClip("SfxRocket", 0.26f, 180f, 420f, 0.28f, addNoise: 0.55f);
            clipExplosion = MakeExplosionClip("SfxExplosion", 0.42f, 0.42f);
            clipPortalAlarm = MakeAlarmClip("SfxPortalAlarm", 0.72f, 0.34f);
            clipCountdownTick = MakeToneClip("SfxTick", 0.09f, 880f, 0.22f);
            clipBuildPlace = MakeChimeClip("SfxBuild", 0.18f, 420f, 640f, 0.28f);
            clipSellRefund = MakeChimeClip("SfxSell", 0.22f, 520f, 880f, 0.28f);
            clipUiClick = MakeToneClip("SfxUiClick", 0.055f, 1180f, 0.18f);
        }

        bool CanPlay(string key, float cooldown)
        {
            float now = Time.unscaledTime;
            if (nextPlayTime.TryGetValue(key, out float allowed) && now < allowed)
                return false;
            nextPlayTime[key] = now + cooldown;
            return true;
        }

        void PlayWorld(AudioClip clip, Vector3 pos, float volume, float pitchMin = 0.94f, float pitchMax = 1.06f)
        {
            if (clip == null || worldSources == null || worldSources.Length == 0) return;
            var src = worldSources[nextWorldSource];
            nextWorldSource = (nextWorldSource + 1) % worldSources.Length;
            src.transform.position = pos;
            src.pitch = Random.Range(pitchMin, pitchMax);
            src.PlayOneShot(clip, volume);
        }

        void PlayUi(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null || uiSource == null) return;
            uiSource.pitch = pitch;
            uiSource.PlayOneShot(clip, volume);
        }

        public static void PlayCannon(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("cannon", 0.08f)) s.PlayWorld(s.clipCannon, pos, 0.6f);
        }

        public static void PlayMarine(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("marine", 0.07f)) s.PlayWorld(s.clipMarine, pos, 0.45f, 0.92f, 1.12f);
        }

        public static void PlayLaser(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("laser", 0.30f)) s.PlayWorld(s.clipLaser, pos, 0.35f, 0.97f, 1.03f);
        }

        public static void PlaySniper(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("sniper", 0.10f)) s.PlayWorld(s.clipSniper, pos, 0.65f);
        }

        public static void PlayRocket(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("rocket", 0.12f)) s.PlayWorld(s.clipRocket, pos, 0.6f);
        }

        public static void PlayExplosion(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("explosion", 0.07f)) s.PlayWorld(s.clipExplosion, pos, 0.72f, 0.88f, 1.12f);
        }

        public static void PlayPortalAlarm(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("alarm", 0.5f)) s.PlayWorld(s.clipPortalAlarm, pos, 0.75f, 0.98f, 1.02f);
        }

        public static void PlayCountdownTick(bool finalTick = false)
        {
            var s = EnsureInstance();
            if (s.CanPlay("tick", 0.15f)) s.PlayUi(s.clipCountdownTick, finalTick ? 0.55f : 0.35f, finalTick ? 1.45f : 1.0f);
        }

        public static void PlayBuildPlace(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("build", 0.06f)) s.PlayWorld(s.clipBuildPlace, pos, 0.6f);
        }

        public static void PlaySellRefund(Vector3 pos)
        {
            var s = EnsureInstance();
            if (s.CanPlay("sell", 0.06f)) s.PlayWorld(s.clipSellRefund, pos, 0.65f);
        }

        public static void PlayUiClick()
        {
            var s = EnsureInstance();
            if (s.CanPlay("ui", 0.05f)) s.PlayUi(s.clipUiClick, 0.45f);
        }

        static AudioClip MakeSweepClip(string name, float duration, float startHz, float endHz, float gain, float addNoise)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Pow(1f - t, 1.8f);
                float wave = Mathf.Sin(phase) * (1f - addNoise) + (Random.value * 2f - 1f) * addNoise;
                data[i] = Mathf.Clamp(wave * env * gain, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        static AudioClip MakeLaserHumClip(string name, float duration, float baseHz, float gain)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float time = (float)i / SampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                float mod = Mathf.Sin(2f * Mathf.PI * 24f * time) * 0.25f + 0.75f;
                float wave = Mathf.Sin(2f * Mathf.PI * baseHz * time) * 0.7f + Mathf.Sin(2f * Mathf.PI * (baseHz * 1.5f) * time) * 0.3f;
                data[i] = Mathf.Clamp(wave * env * mod * gain, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        static AudioClip MakeExplosionClip(string name, float duration, float gain)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            float lowpass = 0f;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(115f, 32f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float noise = Random.value * 2f - 1f;
                lowpass = Mathf.Lerp(lowpass, noise, 0.16f);
                float env = Mathf.Pow(1f - t, 1.6f);
                float sample = (Mathf.Sin(phase) * 0.55f + lowpass * 0.85f) * env * gain;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        static AudioClip MakeAlarmClip(string name, float duration, float gain)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                // Two-pulse sci-fi rift klaxon
                float pulse = Mathf.Sin(t * Mathf.PI * 2f);
                float freq = pulse >= 0f ? Mathf.Lerp(320f, 540f, t) : Mathf.Lerp(540f, 280f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(t * Mathf.PI) * (0.65f + 0.35f * Mathf.Abs(pulse));
                float wave = Mathf.Sin(phase) * 0.75f + Mathf.Sin(phase * 2f) * 0.25f;
                data[i] = Mathf.Clamp(wave * env * gain, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        static AudioClip MakeToneClip(string name, float duration, float freqHz, float gain)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = Mathf.Pow(1f - t, 2.2f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freqHz * i / SampleRate) * env * gain;
            }
            return CreateClip(name, data);
        }

        static AudioClip MakeChimeClip(string name, float duration, float hz1, float hz2, float gain)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = t < 0.45f ? hz1 : hz2;
                float env = Mathf.Pow(1f - t, 1.4f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * i / SampleRate) * env * gain;
            }
            return CreateClip(name, data);
        }

        static AudioClip CreateClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
