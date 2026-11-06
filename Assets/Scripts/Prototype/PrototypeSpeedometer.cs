using UnityEngine;

namespace NoJaywalking.Prototype
{
    public static class PrototypeSpeedometer
    {
        public const float MetresPerSecondToMph = 2.2369363f;
        private static Texture2D _face;
        private static Texture2D _needle;

        public static void Draw(Rect rect,float mph,float needleMph,float boost,Color accent)
        {
            if (!_face)
            {
                _face = MakeTexture(false);
            }
            if (!_needle)
            {
                _needle = MakeTexture(true);
            }
            PrototypeGui.Image(rect,_face,Color.white);
            var center = rect.center;
            for (var speed = 0; speed <= 100; speed += 20)
            {
                var angle = (135 + speed * 2.7f) * Mathf.Deg2Rad;
                var position = center + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * rect.width * .315f;
                PrototypeGui.Label(new Rect(position.x-14,position.y-9,28,18),speed.ToString(),11,
                    PrototypeGui.Muted,false,TextAnchor.MiddleCenter);
            }
            PrototypeGui.Image(rect,_needle,accent,135 + Mathf.Clamp(needleMph,0,100) * 2.7f);
            PrototypeGui.Label(new Rect(center.x-35,center.y+17,70,30),Mathf.RoundToInt(mph).ToString(),25,
                PrototypeGui.Paper,false,TextAnchor.MiddleCenter,PrototypeGui.NumberFont);
            PrototypeGui.Label(new Rect(center.x-30,center.y+43,60,18),"mph",10,
                PrototypeGui.Muted,false,TextAnchor.MiddleCenter);
            PrototypeGui.Progress(new Rect(center.x-28,center.y+64,56,1.5f),boost,accent);
        }

        private static Texture2D MakeTexture(bool needle)
        {
            const int size = 384;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false)
            {
                name = needle ? "Speedometer needle" : "Speedometer face",
                hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size*size];
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
            {
                var point = new Vector2((x+.5f)/size-.5f,.5f-(y+.5f)/size);
                var radius = point.magnitude;
                if (needle)
                {
                    // The needle points right before the GUI rotates it around the hub.
                    var shaft = point.x >= -.05f && point.x <= .345f
                        ? Mathf.Clamp01((.009f-Mathf.Abs(point.y))*size) : 0;
                    var hub = Mathf.Clamp01((.025f-radius)*size);
                    pixels[y*size+x] = new Color(1,1,1,Mathf.Max(shaft,hub));
                    continue;
                }
                var color = PrototypeGui.Ink;
                color.a *= Mathf.Clamp01((.49f-radius)*size);
                var rim = Mathf.Clamp01((.002f-Mathf.Abs(radius-.476f))*size);
                color = Color.Lerp(color,new Color(.65f,.69f,.75f,.45f),rim);
                for (var tick = 0; tick <= 20; tick++)
                {
                    var angle = (135 + tick*13.5f)*Mathf.Deg2Rad;
                    var direction = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    var a = direction * (tick % 4 == 0 ? .392f : .418f);
                    var b = direction * .447f;
                    var segment = b-a;
                    var distance = (point-a-segment*Mathf.Clamp01(Vector2.Dot(point-a,segment)/segment.sqrMagnitude)).magnitude;
                    var coverage = Mathf.Clamp01((.004f-distance)*size);
                    color = Color.Lerp(color,tick >= 16 ? new Color(.94f,.35f,.32f) : PrototypeGui.Paper,coverage);
                }
                pixels[y*size+x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false,true);
            return texture;
        }
    }
}
