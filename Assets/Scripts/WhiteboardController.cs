using System.Collections.Generic;
using TMPro;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class WhiteboardController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text displayText;

    [Header("Paging")]
    [SerializeField] private bool allowKeyboardPaging = true;
    [SerializeField] private bool allowMouseWheelPaging = true;
    [SerializeField] private float dragScrollThreshold = 0.14f;
    [SerializeField] private float mouseWheelDeadZone = 0.01f;
    [SerializeField] private float pageInputCooldownSeconds = 0.22f;

    [Header("VR Readability")]
    [SerializeField] private bool configureTextForVr = true;
    [SerializeField] private float vrFontSize = 17.5f;
    [SerializeField] private int maxCharactersPerLine = 38;
    [SerializeField] private int maxLinesPerPage = 7;

    private List<string> pages = new();
    private int currentPage = 0;
    private float dragScrollAccumulator;
    private float nextPageInputTime;

    public int CurrentPage => currentPage + 1;
    public int TotalPages => pages.Count;
    public bool HasMultiplePages => pages.Count > 1;

    private void Awake()
    {
        ConfigureDisplayText();
    }

    private void Update()
    {
        if (pages.Count <= 1)
        {
            return;
        }

        if (TryConsumeMouseWheelPage(out int mouseWheelDirection))
        {
            MovePageBy(mouseWheelDirection);
        }

        if (allowKeyboardPaging)
        {
            if (WasNextPressed())
            {
                NextPage();
            }
            else if (WasPreviousPressed())
            {
                PreviousPage();
            }
        }
    }

    public void SetResponse(string response)
    {
        pages.Clear();
        currentPage = 0;
        dragScrollAccumulator = 0f;
        nextPageInputTime = 0f;

        if (string.IsNullOrEmpty(response))
        {
            if (displayText != null)
            {
                displayText.text = "";
            }

            return;
        }

        SplitIntoPages(response);

        ShowPage(0);
    }

    public void ScrollByDragDelta(float localVerticalDelta)
    {
        if (pages.Count <= 1)
        {
            return;
        }

        if (Time.unscaledTime < nextPageInputTime)
        {
            return;
        }

        dragScrollAccumulator += localVerticalDelta;

        if (dragScrollAccumulator >= dragScrollThreshold)
        {
            MovePageBy(1);
            dragScrollAccumulator = 0f;
            nextPageInputTime = Time.unscaledTime + pageInputCooldownSeconds;
        }
        else if (dragScrollAccumulator <= -dragScrollThreshold)
        {
            MovePageBy(-1);
            dragScrollAccumulator = 0f;
            nextPageInputTime = Time.unscaledTime + pageInputCooldownSeconds;
        }
    }

    public void ResetScrollGesture()
    {
        dragScrollAccumulator = 0f;
    }

    private void SplitIntoPages(string text)
    {
        List<string> wrappedLines = WrapTextForBoard(text);
        List<string> currentPageLines = new();

        foreach (string line in wrappedLines)
        {
            if (currentPageLines.Count >= maxLinesPerPage)
            {
                AddPage(currentPageLines);
                currentPageLines.Clear();
            }

            currentPageLines.Add(line);
        }

        AddPage(currentPageLines);

        if (pages.Count == 0)
        {
            pages.Add(text);
        }
    }

    private List<string> WrapTextForBoard(string text)
    {
        List<string> lines = new();
        string[] rawLines = text.Replace("\r", "").Split('\n');
        int lineLimit = Mathf.Max(12, maxCharactersPerLine);

        foreach (string rawLine in rawLines)
        {
            string remaining = rawLine.TrimEnd();

            if (string.IsNullOrWhiteSpace(remaining))
            {
                lines.Add("");
                continue;
            }

            while (remaining.Length > lineLimit)
            {
                int breakIndex = remaining.LastIndexOf(' ', lineLimit);

                if (breakIndex <= 0)
                {
                    breakIndex = lineLimit;
                }

                lines.Add(remaining.Substring(0, breakIndex).TrimEnd());
                remaining = remaining.Substring(breakIndex).TrimStart();
            }

            if (!string.IsNullOrEmpty(remaining))
            {
                lines.Add(remaining);
            }
        }

        return lines;
    }

    private void AddPage(List<string> pageLines)
    {
        while (pageLines.Count > 0 && string.IsNullOrWhiteSpace(pageLines[0]))
        {
            pageLines.RemoveAt(0);
        }

        while (pageLines.Count > 0 && string.IsNullOrWhiteSpace(pageLines[pageLines.Count - 1]))
        {
            pageLines.RemoveAt(pageLines.Count - 1);
        }

        if (pageLines.Count > 0)
        {
            pages.Add(string.Join("\n", pageLines));
        }
    }

    public void NextPage()
    {
        MovePageBy(1);
    }

    public void PreviousPage()
    {
        MovePageBy(-1);
    }

    private bool MovePageBy(int pageDelta)
    {
        if (pages.Count == 0)
        {
            return false;
        }

        int targetPage = Mathf.Clamp(currentPage + pageDelta, 0, pages.Count - 1);

        if (targetPage == currentPage)
        {
            return false;
        }

        currentPage = targetPage;
        ShowPage(currentPage);
        return true;
    }

    private bool TryConsumeMouseWheelPage(out int pageDelta)
    {
        pageDelta = 0;

        if (!allowMouseWheelPaging)
        {
            return false;
        }

        float wheelDelta = ReadMouseWheelDelta();
        if (Mathf.Abs(wheelDelta) < mouseWheelDeadZone)
        {
            return false;
        }

        if (Time.unscaledTime < nextPageInputTime)
        {
            return false;
        }

        pageDelta = wheelDelta < 0f ? 1 : -1;
        nextPageInputTime = Time.unscaledTime + pageInputCooldownSeconds;
        return true;
    }

    private float ReadMouseWheelDelta()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.mouseScrollDelta.y * 120f;
