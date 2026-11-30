using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Video;

public abstract class Skill : ScriptableObject
{
    [Header("Info")]
    public string skillId;
    public Sprite skillSprite;

    public string skillName;

    [Header("Info UI (panel de Skills)")]
    [TextArea(3, 8)] public string description;   // texto que se muestra en el panel
    public VideoClip previewVideo;                // video corto de la habilidad (opcional)

    //public CharacterType ownerCharacter;

    [Header("Cost")]
    public StatType resourceType;
    public StatsType statsType;
    public int cost;

    [Header("Casting")]
    public float castTime;
    public float cooldown;
    public float actionTime;
    public bool haveProjection;
    public bool longCasting;
    [Header("Animation")]
    public string castAnimation;
    public string actionAnimation;

    [Header("Audio")]
    public AudioClip castSound;
    public AudioClip actionSound;

    public abstract void ExecuteSkill(PlayerControl player, Vector3 targetPoint, Vector3 lockTargetPos);

    // ==================== NUEVOS: DAÑO Y ESCALADO ====================

    /// <summary>
    /// Retorna el daño base de la skill (override en subclases)
    /// </summary>
    public virtual int GetBaseDamage() => 0;

    /// <summary>
    /// Retorna el escalado de daño físico en formato string (ej: "120%")
    /// </summary>
    public virtual string GetPhysicalScaling() => "";

    /// <summary>
    /// Retorna el escalado de daño mágico en formato string (ej: "90%")
    /// </summary>
    public virtual string GetMagicScaling() => "";

    /// <summary>
    /// Retorna la descripción detallada del daño (override para skills complejas)
    /// </summary>
    public virtual string GetDamageDescription()
    {
        string description = "";

        // Daño actual segun los stats del jugador (mismo calculo que usan los proyectiles y hitboxes)
        var hits = GetHitDataEntries();
        if (hits.Count > 0 && CharacterStatsManager.Instance != null)
        {
            foreach (var entry in hits)
            {
                int dmg = Mathf.FloorToInt(GetCurrentDamage(entry.Value) + 0.5f);   // .5 hacia arriba, igual que EnemyBase
                string label = hits.Count > 1 ? $"Daño ({entry.Key})" : "Daño";
                description += $"<b>{label}:</b> {dmg}\n";
            }
        }
        else if (GetBaseDamage() > 0)
        {
            description += $"<b>Daño:</b> {GetBaseDamage()}\n";
        }

        string physicalScaling = GetPhysicalScaling();
        string magicScaling = GetMagicScaling();

        if (!string.IsNullOrEmpty(physicalScaling) && physicalScaling != "0%")
            description += $"<b>Escalado Físico:</b> {physicalScaling}\n";

        if (!string.IsNullOrEmpty(magicScaling) && magicScaling != "0%")
            description += $"<b>Escalado Mágico:</b> {magicScaling}\n";

        return description;
    }

    // ==================== DAÑO ACTUAL ====================

    /// <summary>
    /// Daño real de un golpe con los stats actuales: Fisico * physicalScale + Magico * magicalScale.
    /// </summary>
    public static float GetCurrentDamage(HitData hit)
    {
        var stats = CharacterStatsManager.Instance;
        if (hit == null || stats == null) return 0f;

        return stats.GetCurrentStat(StatsType.Physical_Damage) * hit.physicalScale
             + stats.GetCurrentStat(StatsType.Magical_Damage) * hit.magicalScale;
    }

    private static readonly Dictionary<System.Type, FieldInfo[]> hitFieldCache = new Dictionary<System.Type, FieldInfo[]>();

    /// <summary>
    /// Busca automaticamente los campos HitData de la skill (hitData, finalHit, etc.).
    /// Asi no hay que tocar cada script de skill.
    /// </summary>
    public List<KeyValuePair<string, HitData>> GetHitDataEntries()
    {
        var type = GetType();
        if (!hitFieldCache.TryGetValue(type, out var fields))
        {
            var found = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(Skill); t = t.BaseType)
            {
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (f.FieldType == typeof(HitData) || typeof(IEnumerable<HitData>).IsAssignableFrom(f.FieldType)) found.Add(f);
            }
            fields = found.ToArray();
            hitFieldCache[type] = fields;
        }

        var result = new List<KeyValuePair<string, HitData>>();
        foreach (var f in fields)
        {
            object value = f.GetValue(this);
            if (value is HitData h)
            {
                result.Add(new KeyValuePair<string, HitData>(Nicify(f.Name), h));
            }
            else if (value is IEnumerable<HitData> list)
            {
                int n = 1;
                foreach (var item in list)
                    if (item != null) result.Add(new KeyValuePair<string, HitData>($"{Nicify(f.Name)} {n++}", item));
            }
        }
        return result;
    }

    private static string Nicify(string field)
    {
        if (string.IsNullOrEmpty(field)) return field;
        var sb = new System.Text.StringBuilder();
        sb.Append(char.ToUpper(field[0]));
        for (int i = 1; i < field.Length; i++)
        {
            if (char.IsUpper(field[i])) sb.Append(' ');
            sb.Append(field[i]);
        }
        return sb.ToString();
    }

    public virtual void CreateProjection(PlayerControl player) { return; }
    public virtual void UpdateProjectionPosition(PlayerControl player, Vector3 targetPoint, Vector3 lockTargetPos) { return; }
    public virtual void DestroyProjectionObject() { return; }
}