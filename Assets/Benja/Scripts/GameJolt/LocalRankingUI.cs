using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LocalRankingUI : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text listText;
    [SerializeField] private Button timeButton;
    [SerializeField] private Button killsButton;
    [SerializeField] private ScoreTable table = ScoreTable.TiempoJugado;
    [Min(1)][SerializeField] private int limit = 10;

    private void Awake()
    {
        if (timeButton != null) timeButton.onClick.AddListener(() => Show(ScoreTable.TiempoJugado));
        if (killsButton != null) killsButton.onClick.AddListener(() => Show(ScoreTable.EnemigosDerrotados));
    }

    private void OnEnable() => Show(table);

    public void Show(ScoreTable newTable)
    {
        table = newTable;

        if (titleText != null)
            titleText.text = table == ScoreTable.TiempoJugado ? Loc.T("Tiempo jugado") : Loc.T("Enemigos derrotados");

        if (listText == null) return;

        GameJoltService service = GameJoltService.Instance;
        List<LocalRankingEntry> top = service != null ? service.GetLocalTop(table, limit) : new List<LocalRankingEntry>();

        if (top.Count == 0)
        {
            listText.text = Loc.T("Aún no hay partidas");
            return;
        }

        var sb = new StringBuilder();
        for (int i = 0; i < top.Count; i++)
        {
            LocalRankingEntry e = top[i];
            string value = table == ScoreTable.TiempoJugado
                ? GameJoltService.FormatTime(e.value)
                : $"{e.value} {Loc.T("enemigos")}";
            sb.AppendLine($"{i + 1}. {e.playerName} ({e.character}) - {value}   <size=70%>{e.date}</size>");
        }
        listText.text = sb.ToString();
    }
}
