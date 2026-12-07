using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Aplat de papier photocopié : bords du haut et du bas déchirés (bande de quads à pas irréguliers) et grain imprimé.
    /// Les bords sont déterministes (graine), donc stables d'un rendu à l'autre. Outline et Shadow marchent dessus.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PaperGraphic : MaskableGraphic
    {
        private const float GrainTile = 256f;

        [SerializeField] private bool _tornTop;
        [SerializeField] private bool _tornBottom;
        [SerializeField] private float _amplitude = 8f;
        [SerializeField] private float _step = 22f;
        [SerializeField] private int _seed = 1;

        public override Texture mainTexture => Zine.Grain;

        public void Configure(bool tornTop, bool tornBottom, float amplitude, float step, int seed)
        {
            _tornTop = tornTop;
            _tornBottom = tornBottom;
            _amplitude = amplitude;
            _step = Mathf.Max(6f, step);
            _seed = seed;
            SetVerticesDirty();
        }

        private static float Hash(int seed, int i, int k)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(i * 19349663) ^ (uint)(k * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (r.width <= 1f || r.height <= 1f) return;
            float x = r.xMin;
            int i = 0;
            Color32 c = color;
            while (true)
            {
                bool last = x >= r.xMax;
                float px = Mathf.Min(x, r.xMax);
                float top = r.yMax - (_tornTop ? _amplitude * (0.2f + 0.8f * Hash(_seed, i, 0)) : 0f);
                float bottom = r.yMin + (_tornBottom ? _amplitude * (0.2f + 0.8f * Hash(_seed, i, 1)) : 0f);
                if (top < bottom) top = bottom;
                vh.AddVert(new Vector3(px, top), c, new Vector2(px / GrainTile, top / GrainTile));
                vh.AddVert(new Vector3(px, bottom), c, new Vector2(px / GrainTile, bottom / GrainTile));
                if (i > 0)
                {
                    int v = vh.currentVertCount - 4;
                    vh.AddTriangle(v, v + 2, v + 1);
                    vh.AddTriangle(v + 1, v + 2, v + 3);
                }
                if (last) break;
                x += _step * (0.6f + 0.8f * Hash(_seed, i, 2));
                i++;
            }
        }
    }

    /// <summary>Texture de grain et petits générateurs communs aux écrans.</summary>
    public static class Zine
    {
        public static readonly Color Tape = new Color32(0xD9, 0xD1, 0xB4, 235);
        public static readonly Color Concrete = new Color32(0x6D, 0x6D, 0x70, 255);
        public static readonly Color Floor = new Color32(0x0A, 0x0A, 0x0B, 255);

        private static readonly float[] RansomTilt = { -2f, 1.5f, 1f, -1.2f, 2.2f };

        private static Texture2D _grain;
        private static Font _marker;

        /// <summary>Grain du papier : blanc cassé moucheté de points sombres, se répète sans raccord visible.</summary>
        public static Texture2D Grain
        {
            get
            {
                if (_grain != null) return _grain;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Grain" };
                var rng = new System.Random(41);
                var pixels = new Color32[size * size];
                for (int p = 0; p < pixels.Length; p++)
                {
                    float v = 0.93f + 0.07f * (float)rng.NextDouble();
                    if (rng.NextDouble() < 0.025) v = 0.55f + 0.25f * (float)rng.NextDouble();
                    byte b = (byte)Mathf.RoundToInt(v * 255f);
                    pixels[p] = new Color32(b, b, b, 255);
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                return _grain = tex;
            }
        }

        /// <summary>Permanent Marker : le feutre du proto pour les mots écrits à la main.</summary>
        public static Font Marker => _marker != null ? _marker : (_marker = Resources.Load<Font>("Fonts/PermanentMarker") ?? Ui.Font);

        /// <summary>Rotation d'une lettre de ransom : cinq inclinaisons qui reviennent dans le même ordre.</summary>
        public static float Tilt(int i) => RansomTilt[i % RansomTilt.Length];

        public static Color RansomFill(int i)
        {
            switch (i % 5)
            {
                case 1: case 3: return Pal.Ink;
                case 4: return Pal.Paper2;
                default: return Pal.Paper;
            }
        }
    }
}
