using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Champions annoncés : une affiche verrouillée dans la colonne, sans entrée dans <see cref="GameText.Champions"/>.</summary>
    public static class ComingSoon
    {
        public const string Label = "COMING SOON";

        public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
        {
            ["rudie"] = "Rudie",
            ["knell"] = "Knell",
            ["veil"] = "Veil",
        };

        /// <summary>Faces de la colonne : les champions jouables, puis les annoncés.</summary>
        public static readonly IReadOnlyList<string> Posters = GameText.Champions.Select(c => c.Id).Concat(new[] { "rudie", "knell", "veil" }).ToList();

        public static bool Has(string id) => Names.ContainsKey(id);

        public static string NameOf(string id) => Names.TryGetValue(id, out string name) ? name : Lullbreakers.Engine.Cards.Champions[id].Name;
    }

    public sealed partial class GameApp
    {
        /// <summary>Teinte de la découpe : plus claire que celle d'un champion verrouillé, le visage reste lisible.</summary>
        private static readonly Color SoonTint = new Color(0.62f, 0.62f, 0.64f, 1f);

        /// <summary>Affiche annoncée devant la colonne ; null quand c'est celle de <see cref="_champion"/>, qui reste toujours jouable.</summary>
        private string _soonPoster;

        private string ShownPoster => _soonPoster ?? _champion;

        private void ShowPoster(string id)
        {
            _soonPoster = ComingSoon.Has(id) ? id : null;
            if (_soonPoster == null) _champion = id;
        }

        /// <summary>Bande en travers du buste, sous le visage (cotes en 1/127 de la largeur de l'affiche).</summary>
        private static void SoonBand(Transform slot, float unit)
        {
            const float X = -4f, Y = 92f, W = 135f, H = 28f, TextPx = 16.5f, Tilt = -5f;
            var band = Fill(slot, "Soon", X * unit, Y * unit, W * unit, H * unit, Pal.Ink, Tilt);
            Txt(band, ComingSoon.Label, TextPx * unit, Zine.Marker, Cream, TextAnchor.MiddleCenter, 0f, 0f, W * unit, H * unit);
        }

        private Button SoonAction(Transform root)
        {
            var b = MenuButton(root, "soon", "Coming soon", 36f, 863f - TopPx, 378f, 77f, 16f, false, () => { });
            b.interactable = false;
            b.GetComponentInChildren<Text>().color = Color.white;
            return b;
        }
    }
}
