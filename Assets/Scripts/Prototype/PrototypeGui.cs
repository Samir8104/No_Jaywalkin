using UnityEngine;
using System;
using System.Collections.Generic;

namespace NoJaywalking.Prototype
{
    public static class PrototypeGui
    {
        public static readonly Color Ink = new Color(.07f, .09f, .12f, .90f);
        public static readonly Color Paper = new Color(.96f, .97f, .98f);
        public static readonly Color Muted = new Color(.65f, .69f, .75f);
        private static GUIStyle _card;
        private static Font _font;
        private static Font _numberFont;
        private static List<DrawItem> _capture;
        private static bool _enabled = true;
        private static readonly Texture2D[] _icons = new Texture2D[4];
        public enum IconKind { Person, Car }
        public static bool Enabled
        {
            get => _capture != null ? _enabled : GUI.enabled;
            set
            {
                if (_capture != null)
                {
                    _enabled = value;
                }
                else
                {
                    GUI.enabled = value;
                }
            }
        }
        public static Font UiFont => _font ? _font : _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" },18);
        public static Font NumberFont => _numberFont ? _numberFont : _numberFont = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Arial Narrow", "Arial" },32);

        public struct DrawItem
        {
            public Rect rect;
            public string text;
            public Color color;
            public int size;
            public bool bold;
            public TextAnchor alignment;
            public Texture2D texture;
            public float rotation;
            public Font font;
        }

        // Capture the same layout used by OnGUI for an offscreen visual check.
        public static List<DrawItem> Capture(Action draw)
        {
            _capture = new List<DrawItem>();
            try { draw(); return _capture; }
            finally { _capture = null; _enabled = true; }
        }

        public static GUIStyle Text(int size, Color color, bool bold = false, TextAnchor alignment = TextAnchor.UpperLeft, Font font = null)
        {
            return new GUIStyle(GUI.skin.label)
            {
                font = font ? font : UiFont, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                normal = { textColor = color }, alignment = alignment, wordWrap = true, richText = false,
                padding = new RectOffset(0,0,0,0)
            };
        }

