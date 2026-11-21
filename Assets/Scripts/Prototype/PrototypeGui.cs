using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NoJaywalking.Prototype
{
    // Shared palette and a read-only Canvas snapshot for development smoke tests.
    public static class PrototypeGui
    {
        public static readonly Color Ink = new Color(.07f, .09f, .12f, .90f);
        public static readonly Color Paper = new Color(.96f, .97f, .98f);
        public static readonly Color Muted = new Color(.65f, .69f, .75f);
        public enum IconKind { Person, Car }
        public static Font UiFont => TMP_Settings.defaultFontAsset.sourceFontFile;
        public static Font NumberFont => UiFont;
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

        public static List<DrawItem> Capture(Action refresh)
        {
            refresh();
            Canvas.ForceUpdateCanvases();
            var component = refresh.Target as Component;
            var canvas = component.GetComponent<Canvas>();
            var root = (RectTransform)canvas.transform;
            var result = new List<DrawItem>();
            var corners = new Vector3[4];
            foreach (var graphic in canvas.GetComponentsInChildren<Graphic>())
            {
                graphic.rectTransform.GetWorldCorners(corners);
                var topLeft = root.InverseTransformPoint(corners[1]);
                var bottomRight = root.InverseTransformPoint(corners[3]);
                var item = new DrawItem
                {
                    rect = new Rect(Round(topLeft.x - root.rect.xMin), Round(root.rect.yMax - topLeft.y),
                        Round(bottomRight.x - topLeft.x), Round(topLeft.y - bottomRight.y)),
                    color = graphic.color
                };
                if (graphic is TMP_Text text)
                {
                    item.text = text.text;
                    item.size = Mathf.RoundToInt(text.fontSize);
                    item.font = text.font.sourceFontFile;
                    item.bold = text.fontStyle.HasFlag(FontStyles.Bold);
                }
                else if (graphic is Image image)
                {
                    item.texture = image.sprite ? image.sprite.texture : Texture2D.whiteTexture;
                    var dial = image.GetComponentInParent<PrototypeSpeedometer>();
                    if (dial && image == dial.needle)
                    {
                        item.rotation = dial.NeedleAngle;
                    }
                }
                result.Add(item);
            }
            return result;
        }

        private static float Round(float value) => Mathf.Round(value * 1000) / 1000;

        internal static Matrix4x4 ImageMatrix(Rect rect, float rotation, Matrix4x4 display)
            => rotation == 0 ? display : display * Matrix4x4.Translate(rect.center) *
                Matrix4x4.Rotate(Quaternion.Euler(0, 0, rotation)) * Matrix4x4.Translate(-rect.center);
        public static Texture2D MakeIcon(IconKind kind, bool filled)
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
            texture.Apply(false, false);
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

    }
}
