using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pantalla de créditos del proyecto. Se dibuja ENCIMA de las demás (poner el panel como ÚLTIMO hijo del
/// Canvas, con un fondo opaco que cubra todo) y arranca desactivada. Se abre con Open() desde el botón de
/// créditos y se cierra con el botón Cerrar (Close()).
///
/// Todo el contenido se edita desde el Inspector, sin tocar código: título, subtítulo, la lista de integrantes
/// (nombre + rol) y un bloque de texto libre para curso, docente, librerías y licencias.
/// </summary>
public class CreditsScreen : MonoBehaviour
{
    [Serializable]
    public class CreditEntry
    {
        public string name;
        [Tooltip("Rol en el proyecto (ej. 'Programación', 'Diseño de UI'). Si se deja vacío solo se muestra el nombre.")]
        public string role;
    }

    [Header("Contenido")]
    [SerializeField] private string title = "Créditos";
    [SerializeField] private string subtitle = "MIDI Soundboard PUCV";

    [Tooltip("Sección con los integrantes del equipo.")]
    [SerializeField] private string teamHeading = "Equipo";

    [SerializeField]
    private CreditEntry[] team =
    {
        new CreditEntry { name = "Francisco Torres" },
        new CreditEntry { name = "Renato Cruz" },
        new CreditEntry { name = "Maximiliano Placencia" }
    };

    [Tooltip("Texto libre al final: curso, docente, institución, año, librerías y licencias, agradecimientos...")]
    [SerializeField] [TextArea(4, 12)]
    private string extraText =
        "Librerías de terceros\n" +
        "Selector de archivos: UnityNativeFilePicker, de Yasirkula.";

    [Header("Referencias de la UI")]
    [Tooltip("Text (Legacy) con 'Rich Text' activado, dentro de un ScrollRect. Debe tener un ContentSizeFitter " +
             "(Vertical Fit = Preferred Size) para que el scroll funcione.")]
    [SerializeField] private Text creditsText;

    [SerializeField] private Button closeButton;

    [Tooltip("Tamaños relativos del texto de título y de encabezados (en puntos extra sobre el tamaño base del Text).")]
    [SerializeField] private int titleExtraSize = 14;
    [SerializeField] private int headingExtraSize = 6;

    private bool wired;

    private void Awake()
    {
        if (wired) return;
        wired = true;

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (creditsText != null) creditsText.supportRichText = true;
    }

    /// <summary>Conectar al botón de créditos.</summary>
    public void Open()
    {
        gameObject.SetActive(true); // si era la primera vez, ejecuta Awake antes de seguir
        Rebuild();
    }

    public void Close() => gameObject.SetActive(false);

    private void Rebuild()
    {
        if (creditsText == null) return;

        int baseSize = creditsText.fontSize;
        var sb = new StringBuilder();

        sb.Append($"<size={baseSize + titleExtraSize}><b>{Escape(title)}</b></size>\n");
        if (!string.IsNullOrWhiteSpace(subtitle)) sb.Append($"{Escape(subtitle)}\n");
        sb.Append('\n');

        if (team != null && team.Length > 0)
        {
            if (!string.IsNullOrWhiteSpace(teamHeading))
                sb.Append($"<size={baseSize + headingExtraSize}><b>{Escape(teamHeading)}</b></size>\n");

            foreach (CreditEntry entry in team)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
                sb.Append($"<b>{Escape(entry.name)}</b>");
                if (!string.IsNullOrWhiteSpace(entry.role)) sb.Append($" — {Escape(entry.role)}");
                sb.Append('\n');
            }
            sb.Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(extraText)) sb.Append(Escape(extraText)).Append('\n');

        creditsText.text = sb.ToString();
    }

    // Un '<' escrito a mano en el Inspector rompería el formato; se neutraliza.
    private static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");
}
