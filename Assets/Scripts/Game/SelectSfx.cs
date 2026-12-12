using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>Bruitages de papier de la colonne d'affiches (froissement, déchirure, éclat), synthétisés une fois en mémoire.</summary>
    public static class SelectSfx
    {
        private const int Rate = 22050;
        private const float PaperVolume = 0.35f, TearVolume = 0.7f, BurstVolume = 0.6f, CrowdVolume = 0.8f;
        private static AudioSource _source;
        private static AudioClip _paper, _tear, _burst, _crowd;

        public static bool Muted;

        public static void Paper() => Play(ref _paper, BuildPaper, PaperVolume);
        public static void Tear() => Play(ref _tear, BuildTear, TearVolume);
        public static void Burst() => Play(ref _burst, BuildBurst, BurstVolume);

        /// <summary>La foule qui reprend la ville après The Lull : bruit filtré qui monte, claquements épars.</summary>
        public static void Crowd() => Play(ref _crowd, BuildCrowd, CrowdVolume);

        private static void Play(ref AudioClip clip, System.Func<AudioClip> build, float volume)
        {
            if (Muted || !Application.isPlaying) return;
            if (clip == null) clip = build();
            if (_source == null)
            {
                var go = new GameObject("SelectSfx");
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }
            _source.PlayOneShot(clip, volume * Levels.Effects);
        }

        private static AudioClip Make(string name, float seconds, System.Func<float, float, float> sample)
        {
            int n = Mathf.RoundToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate, i / (float)n), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildPaper()
        {
            var rng = new System.Random(11);
            float low = 0f;
            return Make("paper", 0.09f, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2 - 1);
                low += (noise - low) * 0.5f;
                return (noise - low) * 0.8f * Mathf.Pow(1f - u, 2f);
            });
        }

        private static AudioClip BuildTear()
        {
            var rng = new System.Random(23);
            float low = 0f;
            return Make("tear", 0.34f, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2 - 1);
                low += (noise - low) * 0.35f;
                float crackle = rng.NextDouble() < 0.06 ? 1f : 0.35f;
                float env = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.4f);
                return (noise - low) * crackle * env;
            });
        }

        private static AudioClip BuildCrowd()
        {
            var rng = new System.Random(53);
            float low = 0f, clap = 0f;
            return Make("crowd", 3.6f, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2 - 1);
                low += (noise - low) * 0.12f;
                if (rng.NextDouble() < 0.0012) clap = 1f;
                clap *= 0.985f;
                float swell = Mathf.Min(1f, u * 5f) * Mathf.Pow(1f - u, 0.8f);
                return (low * 1.4f + noise * clap * 0.5f) * swell * 0.8f;
            });
        }

        private static AudioClip BuildBurst()
        {
            var rng = new System.Random(37);
            float low = 0f;
            return Make("burst", 0.3f, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2 - 1);
                low += (noise - low) * 0.2f;
                float thump = Mathf.Sin(2f * Mathf.PI * (90f - 50f * u) * t) * Mathf.Exp(-9f * u);
                return thump * 0.9f + low * 0.5f * Mathf.Exp(-6f * u);
            });
        }
    }
}
