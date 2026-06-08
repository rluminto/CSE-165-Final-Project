using System;
using UnityEngine;
using UnityEngine.XR;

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

public interface IWorldGripInteractable
{
    void BeginGrip(RaycastHit hit, Ray ray, Vector3 controllerPosition, Quaternion controllerRotation);
    void Grip(Ray ray, Vector3 controllerPosition, Quaternion controllerRotation);
    void EndGrip();
}

public class ControllerRaycast : MonoBehaviour
{
    [SerializeField]
    private float maxDistance = 12f;

    [SerializeField]
    private float sphereCastRadius = 0.035f;

    [SerializeField]
    private float triggerPressThreshold = 0.45f;

    [SerializeField]
    private Color readyColor = new Color(0.12f, 0.72f, 0.9f, 0.82f);

    [SerializeField]
    private Color hitColor = new Color(0.25f, 0.95f, 1f, 0.95f);

    [SerializeField]
    private Color leftReadyColor = new Color(0.2f, 0.85f, 0.45f, 0.72f);

    [SerializeField]
    private Color leftHitColor = new Color(0.42f, 1f, 0.6f, 0.95f);

    [SerializeField]
    private float pointerSmoothing = 18f;

    [SerializeField]
    private Vector3 pointerEulerOffset = new Vector3(0f, 0f, 0f);

    [SerializeField]
    private bool useRightControllerTrigger;

    private IWorldDragInteractable activeDrag;
    private LineRenderer lineRenderer;
    private Transform reticle;
    private InputDevice xrDevice;
    private bool wasTriggerPressed;
    private bool wasGripPressed;
    private bool hasDisplayedEndPoint;
    private Vector3 displayedEndPoint;

    private OVRInput.Button TriggerButton =>
        useRightControllerTrigger
            ? OVRInput.Button.SecondaryIndexTrigger
            : OVRInput.Button.PrimaryIndexTrigger;

    private OVRInput.Axis1D TriggerAxis =>
        useRightControllerTrigger
            ? OVRInput.Axis1D.SecondaryIndexTrigger
            : OVRInput.Axis1D.PrimaryIndexTrigger;

    private OVRInput.Button GripButton =>
        useRightControllerTrigger
            ? OVRInput.Button.SecondaryHandTrigger
            : OVRInput.Button.PrimaryHandTrigger;

    private OVRInput.Axis1D GripAxis =>
        useRightControllerTrigger
            ? OVRInput.Axis1D.SecondaryHandTrigger
            : OVRInput.Axis1D.PrimaryHandTrigger;

    private OVRInput.Controller OvrController =>
        useRightControllerTrigger
            ? OVRInput.Controller.RTouch
            : OVRInput.Controller.LTouch;

    private void Awake()
    {
        useRightControllerTrigger = IsRightControllerTransform(transform);
        BuildPointerVisuals();
    }

    void Update()
    {
        Ray ray = BuildControllerRay(out Vector3 controllerPosition, out Quaternion controllerRotation);
        bool triggerPressed = IsTriggerPressed();
        bool triggerDown = triggerPressed && !wasTriggerPressed;
        bool triggerUp = !triggerPressed && wasTriggerPressed;
        bool gripPressed = IsGripPressed();
        bool gripDown = gripPressed && !wasGripPressed;
        bool gripUp = !gripPressed && wasGripPressed;
        bool hasHit = TryGetBestHit(ray, out RaycastHit hit);

        UpdatePointerVisual(ray, hasHit, hit);

        if (activeGrip != null)
        {
            if (gripUp || !gripPressed)
            {
                activeGrip.EndGrip();
                activeGrip = null;
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }

            activeGrip.Grip(ray, controllerPosition, controllerRotation);
            wasGripPressed = gripPressed;
            wasTriggerPressed = triggerPressed;
            return;
        }

        if (gripDown && hasHit && TryGetComponentOnHit(hit.collider, out IWorldGripInteractable gripInteractable))
        {
            activeGrip = gripInteractable;
            activeGrip.BeginGrip(hit, ray, controllerPosition, controllerRotation);
            wasGripPressed = gripPressed;
            wasTriggerPressed = triggerPressed;
            return;
        }

        if (activeDrag != null)
        {
            if (triggerUp || !triggerPressed)
            {
                activeDrag.EndDrag();
                activeDrag = null;
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }

            if (triggerPressed)
            {
                activeDrag.Drag(ray);
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }
        }

        if (!triggerDown)
        {
            wasGripPressed = gripPressed;
            wasTriggerPressed = triggerPressed;
            return;
        }

        if (hasHit)
        {
            if (TryGetComponentOnHit(hit.collider, out IWorldInteractable interactable))
            {
                interactable.Press();
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }

            if (TryGetComponentOnHit(hit.collider, out IWorldDragInteractable dragInteractable))
            {
                activeDrag = dragInteractable;
                activeDrag.BeginDrag(hit);
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }

            NextButton next =
                hit.collider.GetComponent<NextButton>();

            if (next != null)
            {
                next.Press();
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }

            PrevButton prev =
                hit.collider.GetComponent<PrevButton>();

            if (prev != null)
            {
                prev.Press();
                wasGripPressed = gripPressed;
                wasTriggerPressed = triggerPressed;
                return;
            }
        }

        wasGripPressed = gripPressed;
        wasTriggerPressed = triggerPressed;
    }

