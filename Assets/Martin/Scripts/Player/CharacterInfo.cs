using UnityEngine;

[CreateAssetMenu(menuName = "Characters/Character Data")]
public class CharacterInfo : ScriptableObject
{

    public CharacterData data;

    [TextArea]
    public string description;
    public Sprite portrait;
    public GameObject prefab;

    [Header("Dialogue")]
    [Tooltip("Expression sprites used when a dialogue line has Is Player on.")]
    public DialogueCharacter dialogueCharacter;


    [Header("Stats value")]
    public int hp;
    public int stamina;
    public int mana;
    public int physicalDamage;
    public int magicalDamage;
}
