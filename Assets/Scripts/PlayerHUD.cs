using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Runtime Canvas (uGUI) HUD for crosshair, hitmarker, ammo/reload state,
/// equipped loadout bar, world pickup prompt, and interactive inventory overlay.
/// </summary>
[DisallowMultipleComponent]
public class PlayerHUD : MonoBehaviour
{
    [SerializeField]
    private PlayerGunSelector GunSelector;
    [SerializeField]
    private PlayerAction PlayerAction;
    [SerializeField]
    private Key ToggleInventoryKey = Key.I;
    [SerializeField]
    private Key AlternateToggleKey = Key.Tab;

    private StarterAssetsInputs starterInputs;
    private Health playerHealth;
    private PlayerHealthController playerHealthController;
    private Font uiFont;
    private Sprite solidSprite;

    private Canvas rootCanvas;
    private GameObject crosshairRoot;
    private Image[] hitmarkerLines;
    private float hitmarkerTimer;

    private Image damageFlashImage;
    private float damageFlashTimer;
    private Image playerHealthFill;
    private Text playerHealthText;
    private GameObject deathOverlayRoot;
    private Text deathOverlayText;

    private Text activeWeaponNameText;
    private Image activeRarityBadge;
    private Text activeRarityText;
    private Text ammoText;
    private GameObject reloadBarRoot;
    private Image reloadFillImage;

    private GameObject pickupPromptRoot;
    private Text pickupPromptText;
    private Image pickupPromptAccent;

    private readonly List<Image> slotBackgrounds = new List<Image>();
    private readonly List<Image> slotRarityBars = new List<Image>();
    private readonly List<Text> slotLabels = new List<Text>();

    private GameObject inventoryOverlayRoot;
    private Transform equippedSlotsContainer;
    private Transform storedWeaponsContainer;
    private Text storedHeaderText;

    private bool isInventoryOpen;
    private bool inventoryDirty = true;
    private bool savedCursorLocked = true;
    private bool savedCursorInputForLook = true;
    private GunScriptableObject subscribedGun;

    private void Awake()
    {
        if (GunSelector == null)
        {
            TryGetComponent(out GunSelector);
        }

        if (PlayerAction == null)
        {
            TryGetComponent(out PlayerAction);
        }

        TryGetComponent(out starterInputs);
        TryGetComponent(out playerHealth);
        TryGetComponent(out playerHealthController);

        LoadUIResources();
        EnsureEventSystem();
        BuildHUD();
    }

    private void OnEnable()
    {
        SubscribeInventoryEvents();
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandlePlayerHealthChanged;
            playerHealth.OnDamaged += HandlePlayerDamaged;
        }

