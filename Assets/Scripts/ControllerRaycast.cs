using UnityEngine;

public class ControllerRaycast : MonoBehaviour
{
    [SerializeField]
    private float maxDistance = 20f;

    void Update()
    {
        if (!OVRInput.GetDown(
            OVRInput.Button.PrimaryIndexTrigger))
            return;

        Ray ray = new Ray(
            transform.position,
            transform.forward);

        if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                maxDistance))
        {
            NextButton next =
                hit.collider.GetComponent<NextButton>();

            if (next != null)
            {
                next.Press();
                return;
            }

            PrevButton prev =
                hit.collider.GetComponent<PrevButton>();

            if (prev != null)
            {
                prev.Press();
                return;
            }
        }
    }
}