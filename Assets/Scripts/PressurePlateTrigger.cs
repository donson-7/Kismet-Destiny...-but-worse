using UnityEngine;

/// <summary>
/// Step-on pressure plate that starts a <see cref="StrikeEncounter"/> when the player enters.
/// </summary>
public class PressurePlateTrigger : MonoBehaviour
{
    [SerializeField] private StrikeEncounter TargetEncounter;
    [SerializeField] private Transform PlateVisual;
    [SerializeField] private float PressedDepth = 0.06f;
    [SerializeField] private Renderer PlateRenderer;

    private bool isTriggered;

    private void Start() => UpdateColor();
    private void Update() { if (TargetEncounter != null && TargetEncounter.IsCleared) UpdateColor(); }

    private void OnTriggerEnter(Collider other)
    {
        if (isTriggered || !other.CompareTag("Player") || TargetEncounter == null) return;
        if (!TargetEncounter.StartEncounter()) return;

        isTriggered = true;
        if (PlateVisual != null) PlateVisual.localPosition -= new Vector3(0f, PressedDepth, 0f);
        UpdateColor();
    }

    private void UpdateColor()
    {
        if (PlateRenderer == null) return;
        Color c = TargetEncounter != null && TargetEncounter.IsCleared
            ? new Color(0.25f, 0.85f, 0.35f)
            : (isTriggered ? new Color(1f, 0.45f, 0.15f) : new Color(0.25f, 0.78f, 1f));

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        PlateRenderer.GetPropertyBlock(block);
        block.SetColor("_Color", c);
        block.SetColor("_BaseColor", c);
        PlateRenderer.SetPropertyBlock(block);
    }
}