        public static void Box(Rect rect, Color color)
        {
            if (_capture != null)
            {
                _capture.Add(new DrawItem { rect = rect, color = color });
                return;
            }
            if (_card == null)
            {
                var texture = new Texture2D(32,32,TextureFormat.RGBA32,false) { hideFlags = HideFlags.HideAndDontSave };
                for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++)
                {
                    var d = new Vector2(Mathf.Max(0, Mathf.Abs(x - 15.5f) - 5.5f), Mathf.Max(0, Mathf.Abs(y - 15.5f) - 5.5f)).magnitude;
                    texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(10.5f-d)));
                }
                texture.Apply();
                _card = new GUIStyle { normal = { background = texture }, border = new RectOffset(12,12,12,12) };
            }
            var previous = GUI.color;
            GUI.color = color;
            GUI.Box(rect, GUIContent.none, _card);
            GUI.color = previous;
        }

        public static void Label(Rect rect, string text, int size = 18, Color? color = null, bool bold = false,
            TextAnchor alignment = TextAnchor.UpperLeft, Font font = null)
        {
            text = text?.Replace('\u2014',' ').Replace(';',',');
            if (_capture != null)
            {
                _capture.Add(new DrawItem { rect = rect, text = text, color = color ?? Paper, size = size, bold = bold, alignment = alignment, font = font });
                return;
            }
            GUI.Label(rect,text,Text(size,color ?? Paper,bold,alignment,font));
        }

        public static bool Button(Rect rect, string text, Color? color = null)
        {
            Box(rect, color ?? new Color(.19f,.23f,.29f));
            if (_capture != null)
            {
                Label(rect,text,17,Paper,false,TextAnchor.MiddleCenter);
                return false;
            }
            if (GUI.enabled && rect.Contains(Event.current.mousePosition))
            {
                Box(rect, new Color(1,1,1,.08f));
            }
            return GUI.Button(rect, text, Text(17, Paper, false, TextAnchor.MiddleCenter));
        }

        public static void Progress(Rect rect, float amount, Color color)
        {
            Fill(rect, new Color(1,1,1,.18f));
            if (amount > 0)
            {
                Fill(new Rect(rect.x,rect.y,rect.width*Mathf.Clamp01(amount),rect.height),color);
            }
        }

        // Thin bars must not inherit the panel's 12-pixel sliced borders.
        public static void Fill(Rect rect, Color color) => Image(rect,Texture2D.whiteTexture,color);

        public static void Icon(Rect rect, IconKind kind, Color color, bool filled = true)
        {
            var index = (int)kind * 2 + (filled ? 0 : 1);
            if (!_icons[index])
            {
                _icons[index] = MakeIcon(kind, filled);
            }
            Image(rect, _icons[index], color);
        }

        public static void Image(Rect rect, Texture2D texture, Color color, float rotation = 0)
        {
            if (_capture != null)
            {
                _capture.Add(new DrawItem { rect = rect, texture = texture, color = color, rotation = rotation });
                return;
            }
            var previous = GUI.color;
            var matrix = GUI.matrix;
            GUI.color = color;
            GUI.matrix = ImageMatrix(rect,rotation,matrix);
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        // Rotate in the virtual HUD space before applying display scaling or letterboxing.
        internal static Matrix4x4 ImageMatrix(Rect rect,float rotation,Matrix4x4 display)
            => rotation == 0 ? display : display * Matrix4x4.Translate(rect.center) *
                Matrix4x4.Rotate(Quaternion.Euler(0,0,rotation)) * Matrix4x4.Translate(-rect.center);

        private static Texture2D MakeIcon(IconKind kind, bool filled)
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = kind + (filled ? " filled" : " outline"), hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            bool Inside(float x, float y)
            {
                if (kind == IconKind.Person)
                {
                    return Circle(x,y,.5f,.17f,.11f) || Segment(x,y,.5f,.36f,.5f,.59f,.105f) ||
                        Segment(x,y,.40f,.36f,.25f,.58f,.055f) || Segment(x,y,.60f,.36f,.75f,.58f,.055f) ||
                        Segment(x,y,.44f,.58f,.35f,.88f,.064f) || Segment(x,y,.56f,.58f,.65f,.88f,.064f);
                }
                var body = x > .12f && x < .88f && y > .43f && y < .76f;
                var roof = y > .2f && y <= .43f && Mathf.Abs(x-.5f) < .22f + (y-.2f)*.5f;
                var wheels = y > .70f && y < .88f && ((x > .16f && x < .31f) || (x > .69f && x < .84f));
                var window = y > .26f && y < .41f && Mathf.Abs(x-.5f) < .17f + (y-.26f)*.4f;
                var headlights = y > .51f && y < .59f && ((x > .20f && x < .32f) || (x > .68f && x < .80f));
                return (body || roof || wheels) && !window && !headlights;
            }
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
            {
                var coverage = 0f;
                for (var sy = 0; sy < 2; sy++) for (var sx = 0; sx < 2; sx++)
                {
                    var px = (x + .25f + sx*.5f) / size;
                    var py = 1 - (y + .25f + sy*.5f) / size;
                    var inside = Inside(px, py);
                    if (!filled && inside)
                    {
                        const float stroke = .035f;
                        inside = !Inside(px-stroke,py) || !Inside(px+stroke,py) ||
                            !Inside(px,py-stroke) || !Inside(px,py+stroke);
                    }
                    if (inside)
                    {
                        coverage += .25f;
                    }
                }
                texture.SetPixel(x,y,new Color(1,1,1,coverage));
            }
            texture.Apply(false, true);
            return texture;
        }

        private static bool Circle(float x,float y,float cx,float cy,float radius)
            => (x-cx)*(x-cx)+(y-cy)*(y-cy) < radius*radius;

        private static bool Segment(float x,float y,float ax,float ay,float bx,float by,float radius)
        {
            var point = new Vector2(x,y);
            var a = new Vector2(ax,ay);
            var delta = new Vector2(bx-ax,by-ay);
            return (point-a-delta*Mathf.Clamp01(Vector2.Dot(point-a,delta)/delta.sqrMagnitude)).sqrMagnitude < radius*radius;
        }

        public static Matrix4x4 Begin()
        {
            if (_capture != null)
            {
                return Matrix4x4.identity;
            }
            var previous = GUI.matrix;
            var scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280 * scale) / 2, (Screen.height - 720 * scale) / 2, 0),
                Quaternion.identity, Vector3.one * scale);
            return previous;
        }

        public static void End(Matrix4x4 previous)
        {
            if (_capture == null)
            {
                GUI.matrix = previous;
            }
        }
    }
}
