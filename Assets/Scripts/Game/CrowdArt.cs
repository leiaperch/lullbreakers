using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>Silhouettes de papier découpé de la Crowd de Rally, dessinées par code : quatre poses, pleines ou en contour pointillé.</summary>
    public static class CrowdArt
    {
        public const int Poses = 4;
        private const int W = 64, H = 128;
        private static readonly Sprite[] Solid = new Sprite[Poses];
        private static readonly Sprite[] Outline = new Sprite[Poses];

        /// <summary>Pose fixe de la place `slot` : la rangée ne se ressemble pas, et reste la même d'un tour à l'autre.</summary>
        public static int PoseOf(int slot) => PoseOrder[slot % PoseOrder.Length];

        private static readonly int[] PoseOrder = { 0, 2, 1, 3, 2, 0, 3, 1, 0, 2 };

        public static Sprite Figure(int pose) => Solid[pose] != null ? Solid[pose] : (Solid[pose] = Build(pose, false));

        public static Sprite Empty(int pose) => Outline[pose] != null ? Outline[pose] : (Outline[pose] = Build(pose, true));

        // Segment (ax, ay, bx, by, rayon) en pixels de texture, y vers le bas.
        private static float[][] Shapes(int pose)
        {
            var body = new[]
            {
                new[] { 32f, 22f, 32f, 22f, 11f },
                new[] { 32f, 38f, 32f, 78f, 11f },
            };
            switch (pose)
            {
                case 0: // poing levé
                    return Join(body,
                        new[] { 28f, 78f, 24f, 120f, 6.5f }, new[] { 36f, 78f, 40f, 120f, 6.5f },
                        new[] { 40f, 44f, 52f, 20f, 5f }, new[] { 52f, 14f, 52f, 14f, 7f }, new[] { 24f, 46f, 18f, 72f, 5f });
                case 1: // bras en l'air
                    return Join(body,
                        new[] { 28f, 78f, 24f, 120f, 6.5f }, new[] { 36f, 78f, 40f, 120f, 6.5f },
                        new[] { 24f, 44f, 10f, 14f, 5f }, new[] { 40f, 44f, 54f, 14f, 5f });
                case 2: // sauteur : genoux pliés, bras écartés
                    return Join(body,
                        new[] { 28f, 78f, 14f, 94f, 6.5f }, new[] { 14f, 94f, 22f, 112f, 6f },
                        new[] { 36f, 78f, 50f, 94f, 6.5f }, new[] { 50f, 94f, 42f, 112f, 6f },
                        new[] { 24f, 46f, 6f, 58f, 5f }, new[] { 40f, 46f, 58f, 58f, 5f });
                default: // épaule en avant
                    return Join(new[]
                    {
                        new[] { 40f, 22f, 40f, 22f, 11f },
                        new[] { 34f, 38f, 30f, 78f, 11f },
                        new[] { 42f, 42f, 42f, 42f, 9f },
                    },
                        new[] { 27f, 78f, 20f, 120f, 6.5f }, new[] { 34f, 78f, 44f, 118f, 6.5f },
                        new[] { 42f, 48f, 58f, 64f, 5.5f }, new[] { 24f, 48f, 14f, 74f, 5f });
            }
        }

        private static float[][] Join(float[][] a, params float[][] b)
        {
            var all = new float[a.Length + b.Length][];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        private static float Dist(float px, float py, float[] s)
        {
            float dx = s[2] - s[0], dy = s[3] - s[1];
            float len2 = dx * dx + dy * dy;
            float t = len2 <= 0f ? 0f : Mathf.Clamp01(((px - s[0]) * dx + (py - s[1]) * dy) / len2);
            float cx = s[0] + t * dx - px, cy = s[1] + t * dy - py;
            return Mathf.Sqrt(cx * cx + cy * cy) - s[4];
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(seed * 83492791);
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Bruit de valeur lisse, pour un bord ondulé comme découpé aux ciseaux.</summary>
        private static float Wobble(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
            float b = Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
            return Mathf.Lerp(a, b, fy) - 0.5f;
        }

        private static Sprite Build(int pose, bool outline)
        {
            var shapes = Shapes(pose);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = float.MaxValue;
                    foreach (var s in shapes) d = Mathf.Min(d, Dist(fx, fy, s));
                    d += Wobble(fx / 5f, fy / 5f, pose + 1) * 3.2f + (Hash(x, y, 9) - 0.5f) * 0.8f;
                    float a;
                    if (!outline) a = Mathf.Clamp01(0.5f - d);
                    else
                    {
                        bool dash = (((x >> 2) + (y >> 2)) & 1) == 0;
                        a = dash ? Mathf.Clamp01(1.3f - Mathf.Abs(d + 1.3f)) : 0f;
                    }
                    px[y * W + x] = new Color(1f, 1f, 1f, a);
                }
            // La texture est lue du bas vers le haut : on retourne les lignes pour garder la tête en haut.
            var flipped = new Color[W * H];
            for (int y = 0; y < H; y++) System.Array.Copy(px, y * W, flipped, (H - 1 - y) * W, W);
            tex.SetPixels(flipped);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>Une silhouette qui se redresse : bascule de 0,2 s de couchée à debout. Sans animation, seul l'état final reste.</summary>
    public sealed class Raise : MonoBehaviour
    {
        public const float Seconds = 0.2f;
        public float From = 90f;
        private float _t;

        private void Start()
        {
            if (Motion.Reduced) { Destroy(this); return; }
            transform.localRotation = Quaternion.Euler(0f, 0f, -From);
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Motion.EaseOut(Mathf.Clamp01(_t / Seconds));
            transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Lerp(From, 0f, k));
            if (_t >= Seconds) { transform.localRotation = Quaternion.identity; Destroy(this); }
        }
    }

    /// <summary>Appelle `then` une fois `seconds` écoulées (sans animation : rien à faire, l'appelant n'en pose pas).</summary>
    public sealed class Expire : MonoBehaviour
    {
        private float _left;
        private System.Action _then;

        public void Init(float seconds, System.Action then) { _left = seconds; _then = then; }

        private void Update()
        {
            _left -= Time.unscaledDeltaTime;
            if (_left > 0f) return;
            var then = _then;
            _then = null;
            Destroy(this);
            then?.Invoke();
        }
    }

    /// <summary>Têtes de note à l'encre pour le Choir de Keena : pleine (voix active) ou en contour (voix brûlée), bord irrégulier.</summary>
    public static class NoteArt
    {
        private static Sprite _solid, _ring;

        public static Sprite Solid => _solid != null ? _solid : (_solid = Build(false));

        public static Sprite Ring => _ring != null ? _ring : (_ring = Build(true));

        private static Sprite Build(bool ring)
        {
            const int w = 48, h = 36;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            float cos = Mathf.Cos(-0.38f), sin = Mathf.Sin(-0.38f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - w / 2f, dy = y + 0.5f - h / 2f;
                    float rx = dx * cos - dy * sin, ry = dx * sin + dy * cos;
                    float d = Mathf.Sqrt((rx * rx) / (21f * 21f) + (ry * ry) / (14f * 14f)) - 1f;
                    d = d * 14f + (Mathf.Sin(x * 0.9f + y * 0.4f) * 0.5f + Mathf.Sin(y * 1.7f) * 0.4f);
                    float a = ring ? Mathf.Clamp01(1.7f - Mathf.Abs(d + 2f) * 0.55f) : Mathf.Clamp01(0.5f - d);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
