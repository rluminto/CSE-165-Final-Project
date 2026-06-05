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
    [SerializeField] private int charactersPerPage = 420;
    [SerializeField] private bool allowKeyboardPaging = true;

    private List<string> pages = new();
    private int currentPage = 0;

    public int CurrentPage => currentPage + 1;
    public int TotalPages => pages.Count;

    private void Update()
    {
        if (!allowKeyboardPaging || pages.Count <= 1)
        {
            return;
        }

        if (WasNextPressed())
        {
            NextPage();
        }
        else if (WasPreviousPressed())
        {
            PreviousPage();
        }
    }

    public void SetResponse(string response)
    {
        pages.Clear();
        currentPage = 0;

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

    private void SplitIntoPages(string text)
    {
        int start = 0;

        while (start < text.Length)
        {
            int length = Mathf.Min(charactersPerPage,
                text.Length - start);

            int end = start + length;

            if (end < text.Length)
            {
                int lastSpace =
                    text.LastIndexOf(' ', end - 1, length);

                if (lastSpace > start)
                {
                    end = lastSpace;
                }
            }

            pages.Add(
                text.Substring(start, end - start)
            );

            start = end;
        }
    }

    public void NextPage()
    {
        if (currentPage >= pages.Count - 1)
            return;

        currentPage++;

        ShowPage(currentPage);
    }

    public void PreviousPage()
    {
        if (currentPage <= 0)
            return;

        currentPage--;

        ShowPage(currentPage);
    }

    private void ShowPage(int index)
    {
        if (displayText == null || pages.Count == 0)
        {
            return;
        }

        displayText.text =
            pages[index] +
            $"\n\n<size=60%>Page {index + 1}/{pages.Count}</size>";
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
