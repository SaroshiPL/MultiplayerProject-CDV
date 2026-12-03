
using System;
using UnityEngine;

public static class BombermanNicknameProfile
{
    private const string NicknameKey = "Playernickname";
    private static string _currentNickname;
    private static bool _initialized;

    public static string CurrentNickname => GetNickname();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        _currentNickname = null;
        _initialized = false;
    }

    public static string GetNickname()
    {
        if (_initialized)
            return _currentNickname;

        // Command-line override for local multiplayer testing.
        string commandLineNickname = GetCommandLineNickname();

        if (!string.IsNullOrWhiteSpace(commandLineNickname))
        {
            _currentNickname = CleanNickname(commandLineNickname);
        }
        else
        {
            _currentNickname = PlayerPrefs.GetString(
                NicknameKey,
                ""
            );
        }

        // Generate a default nickname if none exists.
        if (string.IsNullOrWhiteSpace(_currentNickname))
        {
            _currentNickname =
                "Player" + UnityEngine.Random.Range(1000, 9999);

            PlayerPrefs.SetString(
                NicknameKey,
                _currentNickname
            );

            PlayerPrefs.Save();
        }

        _initialized = true;

        return _currentNickname;
    }

    public static bool SetNickname(string nickname)
    {
        nickname = CleanNickname(nickname);

        if (string.IsNullOrWhiteSpace(nickname))
            return false;

        _currentNickname = nickname;
        _initialized = true;

        PlayerPrefs.SetString(
            NicknameKey,
            _currentNickname
        );

        PlayerPrefs.Save();

        return true;
    }

    private static string CleanNickname(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
            return "";

        nickname = nickname
            .Replace("\n", " ")
            .Replace("\r", " ")
            .Trim();

        if (nickname.Length > 16)
            nickname = nickname.Substring(0, 16);

        return nickname;
    }

    private static string GetCommandLineNickname()
    {
        string[] args = Environment.GetCommandLineArgs();

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(
                "-playerName=",
                StringComparison.OrdinalIgnoreCase))
            {
                return args[i].Substring("-playerName=".Length);
            }

            if (string.Equals(
                args[i],
                "-playerName",
                StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length)
                    return args[i + 1];
            }
        }

        return null;
    }
}