    private IWorldGripInteractable activeGrip;

    private bool TryGetComponentOnHit<T>(Collider hitCollider, out T match) where T : class
    {
        foreach (MonoBehaviour component in hitCollider.GetComponentsInParent<MonoBehaviour>(true))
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

    private bool TryGetBestHit(Ray ray, out RaycastHit bestHit)
    {
        RaycastHit[] hits = Physics.SphereCastAll(
            ray,
            sphereCastRadius,
            maxDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);

        if (hits.Length == 0)
        {
            hits = Physics.RaycastAll(
                ray,
                maxDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
        }

        if (hits.Length == 0)
        {
            bestHit = default;
            return false;
        }

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (TryGetComponentOnHit(hit.collider, out IWorldDragInteractable _) ||
                TryGetComponentOnHit(hit.collider, out IWorldGripInteractable _) ||
                TryGetComponentOnHit(hit.collider, out IWorldInteractable _) ||
                hit.collider.GetComponent<NextButton>() != null ||
                hit.collider.GetComponent<PrevButton>() != null)
            {
                bestHit = hit;
                return true;
            }
        }

        bestHit = default;
        return false;
    }

    private bool IsTriggerPressed()
    {
        if (OVRInput.Get(TriggerButton, OvrController) ||
            OVRInput.Get(TriggerAxis, OvrController) >= triggerPressThreshold)
        {
            return true;
        }

        InputDevice device = GetInputDevice();
        if (!device.isValid)
        {
            return false;
        }

        if (device.TryGetFeatureValue(CommonUsages.triggerButton, out bool triggerButton) && triggerButton)
        {
            return true;
        }

        return device.TryGetFeatureValue(CommonUsages.trigger, out float triggerValue) &&
            triggerValue >= triggerPressThreshold;
    }

    private bool IsGripPressed()
    {
        if (OVRInput.Get(GripButton, OvrController) ||
            OVRInput.Get(GripAxis, OvrController) >= triggerPressThreshold)
        {
            return true;
        }

        InputDevice device = GetInputDevice();
        if (!device.isValid)
        {
            return false;
        }

        if (device.TryGetFeatureValue(CommonUsages.gripButton, out bool gripButton) && gripButton)
        {
            return true;
        }

        return device.TryGetFeatureValue(CommonUsages.grip, out float gripValue) &&
            gripValue >= triggerPressThreshold;
    }

    private InputDevice GetInputDevice()
    {
        if (xrDevice.isValid)
        {
            return xrDevice;
        }

        InputDeviceCharacteristics hand =
            useRightControllerTrigger
                ? InputDeviceCharacteristics.Right
                : InputDeviceCharacteristics.Left;

        var devices = new System.Collections.Generic.List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Controller | hand,
            devices);

        xrDevice = devices.Count > 0 ? devices[0] : default;
        return xrDevice;
    }

    private Ray BuildControllerRay(out Vector3 controllerPosition, out Quaternion controllerRotation)
    {
        Vector3 origin = transform.position;
        Quaternion pointerRotation = transform.rotation * Quaternion.Euler(pointerEulerOffset);
        Transform space = FindTrackingSpace();

        if (space == null || (origin - space.position).sqrMagnitude > 0.0025f)
        {
            controllerPosition = origin;
            controllerRotation = transform.rotation;
            return new Ray(origin, pointerRotation * Vector3.forward);
        }

        if (TryGetControllerPoseFallback(out Vector3 fallbackPosition, out Quaternion fallbackRotation))
        {
            controllerPosition = fallbackPosition;
            controllerRotation = fallbackRotation;
            pointerRotation = fallbackRotation * Quaternion.Euler(pointerEulerOffset);
            return new Ray(fallbackPosition, pointerRotation * Vector3.forward);
        }

        controllerPosition = transform.position;
        controllerRotation = transform.rotation;
        return new Ray(transform.position, transform.forward);
    }

