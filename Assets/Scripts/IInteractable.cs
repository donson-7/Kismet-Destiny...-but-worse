using UnityEngine;

public interface IInteractable
{
    Color PromptColor { get; }
    string GetPromptText();
    bool Interact(PlayerGunSelector selector);
}
