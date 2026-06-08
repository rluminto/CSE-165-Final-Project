using System;
using TMPro;
using UnityEngine;

public class InterviewExperienceController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private GeminiManager geminiManager;
    [SerializeField] private SpeechToTextManager speechToTextManager;
    [SerializeField] private WhiteboardController whiteboard;

    [Header("Experience Layout")]
    [SerializeField] private bool attachControlsToWhiteboard = true;
    [SerializeField] private Vector3 controlPanelPosition = new Vector3(1.18f, 1.2f, -0.52f);
    [SerializeField] private Vector3 controlPanelLocalPosition = new Vector3(0f, -0.78f, -0.56f);
    [SerializeField] private Vector3 controlPanelLocalEulerAngles = Vector3.zero;
    [SerializeField] private bool hideLegacyPageButtons = true;
    [SerializeField] private bool tuneWhiteboardTextFrame = true;
    [SerializeField] private bool addWhiteboardMoveHandle = true;
    [SerializeField] private bool addWhiteboardPageIndicator = true;
    [SerializeField] private Vector3 whiteboardSurfaceScale = new Vector3(2.35f, 1.25f, 0.053f);
    [SerializeField] private Vector2 whiteboardTextFrameSize = new Vector2(29.5f, 28f);
    [SerializeField] private bool polishGeneratedMaterials = true;
    [SerializeField] private bool enableVrLocomotion = true;
    [SerializeField] private bool hideLegacyControllerPointers = true;
    [SerializeField] private bool ensurePresentationColliders = true;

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
    private TMP_FontAsset whiteboardFont;
    private Material whiteboardFontMaterial;
    private float legacyPointerCleanupEndTime;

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
        DisableUnusedMetaInteractionComponents();
        HideLegacyControllerPointerVisuals();
        EnsurePresentationColliders();
        EnsureVrLocomotionFallback();
        TuneWhiteboardSurface();
        TuneWhiteboardForVr();
        legacyPointerCleanupEndTime = Time.unscaledTime + 3f;

        if (geminiManager != null)
        {
            geminiManager.SetInterviewQuestion(interviewQuestions[currentQuestionIndex]);
        }

        BuildCoachConsole();
        EnableWhiteboardScrolling();
        EnableWhiteboardGrip();
        BuildWhiteboardMoveHandle();
        BuildWhiteboardPageIndicator();
        HideLegacyPagingButtons();
    }

    private void Update()
    {
        RefreshRecordButton();
    }

    private void LateUpdate()
    {
        if (hideLegacyControllerPointers && Time.unscaledTime <= legacyPointerCleanupEndTime)
        {
            HideLegacyControllerPointerVisuals();
        }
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
        background.transform.localScale = new Vector3(0.66f, 0.2f, 0.03f);
        SetRendererColor(background, new Color(0.045f, 0.052f, 0.058f));
        Destroy(background.GetComponent<Collider>());

        CreateStatusChip(panelRoot.transform);

        recordButton = CreateButton(
            panelRoot.transform,
            "Record",
            new Vector3(-0.21f, -0.035f, -0.065f),
            new Vector2(0.17f, 0.075f),
            new Color(0.05f, 0.29f, 0.45f),
            ToggleRecording,
            8f
        );

        CreateButton(
            panelRoot.transform,
            "Preview",
            new Vector3(0f, -0.035f, -0.065f),
            new Vector2(0.17f, 0.075f),
            new Color(0.14f, 0.34f, 0.22f),
            ShowSampleFeedback,
            7.4f
        );

        questionButton = CreateButton(
            panelRoot.transform,
            GetQuestionLabel(),
            new Vector3(0.21f, -0.035f, -0.065f),
            new Vector2(0.17f, 0.075f),
            new Color(0.18f, 0.21f, 0.36f),
            NextQuestion,
            7.2f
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

        const float labelScale = 0.03f;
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
        chip.transform.localPosition = new Vector3(0f, 0.062f, -0.067f);
        chip.transform.localScale = new Vector3(0.34f, 0.04f, 0.02f);
        SetRendererColor(chip, new Color(0.085f, 0.095f, 0.105f));
        Destroy(chip.GetComponent<Collider>());

        GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        indicator.name = "Coach Status Indicator";
        indicator.transform.SetParent(parent, false);
        indicator.transform.localPosition = new Vector3(-0.13f, 0.062f, -0.095f);
        indicator.transform.localScale = new Vector3(0.022f, 0.022f, 0.012f);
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
            new Vector3(0.018f, 0.062f, -0.095f),
            7f,
            new Color(0.92f, 0.94f, 0.92f),
            new Vector2(4.8f, 0.7f),
            0.028f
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

    private void EnableWhiteboardGrip()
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

        WhiteboardGripSurface gripSurface = surface.GetComponent<WhiteboardGripSurface>();
        if (gripSurface == null)
        {
            gripSurface = surface.gameObject.AddComponent<WhiteboardGripSurface>();
        }

        gripSurface.Initialize(whiteboard.transform, surface.GetComponent<Renderer>());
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

        TextMeshPro label = CreateText(
            "Whiteboard Move Label",
            "Grip Board",
            handle.transform,
            new Vector3(0f, 0f, -0.075f),
            9f,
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
        rectTransform.localPosition = new Vector3(0f, 0.02f, rectTransform.localPosition.z);
        rectTransform.localScale = new Vector3(0.033f, 0.033f, 0.033f);
        rectTransform.sizeDelta = whiteboardTextFrameSize;

        boardText.margin = new Vector4(0.22f, 0.16f, 0.22f, 0.16f);
        boardText.lineSpacing = -1f;
        boardText.raycastTarget = false;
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

    private void DisableUnusedMetaInteractionComponents()
    {
        foreach (MonoBehaviour component in FindObjectsByType<MonoBehaviour>())
        {
            Type componentType = component.GetType();
            if (componentType.Namespace == null ||
                !componentType.Namespace.StartsWith("Oculus.Interaction", StringComparison.Ordinal))
            {
                continue;
            }

            component.enabled = false;
        }
    }

    private void HideLegacyControllerPointerVisuals()
    {
        if (!hideLegacyControllerPointers)
        {
            return;
        }

        foreach (LineRenderer lineRenderer in FindObjectsByType<LineRenderer>())
        {
            if (!IsCoachPointerVisual(lineRenderer.transform) &&
                (IsControllerVisual(lineRenderer.transform) || IsMagentaLine(lineRenderer)))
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

            if (!IsCoachPointerVisual(renderer.transform) &&
                IsMagentaRenderer(renderer) &&
                IsControllerVisual(renderer.transform))
            {
                renderer.enabled = false;
            }
        }
    }

    private void EnsureVrLocomotionFallback()
    {
        if (!enableVrLocomotion)
        {
            return;
        }

        Transform rigRoot = GetVrRigRoot();
        if (rigRoot == null)
        {
            return;
        }

        OVRThumbstickLocomotion locomotion = rigRoot.GetComponent<OVRThumbstickLocomotion>();
        if (locomotion == null)
        {
            locomotion = rigRoot.gameObject.AddComponent<OVRThumbstickLocomotion>();
        }

        locomotion.Configure(GetHeadsetTransform());
    }

    private void EnsurePresentationColliders()
    {
        if (!ensurePresentationColliders)
        {
            return;
        }

        foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>())
        {
            if (!ShouldHaveSceneCollider(renderer))
            {
                continue;
            }

            if (renderer.GetComponent<Collider>() != null)
            {
                continue;
            }

            BoxCollider collider = renderer.gameObject.AddComponent<BoxCollider>();
            MeshFilter meshFilter = renderer.GetComponent<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                collider.center = meshFilter.sharedMesh.bounds.center;
                collider.size = EnsureMinimumColliderThickness(meshFilter.sharedMesh.bounds.size);
            }
            else
            {
                Bounds localBounds = renderer.localBounds;
                collider.center = localBounds.center;
                collider.size = EnsureMinimumColliderThickness(localBounds.size);
            }
        }

        foreach (SkinnedMeshRenderer renderer in FindObjectsByType<SkinnedMeshRenderer>())
        {
            if (!ShouldHaveSceneCollider(renderer) ||
                renderer.GetComponent<Collider>() != null ||
                renderer.GetComponentInParent<CharacterController>() != null)
            {
                continue;
            }

            CapsuleCollider collider = renderer.gameObject.AddComponent<CapsuleCollider>();
            Bounds localBounds = renderer.localBounds;
            collider.center = localBounds.center;
            collider.height = Mathf.Max(0.25f, localBounds.size.y);
            collider.radius = Mathf.Max(0.12f, Mathf.Max(localBounds.size.x, localBounds.size.z) * 0.32f);
            collider.direction = 1;
        }
    }

    private bool ShouldHaveSceneCollider(Renderer renderer)
    {
        if (renderer == null || renderer is LineRenderer || renderer.GetComponentInParent<ControllerRaycast>() != null)
        {
            return false;
        }

        string objectName = renderer.gameObject.name;
        if (ContainsAny(objectName,
                "Text",
                "Label",
                "Pointer",
                "Reticle",
                "Indicator",
                "Status",
                "Controller",
                "Hand",
                "Eye",
                "Coach Control",
                "Button Face"))
        {
            return false;
        }

        Vector3 size = renderer.bounds.size;
        int largeDimensions = 0;
        largeDimensions += size.x >= 0.12f ? 1 : 0;
        largeDimensions += size.y >= 0.12f ? 1 : 0;
        largeDimensions += size.z >= 0.12f ? 1 : 0;
        return largeDimensions >= 2;
    }

    private Vector3 EnsureMinimumColliderThickness(Vector3 size)
    {
        return new Vector3(
            Mathf.Max(size.x, 0.06f),
            Mathf.Max(size.y, 0.06f),
            Mathf.Max(size.z, 0.06f)
        );
    }

    private bool ContainsAny(string value, params string[] tokens)
    {
        foreach (string token in tokens)
        {
            if (value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private Transform GetVrRigRoot()
    {
        OVRCameraRig cameraRig = FindAnyObjectByType<OVRCameraRig>();
        if (cameraRig != null)
        {
            return cameraRig.transform;
        }

        Transform headset = GetHeadsetTransform();
        return headset != null ? headset.root : null;
    }

    private Transform GetHeadsetTransform()
    {
        GameObject centerEye = GameObject.Find("CenterEyeAnchor");
        if (centerEye != null)
        {
            return centerEye.transform;
        }

        Camera camera = Camera.main;
        return camera != null ? camera.transform : null;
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

    private bool IsCoachPointerVisual(Transform target)
    {
        Transform current = target;
        while (current != null)
        {
            if (current.name.Contains("Coach Pointer") ||
                current.name.Contains("Coach Reticle"))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private bool IsMagentaLine(LineRenderer lineRenderer)
    {
        if (lineRenderer == null)
        {
            return false;
        }

        return IsMagentaColor(lineRenderer.startColor) ||
            IsMagentaColor(lineRenderer.endColor) ||
            IsMagentaRenderer(lineRenderer);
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
        return IsMagentaColor(color);
    }

    private bool IsMagentaColor(Color color)
    {
        return color.r > 0.85f && color.b > 0.85f && color.g < 0.35f;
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
        float thumbHeight = Mathf.Clamp(trackHeight * whiteboard.VisibleScrollFraction, 0.11f, trackHeight);
        float progress = whiteboard.ScrollProgress;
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
            pageLabel.text = totalPages <= 1 ? "" : currentPage + "/" + totalPages;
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

public class WhiteboardGripSurface : MonoBehaviour, IWorldGripInteractable
{
    private Transform boardRoot;
    private Renderer boardRenderer;
    private Color baseColor;
    private Vector3 gripPositionOffset;
    private Quaternion gripRotationOffset;
    private Vector3 lockedBoardEuler;
    private bool isGripping;
    private float verticalVelocity;

    private const float FloorY = 0f;
    private const float Gravity = -5.5f;

    public void Initialize(Transform targetRoot, Renderer highlightRenderer)
    {
        boardRoot = targetRoot;
        boardRenderer = highlightRenderer != null ? highlightRenderer : GetComponent<Renderer>();

        if (boardRenderer != null)
        {
            baseColor = boardRenderer.material.color;
        }
    }

    private void Update()
    {
        if (!isGripping)
        {
            ApplyGravityToFloor();
        }
    }

    public void BeginGrip(RaycastHit hit, Ray ray, Vector3 controllerPosition, Quaternion controllerRotation)
    {
        if (boardRoot == null)
        {
            return;
        }

        isGripping = true;
        verticalVelocity = 0f;
        gripPositionOffset = boardRoot.position - controllerPosition;
        gripRotationOffset = Quaternion.Inverse(controllerRotation) * boardRoot.rotation;
        lockedBoardEuler = boardRoot.rotation.eulerAngles;
        SetActiveTint(true);
    }

    public void Grip(Ray ray, Vector3 controllerPosition, Quaternion controllerRotation)
    {
        if (!isGripping || boardRoot == null)
        {
            return;
        }

        boardRoot.position = controllerPosition + gripPositionOffset;
        boardRoot.rotation = BuildYawOnlyRotation(controllerRotation * gripRotationOffset);
    }

    public void EndGrip()
    {
        isGripping = false;
        SetActiveTint(false);
    }

    private Quaternion BuildYawOnlyRotation(Quaternion requestedRotation)
    {
        Vector3 euler = requestedRotation.eulerAngles;
        return Quaternion.Euler(lockedBoardEuler.x, euler.y, lockedBoardEuler.z);
    }

    private void ApplyGravityToFloor()
    {
        if (boardRoot == null || !TryGetBoardBounds(out Bounds bounds))
        {
            return;
        }

        float bottom = bounds.min.y;
        if (bottom <= FloorY + 0.002f)
        {
            Vector3 position = boardRoot.position;
            position.y += FloorY - bottom;
            boardRoot.position = position;
            verticalVelocity = 0f;
            return;
        }

        verticalVelocity += Gravity * Time.deltaTime;
        float movement = verticalVelocity * Time.deltaTime;
        float maxDrop = FloorY - bottom;

        if (movement < maxDrop)
        {
            movement = maxDrop;
        }

        boardRoot.position += Vector3.up * movement;
    }

    private bool TryGetBoardBounds(out Bounds bounds)
    {
        Renderer[] renderers = boardRoot.GetComponentsInChildren<Renderer>();
        bool hasBounds = false;
        bounds = default;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null ||
                renderer is LineRenderer ||
                renderer.GetComponentInParent<ControllerRaycast>() != null)
            {
                continue;
            }

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    private void SetActiveTint(bool active)
    {
        if (boardRenderer == null)
        {
            return;
        }

        boardRenderer.material.color = active
            ? new Color(0.2f, 0.45f, 0.52f)
            : baseColor;
    }
}
