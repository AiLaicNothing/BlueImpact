using UnityEngine;

public enum StatsType
{
    Health,
    Stamina,
    Mana,
    Physical_Damage,
    Magical_Damage
}

// Nombres en español para mostrar en la UI (no cambia el enum ni el guardado).
public static class StatsTypeNames
{
    public static string ToDisplayName(this StatsType type)
    {
        switch (type)
        {
            case StatsType.Health: return "Vida";
            case StatsType.Stamina: return "Resistencia";
            case StatsType.Mana: return "Man\u00e1";
            case StatsType.Physical_Damage: return "Da\u00f1o F\u00edsico";
            case StatsType.Magical_Damage: return "Da\u00f1o M\u00e1gico";
            default: return type.ToString();
        }
    }
}
