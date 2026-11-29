
using UnityEngine;
using Steamworks;

[DisallowMultipleComponent]
public class SteamManager : MonoBehaviour
{
    // Shared Steam test App ID: Spacewar.
    private const uint TestAppId = 480;

    public static SteamManager Instance { get; private set; }

    public static bool Initialized =>
        Instance != null && Instance.isInitialized;

    public bool IsInitialized => isInitialized;

    private bool isInitialized = false;

    // Current Steam user's ID.
    public CSteamID SteamId
    {
        get
        {
            if (!isInitialized)
                return CSteamID.Nil;

            return SteamUser.GetSteamID();
        }
    }

    // Current Steam username.
    public string SteamUsername
    {
        get
        {
            if (!isInitialized)
                return "Steam not initialized";

            return SteamFriends.GetPersonaName();
        }
    }

    // --------------------------------------------
    // RESET STATIC DATA
    // --------------------------------------------

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    // --------------------------------------------
    // INITIALIZATION
    // --------------------------------------------

    private void Awake()
    {
        // Prevent multiple SteamManagers.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        Application.runInBackground = true;

        // In standalone builds, attempt to launch through Steam.
        // In the Editor, use steam_appid.txt instead.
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

        // Check Steamworks.NET installation.
        if (!Packsize.Test())
        {
            Debug.LogError(
                "[SteamManager] Packsize test failed!"
            );
        }

        if (!DllCheck.Test())
        {
            Debug.LogError(
                "[SteamManager] Steam DLL version check failed!"
            );
        }

        // Initialize Steam API.
        try
        {
            isInitialized = SteamAPI.Init();
        }
        catch (System.DllNotFoundException e)
        {
            Debug.LogError(
                "[SteamManager] Steam API DLL not found!\n" + e
            );

            isInitialized = false;
            return;
        }

        if (!isInitialized)
        {
            Debug.LogError(
                "[SteamManager] SteamAPI.Init() failed!\n" +
                "Make sure Steam is running and steam_appid.txt " +
                "contains 480."
            );

            return;
        }

        Debug.Log("[SteamManager] Steam initialized successfully!");

        Debug.Log(
            "[SteamManager] Username: " + SteamUsername
        );

        Debug.Log(
            "[SteamManager] Steam ID: " + SteamId
        );
    }

    // --------------------------------------------
    // STEAM CALLBACKS
    // --------------------------------------------

    private void Update()
    {
        if (!isInitialized)
            return;

        // Processes Steam events and callbacks.
        SteamAPI.RunCallbacks();
    }

    // --------------------------------------------
    // SHUTDOWN
    // --------------------------------------------

    private void OnDestroy()
    {
        // Only the original instance can shut down Steam.
        if (Instance != this)
            return;

        if (isInitialized)
        {
            SteamAPI.Shutdown();

            Debug.Log(
                "[SteamManager] Steam shut down successfully."
            );
        }

        isInitialized = false;
        Instance = null;
    }
}
