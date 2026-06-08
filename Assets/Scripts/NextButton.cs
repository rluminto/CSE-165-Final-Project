using UnityEngine;
using TMPro;

public class NextButton : MonoBehaviour
{
    [SerializeField]
    private WhiteboardController whiteboard;

    [SerializeField]
    private bool showAsFallbackButton = false;

    private void Start()
    {
        if (!showAsFallbackButton)
        {
            gameObject.SetActive(false);
            return;
        }

        WhiteboardPageButtonStyler.Apply(gameObject, whiteboard, ">");
    }

    public void Press()
    {
        if (whiteboard != null)
        {
            whiteboard.NextPage();
        }
    }

    private void OnMouseDown()
    {
        Press();
    }
}
