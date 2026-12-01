using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

internal sealed class FellowshipSoloView
{
    private static readonly Color Ink = new Color32(23, 18, 19, 255);
    private static readonly Color Panel = new Color32(39, 29, 31, 255);
    private static readonly Color Surface = new Color32(52, 39, 41, 255);
    private static readonly Color Accent = new Color32(132, 52, 58, 255);
    private static readonly Color Paper = new Color32(248, 236, 221, 255);
    private static readonly Color Muted = new Color32(223, 186, 168, 255);

    private readonly Font font;
    private readonly RectTransform directory;
    private readonly RectTransform evidence;
    private readonly RectTransform portraitFrame;
    private readonly Text role;
    private readonly Text profile;
    private readonly Text transcript;
    private readonly Text chat;
    private readonly ScrollRect chatScroll;
    private readonly ScrollRect evidenceScroll;
    private readonly ScrollRect transcriptScroll;
    private readonly ScrollRect profileScroll;
    private readonly InputField input;
    private readonly Text restartLabel;
    private readonly PortraitRenderer portrait;
    private readonly CanvasGroup inputGroup;

    public Button Restart { get; }
    public Button TakeRole { get; }
    public Button RetryProfile { get; }
    public Button Send { get; }
    public Button OpenEvidence { get; }
    public Button RetryEvidence { get; }
    public Button QuestionFirst { get; }
    public Button QuestionSecond { get; }
    public Text Status { get; }
    public Text ChatStatus { get; }
    public Text EvidenceStatus { get; }
    public Text CharacterName { get; }

    public string Draft
    {
        get => input.text;
        set => input.text = value;
    }

    public FellowshipSoloView(Transform owner, PortraitRenderer portraitPrefab, UnityAction send)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (EventSystem.current == null)
        {
            var events = new GameObject("Fellowship input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(owner, false);
        }

        RectTransform root = CreateRect(owner, "Fellowship interface");
        root.gameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.gameObject.AddComponent<GraphicRaycaster>();
        inputGroup = root.gameObject.AddComponent<CanvasGroup>();
        AddImage(root, Ink);
        AddVertical(root, 28, 16);

        RectTransform header = CreateRow(root, "En-tête", 18);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;
        Text title = AddLabel(header, "Cannibal Café", 42, FontStyle.Bold);
        title.gameObject.AddComponent<LayoutElement>().preferredWidth = 315;
        Status = AddLabel(header, "Crée une partie pour découvrir les habitants.", 17, color: Muted);
        Status.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        Restart = AddButton(header, "Jouer", width: 185, height: 45, accent: true);
        restartLabel = Restart.GetComponentInChildren<Text>();

        RectTransform columns = CreateRow(root, "Jeu", 15);
        columns.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

        RectTransform left = CreatePanel(columns, "Habitants", 240);
        AddLabel(left, "Habitants", 24, FontStyle.Bold);
        role = AddLabel(left, "", 15, color: Muted);
        CreateScroll(left, "Liste des habitants", out directory, flexibleHeight: 1);

        RectTransform middle = CreatePanel(columns, "Discussion", 0);
        RectTransform characterHeader = CreateRow(middle, "Fiche du personnage", 12);
        characterHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 128;
        portraitFrame = CreateRect(characterHeader, "Portrait");
        portraitFrame.gameObject.AddComponent<LayoutElement>().preferredWidth = 88;
        if (portraitPrefab != null)
        {
            portrait = Object.Instantiate(portraitPrefab, portraitFrame);
            var portraitRect = (RectTransform)portrait.transform;
            portraitRect.anchorMin = portraitRect.anchorMax = new Vector2(0.5f, 0.5f);
            portraitRect.anchoredPosition = Vector2.zero;
            portraitRect.localScale = Vector3.one * (88f / 500f);
        }

        RectTransform profileHeader = CreateRect(characterHeader, "Identité");
        AddVertical(profileHeader, 0, 3);
        profileHeader.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        CharacterName = AddLabel(profileHeader, "Portrait du village", 28, FontStyle.Bold);
        profileScroll = CreateScroll(profileHeader, "Biographie", out RectTransform profileContent, flexibleHeight: 1);
        profile = AddLabel(profileContent, "", 16, color: Muted);

        TakeRole = AddButton(middle, "Jouer ce personnage", accent: true);
        RetryProfile = AddButton(middle, "Relancer la bio");
        AddLabel(middle, "Discussion", 20, FontStyle.Bold);
        chatScroll = CreateScroll(middle, "Messages", out RectTransform chatContent, flexibleHeight: 1);
        chat = AddLabel(chatContent, "", 18);
        ChatStatus = AddLabel(middle, "", 15, color: Muted);
        ChatStatus.gameObject.AddComponent<LayoutElement>().minHeight = 25;

        RectTransform composer = CreateRow(middle, "Écrire un message", 8);
        input = AddInput(composer, send);
        Send = AddButton(composer, "Envoyer", width: 104, height: 46, accent: true);
        Send.onClick.AddListener(send);

        RectTransform right = CreatePanel(columns, "Dossier d’enquête", 350);
        AddLabel(right, "Dossier d’enquête", 24, FontStyle.Bold);
        EvidenceStatus = AddLabel(right, "", 15, color: Muted);
        OpenEvidence = AddButton(right, "Ouvrir les archives", accent: true);
        RetryEvidence = AddButton(right, "Relancer la génération");
        evidenceScroll = CreateScroll(right, "Échanges archivés", out evidence, preferredHeight: 132);
        transcriptScroll = CreateScroll(right, "Transcription", out RectTransform transcriptContent, flexibleHeight: 1);
        transcript = AddLabel(transcriptContent, "", 17);
        QuestionFirst = AddButton(right, "Interroger");
        QuestionSecond = AddButton(right, "Interroger");
    }

