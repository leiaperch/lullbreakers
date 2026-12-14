using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    public sealed partial class GameApp
    {
        private const float DoorHeight = 300f;
        private const float WideCard = 960f;
        private const float WideCardHeight = 340f;
        private const string OverlayDeck = "deck";
        private const string OverlayPiles = "piles";
        private const string OverlayAbandon = "abandon";
        private const string OverlayCut = "cut";
        private const string OverlayRehearse = "rehearse";

        private RectTransform NewScreen(string name, Sprite backdrop = null)
        {
            var col = Ui.Column(_content, name, 0, 24);
            Ui.Stretch(col);
            Ui.Cover(col, backdrop, Faint);
            var sheet = Ui.Sheet(col, "Sheet", Pal.Paper, true, true, 16, 30, 12f, 21);
            Ui.Size(sheet, flexH: 1f);
            Ui.Tape(sheet, new Vector2(0.5f, 1f), new Vector2(0f, -8f), 240f, 44f, -2f);
            return sheet;
        }

        private Sprite Place(StepType type) => Art.Door(_s.Run.District, type);

        private void VoicePanel(Transform parent)
        {
            var panel = Ui.Panel(parent, "VoicePanel", Pal.Paper2, Pal.Ink, 6f, 14);
            VoiceLine(panel, _s.Run.Voice, _s.Run.MaxVoice);
        }

        // ---- carte ----------------------------------------------------------

        private const float RouteWidth = 1000f;
        private const float RouteHeight = 1180f;
        private const float DotSize = 22f;
        private const float DotGap = 52f;
        private const float NodeSize = 96f;
        private const float DoorIconShare = 0.8f;
        private const float DoorIconSize = 56f;
        private const float DoorWidth = 300f;
        private const float DoorTall = 360f;
        private const float StepRise = 0.082f;
        private const float BaseRise = 0.07f;
        /// <summary>Hauteur maximale du point « on est ici » : en dessous du pied des portes, qu'il ne doit jamais couvrir.</summary>
        private const float HereCeiling = 0.47f;

        /// <summary>
        /// La route : un chemin à points qui monte sur la rue du quartier. Les carrefours franchis sont des points à icône, le carrefour
        /// courant porte 2 ou 3 embranchements qui finissent sur des portes en polaroïd, et le brouillard recouvre la suite avec le boss en repère.
        /// </summary>
        private int _inked;

        private void BuildMap()
        {
            var run = _s.Run;
            var col = Ui.Column(_content, "Map", 10, 24);
            Ui.Stretch(col);
            Ui.Cover(col, Art.Background(run.District), new Color(0.78f, 0.78f, 0.78f, 1f));
            Hud(col, true, false);
            var voice = Ui.Panel(col, "VoicePanel", Pal.Paper2, Pal.Ink, 6f, 12);
            Torn(voice, true, true, 6f, 8);
            VoiceLine(voice, run.Voice, run.MaxVoice);
            var route = Ui.Node(col, "Route");
            Ui.Size(route, flexH: 1f);
            int cleared = run.Path.Count;
            var spots = new List<Vector2>();
            for (int i = 0; i <= cleared; i++) spots.Add(RoutePx(RoutePoint(i, run.Config.CrossroadsPerDistrict)));
            var trail = new List<Vector2> { spots[0] + new Vector2(-70f, -150f) };
            trail.AddRange(spots);
            var here = spots[cleared];
            int count = run.Doors.Count;
            for (int i = 0; i < count; i++)
            {
                var doorAt = RoutePx(DoorPoint(i, count));
                var foot = doorAt + new Vector2(0f, -DoorTall / 2f + 30f);
                var bend = Vector2.Lerp(here, foot, 0.5f) + new Vector2((i - (count - 1) / 2f) * 40f, 0f);
                Stroke(route, new List<Vector2> { here, bend, foot }, 11f, 28f, 20f, 1f, 1f, 30 + i, Pal.Ink);
            }
            var beyond = new List<Vector2> { here + new Vector2(0f, 60f), RoutePx(new Vector2(0.47f, 0.78f)), RoutePx(new Vector2(0.55f, 0.88f)), RoutePx(new Vector2(0.5f, 1f)) };
            Stroke(route, beyond, 10f, 20f, 26f, 0.7f, 0f, 41, Pal.Ink);
            var trailPath = Stroke(route, trail, 17f, 0f, 0f, 1f, 1f, 7, Pal.Ink);
            for (int i = 0; i < cleared; i++) RouteNode(route, spots[i], run.Path[i].Type, true);
            for (int i = 0; i < count; i++) DoorButton(route, i, run.Doors[i], DoorPoint(i, count));
            var hereNode = RouteNode(route, here, StepType.Combat, false);
            Fog(route, run);
            if (cleared == 0) _inked = 0;
            else if (cleared > _inked)
            {
                _inked = cleared;
                trailPath.gameObject.AddComponent<Inking>();
                hereNode.gameObject.AddComponent<Stamp>().Delay = Inking.TraceSeconds;
            }
            Ui.Label(col, "Setlist: " + Setlist(), Ui.Small, Pal.Text);
        }

        /// <summary>Position (0 à 1, depuis le bas) du carrefour d'indice i : une sinusoïde qui serpente.</summary>
        private static Vector2 RoutePoint(int i, int crossroads)
        {
            float rise = Mathf.Min(StepRise, (HereCeiling - BaseRise) / Mathf.Max(1, crossroads));
            return new Vector2(0.5f + 0.26f * Mathf.Sin(i * 1.25f), BaseRise + i * rise);
        }

        /// <summary>Vrai quand le point « on est ici » de chaque carrefour reste sous le pied des portes (2 ou 3 embranchements).</summary>
        public static bool RouteClearsDoors(int crossroads)
        {
            float hereHalf = (NodeSize + 30f + 14f) / 2f;
            for (int i = 0; i <= crossroads; i++)
            {
                float top = RoutePx(RoutePoint(i, crossroads)).y + hereHalf;
                for (int count = 2; count <= 3; count++)
                    for (int d = 0; d < count; d++)
                        if (top > RoutePx(DoorPoint(d, count)).y - DoorTall / 2f) return false;
            }
            return true;
        }

        private static Vector2 DoorPoint(int index, int count)
        {
            float x = count == 2 ? (index == 0 ? 0.27f : 0.73f) : 0.19f + 0.31f * index;
            return new Vector2(x, 0.69f + (index % 2 == 0 ? 0f : 0.03f));
        }

        private static void PlaceAt(RectTransform rt, Vector2 normalized, float w, float h)
        {
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(normalized.x * RouteWidth + 20f, normalized.y * RouteHeight);
        }

        private static Vector2 RoutePx(Vector2 n) => new Vector2(n.x * RouteWidth + 20f, n.y * RouteHeight);

        private static RoutePath Stroke(Transform route, List<Vector2> points, float width, float dash, float gap, float alphaStart, float alphaEnd, int seed, Color color)
        {
            var rt = Ui.Node(route, "Path");
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(RouteWidth + 40f, RouteHeight);
            rt.anchoredPosition = Vector2.zero;
            var path = rt.gameObject.AddComponent<RoutePath>();
            path.color = color;
            path.Configure(points, width, dash, gap, alphaStart, alphaEnd, seed);
            return path;
        }

        /// <summary>Point du chemin : une pastille ronde cerclée d'encre portant l'image du lieu de son type ; le carrefour courant est plein d'accent.</summary>
        private RectTransform RouteNode(Transform route, Vector2 at, StepType type, bool done)
        {
            float size = done ? NodeSize : NodeSize + 30f;
            var ring = Ui.Picture(route, Ui.DiscSprite, size + 14f, size + 14f, "Node");
            ring.color = done ? Pal.Ink : Pal.Paper;
            PlaceAt(ring.rectTransform, new Vector2((at.x - 20f) / RouteWidth, at.y / RouteHeight), size + 14f, size + 14f);
            var face = Ui.Picture(ring.transform, Ui.DiscSprite, size, size, "Face");
            face.color = done ? Pal.Paper2 : Pal.Accent;
            face.rectTransform.anchorMin = face.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            face.rectTransform.anchoredPosition = Vector2.zero;
            face.rectTransform.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            if (!done) return ring.rectTransform;
            var icon = Ui.Picture(face.transform, Art.DoorIcon(type), size * DoorIconShare, size * DoorIconShare, "Icon");
            icon.rectTransform.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            icon.rectTransform.anchoredPosition = Vector2.zero;
            return ring.rectTransform;
        }

        /// <summary>Brouillard au-dessus des portes : un voile d'encre, le repère du boss et le compteur de carrefours.</summary>
        private void Fog(Transform route, MapRun run)
        {
            var veil = Ui.Paper(route, "Fog", new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, 0.8f), false, true, 70f, 17);
            var rt = veil.rectTransform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 150f);
            int total = run.Config.CrossroadsPerDistrict;
            var tag = Ui.Tag(rt, $"Crossroad {Mathf.Min(run.Crossroad, total)}/{total}   Boss ahead", 30, -1.5f);
            tag.font = Zine.Marker;
            var holder = tag.transform.parent;
            var hrt = (RectTransform)holder;
            hrt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
            hrt.sizeDelta = new Vector2(620f, 64f);
            hrt.anchoredPosition = Vector2.zero;
            var mark = Ui.Picture(rt, Ui.DiscSprite, 112f, 112f, "Boss");
            mark.color = Pal.Paper;
            var markRt = mark.rectTransform;
            markRt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            markRt.anchorMin = markRt.anchorMax = new Vector2(0.88f, 0.5f);
            markRt.anchoredPosition = Vector2.zero;
            var core = Ui.Picture(mark.transform, Ui.DiscSprite, 92f, 92f, "Core");
            core.color = Pal.Paper2;
            core.rectTransform.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            core.rectTransform.anchorMin = core.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            core.rectTransform.anchoredPosition = Vector2.zero;
            var emblem = Ui.Picture(core.transform, Art.BossIcon(), 84f, 84f, "BossIcon");
            emblem.rectTransform.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            emblem.rectTransform.anchorMin = emblem.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            emblem.rectTransform.anchoredPosition = Vector2.zero;
        }

        /// <summary>Porte en polaroïd scotché : image du lieu, type, récompense.</summary>
        private void DoorButton(Transform route, int index, Door door, Vector2 at)
        {
            bool elite = door.Type == StepType.Elite;
            var panel = Ui.Panel(route, "door:" + index, Pal.Paper, Pal.Ink, 4f, 12);
            PlaceAt(panel, at, DoorWidth, DoorTall);
            panel.localRotation = Quaternion.Euler(0f, 0f, index == 0 ? -3.5f : index == 1 ? 2.5f : -1.5f);
            var drop = panel.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Ink;
            drop.effectDistance = new Vector2(6f, -6f);
            Ui.Tape(panel, new Vector2(0.5f, 1f), new Vector2(0f, -4f), 120f, 38f, index % 2 == 0 ? 8f : -8f);
            var heading = Ui.Row(panel, "Heading", 8, 0);
            Ui.Size(heading, h: DoorIconSize);
            Ui.Picture(heading, Art.DoorIcon(door.Type), DoorIconSize, DoorIconSize, "DoorIcon");
            var title = Ui.Label(heading, GameText.DoorTitle(door.Type), 38, elite ? Pal.Danger : Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Size(title, w: 0f, flexW: 1f);
            var box = Ui.ArtBox(panel, Art.Door(_s.Run.District, door.Type), Color.white, Pal.Paper2);
            Ui.Size(box, flexH: 1f);
            var art = box.Find("Art");
            if (art != null) art.localScale = index % 2 == 1 ? new Vector3(-1.15f, 1.15f, 1f) : index == 2 ? new Vector3(1.35f, 1.35f, 1f) : Vector3.one;
            var hint = Ui.Label(panel, GameText.DoorHint(door, _s.Run.Config), 22, Pal.Ink, TextAnchor.MiddleCenter);
            Ui.Size(hint, h: 70f, flexH: 0f);
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Graphic>();
            button.targetGraphic.raycastTarget = true;
            int i = index;
            button.onClick.AddListener(() => Act(() => _s.ChooseDoor(i)));
        }

        private string Setlist()
        {
            var path = _s.Run.Path;
            if (path.Count == 0) return "empty so far";
            return string.Join(", ", path.Select(p => GameText.StepName(p.Type)));
        }

        // ---- récompense -----------------------------------------------------

        private void BuildReward()
        {
            var run = _s.Run;
            var door = run.PendingReward;
            var col = NewScreen("Reward", Art.Background(run.District));
            Hud(col);
            Ui.Label(col, "VICTORY", Ui.Title, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (door.Reward == RewardKind.Card || door.Reward == RewardKind.Ally)
            {
                Ui.Label(col, door.Reward == RewardKind.Card ? "Pick a card" : "Pick an ally", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
                var list = Ui.Scroll(col, "Choices", true, 14f);
                Ui.Size(list.parent.parent, flexH: 1f);
                foreach (string id in run.RewardChoices)
                {
                    string pick = id;
                    DefCardWidget(list, "claim:" + id, id, () => Act(() => _s.ClaimReward(pick)), WideCard, WideCardHeight);
                }
                Ui.Button(col, "skip", "Skip", () => Act(() => _s.ClaimReward(null)));
                return;
            }
            string text = door.Reward == RewardKind.Gold
                ? $"{door.Amount} gold"
                : $"+{run.Config.VoiceMaxBonus} max Voice and heal {door.Amount}";
            Ui.Size(Ui.ArtBox(col, Place(door.Reward == RewardKind.Gold ? StepType.Fence : StepType.Campfire), Color.white, Pal.Paper2), flexH: 1f);
            Ui.Label(col, text, Ui.Title, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Button(col, "take", "Take it", () => Act(() => _s.ClaimReward()), primary: true);
        }

        // ---- feu de camp ----------------------------------------------------

        private void BuildCampfire()
        {
            var run = _s.Run;
            var col = NewScreen("Campfire", Place(StepType.Campfire));
            if (!run.CampfireDone) CampfireScene(col);
            Hud(col);
            VoicePanel(col);
            Ui.Label(col, run.ForcedCampfire ? "LAST FIRE BEFORE THE BOSS" : "CAMPFIRE", Ui.Title, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (run.CampfireDone)
            {
                Ui.Size(Ui.ArtBox(col, Place(StepType.Campfire), Color.white, Pal.Paper2), flexH: 1f);
                Ui.Button(col, "continue", run.ForcedCampfire ? "Face the boss" : "Back to the road", () => Act(_s.LeaveCampfire), primary: true);
                return;
            }
            Ui.Label(col, "Choose one.", Ui.Body, Concrete, TextAnchor.MiddleCenter);
            int heal = run.MaxVoice * run.Config.RestPercent / 100;
            Ui.Size(Ui.Button(col, "rest", $"Rest\nHeal {heal} Voice", () => Act(_s.Rest), primary: true, height: 150f), flexH: 1f);
            Ui.Size(Ui.Button(col, "cut", "Cut\nRemove every copy of one card", () => OpenOverlay(OverlayCut), height: 150f), flexH: 1f);
            var full = Ui.Button(col, "full", $"Full Rest\nAll Voice for {run.FullRestCost} gold", () => Act(_s.FullRest), height: 150f);
            full.interactable = run.Gold >= run.FullRestCost;
            Ui.Size(full, flexH: 1f);
        }

        private const float CampfireSceneShare = 0.40f, CampfireChampionShare = 0.86f, CampfireBorderCss = 2f;

        /// <summary>Décor du feu de camp sur 40 % de l'écran, le champion courant debout en bas au centre (proto : .campfire-scene).</summary>
        private void CampfireScene(Transform col)
        {
            var scene = Ui.Node(col, "CampfireScene");
            Ui.Size(scene, h: 0f, flexH: 0f);
            var share = scene.gameObject.AddComponent<ScreenShareHeight>();
            share.Share = CampfireSceneShare;
            share.Fallback = ReferenceHeight;
            share.Apply();
            Backdrop(scene, "campfire");
            Shade(scene);
            var champion = Art.Champion(_s.Champion);
            if (champion != null)
            {
                var figure = Ui.Node(scene, "CampfireChampion");
                figure.anchorMin = new Vector2(0.5f, 0f);
                figure.anchorMax = new Vector2(0.5f, CampfireChampionShare);
                figure.pivot = new Vector2(0.5f, 0f);
                figure.offsetMin = figure.offsetMax = Vector2.zero;
                var fit = figure.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                fit.aspectRatio = champion.rect.width / champion.rect.height;
                var image = figure.gameObject.AddComponent<Image>();
                image.sprite = champion;
                image.raycastTarget = false;
                image.preserveAspect = true;
                figure.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            Frame(scene, "Border", 0f, CampfireBorderCss * K, Pal.Ink);
        }

        private const float BackdropZoom = 1.05f;

        /// <summary>Décor en fond (cover), agrandi de 5 % pour rogner la marge blanche de 2 % que portent les images sources.</summary>
        private static bool Backdrop(Transform parent, string name)
        {
            var image = Ui.Cover(parent, Art.Scene(name), Color.white);
            if (image == null) return false;
            image.rectTransform.localScale = new Vector3(BackdropZoom, BackdropZoom, 1f);
            return true;
        }

        /// <summary>Dégradé sombre en bas d'un décor, au-dessus de l'image et sous les personnages.</summary>
        private static void Shade(Transform parent)
        {
            var shade = Ui.Node(parent, "Shade");
            Ui.Stretch(shade);
            shade.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var image = shade.gameObject.AddComponent<Image>();
            image.sprite = Art.BottomShade();
            image.raycastTarget = false;
            shade.SetSiblingIndex(1);
        }

        // ---- receleur -------------------------------------------------------

        private void BuildFence()
        {
            var run = _s.Run;
            var col = NewScreen("Fence", Place(StepType.Fence));
            Hud(col);
            if (!Motion.Reduced && !ReferenceEquals(_hockCoatDone, run.Shop))
            {
                BuildHockCoat(col, run.Shop);
                return;
            }
            BeginHockVisit(run.Shop);
            Ui.Label(col, "HOCK, THE FENCE", Ui.Title, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, $"You have {run.Gold} gold.", Ui.Body, Pal.AccentInk, TextAnchor.MiddleCenter);
            BuildHockCounter(col);
            var list = Ui.Scroll(col, "Stock", true, 14f);
            Ui.Size(list.parent.parent, flexH: 1f);
            for (int i = 0; i < run.Shop.Count; i++) ShopRow(list, i, run.Shop[i]);
            var remove = Ui.Button(col, "rehearse", $"Remove a card  ({run.RehearsePrice} gold)", () => OpenOverlay(OverlayRehearse), height: 100f, size: Ui.Body);
            remove.interactable = !run.RehearseUsed && run.Gold >= run.RehearsePrice;
            Ui.Button(col, "leave", "Leave", () => { HockSay("hock_leave"); Act(_s.LeaveStep); }, primary: true);
        }

        private IReadOnlyList<ShopItem> _hockVisit, _hockCoatDone;
        private string _hockPose;
        private float _hockGreetSeconds;
        private const float HockCounterHeight = 270f, HockCounterWidth = 150f;

        /// <summary>Au premier affichage d'une visite : Hock salue (réplique, durée) et reprend sa pose d'attente.</summary>
        private void BeginHockVisit(IReadOnlyList<ShopItem> visit)
        {
            if (ReferenceEquals(_hockVisit, visit)) return;
            _hockVisit = visit;
            _hockPose = null;
            HockSay("hock_greet_" + _s.Champion);
        }

        /// <summary>Hock en pied à gauche de sa bulle ; sa pose suit le dernier geste (buy, tear), sinon broke quand rien de ce qui reste n'est payable.</summary>
        private void BuildHockCounter(Transform col)
        {
            var run = _s.Run;
            var row = Ui.Row(col, "HockCounter", 10f);
            Ui.Size(row, h: HockCounterHeight, flexH: 0f);
            if (Backdrop(row, "hock")) Shade(row);
            var left = run.Shop.Where(i => !i.Sold).ToList();
            string pose = _hockPose ?? (left.Count > 0 && left.All(i => i.Price > run.Gold) ? "broke" : "wait");
            var figure = Ui.Node(row, "Hock");
            Ui.Size(figure, w: HockCounterWidth, h: HockCounterHeight, flexW: 0f, flexH: 0f);
            var image = figure.gameObject.AddComponent<Image>();
            image.sprite = Art.Hock(pose) ?? Art.Hock();
            image.preserveAspect = true;
            image.raycastTarget = false;
            var speech = Ui.Column(row, "HockSpeech", 0f);
            Ui.Size(speech, flexW: 1f, flexH: 0f);
            if (_hockLine.Length > 0) BuildSpeakerBubble(speech, "Hock", _hockLine);
        }

        /// <summary>Premier temps de la visite : le manteau s'ouvre, puis l'étal seul après 1,8 s ; le toucher sur Hock ou Skip avance.</summary>
        private void BuildHockCoat(Transform col, IReadOnlyList<ShopItem> visit)
        {
            var full = Ui.Node(_overlay, "HockCoat");
            Ui.Stretch(full);
            var back = full.gameObject.AddComponent<Image>();
            back.color = Pal.Ink;
            back.raycastTarget = true;
            var art = Ui.Cover(full, Art.Hock() ?? Place(StepType.Fence), Color.white);
            full.gameObject.AddComponent<HockCoat>().Target = art;
            BeginHockVisit(visit);
            if (_hockLine.Length > 0)
            {
                var speech = Ui.Column(full, "HockSpeech", 0f);
                speech.anchorMin = new Vector2(0f, 0f);
                speech.anchorMax = new Vector2(1f, 0f);
                speech.pivot = new Vector2(0.5f, 0f);
                speech.anchoredPosition = new Vector2(0f, 200f);
                speech.sizeDelta = new Vector2(-40f, 220f);
                BuildSpeakerBubble(speech, "Hock", _hockLine);
            }
            var tap = full.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.targetGraphic = back;
            tap.onClick.AddListener(() => EndHockCoat(visit));
            var title = Ui.Label(full, "HOCK", Ui.Title, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            title.rectTransform.sizeDelta = new Vector2(0f, 90f);
            var skip = Ui.Button(full, "skip-intro", "Skip", () => EndHockCoat(visit), primary: true);
            var rt = (RectTransform)skip.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 60f);
            rt.sizeDelta = new Vector2(420f, 110f);
            col.gameObject.AddComponent<Expire>().Init(Mathf.Max(HockCoat.OpenSeconds + HockCoat.PauseSeconds, _hockGreetSeconds), () => EndHockCoat(visit));
        }

        private void EndHockCoat(IReadOnlyList<ShopItem> visit)
        {
            if (_s == null || !ReferenceEquals(_s.Run.Shop, visit) || ReferenceEquals(_hockCoatDone, visit)) return;
            _hockCoatDone = visit;
            Render();
        }
        private const float HockBubbleMaxW = 300f, HockBubblePadX = 12f, HockBubbleFont = 13.6f, HockTail = 11f, HockTailX = 28f, HockBubbleX = 8f, HockNameLift = 5f;

        /// <summary>Réplique de Hock ou du visiteur de la halte dans la bulle des combats (ruban déchiré, queue vers le haut, nom en police d'affiche), dans la colonne et sous l'image.</summary>
        private void BuildSpeakerBubble(Transform col, string speaker, string text)
        {
            string label = speaker.ToUpperInvariant() + ":";
            var slot = Ui.Node(col, "HockBubble");
            var nameProbe = Txt(slot, label, HockBubbleFont + 1f, Ui.Display, Pal.Ink, TextAnchor.UpperLeft, 0f, 0f, 10f, 10f);
            float nameW = nameProbe.preferredWidth / K + 4f;
            Object.DestroyImmediate(nameProbe.gameObject);
            var gap = Txt(slot, "\u00A0\u00A0\u00A0\u00A0\u00A0\u00A0\u00A0\u00A0\u00A0\u00A0", HockBubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 0f, 0f, 10f, 10f);
            float spaceW = gap.preferredWidth / K / 10f;
            Object.DestroyImmediate(gap.gameObject);
            string markup = new string('\u00A0', Mathf.CeilToInt(nameW / Mathf.Max(spaceW, 1f))) + text;
            var wide = Txt(slot, markup, HockBubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 0f, 0f, 10f, 10f);
            float natural = wide.preferredWidth / K;
            Object.DestroyImmediate(wide.gameObject);
            float w = Mathf.Min(HockBubbleMaxW, natural + 2f * HockBubblePadX + 4f);
            var probe = Txt(slot, markup, HockBubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 0f, 0f, w - 2f * HockBubblePadX, 10f);
            probe.horizontalOverflow = HorizontalWrapMode.Wrap;
            probe.lineSpacing = 1.1f;
            float h = probe.preferredHeight / K + 8f;
            Object.DestroyImmediate(probe.gameObject);
            const float top = HockTail;
            Ui.Size(slot, h: (h + top + 6f) * K, flexH: 0f);
            var tail = Fill(slot, "Tail", HockBubbleX + HockTailX - HockTail / 2f, top - HockTail / 2f + 1f, HockTail, HockTail, Zine.Tape, 45f);
            tail.GetComponent<Image>().raycastTarget = false;
            var body = Sheet(slot, "Bubble", HockBubbleX, top, w, h, Zine.Tape, -1.5f, true, true, 2f, 62);
            var words = Txt(body, markup, HockBubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, HockBubblePadX, 3f, w - 2f * HockBubblePadX, h - 4f);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.verticalOverflow = VerticalWrapMode.Overflow;
            words.lineSpacing = 1.1f;
            Txt(body, label, HockBubbleFont + 1f, Ui.Display, Pal.Ink, TextAnchor.UpperLeft, HockBubblePadX, 3f - HockNameLift, nameW + 4f, h - 4f);
            if (!Motion.Reduced) body.gameObject.AddComponent<Pop>();
        }

        private string _hockLine = "";
        private readonly System.Random _hockTalk = new System.Random();

        /// <summary>Hock dit une réplique de son groupe, en texte seul comme les autres voix ; sans variante pour ce champion, la ligne reste vide.</summary>
        private void HockSay(string group)
        {
            var options = VoiceLines.Variants(group, _s.Champion);
            if (options.Count == 0) { _hockLine = ""; return; }
            var line = options[_hockTalk.Next(options.Count)];
            _hockLine = line.Text;
            _hockGreetSeconds = VoicePlayer.Line(VoiceLines.SpeakerOf(line.Id), line.Id);
        }

        private bool RehearseWithHock(string uid)
        {
            bool done = _s.BuyRehearse(uid);
            if (done) _hockPose = "tear";
            return done;
        }

        private bool BuyFromHock(int index)
        {
            bool bought = _s.Buy(index);
            if (bought) { HockSay("hock_buy"); _hockPose = "buy"; }
            return bought;
        }

        private void ShopRow(Transform parent, int index, ShopItem item)
        {
            bool afford = _s.Run.Gold >= item.Price && !item.Sold;
            string footer = item.Sold ? "SOLD" : $"{item.Price} gold" + (afford ? "" : "  (not enough)");
            int i = index;
            DefCardWidget(parent, "buy:" + index, item.CardId, afford ? (System.Action)(() => Act(() => BuyFromHock(i))) : null, WideCard, 280f, footer);
        }

        // ---- événement ------------------------------------------------------

        private void BuildEvent()
        {
            var run = _s.Run;
            var (title, text) = GameText.EventText(run.EventId);
            var col = NewScreen("Event", Place(StepType.Event));
            Hud(col);
            Ui.Label(col, title.ToUpper(), Ui.Title, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, text, Ui.Body, Concrete, TextAnchor.MiddleCenter);
            if (run.EventPhase == EventPhases.PickCard) EventPick(col);
            else if (run.EventPhase == EventPhases.RemoveCard) EventRemove(col);
            else EventOptions(col);
        }

        private void EventOptions(Transform col)
        {
            var picture = Art.Door(_s.Run.District, StepType.Event);
            if (picture != null) Ui.Size(Ui.ArtBox(col, picture, Color.white, Pal.Paper2), flexH: 1f);
            else Ui.Size(Ui.Node(col, "Gap"), flexH: 1f);
            var options = _s.Run.EventOptions();
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var b = Ui.Button(col, "event:" + i, options[i].Label, () => Act(() => _s.ChooseEventOption(index)), primary: i == 0, height: 170f, size: 38);
                b.interactable = options[i].Enabled;
            }
        }

        private void EventPick(Transform col)
        {
            Ui.Label(col, "Pick a card", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var list = Ui.Scroll(col, "Choices", true, 14f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (string id in _s.Run.RewardChoices)
            {
                string pick = id;
                DefCardWidget(list, "pick:" + id, id, () => Act(() => _s.PickEventCard(pick)), WideCard, WideCardHeight);
            }
            Ui.Button(col, "skip", "Take none", () => Act(() => _s.PickEventCard(null)));
        }

        private void EventRemove(Transform col)
        {
            Ui.Label(col, "Remove a card", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var list = Ui.Scroll(col, "Deck", true, 10f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var entry in _s.Run.Deck)
            {
                string uid = entry.Uid;
                Ui.Button(list, "remove:" + uid, entry.Name, () => Act(() => _s.EventRemoveCard(uid)), size: Ui.Body, height: 100f);
            }
        }

        // ---- fin ------------------------------------------------------------

        private void BuildEnd()
        {
            var run = _s.Run;
            if (BuildEndClip()) return;
            bool won = run.Result == "victory" || run.Result == "practice";
            var col = NewScreen("End");
            Ui.Label(col, run.Result == "practice" ? "PRACTICE DONE" : won ? "VICTORY" : "DEFEAT", 96, won ? Pal.AccentInk : Pal.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, run.Result == "practice" ? "One fight, no stakes. Now do it for real." : run.Story ? (won ? "The story is told." : "The story ends here.") : won ? "The Lull is broken." : $"You fell in {GameText.District(run.District)}.", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            EndStill(col);
            var panel = Ui.Panel(col, "Stats", Pal.Paper2, Pal.Ink, 8f, 24);
            Ui.Label(panel, $"{Cards.Champions[_s.Champion].Name}   Combats {run.CombatsPlayed}   Gold {run.Gold}   Deck {run.Deck.Count}", Ui.Body, Pal.Ink);
            Ui.Label(panel, "Setlist", Ui.Small, Pal.Ink, style: FontStyle.Bold);
            Ui.Label(panel, Setlist(), Ui.Small, Pal.Ink);
            Ui.Label(panel, $"Runs {_store.Runs}   Wins {_store.Wins}", Ui.Small, Pal.Ink);
            if (run.Result != "practice") AccountGains(panel);
            if (run.Story && run.Result == "victory") StoryReward(col);
            if (run.Challenge) ChallengeReward(col);
            if (run.Challenge2) Challenge2Reward(col);
            var gap = Ui.Node(col, "Gap");
            Ui.Size(gap, flexH: 1f);
            Ui.Button(col, "again", run.Story ? "Play the story again" : run.Challenge ? "Play the challenge again" : run.Challenge2 ? "Play the second challenge again" : "New run", () => BeginRun(_s.Champion, run.Story, run.Challenge, run.Challenge2), primary: true);
            Ui.Button(col, "menu", "Menu", ToMenu);
        }

        /// <summary>Le défi sur l'écran de fin : son nom, le score, et le dos de cartes gagné la première fois (docs/mur-et-defis-spec.md, section 2.3).</summary>
        private void ChallengeReward(Transform col)
        {
            string id = _s.Champion;
            var panel = Ui.Panel(col, "ChallengeReward", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Challenge: " + ChallengeRules.Names[id], Ui.Body, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            if (_score != null) Ui.Label(panel, "Score: " + _score.Label(), Ui.Small, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold).name = "score";
            if (_s.Run.Result != "victory") return;
            var row = Ui.Row(panel, "Back", 14, 0);
            Ui.Size(row, h: 170f);
            Ui.Picture(row, Art.Back(id), 100f, 150f, "Card back");
            Ui.Label(row, _backNew ? $"New card back: {Cards.Champions[id].Name}" : "Card back already won", Ui.Small, Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        /// <summary>Le second défi sur l'écran de fin : son nom, le score, et le fond et la pose alt2 gagnés la première fois.</summary>
        private void Challenge2Reward(Transform col)
        {
            string id = _s.Champion;
            var panel = Ui.Panel(col, "Challenge2Reward", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Second challenge: " + Challenge2Rules.Names[id], Ui.Body, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            if (_score != null) Ui.Label(panel, "Score: " + _score.Label(), Ui.Small, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold).name = "score";
            if (_s.Run.Result != "victory") return;
            var row = Ui.Row(panel, "Poster2", 14, 0);
            Ui.Size(row, h: 230f);
            var scene = Ui.Node(row, "Scene");
            Ui.Size(scene, 150f, 224f);
            Ui.Stretch((RectTransform)Ui.Picture(scene, Art.Backdrop(id, Equipment.Alt2), -1f, -1f, "Second challenge background").transform);
            Ui.Stretch((RectTransform)Ui.Picture(scene, Art.Pose(id, Equipment.Alt2), -1f, -1f, "Second challenge pose").transform);
            Ui.Label(row, _poster2New ? "New: second challenge background and pose" : "Second challenge background and pose already won", Ui.Small, Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        /// <summary>Ce qu'une histoire gagnée apporte : l'affiche alternative, la carte d'histoire, le défi ouvert (proto : storyBlock).</summary>
        private void StoryReward(Transform col)
        {
            string id = _s.Champion;
            string state = _storyNew ? "New" : "Already won";
            var panel = Ui.Panel(col, "StoryReward", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, $"Story complete: {Cards.Champions[id].Name}", Ui.Body, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            var row = Ui.Row(panel, "Items", 20, 0);
            Ui.Size(row, h: 330f);
            void Item(Sprite sprite, string title, string name)
            {
                var item = Ui.Row(row, "Item", 12, 0);
                Ui.Size(item, flexW: 1f);
                Ui.Picture(item, sprite, 150f, 224f, title);
                var text = Ui.Column(item, "Caption", 4, 0);
                Ui.Size(text, flexW: 1f);
                Ui.Label(text, title, Ui.Small, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                Ui.Label(text, name, Ui.Small, Pal.Ink);
                Ui.Label(text, state, Ui.Small, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold);
            }
            Item(Art.AltFlyer(id), "Alternate poster", Cards.Champions[id].Name);
            Item(Art.StoryCard(id), "Story card", StoryConstants.CardNames[id]);
            Ui.Label(panel, _storyNew ? "Challenge unlocked" : "Challenge open", Ui.Small, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
        }

        // ---- fenêtres -------------------------------------------------------

        private void BuildOverlay()
        {
            switch (_overlayKind)
            {
                case OverlayDeck: DeckOverlay(); break;
                case OverlaySettings: SettingsOverlay(); break;
                case OverlayPiles: PilesOverlay(); break;
                case OverlayAbandon: AbandonOverlay(); break;
                case OverlayKeep: KeepOverlay(); break;
                case OverlayPreview: PreviewOverlay(); break;
                case OverlayCut: PickerOverlay("Cut which card?", UniqueDeck(), id => Act(() => _s.Cut(id))); break;
                case OverlayRehearse: PickerOverlay("Remove which card?", _s.Run.Deck.Select(c => (c.Uid, c.Name)).ToList(), uid => Act(() => RehearseWithHock(uid))); break;
            }
        }

        private Transform Window(string title)
        {
            var shade = Ui.Node(_overlay, "Shade");
            Ui.Stretch(shade);
            var img = shade.gameObject.AddComponent<Image>();
            img.color = Pal.Shade;
            var panel = Ui.Panel(shade, "Window", Pal.Paper, Pal.Ink, 12f, Mathf.RoundToInt(DialogPadding * K));
            Ui.Stretch(panel);
            panel.offsetMin = new Vector2(DialogMargin * K, 120);
            panel.offsetMax = new Vector2(-DialogMargin * K, -120);
            Ui.Label(panel, title, Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            var drop = panel.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Accent;
            drop.effectDistance = new Vector2(10f, -10f);
            return panel;
        }

        /// <summary>`.pile-dialog` du proto à 390 px : 359 de large (marge 16), 20 de marge intérieure ; bouton Close de 77 x 44.</summary>
        private const float DialogMargin = 16f;
        private const float DialogPadding = 20f;
        private const float CloseWidth = 77f;

        private void CloseButton(Transform window) => HelpButton(window, "close", "Close", CloseOverlay, CloseWidth, false);

        private List<(string Key, string Name)> UniqueDeck() =>
            _s.Run.Deck.GroupBy(c => c.Id).Select(g => (g.Key, g.Count() > 1 ? $"{g.First().Name}  x{g.Count()}" : g.First().Name)).ToList();

        private void PickerOverlay(string title, List<(string Key, string Name)> items, System.Action<string> onPick)
        {
            var window = Window(title);
            var list = Ui.Scroll(window, "Items", true, 10f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var item in items)
            {
                string key = item.Key;
                Ui.Button(list, "pick:" + item.Key, item.Name, () => onPick(key), size: Ui.Body, height: 100f);
            }
            CloseButton(window);
        }

        private const int DeckColumns = 2;
        private const float DeckCardScale = 0.72f, DeckCardGap = 24f;

        /// <summary>Le deck en grille de vraies cartes de combat, deux par rangée ; un doublon se lit « x2 » en coin.</summary>
        private void DeckOverlay()
        {
            var window = Window($"Deck  ({_s.Run.Deck.Count} cards)");
            var list = Ui.Scroll(window, "Items", true, DeckCardGap);
            Ui.Size(list.parent.parent, flexH: 1f);
            var groups = _s.Run.Deck.GroupBy(c => c.Id).OrderBy(g => Cards.ById[g.Key].Cost).ThenBy(g => g.First().Name).ToList();
            for (int i = 0; i < groups.Count; i += DeckColumns)
            {
                var row = Ui.Node(list, "Row");
                var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = DeckCardGap;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                for (int j = i; j < Mathf.Min(i + DeckColumns, groups.Count); j++) DeckCard(row, groups[j].Key, groups[j].Count());
            }
            CloseButton(window);
        }

        private void DeckCard(Transform row, string id, int count)
        {
            var d = Cards.ById[id];
            float w = LiftW * K * DeckCardScale, h = LiftH * K * DeckCardScale;
            var cell = Ui.Node(row, "deck:" + id);
            var size = cell.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = w;
            size.preferredHeight = h;
            var card = Box(cell, "Card", 0f, 0f, LiftW, LiftH);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 1f);
            card.anchoredPosition = Vector2.zero;
            card.localScale = new Vector3(DeckCardScale, DeckCardScale, 1f);
            card.gameObject.AddComponent<Image>().color = Cream;
            Ink(card.gameObject, 1f, 3f);
            string type = d.AllyVoice.HasValue ? $"{d.Type}, Voice {d.AllyVoice}" : $"{d.Type}";
            CardFace(card, id, d.Name, type, d.Text, d.Cost);
            if (count < 2) return;
            var badge = Fill(card, "Count", LiftW - 52f, LiftH - 36f, 46f, 30f, Pal.Ink, 4f);
            Txt(badge, $"x{count}", 18f, Zine.Marker, Cream, TextAnchor.MiddleCenter, 0f, 0f, 46f, 30f);
        }

        private void PilesOverlay()
        {
            var window = Window("Piles");
            var combat = _s.Run.Combat;
            var list = Ui.Scroll(window, "Items", true, 8f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var (key, title) in new[] { ("draw", "Draw pile (order hidden)"), ("discard", "Discard pile"), ("burn", "Burned") })
            {
                var cards = combat.Pile(key);
                Ui.Label(list, $"{title}: {cards.Count}", Ui.Body, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold);
                var names = string.Join(", ", cards.GroupBy(c => c.Name).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key));
                Ui.Label(list, names.Length == 0 ? "empty" : names, Ui.Small, Concrete);
            }
            CloseButton(window);
        }

        private void AbandonOverlay()
        {
            var window = Window("Leave the run?");
            Ui.Label(window, "Your run is saved. You can continue it from the menu.", Ui.Body, Concrete);
            var gap = Ui.Node(window, "Gap");
            Ui.Size(gap, flexH: 1f);
            Ui.Button(window, "to-menu", "Back to menu", ToMenu, primary: true);
            Ui.Button(window, "close", "Keep playing", CloseOverlay);
        }
    }
}
