using UnityEngine;
using TMPro;

namespace Ashbound.Arena
{
    /// <summary>
    /// Всплывающие пиксельные цифры урона/крита/лута в мире.
    /// </summary>
    public class FloatingTextFX : MonoBehaviour
    {
        public TextMeshPro tmp;
        private float elapsed = 0f;
        private const float Duration = 0.65f;
        private Color startCol;

        public void Init(string text, Color color, float scale)
        {
            if (tmp == null) tmp = GetComponent<TextMeshPro>();
            if (tmp != null)
            {
                tmp.text = text;
                tmp.color = color;
            }
            startCol = color;
            transform.localScale = Vector3.one * scale;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            transform.position += Vector3.up * (1.25f * Time.deltaTime);
            float t = elapsed / Duration;
            if (tmp != null)
            {
                tmp.color = new Color(startCol.r, startCol.g, startCol.b, 1f - t * t);
            }
            if (elapsed >= Duration) Destroy(gameObject);
        }
    }
}
