using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space floating damage number popup that rises, faces the camera, and fades out.
/// </summary>
public class DamageNumberPopup : MonoBehaviour
{
    private const float Lifetime = 0.7f;
    private const float FloatSpeed = 1.25f;

    private static Font cachedFont;

    private Text labelText;
    private Color baseColor;
    private float elapsed;

    public static void Spawn(Vector3 worldPosition, float amount, bool isKill = false)
    {
        if (!Application.isPlaying)
        {
            return;
        }

        GameObject root = new GameObject("DamageNumber");
        Vector3 jitter = new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(0.05f, 0.22f), Random.Range(-0.18f, 0.18f));
        root.transform.position = worldPosition + jitter;
        root.transform.localScale = Vector3.one * 0.015f;

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = root.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(160f, 60f);

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(root.transform, false);
        Text text = textObj.AddComponent<Text>();
        text.font = GetFont();
        text.text = isKill ? $"{Mathf.CeilToInt(amount)}!" : $"{Mathf.CeilToInt(amount)}";
        text.fontSize = isKill ? 34 : 26;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;

        Color color = isKill
            ? new Color(1f, 0.35f, 0.22f, 1f)
            : new Color(1f, 0.90f, 0.32f, 1f);
        text.color = color;

        Outline outline = textObj.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        DamageNumberPopup popup = root.AddComponent<DamageNumberPopup>();
        popup.labelText = text;
        popup.baseColor = color;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.up * (FloatSpeed * Time.deltaTime);

        if (Camera.main != null)
        {
            transform.rotation = Quaternion.LookRotation(transform.position - Camera.main.transform.position);
        }

        float t = Mathf.Clamp01(elapsed / Lifetime);
        if (labelText != null)
        {
            Color c = baseColor;
            c.a = 1f - (t * t);
            labelText.color = c;
        }

        if (elapsed >= Lifetime)
        {
            Destroy(gameObject);
        }
    }

    private static Font GetFont()
    {
        if (cachedFont == null)
        {
            cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (cachedFont == null)
            {
                cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }
        }

        return cachedFont;
    }
}
