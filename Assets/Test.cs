using System.Collections;
using MarkdownUGUI;
using MarkdownUGUI.Rendering;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runtime test UI: builds an input field and a Confirm button under the scene Canvas and streams the entered
/// Markdown text into the MarkdownRender object (MarkdownView) when Confirm is clicked.
/// Attach to any GameObject, or just press Play in SampleScene (it auto-boots there).
/// </summary>
public class Test : MonoBehaviour
{
    [SerializeField] private MarkdownTheme theme;
    [SerializeField] private int chunkSize = 3;
    [SerializeField] private float chunkDelaySeconds = 0.02f;
    [SerializeField] private string defaultInput =
        "# Streaming Markdown Test\n\n" +
        "Type Markdown in the input box and press **Confirm** to stream it into the MarkdownView.\n\n" +
        "- First item\n" +
        "- Second item\n" +
        "- [x] Completed task\n\n" +
        "> The output is rendered incrementally through **Markdig** and `MarkdownView.Push`.\n\n" +
        "```csharp\n" +
        "Debug.Log(\"hello markdown\");\n" +
        "```\n";

    private MarkdownView _view;
    private TMP_InputField _inputField;
    private Button _confirmButton;
    private TMP_Text _confirmLabel;
    private Coroutine _streamRoutine;
    private bool _built;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "SampleScene" && GameObject.Find("MarkdownRender") == null)
        {
            return;
        }
        if (FindObjectOfType<Test>() != null)
        {
            return;
        }
        var go = new GameObject("MarkdownInputTest");
        go.AddComponent<Test>();
    }

    private void Start()
    {
        EnsureUi();
    }

    private void OnDestroy()
    {
        if (_streamRoutine != null)
        {
            StopCoroutine(_streamRoutine);
            _streamRoutine = null;
        }
    }

    private void EnsureUi()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        EnsureEventSystem();
        var canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            canvas = CreateCanvas();
        }
        ConfigureCanvas(canvas);
        var canvasRect = (RectTransform)canvas.transform;

        // Full page background so the UI is readable over the sample scene camera.
        var background = CreateUiRect("Background", canvasRect);
        Stretch(background);
        var backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = new Color32(0xEE, 0xF1, 0xF5, 0xFF);
        backgroundImage.raycastTarget = false;
        background.SetAsFirstSibling();

        // Scrollable markdown output area (top).
        var outputPanel = CreateUiRect("OutputPanel", canvasRect);
        outputPanel.anchorMin = Vector2.zero;
        outputPanel.anchorMax = Vector2.one;
        outputPanel.offsetMin = new Vector2(16f, 152f);
        outputPanel.offsetMax = new Vector2(-16f, -16f);
        var outputImage = outputPanel.gameObject.AddComponent<Image>();
        outputImage.color = Color.white;
        outputImage.raycastTarget = true;
        var scroll = outputPanel.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        scroll.scrollSensitivity = 30f;

        var viewport = CreateUiRect("Viewport", outputPanel);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();

        // Use the scene's MarkdownRender object as the scroll content, or create one if missing.
        var markdownGo = GameObject.Find("MarkdownRender");
        RectTransform contentRect;
        if (markdownGo == null)
        {
            contentRect = CreateUiRect("MarkdownRender", viewport);
        }
        else
        {
            contentRect = markdownGo.GetComponent<RectTransform>();
            if (contentRect == null)
            {
                contentRect = markdownGo.AddComponent<RectTransform>();
            }
            contentRect.SetParent(viewport, false);
            markdownGo.SetActive(true);
        }
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 400f);
        contentRect.localScale = Vector3.one;
        contentRect.localRotation = Quaternion.identity;

        scroll.viewport = viewport;
        scroll.content = contentRect;

        _view = contentRect.GetComponent<MarkdownView>();
        if (_view == null)
        {
            _view = contentRect.gameObject.AddComponent<MarkdownView>();
        }
        var useTheme = theme != null ? Instantiate(theme) : MarkdownTheme.CreateDefault();
        _view.Theme = useTheme;
        _view.FollowTail = true;

        BuildInputBar(canvasRect);
    }

    private void BuildInputBar(RectTransform canvasRect)
    {
        var bar = CreateUiRect("InputBar", canvasRect);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.offsetMin = new Vector2(16f, 16f);
        bar.offsetMax = new Vector2(-16f, 140f);
        var barImage = bar.gameObject.AddComponent<Image>();
        barImage.color = Color.white;
        barImage.raycastTarget = true;

        var font = MarkdownUi.ResolveFont(null, null);

        // Input field.
        var inputRect = CreateUiRect("InputField", bar);
        inputRect.anchorMin = Vector2.zero;
        inputRect.anchorMax = Vector2.one;
        inputRect.offsetMin = new Vector2(12f, 12f);
        inputRect.offsetMax = new Vector2(-132f, -12f);
        var inputBackground = inputRect.gameObject.AddComponent<Image>();
        inputBackground.color = new Color32(0xF6, 0xF8, 0xFA, 0xFF);
        inputBackground.raycastTarget = true;

        _inputField = inputRect.gameObject.AddComponent<MarkdownInputField>();
        _inputField.targetGraphic = inputBackground;

        var textArea = CreateUiRect("Text Area", inputRect);
        textArea.anchorMin = Vector2.zero;
        textArea.anchorMax = Vector2.one;
        textArea.offsetMin = new Vector2(10f, 8f);
        textArea.offsetMax = new Vector2(-10f, -8f);
        textArea.gameObject.AddComponent<RectMask2D>();

        var placeholderText = CreateUiText("Placeholder", textArea, "Enter Markdown text...");
        ConfigureInputText(placeholderText, font, new Color32(0x8A, 0x94, 0xA0, 0xFF), FontStyles.Italic);
        var inputText = CreateUiText("Text", textArea, string.Empty);
        ConfigureInputText(inputText, font, MarkdownPalette.Text, FontStyles.Normal);

        _inputField.textViewport = textArea;
        _inputField.textComponent = inputText;
        _inputField.placeholder = placeholderText;
        _inputField.fontAsset = font;
        // Set contentType/inputType before lineType: several TMP content types force SingleLine,
        // which would drop newlines from pasted Markdown.
        _inputField.contentType = TMP_InputField.ContentType.Standard;
        _inputField.inputType = TMP_InputField.InputType.Standard;
        _inputField.lineType = TMP_InputField.LineType.MultiLineNewline;
        _inputField.richText = false;
        _inputField.caretColor = MarkdownPalette.Text;
        _inputField.selectionColor = new Color(0.09f, 0.41f, 0.85f, 0.25f);
        _inputField.SetTextWithoutNotify(NormalizeNewlines(defaultInput));

        // Confirm button.
        var buttonRect = CreateUiRect("ConfirmButton", bar);
        buttonRect.anchorMin = new Vector2(1f, 0f);
        buttonRect.anchorMax = new Vector2(1f, 1f);
        buttonRect.pivot = new Vector2(1f, 0.5f);
        buttonRect.offsetMin = new Vector2(-120f, 12f);
        buttonRect.offsetMax = new Vector2(-12f, -12f);
        var buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = MarkdownPalette.Accent;
        buttonImage.raycastTarget = true;
        _confirmButton = buttonRect.gameObject.AddComponent<Button>();
        _confirmButton.targetGraphic = buttonImage;
        _confirmButton.onClick.AddListener(OnConfirmClicked);

        _confirmLabel = CreateUiText("Label", buttonRect, "Confirm");
        _confirmLabel.fontSize = 16f;
        _confirmLabel.fontStyle = FontStyles.Bold;
        _confirmLabel.color = Color.white;
        _confirmLabel.alignment = TextAlignmentOptions.Center;
    }

    private void OnConfirmClicked()
    {
        if (_view == null || _inputField == null || _streamRoutine != null)
        {
            return;
        }
        var text = NormalizeNewlines(_inputField.text);
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        SetConfirmState(false);
        _streamRoutine = StartCoroutine(StreamInput(text));
    }

    private static string NormalizeNewlines(string value)
    {
        return string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace("\r\n", "\n").Replace('\r', '\n');
    }

    private IEnumerator StreamInput(string text)
    {
        _view.Clear();
        yield return null;

        var step = Mathf.Max(1, chunkSize);
        var wait = new WaitForSecondsRealtime(Mathf.Max(0f, chunkDelaySeconds));
        var index = 0;
        while (index < text.Length)
        {
            var length = Mathf.Min(step, text.Length - index);
            // Never split a UTF-16 surrogate pair across chunks.
            if (length > 0 && index + length < text.Length
                && char.IsHighSurrogate(text[index + length - 1]) && char.IsLowSurrogate(text[index + length]))
            {
                length = length > 1 ? length - 1 : length + 1;
            }
            _view.Push(text.Substring(index, length));
            index += length;
            yield return wait;
        }
        _view.Complete();
        _streamRoutine = null;
        SetConfirmState(true);
    }

    private void SetConfirmState(bool idle)
    {
        if (_confirmButton != null)
        {
            _confirmButton.interactable = idle;
        }
        if (_confirmLabel != null)
        {
            _confirmLabel.text = idle ? "Confirm" : "Streaming...";
        }
    }

    private static void ConfigureInputText(TMP_Text text, TMP_FontAsset font, Color color, FontStyles style)
    {
        text.font = font;
        text.fontSize = 16f;
        text.color = color;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.enableWordWrapping = true;
        text.richText = false;
        text.raycastTarget = false;
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
        {
            return;
        }
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        go.transform.SetParent(null, false);
    }

    private static Canvas CreateCanvas()
    {
        var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = 5;
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        return canvas;
    }

    private static void ConfigureCanvas(Canvas canvas)
    {
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        }
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 800f);
        scaler.matchWidthOrHeight = 0.5f;
        if (canvas.GetComponent<GraphicRaycaster>() == null)
        {
            canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    private static RectTransform CreateUiRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        return rect;
    }

    private static TextMeshProUGUI CreateUiText(string name, Transform parent, string text)
    {
        var rect = CreateUiRect(name, parent);
        Stretch(rect);
        var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.raycastTarget = false;
        tmp.richText = false;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
