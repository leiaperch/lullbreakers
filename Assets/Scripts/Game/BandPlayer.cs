using System.Collections.Generic;
using Lullbreakers.Engine;
using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Joue le groupe en direct d'un combat : une couche par type de carte, toutes en phase sur la grille à 96 BPM, avec la variante A/B/C
    /// de la tranche de 4 mesures, la coupure des mesures 8 et 16, la montée, la chute et le fill de victoire.
    /// Les décisions viennent de Lullbreakers.Engine.Band ; ici on ne fait que planifier les AudioSource sur AudioSettings.dspTime.
    /// </summary>
    public sealed class BandPlayer : MonoBehaviour
    {
        private const double StartLead = 0.25;
        private const double ScheduleAhead = 3.0;
        private const float LayerFade = (float)BandGrid.FadeSeconds;
        private const float DuckFade = 0.05f;
        private const float StopFade = 0.4f;
        private const float BusVolume = 0.8f;
        private const string LoopsPath = "Loops/";
        private const float SceneCutoffHz = 900f;
        private const float SceneGain = 0.3548f;
        private const float SceneFadeIn = 1.5f;
        private const float SceneFadeOut = 0.6f;

        private sealed class Layer
        {
            public readonly AudioSource[] Sources = new AudioSource[2];
            public int Next;
            public float Volume;
            public float From;
            public float Goal;
            public float RampTime;
            public float RampSeconds = LayerFade;
        }

        private sealed class OneShot
        {
            public AudioSource Source;
            public bool Keep;
            public double EndsAt;
        }

        private readonly Dictionary<string, Layer> _layers = new Dictionary<string, Layer>();
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<OneShot> _oneShots = new List<OneShot>();
        private readonly List<(double from, double to)> _ducks = new List<(double, double)>();
        private readonly List<(double at, System.Action apply)> _pending = new List<(double, System.Action)>();
        private LivePlan _plan;
        private string _champion;
        private double _gridStart;
        private int _nextSpanBar;
        private int _nextOneShotBar;
        private float _master = 1f;
        private float _duck = 1f;

        /// <summary>Part du son du joueur qu'on laisse passer (0 à 1) : le silence de The Lull l'efface, la bascule le rend.</summary>
        public void SetDuck(float share) => _duck = Mathf.Clamp01(share);
        private bool _ducked;
        private bool _live;
        private bool _ringing;
        private AudioSource _scene;
        private float _sceneTarget;

        public bool Live => _live;
        public string Champion => _champion;

        /// <summary>Démarre le groupe sur un nouveau combat ; l'allié éventuel est sur scène dès le début.</summary>
        public void Begin(string champion, string allyCardId)
        {
            Halt();
            _champion = champion;
            _plan = new LivePlan(champion);
            _plan.StartTurn(allyCardId);
            foreach (var name in BandNames.Base(champion)) _layers[name] = NewLayer(name);
            _gridStart = AudioSettings.dspTime + StartLead;
            _nextSpanBar = 1;
            _nextOneShotBar = 1;
            _ducked = false;
            _master = 1f;
            _live = true;
            _ringing = true;
            ScheduleSpans();
            ScheduleOneShots();
        }

        public void Turn(string allyCardId)
        {
            if (!_live) return;
            _plan.StartTurn(allyCardId);
        }

        /// <summary>Une carte jouée : sa couche entre au prochain temps de la grille, ou après la coupure si ce temps y tombe.</summary>
        public void Card(CardType type, bool loud, string cardId)
        {
            if (!_live) return;
            double at = BandGrid.NextBeat(AudioSettings.dspTime, _gridStart);
            var (bar, beat) = BandGrid.Position(at, _gridStart);
            if (BandGrid.IsCut(bar, beat)) at = BandGrid.BarStart(bar + 1, _gridStart);
            _pending.Add((at, () => _plan.PlayCard(type, loud, cardId)));
        }

        /// <summary>Le dernier ennemi est tombé : le fill de la mesure suivante, son crash après, et le groupe s'efface.</summary>
        public void Victory()
        {
            if (!_live) return;
            var (bar, _) = BandGrid.Position(AudioSettings.dspTime, _gridStart);
            PlayOneShot(BandNames.Fill(_champion), BandGrid.BarStart(bar + 1, _gridStart), keep: true);
            PlayOneShot(BandNames.Crash(_champion), BandGrid.BarStart(bar + 2, _gridStart), keep: true);
            Stop();
        }

        /// <summary>Fond le groupe et ses one-shots (sauf le fill de victoire).</summary>
        public void Stop()
        {
            if (!_live) return;
            _live = false;
            _pending.Clear();
            foreach (var shot in _oneShots) if (!shot.Keep && shot.Source != null) shot.Source.Stop();
        }

        private void Halt()
        {
            foreach (var layer in _layers.Values)
                foreach (var source in layer.Sources) if (source != null) Destroy(source.gameObject);
            _layers.Clear();
            foreach (var shot in _oneShots) if (shot.Source != null) Destroy(shot.Source.gameObject);
            _oneShots.Clear();
            _ducks.Clear();
            _pending.Clear();
            _live = false;
            _ringing = false;
        }

        private Layer NewLayer(string name)
        {
            var layer = new Layer();
            for (int i = 0; i < layer.Sources.Length; i++) layer.Sources[i] = NewSource($"{name}:{i}", loop: true);
            return layer;
        }

        private AudioSource NewSource(string label, bool loop)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        private AudioClip Clip(string name)
        {
            if (!_clips.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>(LoopsPath + name);
                _clips[name] = clip;
            }
            return clip;
        }

        private AudioClip Pick(string name, string variant) => Clip(BandNames.Variant(name, variant)) ?? Clip(name);

        /// <summary>Sous une scène d'histoire : la boucle d'hymne du champion, passe-bas à 900 Hz et à -9 dB (proto : startSceneMusic).</summary>
        public void SceneMusic(string champion)
        {
            var clip = Clip(BandNames.Layer(champion, "anthem", loud: false));
            if (clip == null) return;
            if (_scene == null)
            {
                _scene = NewSource("scene", loop: true);
                _scene.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = SceneCutoffHz;
            }
            if (_scene.clip != clip) { _scene.Stop(); _scene.clip = clip; }
            if (!_scene.isPlaying) _scene.Play();
            _sceneTarget = SceneGain * BusVolume * Levels.Music;
        }

        public void StopSceneMusic() => _sceneTarget = 0f;

        private void FadeScene()
        {
            if (_scene == null) return;
            float step = Time.unscaledDeltaTime * SceneGain / (_sceneTarget > _scene.volume ? SceneFadeIn : SceneFadeOut);
            _scene.volume = Mathf.MoveTowards(_scene.volume, _sceneTarget, step);
            if (_sceneTarget == 0f && _scene.volume == 0f && _scene.isPlaying) _scene.Stop();
        }

        private void Update()
        {
            FadeScene();
            if (!_ringing) return;
            double now = AudioSettings.dspTime;
            if (_live)
            {
                ScheduleSpans();
                ScheduleOneShots();
                RunPending(now);
            }
            ApplyVolumes(now);
            if (!_live && AllSilent()) Release();
        }

        private void RunPending(double now)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].at > now) continue;
                var apply = _pending[i].apply;
                _pending.RemoveAt(i);
                apply();
            }
        }

        /// <summary>Planifie la tranche de 4 mesures qui suit, une seule d'avance, avec la variante de son arrangement.</summary>
        private void ScheduleSpans()
        {
            double now = AudioSettings.dspTime;
            while (BandGrid.BarStart(_nextSpanBar, _gridStart) - now < ScheduleAhead)
            {
                double start = BandGrid.BarStart(_nextSpanBar, _gridStart);
                double end = BandGrid.BarStart(_nextSpanBar + BandGrid.SpanBars, _gridStart);
                string variant = BandGrid.VariantAt(_nextSpanBar);
                foreach (var pair in _layers)
                {
                    var layer = pair.Value;
                    var clip = Pick(pair.Key, variant);
                    if (clip == null) continue;
                    layer.Next ^= 1;
                    var source = layer.Sources[layer.Next];
                    source.Stop();
                    source.clip = clip;
                    source.PlayScheduled(start);
                    source.SetScheduledEndTime(end);
                }
                _nextSpanBar += BandGrid.SpanBars;
            }
        }

        /// <summary>Planifie la montée et la chute des mesures qui approchent ; la batterie de base s'efface pendant pour les champions qui en ont une dans le one-shot.</summary>
        private void ScheduleOneShots()
        {
            double now = AudioSettings.dspTime;
            while (BandGrid.BarStart(_nextOneShotBar, _gridStart) - now < ScheduleAhead)
            {
                int bar = _nextOneShotBar++;
                string kind = BandGrid.TransitionAt(bar);
                if (kind == null) continue;
                string file = kind == "rise" ? BandNames.Rise(_champion) : BandNames.Drop(_champion);
                double at = BandGrid.BarStart(bar, _gridStart);
                if (!PlayOneShot(file, at, keep: false)) continue;
                if (BandNames.OneShotDrums(_champion)) _ducks.Add((at, at + BandGrid.BarSeconds));
            }
        }

        private bool PlayOneShot(string file, double at, bool keep)
        {
            var clip = Clip(file);
            if (clip == null) return false;
            var source = NewSource("shot:" + file, loop: false);
            source.clip = clip;
            source.volume = BusVolume * Levels.Music;
            source.PlayScheduled(System.Math.Max(at, AudioSettings.dspTime));
            _oneShots.Add(new OneShot { Source = source, Keep = keep, EndsAt = System.Math.Max(at, AudioSettings.dspTime) + clip.length + 0.5 });
            return true;
        }

        private void ApplyVolumes(double now)
        {
            var (bar, beat) = BandGrid.Position(now, _gridStart);
            float dt = Time.unscaledDeltaTime;
            bool hasDrop = Clip(BandNames.Drop(_champion)) != null;
            bool cut = _live && BandGrid.CutActive(bar, beat, hasDrop);
            float masterTarget = _live && !cut ? 1f : (_live ? (float)LivePlan.CutMasterGain : 0f);
            float masterSpeed = _live ? (1f - (float)LivePlan.CutMasterGain) / LayerFade : 1f / StopFade;
            _master = Mathf.MoveTowards(_master, masterTarget, dt * masterSpeed);
            var wanted = new Dictionary<string, float>();
            bool ducked = _live && IsDucked(now);
            if (_live)
            {
                foreach (var target in _plan.Targets())
                {
                    if (ducked && BandNames.TypeOf(target.Name) == "attack") continue;
                    wanted[target.Name] = (float)target.Gain;
                }
            }
            double sum = 0.0;
            foreach (var pair in _layers)
            {
                var layer = pair.Value;
                float goal = wanted.TryGetValue(pair.Key, out float gain) ? gain : 0f;
                StepLayer(layer, goal, dt, ducked != _ducked && BandNames.TypeOf(pair.Key) == "attack");
                sum += layer.Volume;
            }
            _ducked = ducked;
            float limit = (float)LivePlan.CeilingScale(sum);
            foreach (var layer in _layers.Values)
            {
                float volume = layer.Volume * limit * _master * _duck * BusVolume * Levels.Music;
                foreach (var source in layer.Sources) source.volume = volume;
            }
            for (int i = _oneShots.Count - 1; i >= 0; i--)
            {
                var shot = _oneShots[i];
                if (shot.Source == null) { _oneShots.RemoveAt(i); continue; }
                if (AudioSettings.dspTime > shot.EndsAt) { Destroy(shot.Source.gameObject); _oneShots.RemoveAt(i); }
            }
        }

        /// <summary>
        /// En direct, le gain va à son but en un temps de la grille (le retrait ou le retour de la batterie d'un one-shot en
        /// <see cref="DuckFade"/>) ; à l'arrêt, il fond en <see cref="StopFade"/>.
        /// </summary>
        private void StepLayer(Layer layer, float goal, float dt, bool duckEdge)
        {
            if (!_live)
            {
                layer.Volume = Mathf.MoveTowards(layer.Volume, goal, dt / StopFade * 1.5f);
                layer.Goal = goal;
                return;
            }
            if (goal != layer.Goal)
            {
                layer.From = layer.Volume;
                layer.Goal = goal;
                layer.RampTime = 0f;
                layer.RampSeconds = duckEdge ? DuckFade : LayerFade;
            }
            layer.RampTime += dt;
            layer.Volume = Mathf.Lerp(layer.From, layer.Goal, Mathf.Clamp01(layer.RampTime / layer.RampSeconds));
        }

        private bool IsDucked(double now)
        {
            _ducks.RemoveAll(d => d.to < now);
            foreach (var d in _ducks) if (now >= d.from && now < d.to) return true;
            return false;
        }

        private bool AllSilent()
        {
            foreach (var layer in _layers.Values) if (layer.Volume > 0.001f) return false;
            return _master <= 0.001f;
        }

        private void Release()
        {
            foreach (var layer in _layers.Values)
                foreach (var source in layer.Sources) source.Stop();
            _ringing = _oneShots.Count > 0;
        }
    }
}
