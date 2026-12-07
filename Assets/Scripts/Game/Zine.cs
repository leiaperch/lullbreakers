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

    /// <summary>
    /// Trait d'encre sinueux : une polyligne lissée (Catmull-Rom) en pixels locaux depuis le coin bas gauche, pleine ou en pointillé,
    /// d'épaisseur légèrement irrégulière et d'opacité qui passe de `alphaStart` à `alphaEnd` le long du tracé.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoutePath : MaskableGraphic
    {
        private System.Collections.Generic.List<Vector2> _points = new System.Collections.Generic.List<Vector2>();
        private float _width = 14f, _dash, _gap, _alphaStart = 1f, _alphaEnd = 1f;
        private int _seed;
        private float _reveal = 1f;
        private float _lastSegmentStart;

        /// <summary>Part du tracé déjà encrée (0 à 1, mesurée sur la longueur) ; le reste n'est pas dessiné.</summary>
        public float Reveal
        {
            get => _reveal;
            set { _reveal = Mathf.Clamp01(value); SetVerticesDirty(); }
        }

        /// <summary>Calcule le maillage tout de suite (donne LastSegmentStart sans attendre l'image suivante).</summary>
        public void ForceRebuild()
        {
            using (var vh = new VertexHelper()) OnPopulateMesh(vh);
        }

        /// <summary>Part de la longueur où commence le dernier tronçon (entre l'avant-dernier et le dernier point).</summary>
        public float LastSegmentStart => _lastSegmentStart;

        public void Configure(System.Collections.Generic.List<Vector2> points, float width, float dash, float gap, float alphaStart, float alphaEnd, int seed)
        {
            _points = points;
            _width = width;
            _dash = dash;
            _gap = gap;
            _alphaStart = alphaStart;
            _alphaEnd = alphaEnd;
            _seed = seed;
            raycastTarget = false;
            SetVerticesDirty();
        }

        private static Vector2 Spline(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
            0.5f * (2f * b + (-a + c) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (-a + 3f * b - 3f * c + d) * t * t * t);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_points.Count < 2) return;
            var dense = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < _points.Count - 1; i++)
            {
                var a = _points[Mathf.Max(i - 1, 0)];
                var b = _points[i];
                var c = _points[i + 1];
                var d = _points[Mathf.Min(i + 2, _points.Count - 1)];
                for (int k = 0; k < 14; k++) dense.Add(Spline(a, b, c, d, k / 14f));
            }
            dense.Add(_points[_points.Count - 1]);
            float total = 0f;
            for (int i = 1; i < dense.Count; i++) total += Vector2.Distance(dense[i - 1], dense[i]);
            if (total < 1f) return;
            float before = 0f;
            for (int i = 1; i <= (_points.Count - 2) * 14 && i < dense.Count; i++) before += Vector2.Distance(dense[i - 1], dense[i]);
            _lastSegmentStart = before / total;
            float run = 0f;
            var origin = rectTransform.rect.min;
            for (int i = 1; i < dense.Count; i++)
            {
                var p0 = dense[i - 1];
                var p1 = dense[i];
                float len = Vector2.Distance(p0, p1);
                float mid = run + len / 2f;
                run += len;
                if (mid / total > _reveal) break;
                if (_dash > 0f && mid % (_dash + _gap) > _dash) continue;
                var dir = (p1 - p0) / Mathf.Max(len, 0.001f);
                var normal = new Vector2(-dir.y, dir.x);
                float wobble = 1f + 0.22f * (Mathf.PerlinNoise(_seed * 7.3f, mid * 0.035f) - 0.5f) * 2f;
                float half = _width * wobble / 2f;
                var col = (Color32)new Color(color.r, color.g, color.b, color.a * Mathf.Lerp(_alphaStart, _alphaEnd, mid / total));
                int v = vh.currentVertCount;
                vh.AddVert(origin + p0 + normal * half, col, Vector2.zero);
                vh.AddVert(origin + p0 - normal * half, col, Vector2.zero);
                vh.AddVert(origin + p1 + normal * half, col, Vector2.zero);
                vh.AddVert(origin + p1 - normal * half, col, Vector2.zero);
                vh.AddTriangle(v, v + 2, v + 1);
                vh.AddTriangle(v + 1, v + 2, v + 3);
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

        private static Sprite _round, _pedal;

        /// <summary>Rectangle à coins ronds 9-slice (rayon 24 px sur 64) : pastilles du VU.</summary>
        public static Sprite Round
        {
            get
            {
                if (_round != null) return _round;
                const int size = 64;
                const float radius = 24f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - RoundBox(x + 0.5f, y + 0.5f, size / 2f, size / 2f, size / 2f, size / 2f, radius))));
                tex.Apply();
                return _round = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            }
        }

        private static float RoundBox(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px - cx) - (hx - r), qy = Mathf.Abs(py - cy) - (hy - r);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>Pédale d'effet en métal brossé, 131 x 90 px CSS : coque, vis, deux potards, prise de LED et interrupteur au pied.</summary>
        public static Sprite Pedal
        {
            get
            {
                if (_pedal != null) return _pedal;
                const int w = 384, h = 264;
                const float s = 384f / 131f;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var ink = new Color32(0x0D, 0x0D, 0x0D, 255);
                var lo = new Color32(0x8B, 0x8B, 0x8F, 255);
                var mid = new Color32(0xC3, 0xC3, 0xC6, 255);
                var hi = new Color32(0xAD, 0xAD, 0xB1, 255);
                var rnd = new System.Random(7);
                var grain = new float[h];
                for (int y = 0; y < h; y++) grain[y] = (float)(rnd.NextDouble() - 0.5) * 0.07f;
                var px = new Color[w * h];
                float knobY = h - (10f + 8f) * s;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float fx = x + 0.5f, fy = y + 0.5f;
                        float body = RoundBox(fx, fy, w / 2f, h / 2f, w / 2f - 2f, h / 2f - 2f, 8f * s);
                        float a = Mathf.Clamp01(0.5f - body);
                        if (a <= 0f) { px[y * w + x] = Color.clear; continue; }
                        float t = Mathf.Clamp01(((fx / w) * 0.5f + (1f - fy / h) * 0.87f) / 1.2f);
                        Color c = t < 0.55f ? Color.Lerp(mid, lo, t / 0.55f) : Color.Lerp(lo, hi, (t - 0.55f) / 0.45f);
                        c += new Color(1f, 1f, 1f, 0f) * (grain[y] + (float)((x * 7919 + y * 104729) % 13) / 13f * 0.04f - 0.02f);
                        if (body > -3f * s) c = ink;
                        else if (body > -3f * s - 3f) c = Color.Lerp(c, Color.white, 0.35f);
                        foreach (var screw in new[] { new Vector2(14f * s, 12f * s), new Vector2(w - 14f * s, 12f * s), new Vector2(14f * s, h - 12f * s), new Vector2(w - 14f * s, h - 12f * s) })
                        {
                            float d = Vector2.Distance(new Vector2(fx, fy), screw);
                            if (d < 3f * s) c = Mathf.Abs(fx - screw.x) < 1.1f * s ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.62f, 0.62f, 0.65f);
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            float kx = (k == 2 ? 96f + 4.5f : 37f + k * 29f + 7.5f) * s;
                            float kr = (k == 2 ? 4.5f : 7.5f) * s;
                            float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(kx, knobY));
                            if (d < kr + 2f * s) c = d < kr ? new Color(0.07f, 0.07f, 0.07f) : new Color(0.83f, 0.83f, 0.84f);
                            if (k < 2 && d < kr && fx > kx - 1.1f * s && fx < kx + 1.1f * s && fy < knobY + kr * 0.15f && fy > knobY - kr * 0.95f) c = Color.white;
                            if (k < 2 && d < kr && d > kr * 0.82f) c = Color.Lerp(c, new Color(0.3f, 0.3f, 0.3f), 0.6f);
                        }
                        float sw = RoundBox(fx, fy, (28f + 45f) * s, h - (60f + 9.5f) * s, 45f * s, 9.5f * s, 4f * s);
                        if (sw < 0f)
                        {
                            float v = Mathf.Clamp01((fy - (h - (60f + 19f) * s)) / (19f * s));
                            c = Color.Lerp(new Color32(0x3A, 0x3A, 0x3D, 255), new Color32(0x15, 0x15, 0x17, 255), 1f - v);
                            if (sw < -2f * s) c = sw > -4.2f * s ? new Color32(0x66, 0x66, 0x6A, 255) : c;
                            if (sw > -2f * s) c = Color.black;
                        }
                        c.a = a;
                        px[y * w + x] = c;
                    }
                tex.SetPixels(px);
                tex.Apply();
                return _pedal = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            }
        }

        private static Sprite _dial;

        /// <summary>Cadran du VU, 95 x 40 px CSS : papier, bord d'encre, graduations tous les 10,4 degrés autour d'un pivot sous le cadran.</summary>
        public static Sprite Dial
        {
            get
            {
                if (_dial != null) return _dial;
                const int w = 285, h = 120;
                const float s = 3f;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var paper = (Color)new Color32(0xEF, 0xEC, 0xE4, 255);
                var ink = (Color)new Color32(0x0D, 0x0D, 0x0D, 255);
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float fx = x + 0.5f, fy = h - (y + 0.5f);
                        float body = RoundBox(fx, fy, w / 2f, h / 2f + 9f, w / 2f, h / 2f + 9f, 3f * s);
                        float a = Mathf.Clamp01(0.5f - body);
                        Color c = paper;
                        float dx = fx - w / 2f, dy = (h * 1.2f) - fy;
                        float r = Mathf.Sqrt(dx * dx + dy * dy) / s;
                        float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                        float rel = (ang + 52f) % 10.4f;
                        if (r > 37.8f && r < 52.6f && ang > -53f && ang < 53f && rel < 0.8f + 0.55f * (1f - (r - 37.8f) / 14.8f)) c = ink;
                        if (fx < 2f * s || fx > w - 2f * s || fy > h - 2f * s || fy < 2f * s) c = ink;
                        c.a = a;
                        px[y * w + x] = c;
                    }
                tex.SetPixels(px);
                tex.Apply();
                return _dial = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            }
        }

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
