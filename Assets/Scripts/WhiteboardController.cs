using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class WhiteboardController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text displayText;

    [Header("Paging")]
    [SerializeField] private int charactersPerPage = 750;

    private List<string> pages = new();
    private int currentPage = 0;

    public int CurrentPage => currentPage + 1;
    public int TotalPages => pages.Count;

    public void SetResponse(string response)
    {
        pages.Clear();
        currentPage = 0;

        if (string.IsNullOrEmpty(response))
        {
            displayText.text = "";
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
        displayText.text =
            pages[index] +
            $"\n\n<size=60%>Page {index + 1}/{pages.Count}</size>";
    }
}