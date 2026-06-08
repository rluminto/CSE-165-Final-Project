using System;
using TMPro;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class InterviewExperienceController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private GeminiManager geminiManager;
    [SerializeField] private SpeechToTextManager speechToTextManager;
    [SerializeField] private WhiteboardController whiteboard;

    [Header("Experience Layout")]
    [SerializeField] private bool attachControlsToWhiteboard = true;
    [SerializeField] private Vector3 controlPanelPosition = new Vector3(1.18f, 1.2f, -0.52f);
    [SerializeField] private Vector3 controlPanelLocalPosition = new Vector3(0f, -0.94f, -0.56f);
    [SerializeField] private Vector3 controlPanelLocalEulerAngles = Vector3.zero;
    [SerializeField] private bool hideLegacyPageButtons = true;
    [SerializeField] private bool tuneWhiteboardTextFrame = true;
    [SerializeField] private bool addWhiteboardMoveHandle = true;
    [SerializeField] private bool addWhiteboardPageIndicator = true;
    [SerializeField] private Vector3 whiteboardSurfaceScale = new Vector3(2.35f, 1.25f, 0.053f);
    [SerializeField] private Vector2 whiteboardTextFrameSize = new Vector2(43f, 17f);
    [SerializeField] private bool polishGeneratedMaterials = true;

    [Header("Editor Testing")]
    [SerializeField] private bool enableDesktopTesting = true;
    [SerializeField] private Vector3 desktopStartPosition = new Vector3(0f, 1.35f, -2.35f);
    [SerializeField] private float desktopStartYaw = 0f;
    [SerializeField] private float desktopMoveSpeed = 2.2f;
    [SerializeField] private float desktopFastMoveMultiplier = 2f;
    [SerializeField] private float desktopLookSpeed = 0.12f;

    private readonly string[] interviewQuestions =
    {
        "Tell me about a time you worked through a team conflict.",
        "Describe a time you had to learn something quickly.",
        "Tell me about a project where you took initiative."
    };

    private readonly string[] sampleAnswers =
    {
        "In a class project, one teammate stopped communicating. I reached out privately, learned they were stuck, split the remaining tasks, and set short check-ins. We finished the feature on time and the team stayed coordinated.",
        "During a Unity project, I had to learn XR input quickly. I read examples, built a small prototype first, and then integrated the working controls into the main scene before our checkpoint.",
        "For a team prototype, I noticed our interview flow was unclear for new users. I simplified the controls, added a clear question sequence, and created a more reliable rehearsal flow."
    };

    private int currentQuestionIndex;
    private InterviewWorldButton recordButton;
    private InterviewWorldButton questionButton;
    private TextMeshPro statusLabel;
    private Renderer statusIndicatorRenderer;
    private Transform desktopRigRoot;
    private TMP_FontAsset whiteboardFont;
    private Material whiteboardFontMaterial;

    private readonly Color readyColor = new Color(0.1f, 0.48f, 0.58f);
    private readonly Color recordingColor = new Color(0.74f, 0.18f, 0.16f);
    private readonly Color workingColor = new Color(0.78f, 0.53f, 0.16f);
    private readonly Color coachingColor = new Color(0.34f, 0.28f, 0.62f);

    private void Start()
    {
        geminiManager = geminiManager != null ? geminiManager : FindAnyObjectByType<GeminiManager>();
        speechToTextManager = speechToTextManager != null ? speechToTextManager : FindAnyObjectByType<SpeechToTextManager>();
        whiteboard = whiteboard != null ? whiteboard : FindAnyObjectByType<WhiteboardController>();
        CacheWhiteboardTypography();
        DisableDesktopOnlyMetaInteractionErrors();
        HideDesktopOnlyControllerVisuals();
        TuneWhiteboardSurface();
        TuneWhiteboardForVr();

        if (geminiManager != null)
        {
            geminiManager.SetInterviewQuestion(interviewQuestions[currentQuestionIndex]);
        }

        InitializeDesktopTesting();
        BuildCoachConsole();
        EnableWhiteboardScrolling();
        BuildWhiteboardMoveHandle();
        BuildWhiteboardPageIndicator();
        HideLegacyPagingButtons();
    }

    private void Update()
    {
        if (WasKeyPressed(Key.N))
        {
            NextQuestion();
        }

        if (WasKeyPressed(Key.M))
        {
            SubmitSampleAnswer();
        }

        if (WasKeyPressed(Key.B))
        {
            ShowSampleFeedback();
        }

        RefreshRecordButton();
        UpdateDesktopTesting();
    }

    private void BuildCoachConsole()
    {
        GameObject panelRoot = new GameObject("Interview Coach Controls");
        Transform whiteboardSurface = GetWhiteboardSurfaceTransform();

        if (attachControlsToWhiteboard && whiteboardSurface != null)
        {
            panelRoot.transform.SetParent(whiteboardSurface, false);
            panelRoot.transform.localPosition = controlPanelLocalPosition;
            panelRoot.transform.localRotation = Quaternion.Euler(controlPanelLocalEulerAngles);
        }
        else
        {
            panelRoot.transform.position = controlPanelPosition;
            FaceTowardCamera(panelRoot.transform);
        }

        GameObject background = GameObject.CreatePrimitive(PrimitiveType.Cube);
        background.name = "Coach Control Dock";
        background.transform.SetParent(panelRoot.transform, false);
        background.transform.localScale = new Vector3(1.16f, 0.42f, 0.03f);
        SetRendererColor(background, new Color(0.045f, 0.052f, 0.058f));
        Destroy(background.GetComponent<Collider>());

        CreateStatusChip(panelRoot.transform);

        recordButton = CreateButton(
            panelRoot.transform,
            "Record",
            new Vector3(-0.3f, 0.02f, -0.065f),
            new Vector2(0.42f, 0.16f),
            new Color(0.05f, 0.29f, 0.45f),
            ToggleRecording,
            14.5f
        );

        CreateButton(
            panelRoot.transform,
            "Preview",
            new Vector3(0f, -0.14f, -0.065f),
            new Vector2(0.78f, 0.12f),
            new Color(0.14f, 0.34f, 0.22f),
            ShowSampleFeedback,
            12.5f
        );

        questionButton = CreateButton(
            panelRoot.transform,
            GetQuestionLabel(),
            new Vector3(0.31f, 0.02f, -0.065f),
            new Vector2(0.34f, 0.14f),
            new Color(0.18f, 0.21f, 0.36f),
            NextQuestion,
            12.5f
        );

        RefreshRecordButton();
    }

    private InterviewWorldButton CreateButton(
        Transform parent,
        string label,
        Vector3 localPosition,
        Vector2 size,
        Color color,
        Action action,
        float fontSize)
    {
        GameObject button = new GameObject(label + " Button");
        button.name = label + " Button";
        button.transform.SetParent(parent, false);
        button.transform.localPosition = localPosition;

        BoxCollider collider = button.AddComponent<BoxCollider>();
        collider.size = new Vector3(size.x, size.y, 0.055f);

        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = label + " Face";
        face.transform.SetParent(button.transform, false);
        face.transform.localScale = new Vector3(size.x, size.y, 0.045f);
        SetRendererColor(face, color);
        Destroy(face.GetComponent<Collider>());

        const float labelScale = 0.055f;
        TextMeshPro text = CreateText(
            label + " Label",
            label,
            button.transform,
            new Vector3(0f, 0f, -0.065f),
            fontSize,
            Color.white,
            new Vector2(size.x / labelScale * 0.92f, size.y / labelScale * 0.9f),
            labelScale
        );

        InterviewWorldButton worldButton = button.AddComponent<InterviewWorldButton>();
        worldButton.Initialize(text, face.GetComponent<Renderer>(), color, action);
        return worldButton;
    }

    private void CreateStatusChip(Transform parent)
    {
        GameObject chip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        chip.name = "Coach Status Chip";
        chip.transform.SetParent(parent, false);
        chip.transform.localPosition = new Vector3(-0.27f, 0.135f, -0.067f);
        chip.transform.localScale = new Vector3(0.46f, 0.075f, 0.02f);
        SetRendererColor(chip, new Color(0.085f, 0.095f, 0.105f));
        Destroy(chip.GetComponent<Collider>());

        GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        indicator.name = "Coach Status Indicator";
        indicator.transform.SetParent(parent, false);
        indicator.transform.localPosition = new Vector3(-0.45f, 0.135f, -0.095f);
        indicator.transform.localScale = new Vector3(0.038f, 0.038f, 0.015f);
        Destroy(indicator.GetComponent<Collider>());

        statusIndicatorRenderer = indicator.GetComponent<Renderer>();
        if (statusIndicatorRenderer != null)
        {
            statusIndicatorRenderer.material.color = readyColor;
        }

        statusLabel = CreateText(
            "Coach Status Label",
            "Ready",
            parent,
            new Vector3(-0.25f, 0.135f, -0.095f),
            10.5f,
            new Color(0.92f, 0.94f, 0.92f),
            new Vector2(5.4f, 0.85f),
            0.045f
        );
        statusLabel.alignment = TextAlignmentOptions.MidlineLeft;
    }

    private void EnableWhiteboardScrolling()
    {
        if (whiteboard == null)
        {
            return;
        }

        Transform surface = GetWhiteboardSurfaceTransform();
        if (surface == null)
        {
            return;
        }

        WhiteboardScrollSurface scrollSurface =
            surface.GetComponent<WhiteboardScrollSurface>();

        if (scrollSurface == null)
        {
            scrollSurface = surface.gameObject.AddComponent<WhiteboardScrollSurface>();
        }

        scrollSurface.Initialize(whiteboard, surface.GetComponent<Renderer>());
    }

    private void BuildWhiteboardMoveHandle()
    {
        if (!addWhiteboardMoveHandle || whiteboard == null)
        {
            return;
        }

        Transform surface = GetWhiteboardSurfaceTransform();
        if (surface == null)
        {
            return;
        }

        GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        handle.name = "Whiteboard Move Handle";
        handle.transform.SetParent(surface, false);
        handle.transform.localPosition = new Vector3(0f, 0.58f, -0.9f);
        handle.transform.localScale = new Vector3(0.5f, 0.06f, 0.04f);
        SetRendererColor(handle, new Color(0.09f, 0.12f, 0.14f));

        WhiteboardMoveHandle moveHandle = handle.AddComponent<WhiteboardMoveHandle>();
        moveHandle.Initialize(whiteboard.transform, handle.GetComponent<Renderer>());

        TextMeshPro label = CreateText(
            "Whiteboard Move Label",
            "Move Board",
            handle.transform,
            new Vector3(0f, 0f, -0.075f),
            9.5f,
            new Color(0.94f, 0.96f, 0.96f),
            new Vector2(6f, 0.9f),
            0.05f
        );
        label.alignment = TextAlignmentOptions.Center;
    }

    private void BuildWhiteboardPageIndicator()
    {
        if (!addWhiteboardPageIndicator || whiteboard == null)
        {
            return;
        }

        Transform surface = GetWhiteboardSurfaceTransform();
        if (surface == null)
        {
            return;
        }

        const float trackHeight = 0.72f;

        GameObject indicatorRoot = new GameObject("Whiteboard Page Indicator");
        indicatorRoot.transform.SetParent(surface, false);
        indicatorRoot.transform.localPosition = new Vector3(0.52f, 0f, -0.92f);

        GameObject track = GameObject.CreatePrimitive(PrimitiveType.Cube);
        track.name = "Page Track";
        track.transform.SetParent(indicatorRoot.transform, false);
        track.transform.localPosition = Vector3.zero;
        track.transform.localScale = new Vector3(0.025f, trackHeight, 0.018f);
        SetRendererColor(track, new Color(0.12f, 0.15f, 0.16f));
        Destroy(track.GetComponent<Collider>());

        GameObject thumb = GameObject.CreatePrimitive(PrimitiveType.Cube);
        thumb.name = "Page Thumb";
        thumb.transform.SetParent(indicatorRoot.transform, false);
        thumb.transform.localPosition = new Vector3(0f, trackHeight * 0.5f, -0.025f);
        thumb.transform.localScale = new Vector3(0.045f, 0.16f, 0.026f);
        SetRendererColor(thumb, new Color(0.06f, 0.5f, 0.68f));
        Destroy(thumb.GetComponent<Collider>());

        TextMeshPro label = CreateText(
            "Page Indicator Label",
            "1/1",
            indicatorRoot.transform,
            new Vector3(-0.08f, -0.45f, -0.03f),
            7.5f,
            new Color(0.1f, 0.12f, 0.13f),
            new Vector2(3.2f, 0.8f),
            0.045f
        );
        label.alignment = TextAlignmentOptions.Center;

        WhiteboardPageIndicator indicator = indicatorRoot.AddComponent<WhiteboardPageIndicator>();
        indicator.Initialize(whiteboard, thumb.transform, label, trackHeight);
    }

    private void HideLegacyPagingButtons()
    {
        if (!hideLegacyPageButtons)
        {
            return;
        }

        foreach (NextButton button in FindObjectsByType<NextButton>())
        {
            button.gameObject.SetActive(false);
        }

        foreach (PrevButton button in FindObjectsByType<PrevButton>())
        {
            button.gameObject.SetActive(false);
        }
    }

    private void TuneWhiteboardForVr()
    {
        if (!tuneWhiteboardTextFrame || whiteboard == null)
        {
            return;
        }

        TMP_Text boardText = whiteboard.GetComponentInChildren<TMP_Text>();
        if (boardText == null)
        {
            return;
        }

        RectTransform rectTransform = boardText.rectTransform;
        rectTransform.localPosition = new Vector3(0f, 0.05f, rectTransform.localPosition.z);
        rectTransform.sizeDelta = whiteboardTextFrameSize;

        boardText.margin = new Vector4(0.25f, 0.15f, 0.55f, 0.15f);
        boardText.lineSpacing = -2f;
    }

    private void TuneWhiteboardSurface()
    {
        Transform surface = GetWhiteboardSurfaceTransform();
        if (surface == null)
        {
            return;
        }

        surface.localScale = whiteboardSurfaceScale;

        if (!polishGeneratedMaterials)
        {
            return;
        }

        Renderer surfaceRenderer = surface.GetComponent<Renderer>();
        if (surfaceRenderer != null)
        {
            surfaceRenderer.material.color = new Color(0.7f, 0.74f, 0.76f);
        }
    }

    private void DisableDesktopOnlyMetaInteractionErrors()
    {
#if UNITY_EDITOR
        if (IsHeadsetActiveInEditor())
        {
            return;
        }

        foreach (MonoBehaviour component in FindObjectsByType<MonoBehaviour>())
        {
            Type componentType = component.GetType();
            if (componentType.Namespace != "Oculus.Interaction")
            {
                continue;
            }

            string typeName = componentType.Name;
            if (typeName == "InteractorGroup" ||
                typeName == "ActiveStateTracker" ||
                typeName == "ActiveStateUnityEventWrapper")
            {
                component.enabled = false;
            }
        }
#endif
    }

    private void HideDesktopOnlyControllerVisuals()
    {
#if UNITY_EDITOR
        if (IsHeadsetActiveInEditor())
        {
            return;
        }

        foreach (LineRenderer lineRenderer in FindObjectsByType<LineRenderer>())
        {
            if (IsControllerVisual(lineRenderer.transform))
            {
                lineRenderer.enabled = false;
            }
        }

        foreach (Renderer renderer in FindObjectsByType<Renderer>())
        {
            if (renderer is LineRenderer)
            {
                continue;
            }

            if (IsMagentaRenderer(renderer) && IsControllerVisual(renderer.transform))
            {
                renderer.enabled = false;
            }
        }
#endif
    }

    private bool IsControllerVisual(Transform target)
    {
        Transform current = target;
        while (current != null)
        {
            string objectName = current.name;
            if (objectName.Contains("Controller") ||
                objectName.Contains("Interactor") ||
                objectName.Contains("Pointer") ||
                objectName.Contains("Ray"))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private bool IsMagentaRenderer(Renderer renderer)
    {
        if (renderer == null ||
            renderer.sharedMaterial == null ||
            !renderer.sharedMaterial.HasProperty("_Color"))
        {
            return false;
        }

        Color color = renderer.sharedMaterial.color;
        return color.r > 0.85f && color.b > 0.85f && color.g < 0.25f;
    }

    private TextMeshPro CreateText(
        string name,
        string text,
        Transform parent,
        Vector3 localPosition,
        float fontSize,
        Color color,
        Vector2 size,
        float localScale = 0.08f)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = localPosition;
        textObject.transform.localRotation = Quaternion.identity;
        textObject.transform.localScale = new Vector3(localScale, localScale, localScale);

        TextMeshPro tmp = textObject.AddComponent<TextMeshPro>();
        tmp.text = text;
        if (whiteboardFont != null)
        {
            tmp.font = whiteboardFont;
        }

        if (whiteboardFontMaterial != null)
        {
            tmp.fontSharedMaterial = whiteboardFontMaterial;
        }

        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.rectTransform.sizeDelta = size;
        return tmp;
    }

    private void CacheWhiteboardTypography()
    {
        if (whiteboard == null)
        {
            return;
        }

        TMP_Text boardText = whiteboard.GetComponentInChildren<TMP_Text>();
        if (boardText == null)
        {
            return;
        }

        whiteboardFont = boardText.font;
        whiteboardFontMaterial = boardText.fontSharedMaterial;
    }

    private void ToggleRecording()
    {
        if (speechToTextManager != null)
        {
            speechToTextManager.ToggleRecording();
            RefreshRecordButton();
        }
    }

    private void SubmitSampleAnswer()
    {
        if (geminiManager != null)
        {
            geminiManager.SubmitAnswer(sampleAnswers[currentQuestionIndex]);
        }
    }

    private void ShowSampleFeedback()
    {
        if (geminiManager != null)
        {
            geminiManager.ShowSampleFeedback(sampleAnswers[currentQuestionIndex]);
        }
    }

    private void NextQuestion()
    {
        currentQuestionIndex = (currentQuestionIndex + 1) % interviewQuestions.Length;

        if (geminiManager != null)
        {
            geminiManager.SetInterviewQuestion(interviewQuestions[currentQuestionIndex]);
        }

        if (questionButton != null)
        {
            questionButton.SetLabel(GetQuestionLabel());
        }
    }

    private void RefreshRecordButton()
    {
        if (recordButton == null)
        {
            return;
        }

        if (speechToTextManager != null && speechToTextManager.IsTranscribing)
        {
            recordButton.SetLabel("Wait");
            recordButton.SetColor(workingColor);
            SetStatus("Transcribing", workingColor);
        }
        else if (speechToTextManager != null && speechToTextManager.IsRecording)
        {
            recordButton.SetLabel("Stop");
            recordButton.SetColor(recordingColor);
            SetStatus("Listening", recordingColor);
        }
        else if (geminiManager != null && geminiManager.IsProcessingFeedback)
        {
            recordButton.SetLabel("Wait");
            recordButton.SetColor(coachingColor);
            SetStatus("Coaching", coachingColor);
        }
        else
        {
            recordButton.SetLabel("Record");
            recordButton.SetColor(new Color(0.06f, 0.31f, 0.48f));
            SetStatus("Ready", readyColor);
        }
    }

    private void SetStatus(string text, Color color)
    {
        if (statusLabel != null)
        {
            statusLabel.text = text;
        }

        if (statusIndicatorRenderer != null)
        {
            statusIndicatorRenderer.material.color = color;
        }
    }

    private void InitializeDesktopTesting()
    {
#if UNITY_EDITOR
        if (!enableDesktopTesting || IsHeadsetActiveInEditor())
        {
            return;
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        desktopRigRoot = camera.transform.root;
        ResetDesktopStartPose();
#endif
    }

    private void UpdateDesktopTesting()
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        if (!enableDesktopTesting || desktopRigRoot == null || Keyboard.current == null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Vector3 input = Vector3.zero;

        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
        {
            input.z += 1f;
        }

        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
        {
            input.z -= 1f;
        }

        if (keyboard.dKey.isPressed)
        {
            input.x += 1f;
        }

        if (keyboard.aKey.isPressed)
        {
            input.x -= 1f;
        }

        if (keyboard.spaceKey.isPressed)
        {
            input.y += 1f;
        }

        if (keyboard.cKey.isPressed)
        {
            input.y -= 1f;
        }

        if (keyboard.homeKey.wasPressedThisFrame)
        {
            ResetDesktopStartPose();
        }

        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            float yaw = Mouse.current.delta.ReadValue().x * desktopLookSpeed;
            desktopRigRoot.Rotate(Vector3.up, yaw, Space.World);
        }

        if (input.sqrMagnitude <= 0f)
        {
            return;
        }

        Vector3 forward = desktopRigRoot.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 right = desktopRigRoot.right;
        right.y = 0f;
        right.Normalize();

        Vector3 movement = right * input.x + Vector3.up * input.y + forward * input.z;
        float speed = desktopMoveSpeed;

        if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
        {
            speed *= desktopFastMoveMultiplier;
        }

        desktopRigRoot.position += movement.normalized * speed * Time.deltaTime;
#endif
    }

    private void ResetDesktopStartPose()
    {
#if UNITY_EDITOR
        if (desktopRigRoot == null)
        {
            return;
        }

        desktopRigRoot.position = desktopStartPosition;
        desktopRigRoot.rotation = Quaternion.Euler(0f, desktopStartYaw, 0f);
#endif
    }

    private Transform GetWhiteboardSurfaceTransform()
    {
        if (whiteboard == null)
        {
            return null;
        }

        TMP_Text boardText = whiteboard.GetComponentInChildren<TMP_Text>();
        if (boardText != null && boardText.transform.parent != null)
        {
            return boardText.transform.parent;
        }

        return whiteboard.transform;
    }

    private bool IsHeadsetActiveInEditor()
    {
#if UNITY_EDITOR
        return OVRManager.isHmdPresent;
#else
        return false;
#endif
    }

    private string GetQuestionLabel()
    {
        return "Next Q";
    }

    private void SetRendererColor(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = color;
        }
    }

    private void FaceTowardCamera(Transform target)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        target.rotation = Quaternion.LookRotation(target.position - camera.transform.position, Vector3.up);
    }

    private bool WasKeyPressed(Key key)
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
#else
        return false;
