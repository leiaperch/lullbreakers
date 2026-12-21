using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Combat posé aux coordonnées du proto à 390 x 693 px (rapport 9:16 du canevas) : chaque zone est placée au pixel CSS près,
    /// multiplié par K. Les positions viennent de getBoundingClientRect() sur le proto.
    /// </summary>
    public sealed partial class GameApp
    {
        private const float K = 1080f / 390f;
        private const float TopPx = 50f;
        private static readonly Color Cream = new Color32(0xEF, 0xEC, 0xE4, 255);
        private static readonly Color Cream2 = new Color32(0xCF, 0xCA, 0xBE, 255);
        private static readonly Color RedInk = new Color32(0xB0, 0x08, 0x08, 255);
        private static readonly Color AmpFill = new Color32(0x1B, 0x1B, 0x1E, 255);

        // ---- aides de placement (pixels CSS du proto) ------------------------

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, float rot = 0f)
        {
            var rt = Ui.Node(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w * K, h * K);
            rt.anchoredPosition = new Vector2((x + w / 2f) * K, -(y + h / 2f) * K);
            rt.localRotation = Quaternion.Euler(0f, 0f, -rot);
            return rt;
        }

        private static RectTransform Fill(Transform parent, string name, float x, float y, float w, float h, Color color, float rot = 0f)
        {
            var rt = Box(parent, name, x, y, w, h, rot);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static RectTransform Sheet(Transform parent, string name, float x, float y, float w, float h, Color color, float rot, bool tornTop, bool tornBottom, float amp, int seed)
        {
            var rt = Box(parent, name, x, y, w, h, rot);
            var g = rt.gameObject.AddComponent<PaperGraphic>();
            g.color = color;
            g.raycastTarget = false;
            g.Configure(tornTop, tornBottom, amp * K, 22f, seed);
            return rt;
        }

        /// <summary>Une seule ligne qui rétrécit pour tenir dans son cadre (valeurs à trois chiffres).</summary>
        private static Text FitOneLine(Text t, int minSize)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = minSize;
            t.resizeTextMaxSize = t.fontSize;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private static Text Txt(Transform parent, string text, float px, Font font, Color color, TextAnchor anchor, float x, float y, float w, float h, float rot = 0f)
        {
            var rt = Box(parent, "Text", x, y, w, h, rot);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = Mathf.RoundToInt(px * K);
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static void Ink(GameObject go, float linePx, float shadowPx)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Pal.Ink;
            outline.effectDistance = new Vector2(linePx * K, -linePx * K);
            if (shadowPx <= 0f) return;
            var drop = go.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.75f);
            drop.effectDistance = new Vector2(0f, -shadowPx * K);
        }

        private static void Drop(GameObject go, float px)
        {
            var drop = go.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.75f);
            drop.effectDistance = new Vector2(0f, -px * K);
        }

        private static Image Photo(Transform parent, Sprite sprite, float x, float y, float w, float h, Color tint)
        {
            var rt = Fill(parent, "Photo", x, y, w, h, new Color32(0x26, 0x26, 0x2A, 255));
            rt.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var img = Ui.Cover(rt, sprite, tint);
            if (img == null) return null;
            var fit = img.GetComponent<AspectRatioFitter>();
            if (fit != null) Object.DestroyImmediate(fit);
            float scale = Mathf.Max(w / sprite.rect.width, h / sprite.rect.height) * K;
            var art = img.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
            return img;
        }

        // ---- combat ----------------------------------------------------------

        private void BuildCombat()
        {
            var snap = _s.Run.Combat.Snapshot();
            ApplyLull(snap);
            var root = Ui.Node(_content, "Combat");
            Ui.Stretch(root);
            var floor = Sheet(root, "Floor", -12f, 429f - TopPx, 414f, 693f - 429f + 20f, Zine.Floor, 0f, true, false, 3f, 7);
            floor.anchoredPosition = new Vector2(floor.anchoredPosition.x, floor.anchoredPosition.y);
            var dismiss = Ui.Node(root, "dismiss");
            Ui.Stretch(dismiss);
            var dismissImage = dismiss.gameObject.AddComponent<Image>();
            dismissImage.color = new Color(0f, 0f, 0f, 0f);
            dismiss.gameObject.AddComponent<Button>().onClick.AddListener(LowerCard);
            if (_fight == null)
            {
                var menu = Fill(root, "menu", 193f, 8f - TopPx, 98f, 28f, new Color(0f, 0f, 0f, 0f));
                menu.GetComponent<Image>().raycastTarget = true;
                var menuButton = menu.gameObject.AddComponent<Button>();
                menuButton.targetGraphic = menu.GetComponent<Image>();
                menuButton.onClick.AddListener(() => OpenOverlay("abandon"));
            }
            _enemiesLayer = Layer(root, "Enemies");
            BuildEnemies(_enemiesLayer, snap);
            var stageArea = Layer(root, "StageArea");
            stageArea.anchoredPosition = new Vector2(0f, -StageShift * K);
            BuildStage(stageArea, snap);
            BuildLog(root);
            _handLayer = Layer(root, "Hand");
            BuildHand(_handLayer, snap);
            BuildDock(root, snap);
            _toastLayer = Layer(root, "Toast");
            BuildToast(_toastLayer);
            _bubbleLayer = Layer(root, "Speech");
            BuildBubble(_bubbleLayer, snap);
            if (snap.State == ChoosingState) BuildChoice(snap.Choice);
            ShowShuffle(root, snap);
            if (_fight != null) BuildGuide(root, snap);
        }

        /// <summary>Descente de la scène (Rasp, ampli, planches) : l'affiche d'ennemi, devenue plus haute, prend la place gagnée sur le journal.</summary>
        private const float StageShift = 10f;
        /// <summary>Haut de l'affiche d'ennemi dans la page : `.zone` du proto à 390 px, 58 + 8 de marge.</summary>
        private const float EnemyTop = 58f;
        private const float EnemyCardH = 164f;
        private const float EnemyInset = 5f;
        private const float DrawCaseX = 46f;
        private const float DrawCaseY = 625.5f - TopPx;
        private const float DiscardCaseX = 104f;
        private const float DealStagger = 0.09f;
        private const float OpeningShuffleX = 195f;
        private const float OpeningShuffleY = 520f - TopPx;
        private Combat _shuffleFor;
        private int _drawSeen, _discardSeen;

        /// <summary>Le dos de cartes porté par le champion de la run ; null pour celui d'origine.</summary>
        private Sprite WornBack() => Art.Back(ProfileRules.EquippedOf(_profile, _s.Champion).Back);

        /// <summary>Montre le mélange quand la défausse repart dans la pioche, et à l'ouverture d'un combat mélangé (pas l'entraînement).</summary>
        private void ShowShuffle(Transform root, Snapshot snap)
        {
            var combat = _s.Run.Combat;
            bool opening = _shuffleFor != combat;
            bool refilled = !opening && snap.Piles.Draw > _drawSeen + 1 && snap.Piles.Discard < _discardSeen;
            _shuffleFor = combat;
            _drawSeen = snap.Piles.Draw;
            _discardSeen = snap.Piles.Discard;
            if ((!opening || _s.Run.Practice) && !refilled) return;
            float fromX = opening ? OpeningShuffleX : DiscardCaseX;
            var layer = Layer(root, "ShuffleFx");
            var home = new Vector2(fromX * K, -(opening ? OpeningShuffleY : DrawCaseY) * K);
            ShuffleFx.Spawn(layer, home, new Vector2((DrawCaseX - fromX) * K, -(DrawCaseY - (opening ? OpeningShuffleY : DrawCaseY)) * K), WornBack());
        }

        private RectTransform _enemiesLayer, _handLayer, _toastLayer;

        private static RectTransform Layer(Transform parent, string name)
        {
            var layer = Ui.Node(parent, name);
            Ui.Stretch(layer);
            return layer;
        }

        private void BuildToast(Transform layer)
        {
            if (_toast != null) Txt(layer, _toast, 12f, Ui.Font, Cream, TextAnchor.MiddleCenter, 12f, 428f - TopPx, 366f, 16f);
        }

        /// <summary>
        /// Soulever, viser ou refuser une carte ne change que la main, les affiches visées et le message : le reste de l'écran
        /// (bandeau, scène, journal, étui) n'est pas reconstruit.
        /// </summary>
        private void RefreshSelection()
        {
            if (ScreenName != "combat" || _overlayKind != null || _handLayer == null || _s.Run.Combat.Snapshot().State == ChoosingState)
            {
                Render();
                return;
            }
            var snap = _s.Run.Combat.Snapshot();
            Clear(_enemiesLayer);
            Clear(_toastLayer);
            BuildEnemies(_enemiesLayer, snap);
            BuildHand(_handLayer, snap, reuse: true);
            BuildToast(_toastLayer);
            if (_bubbleLayer != null)
            {
                Clear(_bubbleLayer);
                BuildBubble(_bubbleLayer, snap);
            }
        }

        // ---- The Lull : mise en scène ----------------------------------------

        private const float LullDotSize = 7f;
        private LullStage? _lullStage;
        private bool _lullOn;

        /// <summary>Annonces, silence, bascule : délave les accents, baisse ou rend le son du joueur, et lance les voix de la Sirène (docs/ennemis.md).</summary>
        private void ApplyLull(Snapshot snap)
        {
            var lull = snap.Enemies.FirstOrDefault(e => e.Id == LullStaging.EnemyId);
            if (lull == null)
            {
                ClearLull();
                return;
            }
            var stage = LullStaging.StageOf(lull.Voice);
            Pal.SetGrey(LullStaging.Silence(lull.Voice));
            float share = LullStaging.PlayerSound(lull.Voice);
            _band?.SetDuck(share);
            _song?.SetDuck(share);
            if (_lullStage != stage)
            {
                if (stage == LullStage.Announcements) VoicePlayer.Announce(LullStaging.OpeningVoice);
                else if (stage == LullStage.Silence) VoicePlayer.Announce(LullStaging.SilenceVoice);
                _lullStage = stage;
            }
            _lullOn = true;
        }

        private void ClearLull()
        {
            if (!_lullOn && _lullStage == null && Pal.Grey <= 0f) return;
            Pal.SetGrey(0f);
            _band?.SetDuck(1f);
            _song?.SetDuck(1f);
            _lullStage = null;
            _lullOn = false;
        }

        // ---- ennemis ---------------------------------------------------------

        private Combat _slamCombat;
        private int _slamTurn;
        private bool _slamNow;

        /// <summary>Le tampon rouge de l'intention retombe au début de chaque tour du joueur (`is-slam` du proto, une seule fois par tour).</summary>
        private bool TakeSlam(Snapshot snap)
        {
            var combat = _s.Run.Combat;
            if (snap.State != "player" && snap.State != ChoosingState) return false;
            if (_slamCombat == combat && _slamTurn == snap.Turn) return false;
            _slamCombat = combat;
            _slamTurn = snap.Turn;
            return !Motion.Reduced;
        }

        private void BuildEnemies(Transform root, Snapshot snap)
        {
            _slamNow = TakeSlam(snap);
            int n = snap.Enemies.Count;
            float col = n == 1 ? 168f : n == 2 ? 168f : 111f;
            float step = n == 1 ? 0f : n == 2 ? 182f : 121f;
            float first = 195f - (n - 1) * step / 2f - col / 2f;
            for (int i = 0; i < n; i++)
                EnemyPoster(root, snap.Enemies[i], i, first + i * step, EnemyTop - TopPx, col, n);
        }

        private void EnemyPoster(Transform root, EnemyView e, int i, float x, float y, float w, int count)
        {
            bool target = _pendingCard != null;
            bool three = count == 3;
            var poster = Sheet(root, "enemy:" + e.Uid, x, y, w, EnemyCardH, Cream, i % 2 == 0 ? -1.2f : 1f, false, true, 2f, 20 + i);
            Drop(poster.gameObject, 3f);
            if (_lastVoice.TryGetValue(e.Uid, out int before) && e.Voice < before) poster.gameObject.AddComponent<Shake>();
            _lastVoice[e.Uid] = e.Voice;
            if (target)
            {
                var o = poster.gameObject.AddComponent<Outline>();
                o.effectColor = Pal.Accent;
                o.effectDistance = new Vector2(3f * K, -3f * K);
            }
            Ui.Tape(poster, new Vector2(0f, 1f), new Vector2(10f * K, -2f * K), 36f * K, 14f * K, -32f);
            Ui.Tape(poster, new Vector2(1f, 1f), new Vector2(-10f * K, -2f * K), 36f * K, 14f * K, 30f);
            float inner = w - 2f * EnemyInset;
            float bandH = three ? 22f : 26f;
            float stripH = three ? 54f : 41f;
            float stripY = EnemyCardH - EnemyInset - stripH;
            var art = Photo(poster, Art.Portrait(e.Image), EnemyInset, EnemyInset, inner, EnemyCardH - 2f * EnemyInset, Color.white);
            if (art != null)
            {
                var rect = art.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = Vector2.zero;
            }
            bool lull = e.Id == LullStaging.EnemyId;
            if (lull && art != null)
            {
                LullArt.Frame(art);
                LullArt.Light(art, e.Voice, Pal.Vivid(_s.Champion), LullDotSize * K);
            }
            var band = Fill(poster, "NameBand", EnemyInset, EnemyInset, inner, bandH, new Color(Cream.r, Cream.g, Cream.b, 0.92f));
            var name = Txt(band, e.Name.ToUpperInvariant(), three ? 13.6f : 16f, Ui.Display, Pal.Ink, TextAnchor.MiddleCenter, 1f, 0f, inner - 2f, bandH);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 20;
            name.resizeTextMaxSize = name.fontSize;
            if (e.Intent != null)
            {
                float stampH = e.Intent.Text.Length * (three ? 0.7f : 1f) > 18f ? 47f : 25f;
                var stamp = Fill(poster, "Intent", 12f, EnemyInset + bandH + 2f, w - 22f, stampH, new Color(Cream.r, Cream.g, Cream.b, 0.9f), -2.5f);
                Ink(stamp.gameObject, 2f, 0f);
                stamp.GetComponent<Outline>().effectColor = RedInk;
                if (_slamNow)
                {
                    var slam = stamp.gameObject.AddComponent<Stamp>();
                    slam.FromScale = 2.2f;
                    slam.UnderScale = 0.94f;
                    slam.Landing = 0.7f;
                    slam.Seconds = 0.3f;
                }
                var t = Txt(stamp, e.Intent.Text.ToUpperInvariant(), three ? 11.4f : 15.2f, Ui.Display, RedInk, TextAnchor.MiddleCenter, 4f, 0f, w - 30f, stampH);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            var strip = Sheet(poster, "Hp", EnemyInset, stripY, inner, stripH, Cream2, 0f, true, true, 2f, 31 + i);
            string brace = $"Brace {e.Brace}";
            string voice = $"{e.Voice}/{e.MaxVoice}";
            float meterY;
            if (three)
            {
                // Colonne de 111 px : comme le proto, la ligne passe en trois rangées (Voice, Brace, jauge).
                Txt(strip, "Voice", 12.16f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 3f, 34f, 14f);
                FitOneLine(Txt(strip, voice, 16.8f, Zine.Marker, Pal.Ink, TextAnchor.MiddleLeft, 47f, 1f, inner - 50f, 20f), 18);
                Txt(strip, brace, 12.16f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 22f, inner - 12f, 14f);
                meterY = 39f;
            }
            else
            {
                Txt(strip, "Voice", 12.16f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 7f, 40f, 14f);
                FitOneLine(Txt(strip, voice, 16.8f, Zine.Marker, Pal.Ink, TextAnchor.MiddleLeft, 48f, 4f, 60f, 25f), 18);
                Txt(strip, brace, 12.16f, Ui.Font, Pal.Ink, TextAnchor.MiddleRight, inner - 52f, 11f, 46f, 16f);
                meterY = 26f;
            }
            var track = Fill(strip, "Meter", 6f, meterY, inner - 12f, 11f, Pal.Ink);
            float f = e.MaxVoice <= 0 ? 0f : Mathf.Clamp01((float)e.Voice / e.MaxVoice);
            var fill = Fill(track, "Fill", 2f, 1.5f, (inner - 16f) * f, 8f, e.Voice * 4 <= e.MaxVoice ? RedInk : Pal.Accent);
            string status = string.Join("  ", new[]
            {
                e.Crack > 0 ? $"Crack {e.Crack}" : null, e.Mute > 0 ? $"Mute {e.Mute}" : null, e.Muffles ? "Muffles" : null,
                e.Heat > 0 ? $"Heat {e.Heat}" : null, e.Cadence > 0 ? $"Cadence {e.Cadence}" : null,
                e.Extras != null && e.Extras.ContainsKey("sludge") ? SludgeChip(e) : null,
            }.Where(s => s != null));
            if (e.Phase != null)
            {
                var banner = Fill(poster, "Phase", EnemyInset, stripY - 14f, inner, 14f, Pal.Ink);
                var phase = Txt(banner, "PHASE: " + e.Phase.ToUpperInvariant(), 10.5f, Zine.Marker, Cream, TextAnchor.MiddleCenter, 0f, 0f, inner, 14f);
                if (lull && LullStaging.StageOf(e.Voice) == LullStage.Announcements) LullArt.Banner(phase);
            }
            if (status.Length > 0)
            {
                var chips = Txt(poster, status, 10f, Zine.Marker, Cream, TextAnchor.UpperLeft, 8f, EnemyCardH + 1f, w - 16f, 14f);
                Ink(chips.gameObject, 1f, 0f);
            }
            var button = poster.gameObject.AddComponent<Button>();
            button.targetGraphic = poster.GetComponent<Graphic>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(() => OnEnemy(e.Uid));
        }

        /// <summary>La Sludge d'un ennemi de Silt en une pastille ; un point d'exclamation quand sa prochaine action sera perdue.</summary>
        private static string SludgeChip(EnemyView e) => $"Sludge {Int(e.Extras, "sludge")}{(Flag(e.Extras, "bogging") ? "!" : "")}";

        // ---- scène : Rasp, ampli ---------------------------------------------

        private void BuildStage(Transform root, Snapshot snap)
        {
            float top = 214f - TopPx;
            var p = snap.Player;
            var boards = Box(root, "Boards", 4f, 343f - TopPx, 382f, 38f);
            boards.gameObject.AddComponent<Image>().color = new Color32(0x2F, 0x2F, 0x33, 255);
            boards.GetComponent<Image>().raycastTarget = false;
            Fill(boards, "Edge", 0f, -2f, 382f, 2f, new Color32(0x77, 0x77, 0x7C, 255));
            Fill(boards, "Rim", 0f, 0f, 382f, 3f, Pal.Ink);
            for (int i = 0; i < 8; i++) Fill(boards, "Seam", 46f + i * 48f, 3f, 2f, 35f, new Color(0f, 0f, 0f, 0.55f));
            var stage = Art.Champion(_s.Champion, ProfileRules.EquippedOf(_profile, _s.Champion).Pose);
            if (stage != null)
            {
                var pic = Box(root, "Stage", 16f, 218f - TopPx, 85f, 153f, -0.6f);
                var img = pic.gameObject.AddComponent<Image>();
                img.sprite = stage;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            string champ = Cards.Champions[_s.Champion].Name;
            var tag = Sheet(root, "NameTag", 107f, 217f - TopPx, 72f, 25f, Cream, -2f, false, false, 0f, 3);
            Txt(tag, champ, 20f, Zine.Marker, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 72f, 25f);
            var voice = Fill(root, "VoicePlate", 107f, 246f - TopPx, 98f, 24f, Cream);
            Txt(voice, "Voice", 12.8f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 0f, 40f, 24f);
            FitOneLine(Txt(voice, $"{p.Voice}/{p.MaxVoice}", 16f, Zine.Marker, p.Voice * 4 <= p.MaxVoice ? RedInk : Pal.Ink, TextAnchor.MiddleLeft, 46f, 0f, 50f, 24f), 18);
            var brace = Fill(root, "BracePlate", 107f, 274f - TopPx, 60f, 18f, Cream);
            Txt(brace, $"Brace {p.Brace}", 12.8f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 0f, 54f, 18f);
            var extras = string.Join("  ", new[] { p.Mute > 0 ? $"Mute {p.Mute}" : null, p.Lull > 0 ? $"Lull {p.Lull}" : null, p.AccentNext > 0 ? $"Accent {p.AccentNext}" : null }.Where(s => s != null));
            if (extras.Length > 0)
            {
                float chipW = IsKitChampion(_s.Champion) ? 98f : 140f;
                var chip = Fill(root, "Chips", 107f, 296f - TopPx, chipW, 18f, Cream2);
                Txt(chip, extras, 11f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 0f, chipW - 6f, 18f);
            }
            if (snap.Ally != null)
            {
                var ally = Sheet(root, "Ally", 107f, 347f - TopPx, 267f, 18f, Cream, 0.8f, false, false, 0f, 8);
                Txt(ally, $"{snap.Ally.Name}  Voice {snap.Ally.Voice}/{snap.Ally.MaxVoice}{(snap.Ally.Taunt ? "  draws attacks" : "")}", 11f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 0f, 255f, 18f);
            }
            else
            {
                var none = Fill(root, "NoAlly", 107f, 347f - TopPx, 267f, 16f, Cream);
                Txt(none, "No ally on stage", 11f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 0f, 255f, 16f);
            }
            BuildAmp(root, p, snap);
        }

        private void BuildAmp(Transform root, PlayerView p, Snapshot snap)
        {
            var cells = new List<(string Title, int Value, int Max)>();
            string posture = null;
            foreach (var dict in new[] { p.Extras, snap.Champion })
            {
                if (dict == null) continue;
                foreach (var kv in dict)
                {
                    if (kv.Key == "posture") posture = kv.Value?.ToString();
                    else if (kv.Value is int n && dict.TryGetValue(kv.Key + "Max", out object max) && (int)max > 0) cells.Add((char.ToUpper(kv.Key[0]) + kv.Key.Substring(1), n, (int)max));
                }
            }
            bool kit = IsKitChampion(Str(_championPreview ?? snap.Champion, "id"));
            var amp = kit ? Fill(root, "Amp", KitX, 218f - TopPx, KitW, KitH, AmpFill) : Fill(root, "Amp", 262f, 218f - TopPx, 112f, 125f, AmpFill);
            Ink(amp.gameObject, 2.4f, 3f);
            if (BuildChampionPanel(amp, snap)) return;
            var dial = Box(amp, "Dial", 9f, 11f, 95f, 40f);
            var dialImg = dial.gameObject.AddComponent<Image>();
            dialImg.sprite = Zine.Dial;
            dialImg.raycastTarget = false;
            Txt(dial, "VU", 11.2f, Zine.Marker, Pal.Ink, TextAnchor.MiddleCenter, 40f, 20f, 14f, 16f);
            float frac = cells.Count == 0 ? 0f : Mathf.Clamp01((float)cells[0].Value / cells[0].Max);
            var needle = Fill(dial, "Needle", 47.5f - 0.8f, 6f, 1.6f, 34f, Pal.AccentInk);
            needle.pivot = new Vector2(0.5f, 0f);
            needle.anchoredPosition = new Vector2(47.5f * K, -40f * K);
            needle.localRotation = Quaternion.Euler(0f, 0f, 52f - frac * 104f);
            needle.gameObject.AddComponent<Sway>();
            var label = Sheet(amp, "FeedbackLabel", 9f, 69f, 95f, 18f, Zine.Tape, -1f, false, false, 0f, 4);
            string title = cells.Count > 0 ? cells[0].Title : "Feedback";
            Txt(label, cells.Count > 0 ? $"{title} {cells[0].Value}/{cells[0].Max}" : title, 11.5f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 95f, 18f);
            if (cells.Count > 0)
            {
                int shown = Mathf.Min(cells[0].Max, 10);
                float cw = (95f - 1.5f * (shown - 1)) / shown;
                int on = cells[0].Value * shown / cells[0].Max;
                for (int i = 0; i < shown; i++)
                {
                    float cx = 9f + i * (cw + 1.5f);
                    var rim = Box(amp, "Cell", cx, 55f, cw, 11f);
                    var rimImg = rim.gameObject.AddComponent<Image>();
                    rimImg.sprite = Zine.Round;
                    rimImg.type = Image.Type.Sliced;
                    rimImg.pixelsPerUnitMultiplier = 6f;
                    rimImg.color = i < on ? Pal.Accent : new Color(Cream.r, Cream.g, Cream.b, 0.8f);
                    rimImg.raycastTarget = false;
                    var core = Box(rim, "Core", 1.4f, 1.4f, cw - 2.8f, 8.2f);
                    var coreImg = core.gameObject.AddComponent<Image>();
                    coreImg.sprite = Zine.Round;
                    coreImg.type = Image.Type.Sliced;
                    coreImg.pixelsPerUnitMultiplier = 6f;
                    coreImg.color = i < on ? Color.Lerp(Pal.Accent, Color.white, 0.25f) : AmpFill;
                    coreImg.raycastTarget = false;
                }
            }
            var stamp = Fill(amp, "Posture", 8f, 88f, 96f, 29f, Cream, 1.5f);
            Ink(stamp.gameObject, 2.4f, 0f);
            Txt(stamp, (posture ?? "quiet").ToUpperInvariant(), 17.6f, Ui.Display, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 96f, 29f);
        }

        // ---- journal -----------------------------------------------------------

        private void BuildLog(Transform root)
        {
            var strip = Sheet(root, "Log", 12f, 401f - TopPx, 366f, 31f, Zine.Tape, -0.4f, true, true, 2f, 3);
            var lines = RuleLines(_s.Run.Combat.Snapshot());
            if (lines.Count == 0) lines = _s.Log.Skip(Mathf.Max(0, _s.Log.Count - 2)).ToList();
            float step = lines.Count > 2 ? 9.5f : 14f;
            float px = lines.Count > 2 ? 9f : 11.5f;
            for (int i = 0; i < lines.Count; i++)
                FitOneLine(Txt(strip, lines[i], px, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 14f, 2f + i * step, 340f, step), 8);
        }

        /// <summary>Une ligne par règle d'ennemi (la même règle sur plusieurs ennemis n'en compte qu'une) ou par seconde cible.</summary>
        private static List<string> RuleLines(Snapshot snap)
        {
            var lines = new List<string>();
            var shown = new HashSet<string>();
            foreach (var e in snap.Enemies)
            {
                if (e.Rule != null && shown.Add(e.Rule.Name))
                    lines.Add($"{e.Rule.Name.ToUpperInvariant()}{(e.Rule.Active ? "" : " (next turn)")}: {e.Rule.Text}");
                else if (e.Rule == null && e.SecondTarget)
                    lines.Add($"{e.Name.ToUpperInvariant()}: hit it too, it never attacks");
            }
            return lines;
        }

        // ---- main en éventail ------------------------------------------------

        private const float FanCardW = 68f;
        private const float FanCardH = 97f;

        private readonly Dictionary<string, int> _lastVoice = new Dictionary<string, int>();
        private readonly HashSet<string> _seenCards = new HashSet<string>();
        private string _prevLifted;

        // Carte soulevée : 225 x 260 en (83, 221) ; son centre sert de repère aux deux sens de la transition.
        private const float LiftW = 225f, LiftH = 260f, LiftX = 83f, LiftY = 221f;

        private readonly Dictionary<string, (RectTransform slot, string sig)> _fanSlots = new Dictionary<string, (RectTransform, string)>();
        private RectTransform _liftedObject;

        private void BuildHand(Transform root, Snapshot snap, bool reuse = false)
        {
            int n = snap.Hand.Count;
            if (!reuse) _fanSlots.Clear();
            var kept = new HashSet<string>();
            if (n == 0) { DropStale(kept); return; }
            float step = n <= 1 ? 0f : Mathf.Min(58f, (362f - FanCardW) / (n - 1));
            float mid = (n - 1) / 2f;
            float baseY = 433f - TopPx;
            var shown = new HashSet<string>();
            int dealt = 0;
            CardView liftedCard = null;
            var liftOffset = Vector2.zero;
            float liftAngle = 0f;
            bool lift = false;
            for (int i = 0; i < n; i++)
            {
                var v = snap.Hand[i];
                float d = i - mid;
                float angle = d * 4f;
                float cx = 195f + d * step;
                shown.Add(v.Uid);
                float fanTop = baseY + 2.5f * d * d;
                var fanFromLift = new Vector2((cx - (LiftX + LiftW / 2f)) * K, -(fanTop + FanCardH / 2f - (LiftY + LiftH / 2f)) * K);
                if (v.Uid == _lifted)
                {
                    liftedCard = v;
                    if (_prevLifted != _lifted)
                    {
                        liftOffset = fanFromLift;
                        liftAngle = -angle;
                        lift = true;
                    }
                    continue;
                }
                string sig = $"{n}|{i}|{v.Playable}|{v.Cost}|{v.Name}|{v.Temp}";
                kept.Add(v.Uid);
                if (reuse && _fanSlots.TryGetValue(v.Uid, out var old) && old.sig == sig && old.slot != null && v.Uid != _prevLifted)
                {
                    old.slot.SetAsLastSibling();
                    continue;
                }
                if (_fanSlots.TryGetValue(v.Uid, out var stale) && stale.slot != null) Discard(stale.slot.gameObject);
                var slot = Box(root, "card:" + v.Uid, cx - FanCardW / 2f, fanTop, FanCardW, FanCardH, angle);
                FanCard(slot, v);
                _fanSlots[v.Uid] = (slot, sig);
                if (!_seenCards.Contains(v.Uid))
                {
                    var deal = slot.gameObject.AddComponent<DealFlip>();
                    deal.FromOffset = new Vector2((DrawCaseX - cx) * K, -(DrawCaseY - (fanTop + FanCardH / 2f)) * K);
                    deal.Delay = dealt++ * DealStagger;
                    deal.BackSprite = WornBack();
                }
                else if (v.Uid == _prevLifted && _prevLifted != _lifted)
                {
                    var move = slot.gameObject.AddComponent<CardMove>();
                    move.FromOffset = -fanFromLift;
                    move.FromScale = new Vector3(LiftW / FanCardW, LiftH / FanCardH, 1f);
                    move.FromAngle = 0f;
                }
            }
            _seenCards.Clear();
            _seenCards.UnionWith(shown);
            DropStale(kept);
            if (_liftedObject != null) Discard(_liftedObject.gameObject);
            _liftedObject = null;
            if (liftedCard != null)
            {
                var card = LiftedCard(root, liftedCard, snap);
                _liftedObject = card;
                if (lift)
                {
                    var move = card.gameObject.AddComponent<CardMove>();
                    move.FromOffset = liftOffset;
                    move.FromScale = new Vector3(FanCardW / LiftW, FanCardH / LiftH, 1f);
                    move.FromAngle = liftAngle;
                }
            }
            if (_lifted != null && snap.Hand.All(h => h.Uid != _lifted)) _lifted = null;
            _prevLifted = _lifted;
        }

        /// <summary>Retire les cartes de l'éventail qui ne sont plus en main ou qui sont soulevées.</summary>
        private void DropStale(HashSet<string> kept)
        {
            var gone = _fanSlots.Keys.Where(uid => !kept.Contains(uid)).ToList();
            foreach (string uid in gone)
            {
                if (_fanSlots[uid].slot != null) Discard(_fanSlots[uid].slot.gameObject);
                _fanSlots.Remove(uid);
            }
        }

        private void FanCard(RectTransform slot, CardView v)
        {
            var bg = slot.gameObject.AddComponent<Image>();
            bg.color = v.Playable ? Cream : Cream2;
            Drop(slot.gameObject, 3f);
            var name = Ui.Ransom(slot, v.Name + (v.Temp ? " (temp)" : ""), Mathf.RoundToInt(8.1f * K), (FanCardW - 10f) * K, 1f);
            name.anchorMin = name.anchorMax = new Vector2(0f, 1f);
            name.pivot = new Vector2(0f, 1f);
            name.anchoredPosition = new Vector2(5f * K, -5f * K);
            var art = Photo(slot, Art.Card(v.Id, _s.Champion), 5f, 21f, 58f, IsMend() ? 27f : 38f, v.Playable ? Color.white : Dimmed);
            if (art != null) Ink(art.gameObject, 1.6f, 0f);
            var cost = Box(slot, "Cost", 5f, 61f, 28f, 32f);
            var disc = cost.gameObject.AddComponent<Image>();
            disc.sprite = Ui.DiscSprite;
            disc.color = Pal.Ink;
            disc.raycastTarget = false;
            Txt(cost, v.Cost.ToString(), 16.8f, Ui.Display, Cream, TextAnchor.MiddleCenter, 0f, 0f, 28f, 30f);
            var button = slot.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => OnCard(v));
            var drag = slot.gameObject.AddComponent<CardDrag>();
            drag.PlayLine = -(433f - TopPx) * K;
            drag.EnemiesLayer = _enemiesLayer;
            drag.Released = (inZone, enemy) => OnCardDropped(v, inZone, enemy);
            ChainTags(slot, v.Id, false);
        }

        /// <summary>
        /// Mend : la voix de la carte (Clean pleine, Scream noire, Any grisée) et ce qu'elle ferait à la Chain, sous l'image à côté du coût ;
        /// forme courte sur l'éventail, texte entier sur la carte soulevée, comme `cardChainExtra` du proto.
        /// </summary>
        private bool IsMend() => _s.Champion == "mend";

        private void ChainTags(RectTransform card, string id, bool lifted)
        {
            if (!IsMend()) return;
            var champion = _s.Run.Combat.Snapshot().Champion;
            if (!Cards.ById.TryGetValue(id, out var def)) return;
            int before = System.Convert.ToInt32(champion["chain"]);
            var preview = MendChampion.PreviewChain(champion, id);
            string voice = def.Voice == null ? null : def.Voice == MendVoice.Any ? "ANY" : def.Voice == MendVoice.Scream ? "SCREAM" : "CLEAN";
            string effect = ChainEffect(preview, before, lifted);
            float px = lifted ? 11f : 6.6f, h = lifted ? 20f : 12f, x = lifted ? 40f : 5f, y = lifted ? 226f : 49f;
            if (voice != null)
            {
                float w = lifted ? 62f : 26f;
                var tag = Box(card, "voice", x, y, w, h);
                var fill = tag.gameObject.AddComponent<Image>();
                bool scream = def.Voice == MendVoice.Scream;
                fill.color = scream ? Pal.Ink : def.Voice == MendVoice.Any ? Cream2 : Cream;
                fill.raycastTarget = false;
                Ink(tag.gameObject, lifted ? 1.6f : 1f, 0f);
                Txt(tag, voice, px, Ui.Font, scream ? Cream : Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, w, h);
                x += w + (lifted ? 4f : 2f);
            }
            if (effect.Length == 0) return;
            float ew = lifted ? 112f : 23f;
            var chip = Box(card, "chain-effect", x, y, ew, h);
            var back = chip.gameObject.AddComponent<Image>();
            back.color = Cream;
            back.raycastTarget = false;
            Ink(chip.gameObject, lifted ? 1.6f : 1f, 0f);
            Txt(chip, effect, px, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, ew, h);
        }

        private static string ChainEffect(ChainPreview p, int before, bool full)
        {
            switch (p.Kind)
            {
                case "start": return full ? "STARTS CHAIN" : "START";
                case "break": return full ? "BREAKS CHAIN" : "BREAK";
                case "breakdown": return full ? $"BREAKDOWN ×{p.Multiplier}" : $"BD ×{p.Multiplier}";
                case "up": return p.Chain > before ? (full ? $"CHAIN +{p.Chain - before}" : $"+{p.Chain - before}") : (full ? "CHAIN FULL" : "FULL");
                default: return "";
            }
        }

        private void OnCardDropped(CardView v, bool inZone, string enemy)
        {
            if (!inZone || !v.Playable) { RefreshSelection(); return; }
            var enemies = _s.Run.Combat.Snapshot().Enemies;
            if (!v.NeedsTarget) { Act(() => _s.PlayCard(v.Uid)); return; }
            if (enemy != null) { Act(() => _s.PlayCard(v.Uid, enemy)); return; }
            if (enemies.Count == 1) { Act(() => _s.PlayCard(v.Uid, enemies[0].Uid)); return; }
            _pendingCard = v.Uid;
            _toast = "Tap an enemy to target it";
            RefreshSelection();
        }

        /// <summary>Dessin d'une carte de 225 x 260 px CSS : nom en lettres découpées, image, type, texte, coût.</summary>
        private void CardFace(RectTransform card, string id, string title, string typeLine, string text, int cost)
        {
            var name = Ui.Ransom(card, title, Mathf.RoundToInt(15f * K), (LiftW - 10f) * K, 2f);
            name.anchorMin = name.anchorMax = new Vector2(0f, 1f);
            name.pivot = new Vector2(0f, 1f);
            name.anchoredPosition = new Vector2(5f * K, -5f * K);
            var art = Photo(card, Art.Card(id, _s.Champion), 5f, 33f, 215f, 143f, Color.white);
            if (art != null) Ink(art.gameObject, 1.6f, 0f);
            Txt(card, typeLine.ToUpperInvariant(), 11.52f, Ui.Font, new Color32(0x26, 0x26, 0x2A, 255), TextAnchor.UpperLeft, 5f, 178f, 215f, 13f);
            var body = Txt(card, text, 13.12f, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 5f, 190f, 215f, 33f);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            var disc0 = Box(card, "Cost", 5f, 223f, 28f, 32f);
            var disc = disc0.gameObject.AddComponent<Image>();
            disc.sprite = Ui.DiscSprite;
            disc.color = Pal.Ink;
            disc.raycastTarget = false;
            Txt(disc0, cost.ToString(), 16.8f, Ui.Display, Cream, TextAnchor.MiddleCenter, 0f, 0f, 28f, 30f);
        }

        private RectTransform LiftedCard(Transform root, CardView v, Snapshot snap)
        {
            const float w = LiftW, h = LiftH;
            var card = Box(root, "card:" + v.Uid, LiftX, LiftY, w, h);
            var bg = card.gameObject.AddComponent<Image>();
            bg.color = Cream;
            Ink(card.gameObject, 1f, 3f);
            CardFace(card, v.Id, v.Name, TypeLine(v), CardText(v), v.Cost ?? 0);
            ChainTags(card, v.Id, true);
            var canvas = card.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 5;
            card.gameObject.AddComponent<GraphicRaycaster>();
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => OnCard(v));
            return card;
        }

        /// <summary>Carte soulevée du combat en cours (null si la main est au repos).</summary>
        public string LiftedUid => _lifted;

        /// <summary>Un appui sur le fond ou dans une zone vide repose la carte soulevée, comme `#onOutsidePointer` du proto.</summary>
        private void LowerCard()
        {
            if (_lifted == null) return;
            _lifted = null;
            _pendingCard = null;
            _toast = null;
            RefreshSelection();
        }

        private void OnCard(CardView v)
        {
            var enemies = _s.Run.Combat.Snapshot().Enemies;
            if (!v.Playable)
            {
                _toast = v.Reason;
                RefreshSelection();
                return;
            }
            if (_lifted != v.Uid)
            {
                _lifted = v.Uid;
                _pendingCard = null;
                _toast = null;
                RefreshSelection();
                return;
            }
            if (!v.NeedsTarget) { Act(() => _s.PlayCard(v.Uid)); return; }
            if (enemies.Count == 1) { Act(() => _s.PlayCard(v.Uid, enemies[0].Uid)); return; }
            _pendingCard = _pendingCard == v.Uid ? null : v.Uid;
            _toast = _pendingCard == null ? null : "Tap an enemy to target it";
            RefreshSelection();
        }

        // ---- bas : temps, étuis, pédale --------------------------------------

        private void BuildDock(Transform root, Snapshot snap)
        {
            var p = snap.Player;
            var strip = Sheet(root, "Beats", 12f, 553f - TopPx, 367f, 42f, Zine.Tape, -0.5f, true, true, 2f, 5);
            var label = Sheet(strip, "BeatsLabel", 4f, 8f, 94f, 26f, Zine.Tape, -1.5f, false, false, 0f, 6);
            Txt(label, $"BEATS {p.Beats}/{p.Slots}", 15.2f, Zine.Marker, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 94f, 26f);
            for (int i = 0; i < p.Slots; i++)
            {
                bool spent = i >= p.Beats;
                var beat = Fill(strip, "Beat", 105f + i * 40f, 4f, 32f, 32f, spent ? Pal.Accent : Color.white);
                Ink(beat.gameObject, 2.4f, 0f);
            }
            PileCase(root, "closed", "Draw", snap.Piles.Draw, 15f, 601f - TopPx, -3f);
            PileCase(root, "open", "Discard", snap.Piles.Discard, 73f, 602f - TopPx, 2f);
            PileCase(root, "burnt", "Burn", snap.Piles.Burn, 131f, 603f - TopPx, -1f);
            BuildPedal(root, snap);
            var note = Fill(root, "Note", 12f, 653f - TopPx, 230f, 29f, Cream);
            Txt(note, "Spend every Beat, at least 4, for a Full Bar.", 11.2f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 6f, 0f, 218f, 29f).horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void PileCase(Transform root, string kind, string label, int count, float x, float y, float rot)
        {
            var rt = Box(root, "pile:" + kind, x, y, 62f, 49f, rot);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Art.Case(kind);
            img.preserveAspect = true;
            img.color = img.sprite == null ? Pal.PanelHi : Color.white;
            float tw = Mathf.Max(47f, 6f * label.Length + 16f);
            var tag = Sheet(rt, "Tag", 31f - tw / 2f, 30f, tw, 17f, Zine.Tape, -5f, false, false, 0f, 9);
            Txt(tag, $"{label.ToUpperInvariant()} {count}", 9.6f, Ui.Font, new Color32(0x11, 0x11, 0x11, 255), TextAnchor.MiddleCenter, 0f, 0f, tw, 17f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => OpenOverlay("piles"));
        }

        private void BuildPedal(Transform root, Snapshot snap)
        {
            var rt = Box(root, "end", 249f, 597f - TopPx, 131f, 90f, -2f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Zine.Pedal;
            bg.color = snap.State == "player" ? Color.white : new Color(0.62f, 0.62f, 0.64f, 1f);
            var led = Box(rt, "Led", 96f, 9f, 9f, 9f);
            var glow = led.gameObject.AddComponent<Image>();
            glow.sprite = Ui.DiscSprite;
            glow.color = snap.State == "player" ? Pal.Accent : new Color32(0x44, 0x44, 0x44, 255);
            glow.raycastTarget = false;
            var plate = Sheet(rt, "Plate", 12f, 34f, 121f, 21f, Zine.Tape, 1.5f, false, false, 0f, 10);
            Txt(plate, EndLabel(snap), 15.2f, Zine.Marker, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 121f, 21f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => Act(_s.EndTurn));
            button.interactable = snap.State == "player";
        }

        private static string EndLabel(Snapshot snap) =>
            snap.Player.Beats == 0 && snap.Player.Spent >= Constants.FullBarMinSpend ? "Play the bar (Full Bar)" : "Play the bar";
    }
}