    public void ShowRestart(bool firstGame) => restartLabel.text = firstGame ? "Jouer" : "Nouvelle partie";

    public void ShowPlayer(string name)
    {
        role.gameObject.SetActive(!string.IsNullOrEmpty(name));
        role.text = $"Tu incarnes {name}";
    }

    public void ShowProfile(VillagerData character)
    {
        portraitFrame.gameObject.SetActive(character != null && portrait != null);
        CharacterName.text = character?.name ?? "Portrait du village";
        profile.text = character == null ? "" : $"{character.age} ans · {character.occupation}\n{character.bio}";
        if (portrait != null && character != null)
            portrait.Render(PortraitCoder.Decode(character.portraitCode), PortraitRenderMode.Full);
        ScrollTo(profileScroll, 1);
    }

    public void ShowChat(string text)
    {
        chat.text = text;
        ScrollTo(chatScroll, 0);
    }

    public void ShowTranscript(string text)
    {
        transcript.text = text;
        ScrollTo(transcriptScroll, 1);
    }

    public void BeginDirectory() => ClearList(directory);

    public void AddCharacter(string label, bool selected, bool enabled, UnityAction action)
    {
        Button button = AddButton(directory, label, accent: selected);
        button.interactable = enabled;
        button.onClick.AddListener(action);
    }

    public void BeginEvidence(bool open)
    {
        evidenceScroll.gameObject.SetActive(open);
        ClearList(evidence);
    }

    public void AddEvidence(string label, bool selected, UnityAction action)
    {
        AddButton(evidence, label, height: 46, accent: selected).onClick.AddListener(action);
    }

    public void ShowQuestions(string first, string second)
    {
        QuestionFirst.gameObject.SetActive(first != null);
        QuestionSecond.gameObject.SetActive(second != null);
        if (first != null)
            QuestionFirst.GetComponentInChildren<Text>().text = $"Interroger {first}";
        if (second != null)
            QuestionSecond.GetComponentInChildren<Text>().text = $"Interroger {second}";
    }

    public void SetComposerEnabled(bool enabled)
    {
        input.interactable = enabled;
        Send.interactable = enabled;
    }

    public void FocusComposer() => input.ActivateInputField();

    public void BlockUserInput()
    {
        inputGroup.interactable = false;
        inputGroup.blocksRaycasts = false;
    }

