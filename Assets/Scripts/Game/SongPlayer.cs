using System.Collections.Generic;
using Lullbreakers.Engine;
using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Chanson de Mend en combat : une section de 4 mesures toutes les 4 mesures, choisie par <see cref="SongPlan"/> sur les cartes jouées
    /// (proto : songBand.js). Chaque fichier démarre un temps avant sa barre et garde un temps de queue après ses 10 s.
    /// </summary>
    public sealed class SongPlayer : MonoBehaviour
    {
        private const double StartLead = 0.25;
        private const double DecideAhead = 0.3;
        private const double MinLead = 0.02;
        private const float SwitchFade = 0.08f;
        private const float VictoryFadeOut = 1f;
        private const float StopFade = 0.4f;
        private const float BusVolume = 0.8f;
        private const string LoopsPath = "Loops/";
        /// <summary>-7 dB : la chanson jouait trop fort à côté des autres bandes (proto : SONG_LEVEL).</summary>
        private static readonly float Level = Mathf.Pow(10f, -7f / 20f);

        private sealed class Entry
        {
            public string Name;
            public AudioSource Source;
            public double Begin, End, FileEnd, FadeFrom, FadeTo;
            public bool Spared;
            public Entry Prev;
        }

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly SongPlan _plan = new SongPlan();
        private double _gridStart;
        private int _nextBar;
        private Entry _current;
        private bool _live;
        private float _duck = 1f;

        /// <summary>Part du son du joueur qu'on laisse passer (0 à 1) : le silence de The Lull l'efface, la bascule le rend.</summary>
        public void SetDuck(float share) => _duck = Mathf.Clamp01(share);

        public bool Live => _live;
        public SongPlan Plan => _plan;

        /// <summary>Démarre la chanson sur un nouveau combat : la première section joue dès la première barre, sans le temps d'attaque.</summary>
        public void Begin()
        {
            Halt();
            _plan.Reset();
            _gridStart = AudioSettings.dspTime + StartLead;
            _live = true;
            var first = Resolve(_plan.Next());
            if (first.clip != null) _current = Start(first.name, first.clip, _gridStart, BandGrid.BeatSeconds);
            _nextBar = 1 + SongNames.SectionBars;
        }

        public void Card(string cardId)
        {
            if (_live) _plan.PlayCard(cardId);
        }

        public void BigBreakdown()
        {
            if (_live) _plan.BigBreakdown();
        }

        /// <summary>Le dernier ennemi est tombé : le refrain final entre un temps avant la mesure suivante et joue jusqu'au bout.</summary>
        public void Victory()
        {
            if (!_live) return;
            _live = false;
            double now = AudioSettings.dspTime;
            var clip = Clip(SongNames.LoopName(SongNames.VictorySection));
            Entry prev = Sounding(now);
            if (clip == null) { _current = prev; return; }
            int bar = BandGrid.Position(now, _gridStart).bar + 1;
            if (CueTime(bar) < now) bar++;
            var entry = Start(SongNames.VictorySection, clip, CueTime(bar), 0.0);
            Leave(prev, entry);
            entry.Spared = true;
            if (prev != null) prev.Spared = true;
            entry.FadeFrom = entry.End - VictoryFadeOut;
            entry.FadeTo = entry.End;
            _current = null;
        }

        /// <summary>Défaite ou fin du combat : la section en cours s'éteint ; le refrain de victoire, lui, finit.</summary>
        public void Stop()
        {
            if (!_live) return;
            _live = false;
            double now = AudioSettings.dspTime;
            Sounding(now);
            foreach (var entry in _entries)
            {
                if (entry.Spared) continue;
                entry.FadeFrom = now;
                entry.FadeTo = now + StopFade;
                entry.End = System.Math.Min(entry.End, entry.FadeTo);
                entry.Source.SetScheduledEndTime(entry.End);
            }
            _current = null;
        }

        private void Halt()
        {
            foreach (var entry in _entries) Kill(entry);
            _entries.Clear();
            _current = null;
            _live = false;
        }

        private void Update()
        {
            double now = AudioSettings.dspTime;
            if (_live && CueTime(_nextBar) - now < DecideAhead)
            {
                Enter(_nextBar, CueTime(_nextBar));
                _nextBar += SongNames.SectionBars;
            }
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                if (now > entry.End + 0.1) { Kill(entry); _entries.RemoveAt(i); continue; }
                entry.Source.volume = GainOf(entry, now) * Level * _duck * BusVolume * Levels.Music;
            }
        }

        private static float GainOf(Entry entry, double now)
        {
            if (entry.FadeTo <= entry.FadeFrom || now <= entry.FadeFrom) return 1f;
            float t = Mathf.Clamp01((float)((now - entry.FadeFrom) / (entry.FadeTo - entry.FadeFrom)));
            return Mathf.Cos(t * Mathf.PI * 0.5f);
        }

        private double CueTime(int bar) => BandGrid.BarStart(bar, _gridStart) - BandGrid.BeatSeconds;

        private void Enter(int bar, double cue)
        {
            var wanted = Resolve(_plan.Next());
            if (wanted.clip == null) return;
            double begin = System.Math.Max(cue, AudioSettings.dspTime + MinLead);
            var prev = _current;
            var entry = Start(wanted.name, wanted.clip, begin, begin - cue);
            entry.Prev = prev;
            if (prev != null) prev.Prev = null;
            Leave(prev, entry);
            _current = entry;
        }

        private Entry Start(string name, AudioClip clip, double begin, double offset)
        {
            var go = new GameObject("song:" + name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.clip = clip;
            source.volume = 0f;
            if (offset > 0.0) source.time = (float)offset;
            source.PlayScheduled(begin);
            double end = begin + clip.length - offset;
            source.SetScheduledEndTime(end);
            var entry = new Entry { Name = name, Source = source, Begin = begin, End = end, FileEnd = end };
            _entries.Add(entry);
            return entry;
        }

        /// <summary>La nouvelle section démarre à plein niveau ; un prédécesseur enchaîné s'arrête là (sa queue sonnerait deux fois), un autre tombe dans sa queue.</summary>
        private void Leave(Entry prev, Entry entry)
        {
            if (prev == null || prev.End <= entry.Begin) return;
            if (_plan.IsJoined(prev.Name, entry.Name))
            {
                prev.End = entry.Begin;
                prev.Source.SetScheduledEndTime(prev.End);
                return;
            }
            double from = System.Math.Max(entry.Begin, AudioSettings.dspTime);
            prev.FadeFrom = from;
            prev.FadeTo = from + SwitchFade;
            prev.End = prev.FadeTo;
            prev.Source.SetScheduledEndTime(prev.End);
        }

        /// <summary>La section qui joue à cet instant. Une section en file qui n'a pas démarré est annulée, et celle qu'elle devait remplacer continue.</summary>
        private Entry Sounding(double now)
        {
            var queued = _current;
            if (queued == null || queued.Begin <= now) return queued;
            Kill(queued);
            _entries.Remove(queued);
            var prev = queued.Prev;
            if (prev == null || prev.FileEnd <= now) { _current = null; return null; }
            prev.FadeFrom = prev.FadeTo = 0.0;
            prev.End = prev.FileEnd;
            prev.Source.SetScheduledEndTime(prev.End);
            _current = prev;
            return prev;
        }

        private static void Kill(Entry entry)
        {
            if (entry.Source == null) return;
            entry.Source.Stop();
            Destroy(entry.Source.gameObject);
        }

        private (string name, AudioClip clip) Resolve(string wanted)
        {
            foreach (string name in new[] { wanted, _plan.CurrentRiff, SongNames.FirstRiff })
            {
                var clip = Clip(SongNames.LoopName(name));
                if (clip != null) return (name, clip);
            }
            return (wanted, null);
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
    }
}
