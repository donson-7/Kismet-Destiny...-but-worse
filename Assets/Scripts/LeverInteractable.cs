using UnityEngine;

/// <summary>
/// Interactable lever (`[E]`) that starts a <see cref="StrikeEncounter"/>.
/// </summary>
public class LeverInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private StrikeEncounter TargetEncounter;
    [SerializeField] private Transform LeverHandle;
    [SerializeField] private Vector3 ActivatedLocalEulerAngles = new Vector3(-45f, 0f, 0f);
    [SerializeField] private Renderer IndicatorRenderer;

    private bool isActivated;

    public Color PromptColor =>
        TargetEncounter != null && TargetEncounter.CanStart ? new Color(0.25f, 0.78f, 1f) : Color.gray;

    private void Start() => UpdateColor();
    private void Update() { if (TargetEncounter != null && TargetEncounter.IsCleared) UpdateColor(); }

    public string GetPromptText()
    {
        if (TargetEncounter == null) return "Lever (Unassigned)";
        if (TargetEncounter.IsCleared) return $"{TargetEncounter.Name} Cleared";
        if (TargetEncounter.IsActive || isActivated) return $"{TargetEncounter.Name} In Progress";
        return TargetEncounter.ArePrerequisitesMet
            ? $"Activate {TargetEncounter.Name}"
            : $"{TargetEncounter.Name} Locked";
    }

    public bool Interact(PlayerGunSelector selector)
    {
        if (isActivated || TargetEncounter == null || !TargetEncounter.StartEncounter()) return false;
        isActivated = true;
        if (LeverHandle != null) LeverHandle.localRotation = Quaternion.Euler(ActivatedLocalEulerAngles);
        UpdateColor();
        return true;
    }

    private void UpdateColor()
    {
        if (IndicatorRenderer == null) return;
        Color c = TargetEncounter != null && TargetEncounter.IsCleared
            ? new Color(0.25f, 0.85f, 0.35f)
            : (isActivated ? new Color(1f, 0.55f, 0.15f) : new Color(0.25f, 0.78f, 1f));

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        IndicatorRenderer.GetPropertyBlock(block);
        block.SetColor("_Color", c);
        block.SetColor("_BaseColor", c);
        IndicatorRenderer.SetPropertyBlock(block);
    }
}
