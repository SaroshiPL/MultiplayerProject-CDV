using UnityEngine;
using TMPro;
using Unity.Services.Core;
using Unity.Services.Authentication;

public class BombermanNicknameUI : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_InputField nicknameInput;
    [SerializeField] private TMP_Text statusText;

    private bool saving;

    private async void Start()
    {
        if (nicknameInput == null)
            return;

        nicknameInput.characterLimit = 16;

        nicknameInput.SetTextWithoutNotify(
            BombermanNicknameProfile.GetNickname()
        );

        // Initialize Unity Services.
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            // Ensure the player is authenticated.
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            Debug.Log(
                "[NicknameUI] Authentication ready: " +
                AuthenticationService.Instance.PlayerId
            );
        }
        catch (System.Exception e)
        {
            Debug.LogError(
                "[NicknameUI] Authentication initialization failed: " + e
            );

            SetStatus("Authentication error!");
        }
    }

    public async void SaveNickname()
    {
        if (saving || nicknameInput == null)
            return;

        string nickname = nicknameInput.text.Trim();

        if (string.IsNullOrWhiteSpace(nickname))
        {
            SetStatus("Nickname cannot be empty!");
            return;
        }

        if (nickname.Length > 16)
        {
            SetStatus("Maximum 16 characters!");
            return;
        }

        // Unity Authentication player names cannot contain whitespace.
        foreach (char character in nickname)
        {
            if (char.IsWhiteSpace(character))
            {
                SetStatus("Spaces are not allowed!");
                return;
            }
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            SetStatus("Not authenticated!");
            return;
        }

        saving = true;

        try
        {
            // Save locally.
            BombermanNicknameProfile.SetNickname(nickname);

            // Update Unity Authentication player name.
            string updatedName =
                await AuthenticationService.Instance
                    .UpdatePlayerNameAsync(nickname);

            Debug.Log(
                "[NicknameUI] Player name updated: " + updatedName
            );

            SetStatus("Nickname saved: " + updatedName);
        }
        catch (System.Exception e)
        {
            Debug.LogError(
                "[NicknameUI] Nickname update failed: " + e
            );

            SetStatus("Failed to update nickname!");
        }
        finally
        {
            saving = false;
        }
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}
