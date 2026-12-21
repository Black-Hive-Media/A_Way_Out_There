using UnityEngine;

/// <summary>Reads and writes one player's PlayerSettings file through ISaveStorage (HUD mode, Ship AI tone).</summary>
public static class PlayerSettingsStore
{
    public static PlayerSettings Load(SaveService saves, int playerIndex)
    {
        string name = PlayerSettings.FileNameFor(playerIndex);
        string text = saves?.Storage.ReadSettings(name);
        if (string.IsNullOrEmpty(text))
            return new PlayerSettings();
        try
        {
            return JsonUtility.FromJson<PlayerSettings>(text) ?? new PlayerSettings();
        }
        catch (System.ArgumentException e)
        {
            Debug.LogWarning($"[Settings] '{name}' couldn't be read, using defaults: {e.Message}");
            return new PlayerSettings();
        }
    }

    /// <summary>Loads the file, lets `change` edit it, and writes it back.</summary>
    public static void Update(SaveService saves, int playerIndex, System.Action<PlayerSettings> change)
    {
        if (saves == null)
            return;
        PlayerSettings settings = Load(saves, playerIndex);
        change(settings);
        string name = PlayerSettings.FileNameFor(playerIndex);
        try
        {
            saves.Storage.WriteSettings(name, JsonUtility.ToJson(settings, true));
        }
        catch (System.IO.IOException e)
        {
            Debug.LogWarning($"[Settings] Couldn't save '{name}': {e.Message}");
        }
    }
}
