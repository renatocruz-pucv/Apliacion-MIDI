#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

/// <summary>
/// Al exportar/compilar para Android pone android:allowBackup="false" en el manifest.
/// Así, al desinstalar e instalar la app NO se restauran ajustes viejos (app_settings.json,
/// bancos personalizados) desde el respaldo automático de Google.
/// Va dentro de una carpeta "Editor".
/// </summary>
public class AndroidDisableBackup : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        // 'path' es la carpeta unityLibrary; el manifest final de la app está en ../launcher
        string[] candidates =
        {
            Path.Combine(path, "src/main/AndroidManifest.xml"),
            Path.GetFullPath(Path.Combine(path, "../launcher/src/main/AndroidManifest.xml")),
        };

        foreach (string manifest in candidates)
        {
            try
            {
                if (!File.Exists(manifest)) continue;
                string xml = File.ReadAllText(manifest);
                if (!xml.Contains("<application") || xml.Contains("android:allowBackup=")) 
                {
                    xml = System.Text.RegularExpressions.Regex.Replace(xml, "android:allowBackup=\"[^\"]*\"", "android:allowBackup=\"false\"");
                }
                else
                {
                    xml = xml.Replace("<application", "<application android:allowBackup=\"false\"");
                }
                File.WriteAllText(manifest, xml);
                Debug.Log("[AndroidDisableBackup] allowBackup=false en " + manifest);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AndroidDisableBackup] No se pudo editar " + manifest + ": " + e.Message);
            }
        }
    }
}
#endif