#endif
    }
}

public class InterviewWorldButton : MonoBehaviour, IWorldInteractable
{
    private TextMeshPro label;
    private Renderer buttonRenderer;
    private Color baseColor;
    private Action onPressed;

    public void Initialize(TextMeshPro labelText, Renderer targetRenderer, Color color, Action action)
    {
        label = labelText;
        baseColor = color;
        onPressed = action;
        buttonRenderer = targetRenderer != null ? targetRenderer : GetComponentInChildren<Renderer>();
    }

    public void SetLabel(string text)
    {
        if (label != null)
        {
            label.text = text;
        }
    }

    public void SetColor(Color color)
    {
        baseColor = color;

        if (buttonRenderer != null)
        {
            buttonRenderer.material.color = baseColor;
        }
    }

    public void Press()
    {
        onPressed?.Invoke();
        StartCoroutine(Flash());
    }

    private void OnMouseDown()
    {
        Press();
    }

    private System.Collections.IEnumerator Flash()
    {
        if (buttonRenderer == null)
        {
            yield break;
        }

        buttonRenderer.material.color = Color.white;
        yield return new WaitForSeconds(0.08f);
        buttonRenderer.material.color = baseColor;
    }
}

public class WhiteboardPageIndicator : MonoBehaviour
{
    private WhiteboardController whiteboard;
    private Transform thumb;
    private TextMeshPro pageLabel;
    private float trackHeight;
    private Vector3 baseThumbScale;

