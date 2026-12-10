using System.Collections.Generic;
using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Lit les mp3 de Resources/Voix/&lt;orateur&gt;/&lt;id&gt; : une source pour les répliques de combat et de Hock, une pour les annonces de slogans,
    /// une pour la réplique d'une affiche qui attend la fin de l'annonce (3,5 s au plus, comme le proto). Muet hors lecture et quand `Muted` est levé.
    /// </summary>
    public sealed class VoicePlayer : MonoBehaviour
    {
        /// <summary>Attente maximale de la réplique d'un champion derrière l'annonce de la ville.</summary>
        public const float AnnouncementWaitCap = 3.5f;
        private const string Root = "Voix/", SloganFolder = "slogans";

        /// <summary>Levé par les tests et les captures : rien ne sort des haut-parleurs.</summary>
        public static bool Muted;

        private static VoicePlayer _instance;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        private AudioSource _line, _announcement, _reply;
        private AudioClip _waiting;
        private float _releaseAt;

        /// <summary>Durée du clip de la réplique (0 quand le fichier manque).</summary>
        public static float Length(string speaker, string id) => Clip(speaker, id)?.length ?? 0f;

        /// <summary>Joue la réplique en coupant celle en cours ; rend sa durée, 0 si rien ne sort.</summary>
        public static float Line(string speaker, string id)
        {
            var clip = Playable(speaker, id);
            if (clip == null) return 0f;
            var me = Instance();
            me.Begin(me._line, clip);
            return clip.length;
        }

        public static void StopLine() => _instance?._line.Stop();

        /// <summary>Lit le slogan de la ville (public/voix/slogans) ; coupe l'annonce et la réplique d'affiche en cours.</summary>
        public static float Announce(string id)
        {
            StopMenu();
            var clip = Playable(SloganFolder, id);
            if (clip == null) return 0f;
            Instance().Begin(Instance()._announcement, clip);
            return clip.length;
        }

        /// <summary>Réplique d'une affiche : derrière l'annonce en cours si `afterAnnouncement`, sinon tout de suite.</summary>
        public static void Reply(string speaker, string id, bool afterAnnouncement = false)
        {
            var clip = Playable(speaker, id);
            if (clip == null) return;
            var me = Instance();
            me._waiting = null;
            me._reply.Stop();
            if (afterAnnouncement && me._announcement.isPlaying)
            {
                me._waiting = clip;
                me._releaseAt = Time.unscaledTime + AnnouncementWaitCap;
                return;
            }
            me.Begin(me._reply, clip);
        }

        public static void StopMenu()
        {
            if (_instance == null) return;
            _instance._waiting = null;
            _instance._announcement.Stop();
            _instance._reply.Stop();
        }

        private static AudioClip Playable(string speaker, string id) => Muted || !Application.isPlaying ? null : Clip(speaker, id);

        private static AudioClip Clip(string speaker, string id)
        {
            string path = Root + speaker + "/" + id;
            if (!Cache.TryGetValue(path, out var clip)) Cache[path] = clip = Resources.Load<AudioClip>(path);
            return clip;
        }

        private static VoicePlayer Instance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("VoicePlayer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<VoicePlayer>();
            _instance._line = _instance.NewSource();
            _instance._announcement = _instance.NewSource();
            _instance._reply = _instance.NewSource();
            return _instance;
        }

        private AudioSource NewSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        private void Begin(AudioSource source, AudioClip clip)
        {
            source.Stop();
            source.clip = clip;
            source.volume = Levels.Voice;
            if (clip != null) source.Play();
        }

        private void Update()
        {
            if (_waiting == null) return;
            if (_announcement.isPlaying && Time.unscaledTime < _releaseAt) return;
            _announcement.Stop();
            var clip = _waiting;
            _waiting = null;
            Begin(_reply, clip);
        }
    }
}
