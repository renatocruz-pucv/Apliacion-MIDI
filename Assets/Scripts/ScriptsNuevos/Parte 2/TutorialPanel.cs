using System.Collections;
using UnityEngine;

/// <summary>
/// Se agrega al objeto raíz de CADA panel/pantalla. La primera vez que el panel se abre
/// (OnEnable) muestra su tutorial; después queda marcado como visto y no vuelve a salir,
/// hasta que se restablezcan los valores de fábrica o se llame a Replay().
/// </summary>
public class TutorialPanel : MonoBehaviour
{
    [Tooltip("Nombre único de este tutorial (ej. pads, mixer, bancos, editor). No repetir entre paneles.")]
    [SerializeField] private string tutorialId = "pads";

    [SerializeField] private bool autoStart = true;

    [Tooltip("Espera antes de mostrarlo, para que el panel termine de acomodarse.")]
    [SerializeField] private float startDelay = 0.4f;

    [SerializeField] private TutorialStep[] steps;

    private bool pending;

    private void OnEnable()
    {
        if (autoStart && !AppSettings.IsTutorialSeen(tutorialId))
            StartCoroutine(AutoStartRoutine());
    }

    private IEnumerator AutoStartRoutine()
    {
        yield return new WaitForSecondsRealtime(startDelay);
        Show();
    }

    private void Show()
    {
        if (pending || TutorialOverlay.Instance == null) return;
        pending = true;
        TutorialOverlay.Instance.Request(steps, () =>
        {
            pending = false;
            AppSettings.SetTutorialSeen(tutorialId);   // se marca al terminar o al saltar
        });
    }

    /// <summary>Muestra el tutorial de este panel otra vez (botón "?").</summary>
    public void Replay() => Show();
}
