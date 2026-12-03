using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Generates every sprite, material and font the game uses at runtime,
    /// so the project needs no imported art to run.
    /// </summary>
    public static class Art
    {
        // Palette
        public static readonly Color Background = new Color(0.075f, 0.085f, 0.115f);
        public static readonly Color GridLine = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color SignalOn = new Color(0.36f, 1f, 0.58f);
        public static readonly Color SignalOff = new Color(0.26f, 0.29f, 0.37f);
        public static readonly Color WireOff = new Color(0.32f, 0.36f, 0.46f);
        public static readonly Color PanelColor = new Color(0.11f, 0.125f, 0.165f, 0.94f);
        public static readonly Color ButtonColor = new Color(0.19f, 0.215f, 0.28f, 1f);
        public static readonly Color ButtonActive = new Color(0.25f, 0.55f, 0.95f, 1f);
        public static readonly Color TextColor = new Color(0.9f, 0.93f, 1f);
        public static readonly Color TextDim = new Color(0.6f, 0.65f, 0.75f);
        public static readonly Color Danger = new Color(1f, 0.4f, 0.4f);

        static Material _spriteMat;
        static Sprite _rounded, _circle, _square, _glow;
        static Texture2D _gridTex;
        static Font _font;

        public static Material SpriteMat
        {
            get
            {
                if (_spriteMat == null) _spriteMat = new Material(Shader.Find("Sprites/Default"));
                return _spriteMat;
            }
        }

        /// <summary>A white rounded rectangle with 9-slice borders (use drawMode Sliced).</summary>
        public static Sprite Rounded
        {
            get { if (_rounded == null) _rounded = MakeRounded(64, 16); return _rounded; }
        }

        public static Sprite Circle
        {
            get { if (_circle == null) _circle = MakeCircle(64, 0f); return _circle; }
        }

        /// <summary>A soft radial glow.</summary>
        public static Sprite Glow
        {
            get { if (_glow == null) _glow = MakeCircle(64, 1f); return _glow; }
        }

        public static Sprite Square
        {
            get
            {
                if (_square == null)
                {
                    var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    var px = new Color32[16];
                    for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
                    t.SetPixels32(px);
                    t.Apply();
                    _square = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
                }
                return _square;
            }
        }

        public static Texture2D GridTexture
        {
            get
            {
                if (_gridTex == null)
                {
                    const int s = 64;
                    _gridTex = new Texture2D(s, s, TextureFormat.RGBA32, true);
                    _gridTex.wrapMode = TextureWrapMode.Repeat;
                    _gridTex.filterMode = FilterMode.Trilinear;
                    var px = new Color[s * s];
                    for (int y = 0; y < s; y++)
                        for (int x = 0; x < s; x++)
                        {
                            bool line = x < 2 || y < 2;
                            px[y * s + x] = line ? Color.white : new Color(1, 1, 1, 0);
                        }
                    _gridTex.SetPixels(px);
                    _gridTex.Apply(true);
                }
                return _gridTex;
            }
        }

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                // Unity 2022.2+ ships "LegacyRuntime.ttf"; older versions ship "Arial.ttf".
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                if (_font == null)
                {
                    try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
                }
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 32);
                return _font;
            }
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        /// <param name="softness">0 = hard anti-aliased disc, 1 = fully soft glow.</param>
        static Sprite MakeCircle(int size, float softness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = softness > 0f
                        ? Mathf.Pow(Mathf.Clamp01(1f - d / r), 2f)
                        : Mathf.Clamp01(r - d - 0.5f);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, Color color,
            Vector2 size, int order, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            sr.sharedMaterial = SpriteMat;
            if (sprite == Rounded)
            {
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = size;
            }
            else
            {
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
            }
            return sr;
        }

        /// <summary>World-space text. <paramref name="height"/> is roughly the line height in world units.</summary>
        public static TextMesh MakeText(Transform parent, string text, Vector3 localPos, float height, Color color, int order)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = 64;
            tm.characterSize = height / (tm.fontSize * 0.1f);
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Font.material;
            mr.sortingOrder = order;
            return tm;
        }
    }
}
