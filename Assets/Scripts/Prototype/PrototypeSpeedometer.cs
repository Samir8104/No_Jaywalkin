using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NoJaywalking.Prototype
{
    public sealed class PrototypeSpeedometer : MonoBehaviour
    {
        public const float MetresPerSecondToMph = 2.2369363f;
        public TMP_Text speed;
        public Image needle, boostFill;
        public float NeedleAngle { get; private set; }

        public void Refresh(float mph, float needleMph, float boost, Color accent)
        {
            speed.text = Mathf.RoundToInt(mph).ToString();
            NeedleAngle = 135 + Mathf.Clamp(needleMph, 0, 100) * 2.7f;
            needle.rectTransform.localRotation = Quaternion.Euler(0, 0, -NeedleAngle);
            needle.color = accent;
            boostFill.fillAmount = Mathf.Clamp01(boost);
            boostFill.color = accent;
        }
    }
}