    public void Initialize(
        WhiteboardController controller,
        Transform thumbTransform,
        TextMeshPro label,
        float height)
    {
        whiteboard = controller;
        thumb = thumbTransform;
        pageLabel = label;
        trackHeight = height;

        if (thumb != null)
        {
            baseThumbScale = thumb.localScale;
        }

        Refresh();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (whiteboard == null || thumb == null)
        {
            return;
        }

        int totalPages = Mathf.Max(1, whiteboard.TotalPages);
        int currentPage = Mathf.Clamp(whiteboard.CurrentPage, 1, totalPages);
        float thumbHeight = totalPages <= 1
            ? trackHeight
            : Mathf.Clamp(trackHeight / totalPages, 0.11f, trackHeight);
        float progress = totalPages <= 1
            ? 0f
            : (currentPage - 1f) / (totalPages - 1f);
        float travel = (trackHeight - thumbHeight) * 0.5f;
        float thumbY = Mathf.Lerp(travel, -travel, progress);

        thumb.localScale = new Vector3(baseThumbScale.x, thumbHeight, baseThumbScale.z);
        thumb.localPosition = new Vector3(
            thumb.localPosition.x,
            thumbY,
            thumb.localPosition.z
        );

        if (pageLabel != null)
        {
            pageLabel.text = currentPage + "/" + totalPages;
        }
    }
}

