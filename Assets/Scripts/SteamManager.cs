
using UnityEngine;
using Steamworks;

[DisallowMultipleComponent]
public class SteamManager : MonoBehaviour
{
    public static SteamManager Instance { get; private set; }
    public static bool Initialized => Instance != null && Instance._isInitialized;

    public bool IsInitialized => _isInitialized;
    private bool _isInitialized = false;
    public CSteamID SteamId
    {
        get
        {
            if (!_isInitialized)
                return CSteamID.Nil;

            return SteamUser.GetSteamID();
        }
    }
    public string SteamUsername
    {
        get
        {
            if (!_isInitialized)
                return "Steam not initialized";

            return SteamFriends.GetPersonaName();
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Application.runInBackground = true;
#if !UNITY_EDITOR
        try
        {
            if (SteamAPI.RestartAppIfNecessary(
                new AppId_t(TestAppId)))
            {
                Debug.Log(
                    "[SteamManager] Restarting through Steam..."
                );

                Application.Quit();
                return;
            }
        }
        catch (System.DllNotFoundException e)
        {
            Debug.LogError(
                "[SteamManager] Could not load Steam API DLL!\n" + e
            );

            return;
        }
#endif

        if (!Packsize.Test())
        {
            Debug.LogError("[SteamManager] Packsize test failed!");
        }

        if (!DllCheck.Test())
        {
            Debug.LogError("[SteamManager] Steam DLL version check failed!");
        }
        try
        {
            _isInitialized = SteamAPI.Init();
        }
        catch (System.DllNotFoundException e)
        {
            Debug.LogError("[SteamManager] Steam API DLL not found!\n" + e);

            _isInitialized = false;
            return;
        }

        if (!_isInitialized)
        {
            Debug.LogError("[SteamManager] SteamAPI.Init() failed!\n" + "Make sure Steam is running and steam_appid.txt " + "contains 480.");
            return;
        }

        Debug.Log("[SteamManager] Steam initialized successfully!");

        Debug.Log("[SteamManager] Username: " + SteamUsername);

        Debug.Log("[SteamManager] Steam ID: " + SteamId);
    }

    private void Update()
    {
        if (!_isInitialized)
            return;
        SteamAPI.RunCallbacks();
    }
    
    private void OnDestroy()
    {
        if (Instance != this)
            return;

        if (_isInitialized)
        {
            SteamAPI.Shutdown();
            Debug.Log("[SteamManager] Steam shut down successfully.");
        }

        _isInitialized = false;
        Instance = null;
    }
}
