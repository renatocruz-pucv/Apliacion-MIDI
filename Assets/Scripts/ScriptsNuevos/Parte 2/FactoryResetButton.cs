using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Restablece la app a valores de fábrica: borra ajustes guardados (volúmenes, tema, loops,
/// tempo, tutoriales vistos) y, si se quiere, los bancos creados con sus audios. Luego recarga
/// la escena, así todo arranca como en la primera instalación y vuelve a salir el tutorial.
/// Va en un Button (ej. en la pantalla de créditos/ajustes). Opcional: un panel de confirmación
/// con botones Sí / No para evitar toques por error.
/// </summary>
[RequireComponent(typeof(Button))]
public class FactoryResetButton : MonoBehaviour
{
    [Tooltip("Panel de confirmación (opcional). Si se deja vacío, borra al tocar.")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private Button confirmYes;
    [SerializeField] private Button confirmNo;

    [Tooltip("Borrar también los bancos propios y sus audios importados.")]
    [SerializeField] private bool deleteCustomBanks = true;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnPressed);
        if (confirmYes != null) confirmYes.onClick.AddListener(DoReset);
        if (confirmNo != null) confirmNo.onClick.AddListener(() => { if (confirmPanel != null) confirmPanel.SetActive(false); });
        if (confirmPanel != null) confirmPanel.SetActive(false);
    }

    private void OnPressed()
    {
        if (confirmPanel != null && confirmYes != null) confirmPanel.SetActive(true);
        else DoReset();
    }

    private void DoReset()
    {
        AppSettings.ResetAll();
        PlayerPrefs.DeleteAll();

        if (deleteCustomBanks)
        {
            try
            {
                string folder = Path.Combine(Application.persistentDataPath, "CustomAudio");
                if (Directory.Exists(folder)) Directory.Delete(folder, true);

                string json = Path.Combine(Application.persistentDataPath, "custom_banks.json");
                if (File.Exists(json)) File.Delete(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[FactoryReset] No se pudieron borrar los bancos propios: " + e.Message);
            }
        }

        // El AudioManager sobrevive a las recargas de escena (DontDestroyOnLoad): se elimina para que
        // el nuevo arranque con valores de fábrica sea el que quede activo.
        if (AudioManager.Instance != null) Destroy(AudioManager.Instance.gameObject);

        Debug.Log("[FactoryReset] Valores de fábrica restablecidos, recargando escena.");
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
