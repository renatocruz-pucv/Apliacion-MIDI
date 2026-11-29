using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Un paso del tutorial: un título, un texto y (opcional) el elemento que se resalta.</summary>
[Serializable]
public class TutorialStep
{
    public string title;
    [TextArea(2, 5)] public string text;
    [Tooltip("Elemento de la pantalla a resaltar. Vacío = solo se muestra el cuadro de texto al centro.")]
    public RectTransform target;

    [Tooltip("Imagen que se muestra dentro del cuadro (captura o ícono del elemento). Útil para cosas que no están visibles al iniciar: botón detener loops, BPM, HUD de tempo.")]
    public Sprite image;

    [Tooltip("Si el Target está oculto, lo enciende solo durante este paso y lo vuelve a ocultar al terminar. Probar con cuidado en elementos que maneja otro script (HUD).")]
    public bool showTargetTemporarily;
}

/// <summary>
/// Capa del tutorial: oscurece la pantalla, deja un "hueco" iluminado sobre el elemento
/// explicado y muestra un cuadro con título, texto y botones Siguiente / Saltar.
/// Va en un objeto que ocupe toda la pantalla (stretch) dentro del Canvas, como ÚLTIMO hijo
/// del Canvas para quedar sobre todo lo demás. Las franjas oscuras y el marco se crean solos.
/// El objeto debe estar ACTIVO al iniciar (se oculta/muestra por dentro).
/// </summary>
public class TutorialOverlay : MonoBehaviour
{
    public static TutorialOverlay Instance { get; private set; }

    [Header("Cuadro de texto")]
    [SerializeField] private RectTransform box;
    [SerializeField] private Text titleText;
    [SerializeField] private Text bodyText;
    [SerializeField] private Text counterText;
    [SerializeField] private Button nextButton;
    [SerializeField] private Text nextLabel;
    [SerializeField] private Button skipButton;

    [Tooltip("Image dentro del cuadro para la imagen del paso (opcional). Se oculta si el paso no tiene imagen. Usar Preserve Aspect y un alto fijo (ej. 220) o Layout Element.")]
    [SerializeField] private Image stepImage;

    [Header("Textos")]
    [SerializeField] private string nextWord = "Siguiente";
    [SerializeField] private string lastWord = "Entendido";

    [Header("Aspecto")]
    [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.8f);
    [SerializeField] private Color frameColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private float frameThickness = 6f;
    [SerializeField] private Vector2 targetPadding = new Vector2(14f, 14f);
    [SerializeField] private float boxMargin = 24f;

    private class Job
    {
        public TutorialStep[] steps;
        public Action onDone;
    }

    private RectTransform root;
    private readonly Image[] dim = new Image[4];     // abajo, arriba, izquierda, derecha
    private readonly Image[] frame = new Image[4];
    private Image blocker;
    private readonly Queue<Job> queue = new Queue<Job>();
    private bool running, advance, skipped;
    private readonly Vector3[] corners = new Vector3[4];

    public bool IsRunning => running;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        root = (RectTransform)transform;

        blocker = GetComponent<Image>();
        if (blocker == null) blocker = gameObject.AddComponent<Image>();
        blocker.color = Color.clear;

        for (int i = 0; i < 4; i++)
        {
            dim[i] = CreatePiece("Dim" + i, dimColor);
            frame[i] = CreatePiece("Frame" + i, frameColor);
        }

        if (box != null)
        {
            box.anchorMin = box.anchorMax = Vector2.zero;
            box.pivot = new Vector2(0.5f, 0.5f);
            box.SetAsLastSibling();
        }