public class WhiteboardScrollSurface : MonoBehaviour, IWorldDragInteractable
{
    private WhiteboardController whiteboard;
    private Renderer boardRenderer;
    private Color baseColor;
    private bool isDragging;
    private float lastLocalY;

    public void Initialize(WhiteboardController controller, Renderer highlightRenderer)
    {
        whiteboard = controller;
        boardRenderer = highlightRenderer != null ? highlightRenderer : GetComponent<Renderer>();

        if (boardRenderer != null)
        {
            baseColor = boardRenderer.material.color;
        }
    }

    public void BeginDrag(RaycastHit hit)
    {
        isDragging = true;
        lastLocalY = transform.InverseTransformPoint(hit.point).y;
        whiteboard?.ResetScrollGesture();
        SetActiveTint(true);
    }

    public void Drag(Ray ray)
    {
        if (!isDragging || whiteboard == null || !TryGetLocalY(ray, out float currentLocalY))
        {
            return;
        }

        float delta = currentLocalY - lastLocalY;
        lastLocalY = currentLocalY;
        whiteboard.ScrollByDragDelta(delta);
    }

    public void EndDrag()
    {
        isDragging = false;
        whiteboard?.ResetScrollGesture();
        SetActiveTint(false);
    }

#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
    private void OnMouseDown()
    {
        if (TryGetMouseRay(out Ray ray) && TryGetLocalY(ray, out float localY))
        {
            isDragging = true;
            lastLocalY = localY;
            whiteboard?.ResetScrollGesture();
            SetActiveTint(true);
        }
    }

