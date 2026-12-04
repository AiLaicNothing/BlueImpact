using System;
using System.Collections.Generic;
using UnityEngine;

// Reactions a line can ask for. Add new ones at the END of the list
// (adding in the middle shifts the values already saved in assets).
public enum DialogueExpression
{
    Default,
    Happy,
    Sad,
    Angry,
    Surprised,
    Scared,
    Hurt,
    Thinking,
    Embarrassed,
    Determined,
    Coughing
}

[Serializable]
public class ExpressionSprite
{
    public DialogueExpression expression;
    public Sprite sprite;
}

// Portraits of one character for dialogues (Create > World/Dialogue Character).
// Players: assign it in the CharacterInfo (Dialogue Character field).
// NPCs: drag it into the line's Speaker field.
[CreateAssetMenu(fileName = "DialogueCharacter", menuName = "World/Dialogue Character")]
public class DialogueCharacter : ScriptableObject
{
    [Tooltip("Name shown in the panel. For players, empty = use CharacterData.characterName.")]
    public string displayName;

    [Tooltip("Used when a line asks for an expression this character doesn't have.")]
    public Sprite defaultPortrait;

    public List<ExpressionSprite> expressions = new();

    // Requested expression > default portrait. Null if nothing is set.
    public Sprite GetPortrait(DialogueExpression expression)
    {
        if (expression != DialogueExpression.Default && expressions != null)
        {
            foreach (ExpressionSprite e in expressions)
            {
                if (e != null && e.expression == expression && e.sprite != null) return e.sprite;
            }
        }

        return defaultPortrait;
    }
}
