using UnityEngine;

public interface IWorldInteractable
{
    void Press();
}

public interface IWorldDragInteractable
{
    void BeginDrag(RaycastHit hit);
    void Drag(Ray ray);
    void EndDrag();
}

public class ControllerRaycast : MonoBehaviour
{
    [SerializeField]
    private float maxDistance = 20f;

    private IWorldDragInteractable activeDrag;

    void Update()
    {
        Ray ray = new Ray(
            transform.position,
            transform.forward);

        if (activeDrag != null)
        {
            if (OVRInput.GetUp(OVRInput.Button.PrimaryIndexTrigger))
            {
                activeDrag.EndDrag();
                activeDrag = null;
                return;
            }

            if (OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger))
            {
                activeDrag.Drag(ray);
                return;
            }
        }

        if (!OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger))
            return;

        if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                maxDistance))
        {
            if (TryGetComponentOnHit(hit.collider, out IWorldDragInteractable dragInteractable))
            {
                activeDrag = dragInteractable;
                activeDrag.BeginDrag(hit);
                return;
            }

            if (TryGetComponentOnHit(hit.collider, out IWorldInteractable interactable))
            {
                interactable.Press();
                return;
            }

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

    private bool TryGetComponentOnHit<T>(Collider hitCollider, out T match) where T : class
    {
        foreach (MonoBehaviour component in hitCollider.GetComponents<MonoBehaviour>())
        {
            if (component is T typedComponent)
            {
                match = typedComponent;
                return true;
            }
        }

        match = null;
        return false;
    }
}
