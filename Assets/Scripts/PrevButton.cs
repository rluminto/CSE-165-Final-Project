using UnityEngine;
using TMPro;

public class PrevButton : MonoBehaviour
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

        WhiteboardPageButtonStyler.Apply(gameObject, whiteboard, "<");
    }

    public void Press()
    {
        if (whiteboard != null)
        {
            whiteboard.PreviousPage();
        }
    }

    private void OnMouseDown()
    {
        Press();
    }
}

public static class WhiteboardPageButtonStyler
{
    public static void Apply(GameObject button, WhiteboardController whiteboard, string label)
    {
        if (button == null)
        {
            return;
        }

        button.transform.localScale = new Vector3(0.11f, 0.075f, 0.045f);

        Renderer renderer = button.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = new Color(0.07f, 0.32f, 0.48f);
        }

        TMP_FontAsset font = null;
        Material fontMaterial = null;

        if (whiteboard != null)
        {
            TMP_Text boardText = whiteboard.GetComponentInChildren<TMP_Text>();
            if (boardText != null)
            {
                font = boardText.font;
                fontMaterial = boardText.fontSharedMaterial;
            }
        }

        GameObject textObject = new GameObject(label + " Label");
        textObject.transform.SetParent(button.transform.parent, false);
        textObject.transform.localPosition = button.transform.localPosition + new Vector3(0f, 0f, -0.065f);
        textObject.transform.localRotation = Quaternion.identity;
        textObject.transform.localScale = new Vector3(0.055f, 0.055f, 0.055f);

        TextMeshPro text = textObject.AddComponent<TextMeshPro>();
        text.text = label;
        text.fontSize = 16f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(1.4f, 1f);

        if (font != null)
        {
            text.font = font;
        }

        if (fontMaterial != null)
        {
            text.fontSharedMaterial = fontMaterial;
        }
    }
}
