using TMPro;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Online
{
    public class SessionMenagers : MonoBehaviour
    {
        [Header("Scene Settings")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private ISession _subscribedSession;
        private NetworkManager _monitoredNetworkManager;

        private bool _gameplayMonitoring;
        private bool _exitInProgress;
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
            _subscribedSession = session;
            _subscribedSession.PlayerHasLeft += OnSessionPlayerHasLeft;
        }

        private void UnsubscribeFromSessionEvents()
        {
            if (_subscribedSession != null)
            {
                _subscribedSession.PlayerHasLeft -= OnSessionPlayerHasLeft;
                _subscribedSession = null;
            }
        }
    
        private void OnSessionPlayerHasLeft(string playerId)
        {
            if (!_gameplayMonitoring || _exitInProgress)
                return;

            if (CurrentSession == null)
                return;

            if (!CurrentSession.IsHost)
                return;

            if (SceneManager.GetActiveScene().name != "Game")
                return;

            Debug.Log($"[SessionMenagers] Player left: {playerId}");

            Debug.Log($"[SessionMenagers] Remaining players: " + $"{CurrentSession.PlayerCount}");

            if (CurrentSession.PlayerCount <= 1)
            {
                Debug.Log("[SessionMenagers] Host is the last player. Returning to MainMenu.");

                LeaveCurrentSessionAndReturnToMainMenu();
            }
        }
    
        public void BeginGameMonitoring()
        {
            _gameplayMonitoring = true;

            NetworkManager network = NetworkManager.Singleton;

            if (network == null)
                return;

            if (_monitoredNetworkManager == network)
                return;

            if (_monitoredNetworkManager != null)
            {
                _monitoredNetworkManager.OnClientDisconnectCallback -= OnNetworkClientDisconnected;
            }

            _monitoredNetworkManager = network;

            _monitoredNetworkManager.OnClientDisconnectCallback += OnNetworkClientDisconnected;
        }

        private void OnNetworkClientDisconnected(ulong clientId)
        {
            if (!_gameplayMonitoring || _exitInProgress)
                return;

            if (_monitoredNetworkManager == null)
                return;

            if (SceneManager.GetActiveScene().name != "Game")
                return;

            if (_monitoredNetworkManager.IsServer)
            {
                int remainingPlayers = _monitoredNetworkManager.ConnectedClientsIds.Count;
                Debug.Log($"[SessionMenagers] Remaining NGO clients: {remainingPlayers}");
                if (remainingPlayers <= 1)
                {
                    LeaveCurrentSessionAndReturnToMainMenu();
                }
            }
            else if (clientId == _monitoredNetworkManager.LocalClientId)
            {
                Debug.LogWarning("[SessionMenagers] Host disconnected. Returning to MainMenu.");
                LeaveCurrentSessionAndReturnToMainMenu();
            }
        }
    
        public async void LeaveCurrentSessionAndReturnToMainMenu()
        {
            if (_exitInProgress)
                return;
        
            _exitInProgress = true;
            _gameplayMonitoring = false;
            ISession session = CurrentSession;
            NetworkManager network = NetworkManager.Singleton;

            try
            {
                if (session != null)
                {
                    await session.LeaveAsync();

                    Debug.Log("[SessionMenagers] Successfully left session.");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[SessionMenagers] Session leave error: " + e);
            }
            finally
            {
                UnsubscribeFromSessionEvents();
                if (network != null)
                {
                    network.OnClientDisconnectCallback -= OnNetworkClientDisconnected;
                    if (network.IsListening)
                        network.Shutdown();
                }

                _monitoredNetworkManager = null;
                CurrentSession = null;
                sessionID = null;
                sessionName = null;
                sessionCode = null;
                Debug.Log("[SessionMenagers] Returning to MainMenu.");
                SceneManager.LoadScene(mainMenuSceneName);
                _exitInProgress = false;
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
            _gameplayMonitoring = false;
            if (_monitoredNetworkManager != null)
            {
                _monitoredNetworkManager.OnClientDisconnectCallback -= OnNetworkClientDisconnected;
                _monitoredNetworkManager = null;
            }
        }
    }
}