    private void OnMouseDrag()
    {
        if (isDragging && TryGetMouseRay(out Ray ray))
        {
            Drag(ray);
        }
    }

    private void OnMouseUp()
    {
        if (isDragging)
        {
            EndDrag();
        }
    }

    private bool TryGetMouseRay(out Ray ray)
    {
        Camera camera = Camera.main;
        if (camera == null || Mouse.current == null)
        {
            ray = default;
            return false;
        }

        ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        return true;
    }
#endif

    private bool TryGetLocalY(Ray ray, out float localY)
    {
        Plane boardPlane = new Plane(transform.forward, transform.position);

        if (boardPlane.Raycast(ray, out float distance))
        {
            localY = transform.InverseTransformPoint(ray.GetPoint(distance)).y;
            return true;
        }

        localY = 0f;
        return false;
    }

    private void SetActiveTint(bool active)
    {
        if (boardRenderer == null)
        {
            return;
        }

        boardRenderer.material.color = active
            ? Color.Lerp(baseColor, new Color(0.75f, 0.9f, 1f), 0.18f)
            : baseColor;
    }
}

public class WhiteboardMoveHandle : MonoBehaviour, IWorldDragInteractable
{
    private Transform boardRoot;
    private Renderer handleRenderer;
    private Color baseColor;
    private Plane dragPlane;
    private Vector3 grabOffset;
    private bool isDragging;

