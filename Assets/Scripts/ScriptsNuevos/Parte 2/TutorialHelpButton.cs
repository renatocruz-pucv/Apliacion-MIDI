using UnityEngine;
using UnityEngine.UI;

/// <summary>Botón "?" pequeño: vuelve a mostrar el tutorial de un panel.</summary>
[RequireComponent(typeof(Button))]
public class TutorialHelpButton : MonoBehaviour
{
    [SerializeField] private TutorialPanel panel;

    private void Awake()
    {
        if (panel == null) panel = GetComponentInParent<TutorialPanel>();
        GetComponent<Button>().onClick.AddListener(() => { if (panel != null) panel.Replay(); });
    }
}