        RefreshAll();
    }

    private void OnDisable()
    {
        UnsubscribeInventoryEvents();
        UnsubscribeActiveGun();

        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandlePlayerHealthChanged;
            playerHealth.OnDamaged -= HandlePlayerDamaged;
        }

        if (isInventoryOpen)
        {
            SetInventoryOpen(false);
        }
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            (Keyboard.current[ToggleInventoryKey].wasPressedThisFrame ||
             Keyboard.current[AlternateToggleKey].wasPressedThisFrame))
        {
            SetInventoryOpen(!isInventoryOpen);
        }

        UpdateActiveGunSubscription();
        UpdateAmmoAndReloadDisplay();
        UpdateHitmarker();
        UpdateDamageFlashAndDeathOverlay();
        UpdatePickupPrompt();

        if (isInventoryOpen && inventoryDirty)
        {
            RebuildInventoryRows();
            inventoryDirty = false;
        }
    }

    private void OnDestroy()
    {
        if (rootCanvas != null)
        {
            Destroy(rootCanvas.gameObject);
        }

        if (solidSprite != null)
        {
            if (solidSprite.texture != null)
            {
                Destroy(solidSprite.texture);
            }

            Destroy(solidSprite);
            solidSprite = null;
        }
    }

    public void SetInventoryOpen(bool open)
    {
        if (isInventoryOpen == open)
        {
            return;
        }

        isInventoryOpen = open;

        if (PlayerAction != null)
        {
            PlayerAction.IsCombatInputEnabled = !open;
        }

        if (inventoryOverlayRoot != null)
        {
            inventoryOverlayRoot.SetActive(open);
        }

        if (crosshairRoot != null)
        {
            crosshairRoot.SetActive(!open);
        }

        if (open)
        {
            if (starterInputs != null)
            {
                savedCursorLocked = starterInputs.cursorLocked;
                savedCursorInputForLook = starterInputs.cursorInputForLook;
                starterInputs.cursorLocked = false;
                starterInputs.cursorInputForLook = false;
                starterInputs.LookInput(Vector2.zero);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            inventoryDirty = true;
        }
        else
        {
            if (starterInputs != null)
            {
                starterInputs.cursorLocked = savedCursorLocked;
                starterInputs.cursorInputForLook = savedCursorInputForLook;
            }

            Cursor.lockState = savedCursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !savedCursorLocked;
        }
    }

    private void SubscribeInventoryEvents()
    {
        if (GunSelector == null)
        {
            return;
        }

        WeaponInventory inv = GunSelector.Inventory;
        inv.OnWeaponAdded += HandleInventoryMutated;
        inv.OnWeaponRemoved += HandleInventoryMutated;
        inv.OnWeaponEquipped += HandleSlotMutated;
        inv.OnWeaponUnequipped += HandleSlotMutated;
        inv.OnActiveWeaponChanged += HandleActiveWeaponChanged;
    }

    private void UnsubscribeInventoryEvents()
    {
        if (GunSelector == null)
        {
            return;
        }

        WeaponInventory inv = GunSelector.Inventory;
        inv.OnWeaponAdded -= HandleInventoryMutated;
        inv.OnWeaponRemoved -= HandleInventoryMutated;
        inv.OnWeaponEquipped -= HandleSlotMutated;
        inv.OnWeaponUnequipped -= HandleSlotMutated;
        inv.OnActiveWeaponChanged -= HandleActiveWeaponChanged;
    }

    private void HandleInventoryMutated(WeaponInstance _)
    {
        inventoryDirty = true;
        RefreshLoadoutBar();
    }

    private void HandleSlotMutated(WeaponInstance _, int __)
    {
        inventoryDirty = true;
        RefreshLoadoutBar();
    }

    private void HandleActiveWeaponChanged(WeaponInstance _, WeaponInstance __)
    {
        inventoryDirty = true;
        UpdateActiveGunSubscription();
        RefreshAll();
    }

    private void UpdateActiveGunSubscription()
    {
        GunScriptableObject current = GunSelector != null ? GunSelector.ActiveGun : null;
        if (current == subscribedGun)
        {
            return;
        }

        UnsubscribeActiveGun();

        subscribedGun = current;
        if (subscribedGun != null)
        {
            subscribedGun.OnTargetHit += HandleTargetHit;
        }

        RefreshActiveWeaponHeader();
    }

    private void UnsubscribeActiveGun()
    {
        if (subscribedGun != null)
        {
            subscribedGun.OnTargetHit -= HandleTargetHit;
            subscribedGun = null;
        }
    }

    private void HandleTargetHit(RaycastHit hit, float damage)
    {
        hitmarkerTimer = 0.14f;
    }

    private void HandlePlayerHealthChanged(float current, float max)
    {
        if (playerHealthFill != null)
        {
            playerHealthFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        }

        if (playerHealthText != null)
        {
            playerHealthText.text = $"HP  {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }
    }

    private void HandlePlayerDamaged(float amount, Vector3 hitPoint, Vector3 hitDir)
    {
        damageFlashTimer = 0.25f;
    }

    private void RefreshAll()
    {
        RefreshLoadoutBar();
        RefreshActiveWeaponHeader();
        UpdateAmmoAndReloadDisplay();
        if (playerHealth != null)
        {
            HandlePlayerHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }

        if (isInventoryOpen)
        {
            inventoryDirty = true;
        }
    }

    private void RefreshActiveWeaponHeader()
    {
        if (activeWeaponNameText == null)
        {
            return;
        }

        WeaponInstance active = GunSelector != null ? GunSelector.ActiveWeaponInstance : null;
        if (active == null)
        {
            activeWeaponNameText.text = "UNARMED";
            activeRarityBadge.color = new Color(0.25f, 0.27f, 0.30f, 0.9f);
            activeRarityText.text = "NONE";
            return;
        }

        Color rarityColor = WeaponRarityUtility.GetColor(active.Rarity);
        activeWeaponNameText.text = $"{active.Name}  ({active.Type})";
        activeRarityBadge.color = rarityColor;
        activeRarityText.text = active.Rarity.ToString().ToUpperInvariant();
    }

    private void UpdateAmmoAndReloadDisplay()
    {
        if (ammoText == null)
        {
            return;
        }

        GunScriptableObject gun = GunSelector != null ? GunSelector.ActiveGun : null;
        if (gun == null)
        {
            ammoText.text = "-- / --";
            if (reloadBarRoot != null)
            {
                reloadBarRoot.SetActive(false);
            }

            return;
        }

        ammoText.text = $"{gun.CurrentAmmo} / {gun.MaxAmmo}";
        ammoText.color = gun.CurrentAmmo == 0 ? new Color(1f, 0.38f, 0.32f, 1f) : Color.white;

        if (reloadBarRoot != null)
        {
            reloadBarRoot.SetActive(gun.IsReloading);
            if (gun.IsReloading && reloadFillImage != null)
            {
                reloadFillImage.fillAmount = gun.ReloadProgress;
            }
        }
    }

    private void UpdateHitmarker()
    {
        if (hitmarkerLines == null)
        {
            return;
        }

        if (hitmarkerTimer > 0f)
        {
            hitmarkerTimer = Mathf.Max(0f, hitmarkerTimer - Time.deltaTime);
            float alpha = Mathf.Clamp01(hitmarkerTimer / 0.14f);
            Color c = new Color(1f, 0.35f, 0.25f, alpha);
            for (int i = 0; i < hitmarkerLines.Length; i++)
            {
                hitmarkerLines[i].enabled = true;
                hitmarkerLines[i].color = c;
            }
        }
        else
        {
            for (int i = 0; i < hitmarkerLines.Length; i++)
            {
                if (hitmarkerLines[i].enabled)
                {
                    hitmarkerLines[i].enabled = false;
                }
            }
        }
    }

    private void UpdateDamageFlashAndDeathOverlay()
    {
        if (damageFlashImage != null)
        {
            if (damageFlashTimer > 0f)
            {
                damageFlashTimer = Mathf.Max(0f, damageFlashTimer - Time.deltaTime);
                damageFlashImage.enabled = true;
                damageFlashImage.color = new Color(0.85f, 0.08f, 0.08f, Mathf.Clamp01(damageFlashTimer / 0.25f) * 0.38f);
            }
            else if (damageFlashImage.enabled)
            {
                damageFlashImage.enabled = false;
            }
        }

        if (deathOverlayRoot != null && playerHealthController != null)
        {
            bool respawning = playerHealthController.IsRespawning;
            if (deathOverlayRoot.activeSelf != respawning)
            {
                deathOverlayRoot.SetActive(respawning);
            }

            if (respawning && deathOverlayText != null)
            {
                deathOverlayText.text = $"YOU DIED\nRespawning in {playerHealthController.RespawnCountdown:0.0}s...";
            }
        }
    }

    private void UpdatePickupPrompt()
    {
        if (pickupPromptRoot == null)
        {
            return;
        }

        WeaponPickup focused = !isInventoryOpen && PlayerAction != null ? PlayerAction.FocusedPickup : null;
        if (focused == null || focused.WeaponInstance == null)
        {
            if (pickupPromptRoot.activeSelf)
            {
                pickupPromptRoot.SetActive(false);
            }

            return;
        }

        if (!pickupPromptRoot.activeSelf)
        {
            pickupPromptRoot.SetActive(true);
        }

        pickupPromptText.text = $"[E] Pick Up  {focused.GetPromptText()}";
        pickupPromptAccent.color = WeaponRarityUtility.GetColor(focused.WeaponInstance.Rarity);
    }

    private void RefreshLoadoutBar()
    {
        if (GunSelector == null)
        {
            return;
        }

        WeaponInventory inv = GunSelector.Inventory;
        for (int i = 0; i < slotLabels.Count && i < inv.EquippedSlotCount; i++)
        {
            WeaponInstance weapon = inv.GetWeaponInSlot(i);
            bool isActive = i == inv.ActiveSlotIndex;

            slotBackgrounds[i].color = isActive
                ? new Color(0.20f, 0.26f, 0.34f, 0.92f)
                : new Color(0.08f, 0.10f, 0.13f, 0.78f);

            if (weapon != null)
            {
                slotRarityBars[i].color = WeaponRarityUtility.GetColor(weapon.Rarity);
                slotLabels[i].text = $"[{i + 1}] {weapon.Name}";
                slotLabels[i].color = isActive ? Color.white : new Color(0.84f, 0.87f, 0.92f, 1f);
            }
            else
            {
                slotRarityBars[i].color = new Color(0.25f, 0.27f, 0.30f, 0.6f);
                slotLabels[i].text = $"[{i + 1}] Empty";
                slotLabels[i].color = new Color(0.55f, 0.58f, 0.63f, 1f);
            }
        }
    }

    private void RebuildInventoryRows()
    {
        if (GunSelector == null)
        {
            return;
        }

        WeaponInventory inv = GunSelector.Inventory;
        ClearChildren(equippedSlotsContainer);
        ClearChildren(storedWeaponsContainer);

        string capLabel = inv.MaxCapacity > 0 ? $"{inv.Weapons.Count}/{inv.MaxCapacity}" : $"{inv.Weapons.Count}";
        storedHeaderText.text = $"STORED WEAPONS ({capLabel})";

        for (int i = 0; i < inv.EquippedSlotCount; i++)
        {
            int slotIndex = i;
            WeaponInstance slotWeapon = inv.GetWeaponInSlot(slotIndex);
            bool isActive = slotIndex == inv.ActiveSlotIndex;

            GameObject row = CreateRowPanel(
                equippedSlotsContainer,
                40f,
                isActive ? new Color(0.18f, 0.24f, 0.31f, 0.95f) : new Color(0.11f, 0.13f, 0.16f, 0.90f));

            Color barColor = slotWeapon != null
                ? WeaponRarityUtility.GetColor(slotWeapon.Rarity)
                : new Color(0.28f, 0.30f, 0.34f, 0.8f);
            CreateColorStrip(row.transform, barColor);

            string title = slotWeapon != null
                ? $"Slot {slotIndex + 1}: [{slotWeapon.Rarity}] {slotWeapon.Name} ({slotWeapon.Type})  |  DMG {slotWeapon.EffectiveDamage:0.#}  |  Ammo {slotWeapon.CurrentAmmo}/{slotWeapon.MaxAmmo}{(isActive ? "  [ACTIVE]" : string.Empty)}"
                : $"Slot {slotIndex + 1}: <Empty>";
            CreateRowText(row.transform, title, 13);

            if (slotWeapon != null)
            {
                if (!isActive)
                {
                    CreateRowButton(row.transform, "Select", 68f, new Color(0.24f, 0.45f, 0.72f, 1f), () =>
                    {
                        GunSelector.SwitchToSlot(slotIndex);
                    });
                }

                CreateRowButton(row.transform, "Unequip", 74f, new Color(0.42f, 0.34f, 0.22f, 1f), () =>
                {
                    GunSelector.UnequipSlot(slotIndex);
                });
            }
        }

        for (int i = 0; i < inv.Weapons.Count; i++)
        {
            WeaponInstance weapon = inv.Weapons[i];
            int equippedSlot = inv.GetSlotIndex(weapon);
            bool isEquipped = equippedSlot >= 0;

            GameObject row = CreateRowPanel(storedWeaponsContainer, 42f, new Color(0.12f, 0.14f, 0.18f, 0.92f));
            CreateColorStrip(row.transform, WeaponRarityUtility.GetColor(weapon.Rarity));

            string status = isEquipped ? $"[Slot {equippedSlot + 1}]" : "[Stored]";
            string text =
                $"[{weapon.Rarity}] {weapon.Name} ({weapon.Type})  |  DMG {weapon.EffectiveDamage:0.#}  |  FR {weapon.EffectiveFireRate:0.00}s  |  MAG {weapon.EffectiveMagazineSize}  {status}";
            CreateRowText(row.transform, text, 13);

            if (!isEquipped)
            {
                CreateRowButton(row.transform, "Equip", 60f, new Color(0.22f, 0.50f, 0.34f, 1f), () =>
                {
                    GunSelector.EquipWeapon(weapon);
                });
            }
            else
            {
                CreateRowButton(row.transform, "Unequip", 70f, new Color(0.42f, 0.34f, 0.22f, 1f), () =>
                {
                    GunSelector.UnequipWeapon(weapon);
                });
            }

            for (int s = 0; s < inv.EquippedSlotCount; s++)
            {
                int targetSlot = s;
                if (equippedSlot == targetSlot)
                {
                    continue;
                }

                CreateRowButton(row.transform, $"S{targetSlot + 1}", 34f, new Color(0.24f, 0.28f, 0.35f, 1f), () =>
                {
                    GunSelector.EquipWeapon(weapon, targetSlot);
                });
            }

            CreateRowButton(row.transform, "Drop", 54f, new Color(0.55f, 0.22f, 0.22f, 1f), () =>
            {
                GunSelector.DropWeapon(weapon);
            });
        }
    }

    private void BuildHUD()
    {
        GameObject canvasObj = new GameObject("PlayerHUDCanvas");
        rootCanvas = canvasObj.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        BuildDamageAndDeathOverlays(canvasObj.transform);
        BuildCrosshairAndHitmarker(canvasObj.transform);
        BuildActiveWeaponPanel(canvasObj.transform);
        BuildLoadoutBar(canvasObj.transform);
        BuildPlayerHealthBar(canvasObj.transform);
        BuildPickupPrompt(canvasObj.transform);
        BuildControlsLegend(canvasObj.transform);
        BuildInventoryOverlay(canvasObj.transform);
    }

    private void BuildDamageAndDeathOverlays(Transform parent)
    {
        GameObject flashObj = CreateUIObject("DamageFlash", parent);
        StretchFull(flashObj.GetComponent<RectTransform>());
        damageFlashImage = flashObj.AddComponent<Image>();
        damageFlashImage.color = Color.clear;
        damageFlashImage.raycastTarget = false;
        damageFlashImage.enabled = false;

        deathOverlayRoot = CreatePanel("DeathOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            new Color(0.15f, 0.02f, 0.02f, 0.65f));
        StretchFull(deathOverlayRoot.GetComponent<RectTransform>());
        deathOverlayRoot.GetComponent<Image>().raycastTarget = false;
        deathOverlayText = CreateText("DeathText", deathOverlayRoot.transform, "YOU DIED", 38, FontStyle.Bold, TextAnchor.MiddleCenter);
        StretchFull(deathOverlayText.rectTransform);
        deathOverlayRoot.SetActive(false);
    }

    private void BuildPlayerHealthBar(Transform parent)
    {
        if (playerHealth == null)
        {
            return;
        }

        GameObject panel = CreatePanel("PlayerHealthPanel", parent, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 84f), new Vector2(280f, 34f), new Color(0.06f, 0.08f, 0.11f, 0.85f));
        panel.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);

        GameObject fillObj = CreateUIObject("HealthFill", panel.transform);
        StretchFull(fillObj.GetComponent<RectTransform>(), 3f);
        playerHealthFill = fillObj.AddComponent<Image>();
        playerHealthFill.sprite = solidSprite;
        playerHealthFill.type = Image.Type.Filled;
        playerHealthFill.fillMethod = Image.FillMethod.Horizontal;
        playerHealthFill.color = new Color(0.22f, 0.78f, 0.36f, 1f);
        playerHealthFill.raycastTarget = false;

        playerHealthText = CreateText("HealthText", panel.transform, "HP  100 / 100", 14, FontStyle.Bold, TextAnchor.MiddleCenter);
        StretchFull(playerHealthText.rectTransform);
    }

    private void BuildCrosshairAndHitmarker(Transform parent)
    {
        crosshairRoot = CreateUIObject("Crosshair", parent);
        RectTransform rt = crosshairRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(64f, 64f);

        Color chColor = new Color(1f, 1f, 1f, 0.92f);
        CreateCrosshairBar(crosshairRoot.transform, new Vector2(0f, 9f), new Vector2(2f, 8f), chColor);
        CreateCrosshairBar(crosshairRoot.transform, new Vector2(0f, -9f), new Vector2(2f, 8f), chColor);
        CreateCrosshairBar(crosshairRoot.transform, new Vector2(-9f, 0f), new Vector2(8f, 2f), chColor);
        CreateCrosshairBar(crosshairRoot.transform, new Vector2(9f, 0f), new Vector2(8f, 2f), chColor);
        CreateCrosshairBar(crosshairRoot.transform, Vector2.zero, new Vector2(2f, 2f), chColor);

        hitmarkerLines = new Image[4];
        Vector2[] offsets =
        {
            new Vector2(-8f, 8f),
            new Vector2(8f, 8f),
            new Vector2(-8f, -8f),
            new Vector2(8f, -8f)
        };
        float[] angles = { 45f, -45f, -45f, 45f };

        for (int i = 0; i < 4; i++)
        {
            GameObject hmObj = CreateUIObject($"Hitmarker_{i}", crosshairRoot.transform);
            RectTransform hmRt = hmObj.GetComponent<RectTransform>();
            hmRt.anchoredPosition = offsets[i];
            hmRt.sizeDelta = new Vector2(10f, 2f);
            hmRt.localRotation = Quaternion.Euler(0f, 0f, angles[i]);

            Image img = hmObj.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            img.enabled = false;
            hitmarkerLines[i] = img;
        }
    }

    private static void CreateCrosshairBar(Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        GameObject bar = CreateUIObject("Bar", parent);
        RectTransform rt = bar.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = bar.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        Outline outline = bar.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.7f);
        outline.effectDistance = new Vector2(1f, -1f);
    }

    private void BuildActiveWeaponPanel(Transform parent)
    {
        GameObject panel = CreatePanel("ActiveWeaponPanel", parent, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-28f, 28f), new Vector2(310f, 118f), new Color(0.06f, 0.08f, 0.11f, 0.82f));
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.pivot = new Vector2(1f, 0f);

        GameObject badgeObj = CreateUIObject("RarityBadge", panel.transform);
        RectTransform badgeRt = badgeObj.GetComponent<RectTransform>();
        badgeRt.anchorMin = new Vector2(0f, 1f);
        badgeRt.anchorMax = new Vector2(0f, 1f);
        badgeRt.pivot = new Vector2(0f, 1f);
        badgeRt.anchoredPosition = new Vector2(14f, -12f);
        badgeRt.sizeDelta = new Vector2(96f, 22f);
        activeRarityBadge = badgeObj.AddComponent<Image>();
        activeRarityBadge.raycastTarget = false;

        activeRarityText = CreateText("RarityText", badgeObj.transform, "COMMON", 11, FontStyle.Bold, TextAnchor.MiddleCenter);
        activeRarityText.color = new Color(0.06f, 0.07f, 0.09f, 1f);
        StretchFull(activeRarityText.rectTransform);

        activeWeaponNameText = CreateText("WeaponName", panel.transform, "UNARMED", 18, FontStyle.Bold, TextAnchor.MiddleLeft);
        RectTransform nameRt = activeWeaponNameText.rectTransform;
        nameRt.anchorMin = new Vector2(0f, 1f);
        nameRt.anchorMax = new Vector2(1f, 1f);
        nameRt.pivot = new Vector2(0f, 1f);
        nameRt.anchoredPosition = new Vector2(14f, -38f);
        nameRt.sizeDelta = new Vector2(-28f, 26f);

        ammoText = CreateText("AmmoText", panel.transform, "0 / 0", 30, FontStyle.Bold, TextAnchor.MiddleRight);
        RectTransform ammoRt = ammoText.rectTransform;
        ammoRt.anchorMin = new Vector2(0f, 0f);
        ammoRt.anchorMax = new Vector2(1f, 0f);
        ammoRt.pivot = new Vector2(1f, 0f);
        ammoRt.anchoredPosition = new Vector2(-14f, 14f);
        ammoRt.sizeDelta = new Vector2(-28f, 38f);

        reloadBarRoot = CreatePanel("ReloadBar", panel.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(14f, 16f), new Vector2(140f, 18f), new Color(0f, 0f, 0f, 0.7f));
        reloadBarRoot.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);

        GameObject fillObj = CreateUIObject("ReloadFill", reloadBarRoot.transform);
        StretchFull(fillObj.GetComponent<RectTransform>(), 2f);
        reloadFillImage = fillObj.AddComponent<Image>();
        reloadFillImage.sprite = solidSprite;
        reloadFillImage.type = Image.Type.Filled;
        reloadFillImage.fillMethod = Image.FillMethod.Horizontal;
        reloadFillImage.color = new Color(0.95f, 0.76f, 0.22f, 1f);
        reloadFillImage.raycastTarget = false;

        Text reloadingLabel = CreateText("ReloadLabel", reloadBarRoot.transform, "RELOADING", 10, FontStyle.Bold, TextAnchor.MiddleCenter);
        StretchFull(reloadingLabel.rectTransform);
        reloadBarRoot.SetActive(false);
    }

    private void BuildLoadoutBar(Transform parent)
    {
        int slotCount = GunSelector != null ? GunSelector.Inventory.EquippedSlotCount : 3;
        float slotWidth = 148f;
        float spacing = 8f;
        float totalWidth = slotCount * slotWidth + Mathf.Max(0, slotCount - 1) * spacing;

        GameObject container = CreateUIObject("LoadoutBar", parent);
        RectTransform rt = container.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 24f);
        rt.sizeDelta = new Vector2(totalWidth, 44f);

        HorizontalLayoutGroup layout = container.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        slotBackgrounds.Clear();
        slotRarityBars.Clear();
        slotLabels.Clear();

        for (int i = 0; i < slotCount; i++)
        {
            GameObject slotObj = CreateUIObject($"Slot_{i + 1}", container.transform);
            Image bg = slotObj.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.10f, 0.13f, 0.78f);
            bg.raycastTarget = false;
            slotBackgrounds.Add(bg);

            GameObject barObj = CreateUIObject("RarityBar", slotObj.transform);
            RectTransform barRt = barObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(0f, 4f);
            Image barImg = barObj.AddComponent<Image>();
            barImg.raycastTarget = false;
            slotRarityBars.Add(barImg);

            Text label = CreateText("Label", slotObj.transform, $"[{i + 1}] Empty", 14, FontStyle.Bold, TextAnchor.MiddleCenter);
            StretchFull(label.rectTransform, 4f);
            slotLabels.Add(label);
        }
    }

    private void BuildPickupPrompt(Transform parent)
    {
        pickupPromptRoot = CreatePanel("PickupPrompt", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 88f), new Vector2(520f, 38f), new Color(0.05f, 0.07f, 0.10f, 0.88f));
        pickupPromptRoot.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);

        GameObject accentObj = CreateUIObject("Accent", pickupPromptRoot.transform);
        RectTransform accentRt = accentObj.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0f, 0f);
        accentRt.anchorMax = new Vector2(0f, 1f);
        accentRt.pivot = new Vector2(0f, 0.5f);
        accentRt.sizeDelta = new Vector2(6f, 0f);
        pickupPromptAccent = accentObj.AddComponent<Image>();
        pickupPromptAccent.raycastTarget = false;

        pickupPromptText = CreateText("PromptText", pickupPromptRoot.transform, string.Empty, 15, FontStyle.Bold, TextAnchor.MiddleCenter);
        StretchFull(pickupPromptText.rectTransform, 8f);
        pickupPromptRoot.SetActive(false);
    }

    private void BuildControlsLegend(Transform parent)
    {
        GameObject panel = CreatePanel("ControlsLegend", parent, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 24f), new Vector2(360f, 52f), new Color(0.05f, 0.07f, 0.10f, 0.65f));
        panel.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);

        Text legend = CreateText(
            "Legend",
            panel.transform,
            "[LMB] Shoot   [R] Reload   [1-3 / Scroll] Switch\n[E] Pick Up   [G] Drop   [I / Tab] Inventory",
            13,
            FontStyle.Normal,
            TextAnchor.MiddleLeft);
        StretchFull(legend.rectTransform, 8f);
        legend.color = new Color(0.86f, 0.90f, 0.94f, 0.95f);
    }

    private void BuildInventoryOverlay(Transform parent)
    {
        inventoryOverlayRoot = CreatePanel("InventoryOverlay", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(820f, 560f), new Color(0.07f, 0.08f, 0.11f, 0.96f));

        GameObject headerObj = CreateUIObject("Header", inventoryOverlayRoot.transform);
        RectTransform headerRt = headerObj.GetComponent<RectTransform>();
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0.5f, 1f);
        headerRt.anchoredPosition = Vector2.zero;
        headerRt.sizeDelta = new Vector2(0f, 44f);
        Image headerBg = headerObj.AddComponent<Image>();
        headerBg.color = new Color(0.11f, 0.14f, 0.19f, 1f);

        Text headerTitle = CreateText("Title", headerObj.transform, "WEAPON INVENTORY", 17, FontStyle.Bold, TextAnchor.MiddleLeft);
        headerTitle.rectTransform.anchorMin = Vector2.zero;
        headerTitle.rectTransform.anchorMax = Vector2.one;
        headerTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
        headerTitle.rectTransform.offsetMax = new Vector2(-100f, 0f);

        GameObject closeBtnObj = CreateUIObject("CloseButton", headerObj.transform);
        RectTransform closeRt = closeBtnObj.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 0.5f);
        closeRt.anchorMax = new Vector2(1f, 0.5f);
        closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = new Vector2(-12f, 0f);
        closeRt.sizeDelta = new Vector2(76f, 28f);
        Image closeImg = closeBtnObj.AddComponent<Image>();
        closeImg.color = new Color(0.55f, 0.24f, 0.24f, 1f);
        Button closeBtn = closeBtnObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(() => SetInventoryOpen(false));
        Text closeText = CreateText("Label", closeBtnObj.transform, "Close", 13, FontStyle.Bold, TextAnchor.MiddleCenter);
        StretchFull(closeText.rectTransform);

        Text equippedHeader = CreateText("EquippedHeader", inventoryOverlayRoot.transform, "EQUIPPED LOADOUT", 13, FontStyle.Bold, TextAnchor.MiddleLeft);
        equippedHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
        equippedHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
        equippedHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
        equippedHeader.rectTransform.anchoredPosition = new Vector2(0f, -52f);
        equippedHeader.rectTransform.sizeDelta = new Vector2(-28f, 22f);
        equippedHeader.color = new Color(0.70f, 0.78f, 0.88f, 1f);

        GameObject equippedContainerObj = CreateUIObject("EquippedContainer", inventoryOverlayRoot.transform);
        RectTransform eqRt = equippedContainerObj.GetComponent<RectTransform>();
        eqRt.anchorMin = new Vector2(0f, 1f);
        eqRt.anchorMax = new Vector2(1f, 1f);
        eqRt.pivot = new Vector2(0.5f, 1f);
        eqRt.anchoredPosition = new Vector2(0f, -76f);
        eqRt.sizeDelta = new Vector2(-28f, 134f);
        VerticalLayoutGroup eqLayout = equippedContainerObj.AddComponent<VerticalLayoutGroup>();
        eqLayout.spacing = 4f;
        eqLayout.childControlWidth = true;
        eqLayout.childControlHeight = false;
        eqLayout.childForceExpandWidth = true;
        equippedSlotsContainer = equippedContainerObj.transform;

        storedHeaderText = CreateText("StoredHeader", inventoryOverlayRoot.transform, "STORED WEAPONS", 13, FontStyle.Bold, TextAnchor.MiddleLeft);
        storedHeaderText.rectTransform.anchorMin = new Vector2(0f, 1f);
        storedHeaderText.rectTransform.anchorMax = new Vector2(1f, 1f);
        storedHeaderText.rectTransform.pivot = new Vector2(0.5f, 1f);
        storedHeaderText.rectTransform.anchoredPosition = new Vector2(0f, -218f);
        storedHeaderText.rectTransform.sizeDelta = new Vector2(-28f, 22f);
        storedHeaderText.color = new Color(0.70f, 0.78f, 0.88f, 1f);

        GameObject scrollObj = CreatePanel("StoredScroll", inventoryOverlayRoot.transform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            Vector2.zero, Vector2.zero, new Color(0.04f, 0.05f, 0.07f, 0.85f));
        RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
        scrollRt.offsetMin = new Vector2(14f, 52f);
        scrollRt.offsetMax = new Vector2(-14f, -244f);
        scrollObj.AddComponent<RectMask2D>();
        ScrollRect scroll = scrollObj.AddComponent<ScrollRect>();
        scroll.horizontal = false;

        GameObject contentObj = CreateUIObject("Content", scrollObj.transform);
        RectTransform contentRt = contentObj.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.sizeDelta = new Vector2(0f, 0f);
        VerticalLayoutGroup contentLayout = contentObj.AddComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 4f;
        contentLayout.padding = new RectOffset(6, 6, 6, 6);
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = false;
        contentLayout.childForceExpandWidth = true;
        ContentSizeFitter fitter = contentObj.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRt;
        storedWeaponsContainer = contentObj.transform;

        BuildLootTestFooter(inventoryOverlayRoot.transform);

        inventoryOverlayRoot.SetActive(false);
    }

    private void BuildLootTestFooter(Transform parent)
    {
        List<GunScriptableObject> templates = new List<GunScriptableObject>();
        WeaponCatalog catalog = Resources.Load<WeaponCatalog>("WeaponCatalog");
        if (catalog != null && catalog.Weapons != null)
        {
            templates.AddRange(catalog.Weapons);
        }

        if (GunSelector != null && GunSelector.StartingGuns != null)
        {
            templates.AddRange(GunSelector.StartingGuns);
        }

        if (templates.Count == 0)
        {
            return;
        }

        GameObject footer = CreateUIObject("LootTestFooter", parent);
        RectTransform rt = footer.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 10f);
        rt.sizeDelta = new Vector2(-28f, 34f);

        HorizontalLayoutGroup layout = footer.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = true;

        Text label = CreateText("RollLabel", footer.transform, "Roll Loot:", 13, FontStyle.Bold, TextAnchor.MiddleLeft);
        LayoutElement le = label.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 76f;

        HashSet<GunScriptableObject> seen = new HashSet<GunScriptableObject>();
        for (int i = 0; i < templates.Count; i++)
        {
            GunScriptableObject template = templates[i];
            if (template == null || !seen.Add(template))
            {
                continue;
            }

            CreateRowButton(footer.transform, $"+ Roll {template.Name}", 145f, new Color(0.24f, 0.36f, 0.54f, 1f), () =>
            {
                WeaponInstance rolled = WeaponInstance.RollLoot(template);
                GunSelector.PickupWeapon(rolled);
            });
        }
    }

    private GameObject CreateRowPanel(Transform parent, float height, Color color)
    {
        GameObject row = CreateUIObject("Row", parent);
        Image img = row.AddComponent<Image>();
        img.color = color;

        LayoutElement le = row.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;

        HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.padding = new RectOffset(8, 8, 4, 4);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        return row;
    }

    private static void CreateColorStrip(Transform parent, Color color)
    {
        GameObject strip = CreateUIObject("RarityStrip", parent);
        Image img = strip.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        LayoutElement le = strip.AddComponent<LayoutElement>();
        le.preferredWidth = 6f;
        le.minWidth = 6f;
    }

    private Text CreateRowText(Transform parent, string content, int fontSize)
    {
        Text text = CreateText("Label", parent, content, fontSize, FontStyle.Normal, TextAnchor.MiddleLeft);
        LayoutElement le = text.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        return text;
    }

    private void CreateRowButton(Transform parent, string label, float width, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = CreateUIObject($"Btn_{label}", parent);
        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        LayoutElement le = btnObj.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.minWidth = width;

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        Text txt = CreateText("Text", btnObj.transform, label, 12, FontStyle.Bold, TextAnchor.MiddleCenter);
        StretchFull(txt.rectTransform);
    }

    private GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 anchoredPos, Vector2 size, Color bgColor)
    {
        GameObject panel = CreateUIObject(name, parent);
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = panel.AddComponent<Image>();
        img.color = bgColor;
        return panel;
    }

    private Text CreateText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor align)
    {
        GameObject obj = CreateUIObject(name, parent);
        Text txt = obj.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.alignment = align;
        txt.color = Color.white;
        txt.raycastTarget = false;
        return txt;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name);
        obj.AddComponent<RectTransform>();
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void StretchFull(RectTransform rt, float padding = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null)
        {
            return;
        }

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }

    private void LoadUIResources()
    {
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null)
        {
            uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
        }

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        solidSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }
}