    public void Initialize(Transform targetRoot, Renderer highlightRenderer)
    {
        boardRoot = targetRoot;
        handleRenderer = highlightRenderer != null ? highlightRenderer : GetComponent<Renderer>();

        if (handleRenderer != null)
        {
            baseColor = handleRenderer.material.color;
        }
    }

    public void BeginDrag(RaycastHit hit)
    {
        if (boardRoot == null)
        {
            return;
        }

        isDragging = true;
        Vector3 planeNormal = GetDragPlaneNormal();
        dragPlane = new Plane(planeNormal, hit.point);
        grabOffset = boardRoot.position - hit.point;
        SetActiveTint(true);
    }

    public void Drag(Ray ray)
    {
        if (!isDragging || boardRoot == null || !dragPlane.Raycast(ray, out float distance))
        {
            return;
        }

        Vector3 newPosition = ray.GetPoint(distance) + grabOffset;
        newPosition.y = Mathf.Clamp(newPosition.y, 0.35f, 2.4f);
        boardRoot.position = newPosition;
    }

    public void EndDrag()
    {
        isDragging = false;
        SetActiveTint(false);
    }

#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
    private void OnMouseDown()
    {
        if (TryGetMouseRay(out Ray ray) && Physics.Raycast(ray, out RaycastHit hit))
        {
            BeginDrag(hit);
        }
    }

    private void OnMouseDrag()
    {
        if (isDragging && TryGetMouseRay(out Ray ray))
        {
            Drag(ray);
        }
    }

    private void OnMouseUp()
    {
        if (isDragging)
        {
            EndDrag();
        }
    }

    private bool TryGetMouseRay(out Ray ray)
    {
        Camera camera = Camera.main;
        if (camera == null || Mouse.current == null)
        {
            ray = default;
            return false;
        }

        ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        return true;
    }
#endif

    private Vector3 GetDragPlaneNormal()
    {
        if (Camera.main != null)
        {
            return -Camera.main.transform.forward;
        }

        return -transform.forward;
    }

    private void SetActiveTint(bool active)
    {
        if (handleRenderer == null)
        {
            return;
        }

        handleRenderer.material.color = active
            ? new Color(0.2f, 0.45f, 0.52f)
            : baseColor;
    }
}
