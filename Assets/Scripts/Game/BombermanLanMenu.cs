using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

public class BombermanLanMenu : MonoBehaviour
{
    [Header("Network")]
    [SerializeField] private NetworkManager networkManager;

    [Header("Connection")]
    [SerializeField] private string hostAddress = "127.0.0.1";
    [SerializeField] private ushort port = 7777;

    private string status = "Not connected";

    private void Awake()
    {
        if (networkManager == null)
            networkManager = FindFirstObjectByType<NetworkManager>();
    }

    private void OnEnable()
    {
        if (networkManager == null)
            return;

        networkManager.OnClientConnectedCallback += OnClientConnected;
        networkManager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    private void OnDisable()
    {
        if (networkManager == null)
            return;

        networkManager.OnClientConnectedCallback -= OnClientConnected;
        networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }

    private UnityTransport GetTransport()
    {
        if (networkManager == null)
            return null;

        return networkManager.GetComponent<UnityTransport>();
    }

    public void StartHost()
    {
        UnityTransport transport = GetTransport();

        if (transport == null)
        {
            status = "Unity Transport component missing!";
            return;
        }

        transport.UseEncryption = false;

        transport.SetConnectionData(
            "127.0.0.1",
            port,
            "0.0.0.0"
        );

        bool started = networkManager.StartHost();

        status = started
            ? "Starting host..."
            : "Failed to start host!";
    }

    public void JoinGame()
    {
        UnityTransport transport = GetTransport();

        if (transport == null)
        {
            status = "Unity Transport component missing!";
            return;
        }

        transport.UseEncryption = false;

        transport.SetConnectionData(
            hostAddress.Trim(),
            port
        );

        bool started = networkManager.StartClient();

        status = started
            ? "Connecting to host..."
            : "Failed to start client!";
    }

    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"[LAN] Client connected! ID: {clientId}");

        if (networkManager.IsServer)
        {
            int count = networkManager.ConnectedClientsIds.Count;

            status = $"Player connected! Total: {count}";

            Debug.Log($"[LAN] Total connected players: {count}");
        }

        if (clientId == networkManager.LocalClientId)
        {
            status = "Connected successfully!";
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        Debug.Log($"[LAN] Client disconnected! ID: {clientId}");

        if (clientId == networkManager.LocalClientId)
        {
            status = "Disconnected from server.";
        }

        if (networkManager.IsServer)
        {
            int count = networkManager.ConnectedClientsIds.Count;

            Debug.Log($"[LAN] Remaining players: {count}");
        }
    }

    private void OnGUI()
    {
        if (networkManager == null)
        {
            GUI.Label(
                new Rect(15, 15, 350, 30),
                "NetworkManager not found!"
            );

            return;
        }

        GUILayout.BeginArea(
            new Rect(15, 15, 300, 260),
            GUI.skin.box
        );

        GUILayout.Label("BOMB IT - LAN MULTIPLAYER");

        GUILayout.Space(10);

        if (!networkManager.IsListening)
        {
            GUILayout.Label("Host IP Address:");

            hostAddress = GUILayout.TextField(hostAddress);

            GUILayout.Space(10);

            if (GUILayout.Button("HOST GAME"))
                StartHost();

            if (GUILayout.Button("JOIN GAME"))
                JoinGame();
        }
        else
        {
            GUILayout.Label(
                networkManager.IsHost
                    ? "HOST"
                    : "CLIENT"
            );

            if (networkManager.IsServer)
            {
                GUILayout.Label(
                    "Connected players: " +
                    networkManager.ConnectedClientsIds.Count
                );
            }
            else
            {
                GUILayout.Label(
                    "Connected to host (player count available on host)"
                );
            }

            if (GUILayout.Button("DISCONNECT"))
                networkManager.Shutdown();
        }

        GUILayout.Space(10);
        GUILayout.Label("Status: " + status);

        GUILayout.EndArea();
    }
}