    private RectTransform CreatePanel(Transform parent, string name, float width)
    {
        RectTransform panel = CreateRect(parent, name);
        AddImage(panel, Panel);
        AddVertical(panel, 15, 10);
        var size = panel.gameObject.AddComponent<LayoutElement>();
        if (width > 0)
            size.preferredWidth = width;
        else
            size.flexibleWidth = 1;
        return panel;
    }

    private static RectTransform CreateRow(Transform parent, string name, float spacing)
    {
        RectTransform row = CreateRect(parent, name);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        return row;
    }

    private static void AddVertical(RectTransform node, int padding, float spacing)
    {
        var layout = node.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
    }

    private static RectTransform CreateRect(Transform parent, string name)
    {
        var node = new GameObject(name, typeof(RectTransform));
        node.transform.SetParent(parent, false);
        node.layer = LayerMask.NameToLayer("UI");
        return (RectTransform)node.transform;
    }

    private static Image AddImage(RectTransform node, Color color, bool acceptsPointer = false)
    {
        Image image = node.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = acceptsPointer;
        return image;
    }

    private Text AddLabel(Transform parent, string value, int fontSize, FontStyle style = FontStyle.Normal, Color? color = null)
    {
        var label = CreateRect(parent, "Texte").gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.fontStyle = style;
        label.color = color ?? Paper;
        label.text = value;
        label.supportRichText = false;
        label.raycastTarget = false;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    private Button AddButton(Transform parent, string value, float width = 0, float height = 41, bool accent = false)
    {
        RectTransform node = CreateRect(parent, value);
        Image background = AddImage(node, accent ? Accent : Surface, true);
        var button = node.gameObject.AddComponent<Button>();
        button.targetGraphic = background;

        var size = node.gameObject.AddComponent<LayoutElement>();
        size.preferredWidth = width;
        size.preferredHeight = height;
        Text label = AddLabel(node, value, 15, FontStyle.Bold);
        Stretch(label.rectTransform, 9, 2);
        label.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private InputField AddInput(Transform parent, UnityAction send)
    {
        RectTransform node = CreateRect(parent, "Ton message");
        node.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        Image background = AddImage(node, Surface, true);
        var field = node.gameObject.AddComponent<InputField>();
        field.targetGraphic = background;
        field.characterLimit = FellowshipSoloDemo.MessageLimit;
        Text text = AddLabel(node, "", 17);
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(text.rectTransform, 12, 7);
        field.textComponent = text;
        Text placeholder = AddLabel(node, "Écris un message…", 17, color: Muted);
        placeholder.alignment = TextAnchor.MiddleLeft;
        Stretch(placeholder.rectTransform, 12, 7);
        field.placeholder = placeholder;
        field.onEndEdit.AddListener(_ =>
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                send();
        });
        return field;
    }

    private static ScrollRect CreateScroll(Transform parent, string name, out RectTransform content, float preferredHeight = 0, float flexibleHeight = 0)
    {
        RectTransform node = CreateRect(parent, name);
        var size = node.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = preferredHeight;
        size.flexibleHeight = flexibleHeight;
        var scroll = node.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24;

        RectTransform viewport = CreateRect(node, "Fenêtre");
        Stretch(viewport, 0, 0);
        AddImage(viewport, Color.clear, true);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;

        content = CreateRect(viewport, "Contenu");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0, 1);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;
        AddVertical(content, 0, 5);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        return scroll;
    }

    private static void Stretch(RectTransform node, float horizontal, float vertical)
    {
        node.anchorMin = Vector2.zero;
        node.anchorMax = Vector2.one;
        node.offsetMin = new Vector2(horizontal, vertical);
        node.offsetMax = new Vector2(-horizontal, -vertical);
    }

    private static void ScrollTo(ScrollRect scroll, float position)
    {
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = position;
    }

    private static void ClearList(Transform list)
    {
        foreach (Transform child in list)
        {
            child.gameObject.SetActive(false);
            Object.Destroy(child.gameObject);
        }
    }
}