        if (nextButton != null) nextButton.onClick.AddListener(() => advance = true);
        if (skipButton != null) skipButton.onClick.AddListener(() => skipped = true);

        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private Image CreatePiece(string pieceName, Color color)
    {
        var go = new GameObject(pieceName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;   // el bloqueo de toques lo hace este objeto
        return img;
    }

    private void SetVisible(bool visible)
    {
        if (blocker != null) blocker.raycastTarget = visible;
        for (int i = 0; i < 4; i++)
        {
            if (dim[i] != null) dim[i].gameObject.SetActive(visible);
            if (frame[i] != null) frame[i].gameObject.SetActive(visible);
        }
        if (box != null) box.gameObject.SetActive(visible);
    }

    /// <summary>Agrega un tutorial a la cola; si no hay otro mostrándose, empieza de inmediato.</summary>
    public void Request(TutorialStep[] steps, Action onDone)
    {
        if (steps == null || steps.Length == 0) { onDone?.Invoke(); return; }
        queue.Enqueue(new Job { steps = steps, onDone = onDone });
        if (!running) StartCoroutine(RunQueue());
    }

    private IEnumerator RunQueue()
    {
        running = true;
        while (queue.Count > 0)
        {
            Job job = queue.Dequeue();
            SetVisible(true);
            skipped = false;

            for (int i = 0; i < job.steps.Length && !skipped; i++)
            {
                TutorialStep step = job.steps[i];
                GameObject forced = null;
                if (step.showTargetTemporarily && step.target != null && !step.target.gameObject.activeSelf)
                {
                    forced = step.target.gameObject;
                    forced.SetActive(true);
                }

                ShowTexts(step, i, job.steps.Length);
                advance = false;

                // Se reposiciona cada frame por si el elemento resaltado se mueve (rotación, layout).
                while (!advance && !skipped)
                {
                    Layout(step);
                    yield return null;
                }

                if (forced != null) forced.SetActive(false);
            }

            job.onDone?.Invoke();
        }
        SetVisible(false);
        running = false;
    }

    private void ShowTexts(TutorialStep step, int index, int count)
    {
        if (titleText != null) titleText.text = step.title;
        if (bodyText != null) bodyText.text = step.text;
        if (counterText != null) counterText.text = (index + 1) + " / " + count;
        if (nextLabel != null) nextLabel.text = index >= count - 1 ? lastWord : nextWord;
        if (skipButton != null) skipButton.gameObject.SetActive(index < count - 1);
        if (stepImage != null)
        {
            bool has = step.image != null;
            stepImage.gameObject.SetActive(has);
            if (has) { stepImage.sprite = step.image; stepImage.preserveAspect = true; }
        }
        if (box != null) LayoutRebuilder.ForceRebuildLayoutImmediate(box);
    }

    private void Layout(TutorialStep step)
    {
        Rect r = root.rect;
        bool hasTarget = step.target != null && step.target.gameObject.activeInHierarchy;
        Rect hole = default;

        if (hasTarget)
        {
            step.target.GetWorldCorners(corners);
            Vector2 min = root.InverseTransformPoint(corners[0]);
            Vector2 max = root.InverseTransformPoint(corners[2]);
            min -= targetPadding;
            max += targetPadding;
            min = new Vector2(Mathf.Max(min.x, r.xMin), Mathf.Max(min.y, r.yMin));
            max = new Vector2(Mathf.Min(max.x, r.xMax), Mathf.Min(max.y, r.yMax));
            if (max.x <= min.x || max.y <= min.y) hasTarget = false;
            else hole = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        if (hasTarget)
        {
            SetRect(dim[0], r, r.xMin, r.yMin, r.xMax, hole.yMin);               // abajo
            SetRect(dim[1], r, r.xMin, hole.yMax, r.xMax, r.yMax);               // arriba
            SetRect(dim[2], r, r.xMin, hole.yMin, hole.xMin, hole.yMax);         // izquierda
            SetRect(dim[3], r, hole.xMax, hole.yMin, r.xMax, hole.yMax);         // derecha

            float t = frameThickness;
            SetRect(frame[0], r, hole.xMin, hole.yMin, hole.xMax, hole.yMin + t);
            SetRect(frame[1], r, hole.xMin, hole.yMax - t, hole.xMax, hole.yMax);
            SetRect(frame[2], r, hole.xMin, hole.yMin, hole.xMin + t, hole.yMax);
            SetRect(frame[3], r, hole.xMax - t, hole.yMin, hole.xMax, hole.yMax);
        }
        else
        {
            SetRect(dim[0], r, r.xMin, r.yMin, r.xMax, r.yMax);
            for (int i = 1; i < 4; i++) SetRect(dim[i], r, 0, 0, 0, 0);
            for (int i = 0; i < 4; i++) SetRect(frame[i], r, 0, 0, 0, 0);
        }

        PlaceBox(r, hasTarget, hole);
    }

    private static void SetRect(Image img, Rect space, float xMin, float yMin, float xMax, float yMax)
    {
        var rt = (RectTransform)img.transform;
        rt.anchoredPosition = new Vector2(xMin - space.xMin, yMin - space.yMin);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, yMax - yMin));
    }

    private void PlaceBox(Rect r, bool hasTarget, Rect hole)
    {
        if (box == null) return;

        Vector2 size = box.rect.size;
        Vector2 center;

        if (!hasTarget)
        {
            center = r.center;
        }
        else
        {
            float above = r.yMax - hole.yMax;
            float below = hole.yMin - r.yMin;
            float cy;
            if (above >= size.y + boxMargin) cy = hole.yMax + boxMargin + size.y * 0.5f;
            else if (below >= size.y + boxMargin) cy = hole.yMin - boxMargin - size.y * 0.5f;
            else cy = above >= below ? r.yMax - boxMargin - size.y * 0.5f : r.yMin + boxMargin + size.y * 0.5f;

            center = new Vector2(hole.center.x, cy);
        }

        float halfW = size.x * 0.5f, halfH = size.y * 0.5f;
        center.x = Mathf.Clamp(center.x, r.xMin + halfW + boxMargin, Mathf.Max(r.xMin + halfW + boxMargin, r.xMax - halfW - boxMargin));
        center.y = Mathf.Clamp(center.y, r.yMin + halfH + boxMargin, Mathf.Max(r.yMin + halfH + boxMargin, r.yMax - halfH - boxMargin));

        box.anchoredPosition = center - new Vector2(r.xMin, r.yMin);
    }
}
