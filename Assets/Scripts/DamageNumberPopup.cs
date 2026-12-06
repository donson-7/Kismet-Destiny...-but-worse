using UnityEngine;

/// <summary>
/// Floating damage number rendered above a hit point and faded out over time.
/// </summary>
public class DamageNumberPopup : MonoBehaviour
{
    private const float Lifetime = 0.7f;
    private string text;
    private Color color;
    private float elapsed;

    public static void Spawn(Vector3 worldPosition, float amount, bool isKill = false)
    {
        if (!Application.isPlaying) return;

        GameObject go = new GameObject("DamageNumber");
        go.transform.position = worldPosition + new Vector3(Random.Range(-0.15f, 0.15f), 0.15f, Random.Range(-0.15f, 0.15f));
        DamageNumberPopup popup = go.AddComponent<DamageNumberPopup>();
        popup.text = isKill ? $"{Mathf.CeilToInt(amount)}!" : $"{Mathf.CeilToInt(amount)}";
        popup.color = isKill ? new Color(1f, 0.35f, 0.22f) : new Color(1f, 0.9f, 0.3f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.up * (1.2f * Time.deltaTime);
        if (elapsed >= Lifetime) Destroy(gameObject);
    }

    private void OnGUI()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 screen = cam.WorldToScreenPoint(transform.position);
        if (screen.z <= 0f) return;

        Color c = color;
        c.a = 1f - Mathf.Clamp01(elapsed / Lifetime);
        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = c;
        GUI.Label(new Rect(screen.x - 40f, Screen.height - screen.y - 15f, 80f, 30f), text, style);
    }
}
