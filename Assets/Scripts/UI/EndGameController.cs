// Assets/Scripts/UI/EndGameController.cs
// Neon Strike — END GAME
// Shows the victory/defeat screen when GameManager enters PostGame. Reads the
// winning team vs the local hero's team and themes the panel accordingly.
using UnityEngine;
using TMPro;

public class EndGameController : MonoBehaviour
{
    [Header("UI")]
    public GameObject panel;
    public TMP_Text resultText;
    public TMP_Text subtitleText;

    private bool shown;

    void Update()
    {
        if (shown || GameManager.Instance == null) return;
        if (GameManager.Instance.State != GameState.PostGame) return;

        shown = true;
        var local = HUDUtil.LocalHero();
        NeonTeam winner = (NeonTeam)GameManager.Instance.winningTeam.Value;
        bool victory = local != null && local.Team == winner;

        if (panel != null) panel.SetActive(true);
        if (resultText != null)
        {
            resultText.text = victory ? "VICTORY" : "DEFEAT";
            resultText.color = victory ? NeonPalette.AcidGreen : NeonPalette.NeonPink;
        }
        if (subtitleText != null)
            subtitleText.text = winner == NeonTeam.Strip
                ? "The Mainframe stands. The Strip endures."
                : "The Signal Tower holds. The Architecture prevails.";
    }
}
