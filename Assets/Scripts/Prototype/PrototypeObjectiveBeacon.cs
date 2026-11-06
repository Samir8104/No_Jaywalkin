using UnityEngine;

namespace NoJaywalking.Prototype
{
    public sealed class PrototypeObjectiveBeacon : MonoBehaviour
    {
        private PrototypeMatch _match;
        private int _index;
        private Renderer _lamp, _button;
        private Light _light;
        private MaterialPropertyBlock _lampProperties, _buttonProperties;
        public bool Lit { get; private set; }

        public void Initialize(PrototypeMatch match, int index)
        {
            _match = match;
            _index = index;
            _lampProperties = new MaterialPropertyBlock();
            _buttonProperties = new MaterialPropertyBlock();
            _button = transform.Find("Button")?.GetComponent<Renderer>();
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "Flashing red beacon";
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(0, transform.Find("StreetPayPhone01_1") ? 2.3f : 3.15f, 0);
            lamp.transform.localScale = Vector3.one * .46f;
            var collider = lamp.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            _lamp = lamp.GetComponent<Renderer>();
            _lamp.sharedMaterial = Resources.Load<Material>("ObjectiveBeacon");
            _lamp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _light = lamp.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1, .035f, .025f);
            _light.range = 4;
            _light.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (!_match || !_lamp)
            {
                return;
            }
            // Use the replicated half clock so peers see the same flashing phase.
            var clock = _match.Frame.roundDuration - _match.Frame.secondsLeft;
            Lit = Mathf.Repeat(clock, 1.2f) < .45f;
            _lampProperties.SetColor("_BaseColor", Lit ? new Color(1, .04f, .02f) : new Color(.35f, .02f, .015f));
            _lampProperties.SetColor("_EmissionColor", Lit ? new Color(3, .035f, .02f) : Color.black);
            _lamp.SetPropertyBlock(_lampProperties);
            _light.intensity = Lit ? 2.5f : 0;
            if (!_button)
            {
                return;
            }
            var available = _match.ObjectivesUnlocked && _match.ObjectiveCooldown(_index) <= 0;
            _buttonProperties.SetColor("_BaseColor", available ? new Color(.24f, .8f, .38f) : new Color(.55f, .13f, .12f));
            _button.SetPropertyBlock(_buttonProperties);
        }
    }
}
