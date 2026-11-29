
using UnityEngine;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine.SceneManagement;
using Unity.Netcode;

public class LobbyManager : MonoBehaviour
{
    [Header("Session Information")]
    public TMP_Text sessioninfo_TMP;

    [Header("Gameplay")]
    [SerializeField] private string gameSceneName = "Game";

    private bool gameStarting = false;

    private void Start()
    {
        GetSessionInfo();

        // Diagnostic information.
        if (NetworkManager.Singleton != null)
        {
            Debug.Log(
                $"[LobbyManager] NGO Listening: " +
                $"{NetworkManager.Singleton.IsListening}"
            );

            Debug.Log(
                $"[LobbyManager] NGO IsHost: " +
                $"{NetworkManager.Singleton.IsHost}"
            );
        }
    }

    // --------------------------------------------
    // SESSION INFORMATION
    // --------------------------------------------

    public void GetSessionInfo()
    {
        if (SessionMenagers.Instance == null)
        {
            Debug.LogError("SessionMenagers.Instance == NULL!");
            return;
        }

        if (SessionMenagers.Instance.CurrentSession == null)
        {
            Debug.LogError("CurrentSession == NULL!");
            return;
        }

        var session = SessionMenagers.Instance.CurrentSession;

        string sessionName = session.Name;
        string sessionCode = session.Code;

        if (sessioninfo_TMP != null)
        {
            sessioninfo_TMP.text =
                $"SESSION NAME: {sessionName}\n" +
                $"SESSION CODE: {sessionCode}";
        }
    }

    // --------------------------------------------
    // START GAME
    // --------------------------------------------

    public void StartSession()
    {
        if (gameStarting)
            return;

        if (SessionMenagers.Instance == null ||
            SessionMenagers.Instance.CurrentSession == null)
        {
            Debug.LogError("[LobbyManager] No active session!");
            return;
        }

        ISession session =
            SessionMenagers.Instance.CurrentSession;

        // Only the session host can start the game.
        if (!session.IsHost)
        {
            Debug.LogWarning(
                "[LobbyManager] Only the host can start the game!"
            );

            return;
        }

        NetworkManager network = NetworkManager.Singleton;

        if (network == null)
        {
            Debug.LogError(
                "[LobbyManager] NetworkManager not found!"
            );

            return;
        }

        // Make sure the NGO connection is already established.
        if (!network.IsListening)
        {
            Debug.LogError(
                "[LobbyManager] NGO is not connected!\n" +
                "Check your session network configuration."
            );

            return;
        }

        if (!network.IsHost)
        {
            Debug.LogError(
                "[LobbyManager] This player is not the NGO host!"
            );

            return;
        }

        // Network scene management must be enabled.
        if (!network.NetworkConfig.EnableSceneManagement ||
            network.SceneManager == null)
        {
            Debug.LogError(
                "[LobbyManager] Network Scene Management is disabled!"
            );

            return;
        }

        Debug.Log(
            $"[LobbyManager] Starting game: {gameSceneName}"
        );

        gameStarting = true;

        // Host loads the scene for everyone.
        SceneEventProgressStatus status =
            network.SceneManager.LoadScene(
                gameSceneName,
                LoadSceneMode.Single
            );

        if (status != SceneEventProgressStatus.Started)
        {
            gameStarting = false;

            Debug.LogError(
                $"[LobbyManager] Scene loading failed! Status: {status}"
            );
        }
    }

    // --------------------------------------------
    // LEAVE SESSION
    // --------------------------------------------

    public async void LeaveSession()
    {
        Debug.Log("Leaving session...");

        if (SessionMenagers.Instance == null)
        {
            Debug.LogError("SessionMenagers.Instance == NULL!");

            SceneManager.LoadScene("MainMenu");
            return;
        }

        ISession session =
            SessionMenagers.Instance.CurrentSession;

        if (session != null)
        {
            try
            {
                await session.LeaveAsync();

                Debug.Log("Successfully left session.");
            }
            catch (System.Exception e)
            {
                Debug.LogError(
                    $"Error while leaving session: {e}"
                );
            }
            finally
            {
                SessionMenagers.Instance.ClearSession();
            }
        }

        SceneManager.LoadScene("MainMenu");
    }
}