    private bool TryGetControllerPoseFallback(out Vector3 position, out Quaternion rotation)
    {
        OVRInput.Controller controller = OvrController;
        Vector3 localPosition = OVRInput.GetLocalControllerPosition(controller);
        Quaternion localRotation = OVRInput.GetLocalControllerRotation(controller);

        if (localPosition.sqrMagnitude > 0.0001f)
        {
            Transform space = FindTrackingSpace();
            if (space != null)
            {
                position = space.TransformPoint(localPosition);
                rotation = space.rotation * localRotation;
                return true;
            }
        }

        InputDevice device = GetInputDevice();
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 xrPosition) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion xrRotation))
        {
            Transform space = FindTrackingSpace();
            if (space != null)
            {
                position = space.TransformPoint(xrPosition);
                rotation = space.rotation * xrRotation;
                return true;
            }
        }

        position = transform.position;
        rotation = transform.rotation;
        return false;
    }

    private Transform FindTrackingSpace()
    {
        Transform current = transform;
        while (current != null)
        {
            if (current.name == "TrackingSpace")
            {
                return current;
            }

            current = current.parent;
        }

        OVRCameraRig cameraRig = FindAnyObjectByType<OVRCameraRig>();
        return cameraRig != null ? cameraRig.trackingSpace : null;
    }

    private void BuildPointerVisuals()
    {
        GameObject lineObject = new GameObject(useRightControllerTrigger ? "Right Coach Pointer" : "Left Coach Pointer");
        lineObject.transform.SetParent(transform, false);

        lineRenderer = lineObject.AddComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = 0.012f;
        lineRenderer.endWidth = 0.004f;
        lineRenderer.numCapVertices = 4;
        lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        Color ready = GetReadyColor();
        lineRenderer.startColor = ready;
        lineRenderer.endColor = new Color(ready.r, ready.g, ready.b, 0.18f);

        GameObject reticleObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        reticleObject.name = useRightControllerTrigger ? "Right Coach Reticle" : "Left Coach Reticle";
        reticleObject.transform.SetParent(transform, false);
        reticleObject.transform.localScale = Vector3.one * 0.045f;
        Destroy(reticleObject.GetComponent<Collider>());

        reticle = reticleObject.transform;
        Renderer reticleRenderer = reticleObject.GetComponent<Renderer>();
        if (reticleRenderer != null)
        {
            reticleRenderer.material.color = GetHitColor();
        }
    }

    private void UpdatePointerVisual(Ray ray, bool hasHit, RaycastHit hit)
    {
        if (lineRenderer == null)
        {
            return;
        }

        Vector3 targetEndPoint = hasHit ? hit.point : ray.GetPoint(maxDistance);
        if (!hasDisplayedEndPoint)
        {
            displayedEndPoint = targetEndPoint;
            hasDisplayedEndPoint = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-pointerSmoothing * Time.deltaTime);
            displayedEndPoint = Vector3.Lerp(displayedEndPoint, targetEndPoint, t);
        }

        Color startColor = hasHit ? GetHitColor() : GetReadyColor();

        lineRenderer.SetPosition(0, ray.origin);
        lineRenderer.SetPosition(1, displayedEndPoint);
        lineRenderer.startColor = startColor;
        lineRenderer.endColor = new Color(startColor.r, startColor.g, startColor.b, hasHit ? 0.45f : 0.16f);

        if (reticle == null)
        {
            return;
        }

        reticle.gameObject.SetActive(hasHit);
        if (hasHit)
        {
            reticle.position = displayedEndPoint;
            reticle.localScale = Vector3.one * (TryGetComponentOnHit(hit.collider, out IWorldInteractable _) ||
                TryGetComponentOnHit(hit.collider, out IWorldDragInteractable _)
                    ? 0.055f
                    : 0.035f);
        }
    }

    private Color GetReadyColor()
    {
        return useRightControllerTrigger ? readyColor : leftReadyColor;
    }

    private Color GetHitColor()
    {
        return useRightControllerTrigger ? hitColor : leftHitColor;
    }

    private bool IsRightControllerTransform(Transform target)
    {
        Transform current = target;
        while (current != null)
        {
            if (current.name.Contains("Right"))
            {
                return true;
            }

            if (current.name.Contains("Left"))
            {
                return false;
            }

            current = current.parent;
        }

        return true;
    }
}
