
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine.SceneManagement;

public class BombermanGameUI : MonoBehaviour
{
    [Header("Game Reference")]
    [SerializeField] private BombermanGame game;

    [Header("Buttons")]
    [SerializeField] private Button restartButton;
    [SerializeField] private Button leaveButton;

    [Header("End Game Panel")]
    [SerializeField] private GameObject endGamePanel;
    [SerializeField] private TMP_Text resultText;

    private void Awake()
    {
        if (restartButton != null)
            restartButton.onClick.AddListener(RestartMatch);

        if (leaveButton != null)
            leaveButton.onClick.AddListener(LeaveGame);

        if (endGamePanel != null)
            endGamePanel.SetActive(false);
    }

    private void Update()
    {
        if (game == null)
            game = FindFirstObjectByType<BombermanGame>();

        // Only host sees Restart.
        if (restartButton != null)
        {
            bool isHost =
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsServer;

            restartButton.gameObject.SetActive(isHost);
        }

        if (game == null)
            return;

        if (endGamePanel != null)
            endGamePanel.SetActive(game.IsRoundOver);

        if (game.IsRoundOver && resultText != null)
            resultText.text = game.GetRoundResult();
    }

    public void RestartMatch()
    {
        if (game == null)
            return;

        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        game.RequestRestart();
    }

    public void LeaveGame()
    {
        if (SessionMenagers.Instance != null)
        {
            SessionMenagers.Instance.LeaveCurrentSessionAndReturnToMainMenu();
        }
        else
        {
            NetworkManager network = NetworkManager.Singleton;

            if (network != null && network.IsListening)
                network.Shutdown();

            SceneManager.LoadScene("MainMenu");
        }
    }

    private void OnDestroy()
    {
        if (restartButton != null)
            restartButton.onClick.RemoveListener(RestartMatch);

        if (leaveButton != null)
            leaveButton.onClick.RemoveListener(LeaveGame);
    }
}
