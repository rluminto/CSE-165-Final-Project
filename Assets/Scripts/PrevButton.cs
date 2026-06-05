using UnityEngine;

public class PrevButton : MonoBehaviour
{
    [SerializeField]
    private WhiteboardController whiteboard;

    public void Press()
    {
        whiteboard.PreviousPage();
    }
}