using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class WhiteboardController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text displayText;

    [Header("Scrolling")]
    [SerializeField] private float dragScrollSensitivity = 10f;
    [SerializeField] private float scrollSmoothing = 18f;

    [Header("VR Readability")]
    [SerializeField] private bool configureTextForVr = true;
    [SerializeField] private float vrFontSize = 8.5f;
    [SerializeField] private int maxCharactersPerLine = 50;
    [SerializeField] private int maxLinesPerPage = 12;

    private readonly List<string> wrappedLines = new();
    private float targetScrollLine;
    private float displayedScrollLine;
    private int renderedStartLine = -1;

    private float MaxScrollLine => Mathf.Max(0, wrappedLines.Count - maxLinesPerPage);

    public int CurrentPage => Mathf.Clamp(Mathf.RoundToInt(displayedScrollLine) + 1, 1, TotalPages);
    public int TotalPages => Mathf.Max(1, Mathf.FloorToInt(MaxScrollLine) + 1);
    public bool HasMultiplePages => MaxScrollLine > 0.01f;
    public float ScrollProgress => MaxScrollLine <= 0.01f ? 0f : Mathf.Clamp01(displayedScrollLine / MaxScrollLine);
    public float VisibleScrollFraction => wrappedLines.Count <= 0
        ? 1f
        : Mathf.Clamp01((float)maxLinesPerPage / wrappedLines.Count);

    private void Awake()
    {
        ConfigureDisplayText();
    }

    private void Update()
    {
        if (Mathf.Abs(displayedScrollLine - targetScrollLine) <= 0.001f)
        {
            return;
        }

        float t = 1f - Mathf.Exp(-scrollSmoothing * Time.deltaTime);
        displayedScrollLine = Mathf.Lerp(displayedScrollLine, targetScrollLine, t);
        RenderVisibleLines();
    }

    public void SetResponse(string response)
    {
        wrappedLines.Clear();
        targetScrollLine = 0f;
        displayedScrollLine = 0f;
        renderedStartLine = -1;

        if (string.IsNullOrEmpty(response))
        {
            if (displayText != null)
            {
                displayText.text = "";
            }

            return;
        }

        wrappedLines.AddRange(WrapTextForBoard(response));
        if (wrappedLines.Count == 0)
        {
            wrappedLines.Add(response);
        }

        RenderVisibleLines(force: true);
    }

    public void ScrollByDragDelta(float localVerticalDelta)
    {
        if (!HasMultiplePages)
        {
            return;
        }

        targetScrollLine = Mathf.Clamp(
            targetScrollLine + localVerticalDelta * dragScrollSensitivity,
            0f,
            MaxScrollLine);
    }

    public void ResetScrollGesture()
    {
        targetScrollLine = Mathf.Clamp(targetScrollLine, 0f, MaxScrollLine);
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

    public void NextPage()
    {
        ScrollByLineDelta(maxLinesPerPage);
    }

    public void PreviousPage()
    {
        ScrollByLineDelta(-maxLinesPerPage);
    }

    private void ScrollByLineDelta(float lineDelta)
    {
        targetScrollLine = Mathf.Clamp(targetScrollLine + lineDelta, 0f, MaxScrollLine);
    }

    private void ConfigureDisplayText()
    {
        if (!configureTextForVr || displayText == null)
        {
            return;
        }

        dragScrollSensitivity = Mathf.Max(1f, dragScrollSensitivity);
        scrollSmoothing = Mathf.Max(1f, scrollSmoothing);
        maxCharactersPerLine = Mathf.Clamp(maxCharactersPerLine, 12, 52);
        maxLinesPerPage = Mathf.Clamp(maxLinesPerPage, 4, 12);

        displayText.fontSize = vrFontSize;
        displayText.alignment = TextAlignmentOptions.TopLeft;
        displayText.textWrappingMode = TextWrappingModes.Normal;
        displayText.overflowMode = TextOverflowModes.Truncate;
        displayText.raycastTarget = false;
    }

    private void RenderVisibleLines(bool force = false)
    {
        if (displayText == null || wrappedLines.Count == 0)
        {
            return;
        }

        int startLine = Mathf.Clamp(Mathf.FloorToInt(displayedScrollLine), 0, Mathf.FloorToInt(MaxScrollLine));
        if (!force && startLine == renderedStartLine)
        {
            return;
        }

        renderedStartLine = startLine;

        int endLine = Mathf.Min(startLine + maxLinesPerPage, wrappedLines.Count);
        displayText.text = string.Join("\n", wrappedLines.GetRange(startLine, endLine - startLine));
    }

}
