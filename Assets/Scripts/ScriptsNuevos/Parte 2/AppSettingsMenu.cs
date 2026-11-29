#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Menú del Editor para borrar los ajustes guardados y probar el "primer inicio" real.</summary>
public static class AppSettingsMenu
{
    [MenuItem("Tools/MIDI Soundboard/Borrar ajustes guardados (primer inicio)")]
    private static void ResetSettings()
    {
        AppSettings.ResetAll();
        Debug.Log("[AppSettings] Ajustes borrados: " + AppSettings.SettingsFilePath);
    }

    [MenuItem("Tools/MIDI Soundboard/Abrir carpeta de datos")]
    private static void OpenFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);
}
#endif
