using UnityEngine;

public class NextButton : MonoBehaviour
{
    [SerializeField]
    private WhiteboardController whiteboard;

    public void Press()
    {
        whiteboard.NextPage();
    }
}