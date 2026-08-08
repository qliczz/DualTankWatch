using Dalamud.Game.ClientState.Statuses;

namespace DualTankWatch;

internal static class DefensiveStatusDetector
{
    // Stable, commonly used defensive status IDs. Keyword matching below covers new
    // statuses and healer-applied mitigation without pretending to calculate a total.
    private static readonly HashSet<uint> KnownDefensiveStatuses =
    [
        74, 77, 80, 82, 83,       // Paladin / legacy role defensives
        87, 89, 409, 735,         // Warrior defensives / Holmgang
        746, 747, 810, 811,       // Dark Knight defensives / invulnerability
        1178, 1894, 3255,
        1174, 1175, 1176, 1191,   // role / targeted mitigation
        1457, 1832, 1834, 1839,   // party / Gunbreaker defensives
        1836,
        1856, 2678, 2679, 2680,
        2682, 2683, 2684, 2707,
        2708, 2717, 3838,
    ];

    private static readonly string[] DefensiveKeywords =
    [
        "damage taken is reduced",
        "reduces damage taken",
        "creates a barrier",
        "absorbs damage",
        "nullifying damage",
        "impervious to most attacks",
        "cannot reduce your hp to less than 1",
        "will not reduce hp below 1",
        "unable to be ko'd",
        "伤害减轻",
        "伤害降低",
        "抵消一定伤害",
        "防护罩",
        "生命值不会降低到1以下",
        "不会陷入无法战斗状态",
        "大部分攻击无效",
        "无敌",
        "被ダメージを軽減",
        "ダメージを軽減",
        "バリアを張る",
        "hpが1より減ることがない",
        "戦闘不能にならない",
        "無敵",
        "erlittenen schaden",
        "barriere",
        "dégâts subis",
        "barrière",
    ];

    public static bool IsDefensive(IStatus status)
    {
        if (KnownDefensiveStatuses.Contains(status.StatusId))
            return true;

        if (!status.GameData.TryGetValue(out var data))
            return false;

        return ContainsDefensiveKeyword(data.Description.ToString());
    }

    internal static bool ContainsDefensiveKeyword(string description)
        => !string.IsNullOrWhiteSpace(description)
           && DefensiveKeywords.Any(keyword =>
               description.Contains(keyword, StringComparison.OrdinalIgnoreCase));
}