#else
        return 0f;
#endif
    }

    private void ConfigureDisplayText()
    {
        if (!configureTextForVr || displayText == null)
        {
            return;
        }

        dragScrollThreshold = Mathf.Max(0.12f, dragScrollThreshold);
        mouseWheelDeadZone = Mathf.Max(0.001f, mouseWheelDeadZone);
        pageInputCooldownSeconds = Mathf.Max(0.18f, pageInputCooldownSeconds);
        maxCharactersPerLine = Mathf.Clamp(maxCharactersPerLine, 12, 38);
        maxLinesPerPage = Mathf.Clamp(maxLinesPerPage, 4, 7);

        displayText.fontSize = vrFontSize;
        displayText.alignment = TextAlignmentOptions.TopLeft;
        displayText.textWrappingMode = TextWrappingModes.Normal;
        displayText.overflowMode = TextOverflowModes.Truncate;
    }

    private void ShowPage(int index)
    {
        if (displayText == null || pages.Count == 0)
        {
            return;
        }

        displayText.text =
            pages[index] +
            $"\n\n<size=60%>Page {index + 1}/{pages.Count}" +
            (pages.Count > 1 ? " | Scroll or drag" : "") +
            "</size>";
    }

    private bool WasNextPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
            (Keyboard.current.rightArrowKey.wasPressedThisFrame ||
             Keyboard.current.pageDownKey.wasPressedThisFrame ||
             Keyboard.current.eKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.RightArrow) ||
            Input.GetKeyDown(KeyCode.PageDown) ||
            Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }

    private bool WasPreviousPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
            (Keyboard.current.leftArrowKey.wasPressedThisFrame ||
             Keyboard.current.pageUpKey.wasPressedThisFrame ||
             Keyboard.current.qKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.LeftArrow) ||
            Input.GetKeyDown(KeyCode.PageUp) ||
            Input.GetKeyDown(KeyCode.Q);
#else
        return false;
#endif
    }

}
