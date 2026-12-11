using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Lullbreakers.Game
{
    /// <summary>Chemins et réglages des vidéos de fin de run (proto : `endClip`, `endStill` ; fichiers `<champion>_<victoire|defaite>.mp4`).</summary>
    public static class EndMedia
    {
        public const int Width = 540;
        public const int Height = 966;
        /// <summary>Marge ajoutée à la durée du clip avant de le déclarer fini quand « fini » n'arrive pas (proto : END_CLIP_GRACE_MS).</summary>
        public const float GraceSeconds = 1.5f;
        public const string Folder = "video";

        public static string Name(string champion, bool won) => champion + "_" + (won ? "victoire" : "defaite");

        public static string Url(string champion, bool won) =>
            System.IO.Path.Combine(Application.streamingAssetsPath, Folder, Name(champion, won) + ".mp4").Replace('\\', '/');

        /// <summary>Dernier plan du clip, sous le résultat ; null si le fichier manque.</summary>
        public static Sprite Still(string champion, bool won) => Art.Video(Name(champion, won) + "_fin");
    }

    /// <summary>
    /// Clip muet de fin de run, joué une fois. `Done` part une seule fois : à la fin, sur une erreur, ou GraceSeconds après la durée
    /// du clip quand la fin n'arrive pas. Un seul minuteur, coupé par <see cref="Stop"/>.
    /// </summary>
    public sealed class EndClip : MonoBehaviour
    {
        private VideoPlayer _player;
        private RenderTexture _texture;
        private bool _finished;
        private float _deadline = -1f;
        private Action _done;

        public RenderTexture Texture => _texture;
        public bool Finished => _finished;

        public static EndClip Create(Transform parent, string champion, bool won, Action done)
        {
            var go = new GameObject("EndClip");
            go.transform.SetParent(parent, false);
            var clip = go.AddComponent<EndClip>();
            clip._done = done;
            clip._texture = new RenderTexture(EndMedia.Width, EndMedia.Height, 0);
            clip._player = go.AddComponent<VideoPlayer>();
            clip._player.playOnAwake = false;
            clip._player.audioOutputMode = VideoAudioOutputMode.None;
            clip._player.renderMode = VideoRenderMode.RenderTexture;
            clip._player.targetTexture = clip._texture;
            clip._player.isLooping = false;
            clip._player.source = VideoSource.Url;
            clip._player.url = EndMedia.Url(champion, won);
            clip._player.loopPointReached += _ => clip.Finish();
            clip._player.errorReceived += (_, __) => clip.Finish();
            clip._player.prepareCompleted += p => { clip._deadline = Time.unscaledTime + (float)p.length + EndMedia.GraceSeconds; p.Play(); };
            clip._player.Prepare();
            return clip;
        }

        private void Update()
        {
            if (!_finished && _deadline > 0f && Time.unscaledTime >= _deadline) Finish();
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            _deadline = -1f;
            _done?.Invoke();
        }

        /// <summary>Arrête la lecture et le minuteur sans appeler `Done`.</summary>
        public void Stop()
        {
            _finished = true;
            _deadline = -1f;
            if (_player != null) _player.Stop();
        }

        /// <summary>Pour un bouton Passer et pour les tests : termine tout de suite.</summary>
        public void Skip() => Finish();

        private void OnDestroy()
        {
            if (_texture == null) return;
            _texture.Release();
            if (Application.isPlaying) Destroy(_texture); else DestroyImmediate(_texture);
        }
    }
}
