using UnityEngine;

public enum WeaponRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
    Epic = 3,
    Legendary = 4
}

public static class WeaponRarityUtility
{
    public static Color GetColor(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Common:
                return new Color(0.78f, 0.80f, 0.84f, 1f);
            case WeaponRarity.Uncommon:
                return new Color(0.30f, 0.85f, 0.42f, 1f);
            case WeaponRarity.Rare:
                return new Color(0.25f, 0.62f, 1.00f, 1f);
            case WeaponRarity.Epic:
                return new Color(0.72f, 0.35f, 0.96f, 1f);
            case WeaponRarity.Legendary:
                return new Color(1.00f, 0.65f, 0.12f, 1f);
            default:
                return Color.white;
        }
    }

    public static string GetHexColor(WeaponRarity rarity)
    {
        return ColorUtility.ToHtmlStringRGB(GetColor(rarity));
    }

    public static WeaponRarity RollRandomRarity()
    {
        float roll = Random.value;
        if (roll < 0.40f) return WeaponRarity.Common;
        if (roll < 0.68f) return WeaponRarity.Uncommon;
        if (roll < 0.86f) return WeaponRarity.Rare;
        if (roll < 0.96f) return WeaponRarity.Epic;
        return WeaponRarity.Legendary;
    }

    public static void GetStatRollRanges(
        WeaponRarity rarity,
        out float minDamageMult,
        out float maxDamageMult,
        out float minFireRateMult,
        out float maxFireRateMult,
        out int maxBonusMag)
    {
        switch (rarity)
        {
            case WeaponRarity.Uncommon:
                minDamageMult = 1.10f; maxDamageMult = 1.22f;
                minFireRateMult = 0.92f; maxFireRateMult = 1.00f;
                maxBonusMag = 2;
                break;
            case WeaponRarity.Rare:
                minDamageMult = 1.25f; maxDamageMult = 1.42f;
                minFireRateMult = 0.85f; maxFireRateMult = 0.95f;
                maxBonusMag = 4;
                break;
            case WeaponRarity.Epic:
                minDamageMult = 1.45f; maxDamageMult = 1.68f;
                minFireRateMult = 0.78f; maxFireRateMult = 0.90f;
                maxBonusMag = 6;
                break;
            case WeaponRarity.Legendary:
                minDamageMult = 1.72f; maxDamageMult = 2.05f;
                minFireRateMult = 0.70f; maxFireRateMult = 0.84f;
                maxBonusMag = 10;
                break;
            case WeaponRarity.Common:
            default:
                minDamageMult = 0.95f; maxDamageMult = 1.08f;
                minFireRateMult = 0.96f; maxFireRateMult = 1.04f;
                maxBonusMag = 1;
                break;
        }
    }
}
