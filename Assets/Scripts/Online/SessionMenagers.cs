using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using Unity.Netcode;

public class SessionMenagers : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private ISession subscribedSession;
    private NetworkManager monitoredNetworkManager;

    private bool gameplayMonitoring;
    private bool exitInProgress;
    public static SessionMenagers Instance { get; private set; }
    public string sessionID, sessionName, sessionCode;

    public ISession CurrentSession { get; private set; }
    public TMP_Text sessionError;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
    
    public void JoinSession(ISession session)
    {
        if (session == null)
        {
            Debug.LogError("JoinSession NULL!");
            return;
        }

        CurrentSession = session;
        SubscribeToSessionEvents(session);
        
        Debug.Log($"Joined Session!");
        Debug.Log($"Session ID: {CurrentSession.Id}");
        Debug.Log($"Session Name: {CurrentSession.Name}");

        sessionID = CurrentSession.Id;
        sessionName = CurrentSession.Name;
        sessionCode = CurrentSession.Code;
        
        SceneManager.LoadScene("Lobby");
    }
    
    private void SubscribeToSessionEvents(ISession session)
    {
        UnsubscribeFromSessionEvents();

        subscribedSession = session;

        subscribedSession.PlayerHasLeft += OnSessionPlayerHasLeft;
    }

    private void UnsubscribeFromSessionEvents()
    {
        if (subscribedSession != null)
        {
            subscribedSession.PlayerHasLeft -= OnSessionPlayerHasLeft;
            subscribedSession = null;
        }
    }
    
    private void OnSessionPlayerHasLeft(string playerId)
    {
        if (!gameplayMonitoring || exitInProgress)
            return;

        if (CurrentSession == null)
            return;

        if (!CurrentSession.IsHost)
            return;

        if (SceneManager.GetActiveScene().name != "Game")
            return;

        Debug.Log(
            $"[SessionMenagers] Player left: {playerId}"
        );

        Debug.Log(
            $"[SessionMenagers] Remaining players: " +
            $"{CurrentSession.PlayerCount}"
        );

        if (CurrentSession.PlayerCount <= 1)
        {
            Debug.Log(
                "[SessionMenagers] Host is the last player. Returning to MainMenu."
            );

            LeaveCurrentSessionAndReturnToMainMenu();
        }
    }
    
    public void BeginGameMonitoring()
    {
        gameplayMonitoring = true;

        NetworkManager network = NetworkManager.Singleton;

        if (network == null)
            return;

        if (monitoredNetworkManager == network)
            return;

        if (monitoredNetworkManager != null)
        {
            monitoredNetworkManager.OnClientDisconnectCallback -=
                OnNetworkClientDisconnected;
        }

        monitoredNetworkManager = network;

        monitoredNetworkManager.OnClientDisconnectCallback +=
            OnNetworkClientDisconnected;
    }

    private void OnNetworkClientDisconnected(ulong clientId)
    {
        if (!gameplayMonitoring || exitInProgress)
            return;

        if (monitoredNetworkManager == null)
            return;

        if (SceneManager.GetActiveScene().name != "Game")
            return;

        // HOST: check how many network clients remain.
        if (monitoredNetworkManager.IsServer)
        {
            int remainingPlayers =
                monitoredNetworkManager.ConnectedClientsIds.Count;

            Debug.Log(
                $"[SessionMenagers] Remaining NGO clients: {remainingPlayers}"
            );

            if (remainingPlayers <= 1)
            {
                LeaveCurrentSessionAndReturnToMainMenu();
            }
        }
        // CLIENT: host or server disconnected.
        else if (clientId == monitoredNetworkManager.LocalClientId)
        {
            Debug.LogWarning(
                "[SessionMenagers] Host disconnected. Returning to MainMenu."
            );

            LeaveCurrentSessionAndReturnToMainMenu();
        }
    }
    
    public async void LeaveCurrentSessionAndReturnToMainMenu()
    {
        if (exitInProgress)
            return;

        exitInProgress = true;
        gameplayMonitoring = false;

        ISession session = CurrentSession;
        NetworkManager network = NetworkManager.Singleton;

        try
        {
            // Leave Unity Multiplayer Services session.
            if (session != null)
            {
                await session.LeaveAsync();

                Debug.Log(
                    "[SessionMenagers] Successfully left session."
                );
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning(
                "[SessionMenagers] Session leave error: " + e
            );
        }
        finally
        {
            UnsubscribeFromSessionEvents();

            if (network != null)
            {
                network.OnClientDisconnectCallback -=
                    OnNetworkClientDisconnected;

                // Shut down NGO locally.
                if (network.IsListening)
                    network.Shutdown();
            }

            monitoredNetworkManager = null;

            CurrentSession = null;
            sessionID = null;
            sessionName = null;
            sessionCode = null;

            Debug.Log(
                "[SessionMenagers] Returning to MainMenu."
            );

            SceneManager.LoadScene(mainMenuSceneName);

            exitInProgress = false;
        }
    }
    
    public void WriteData(ISession session)
    {
        Debug.Log(session);
    }
    
    public void ErrorMessage(SessionException sExepction)
    {
        Debug.Log(sExepction.Error);
        sessionError.text = $"There was a problem logging into the session! /n Error: {sExepction.Error}";
    }
    
    public void ClearSession()
    {
        CurrentSession = null;
        UnsubscribeFromSessionEvents();

        gameplayMonitoring = false;

        if (monitoredNetworkManager != null)
        {
            monitoredNetworkManager.OnClientDisconnectCallback -=
                OnNetworkClientDisconnected;

            monitoredNetworkManager = null;
        }
    }
}