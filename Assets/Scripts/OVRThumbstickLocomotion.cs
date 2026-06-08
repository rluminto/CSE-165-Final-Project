using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class OVRThumbstickLocomotion : MonoBehaviour
{
    [SerializeField] private Transform headTransform;
    [SerializeField] private float moveSpeed = 1.25f;
    [SerializeField] private float inputDeadZone = 0.18f;
    [SerializeField] private bool enableSmoothTurn = true;
    [SerializeField] private float smoothTurnSpeedDegrees = 85f;
    [SerializeField] private float turnDeadZone = 0.22f;
    [SerializeField] private bool keepStartingHeight = true;

    private readonly List<InputDevice> devices = new();
    private InputDevice leftDevice;
    private InputDevice rightDevice;
    private float startingHeight;
    private CharacterController characterController;

    private void Awake()
    {
        startingHeight = transform.position.y;
        EnsureCharacterController();
        ResolveHeadTransform();
    }

    private void Update()
    {
        ResolveHeadTransform();
        MoveWithLeftStick();
        SmoothTurnWithRightStick();
    }

    public void Configure(Transform headset)
    {
        headTransform = headset != null ? headset : headTransform;
    }

    private void MoveWithLeftStick()
    {
        Vector2 input = ReadThumbstick(true);
        if (input.sqrMagnitude < inputDeadZone * inputDeadZone)
        {
            return;
        }

        Vector3 forward = headTransform != null ? headTransform.forward : transform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 right = headTransform != null ? headTransform.right : transform.right;
        right.y = 0f;
        right.Normalize();

        Vector3 movement = (right * input.x + forward * input.y) * (moveSpeed * Time.deltaTime);

        if (characterController != null && characterController.enabled)
        {
            characterController.Move(movement);
        }
        else
        {
            transform.position += movement;
        }

        if (keepStartingHeight)
        {
            Vector3 position = transform.position;
            position.y = startingHeight;
            transform.position = position;
        }
    }

    private void EnsureCharacterController()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
        {
            characterController = gameObject.AddComponent<CharacterController>();
        }

        characterController.radius = 0.28f;
        characterController.height = 1.65f;
        characterController.center = new Vector3(0f, 0.75f, 0f);
        characterController.stepOffset = 0.22f;
        characterController.slopeLimit = 45f;
        characterController.minMoveDistance = 0.001f;
    }

    private void SmoothTurnWithRightStick()
    {
        if (!enableSmoothTurn)
        {
            return;
        }

        Vector2 input = ReadThumbstick(false);
        float turnInput = Mathf.Abs(input.x);
        if (turnInput < turnDeadZone)
        {
            return;
        }

        float scaledInput = Mathf.Sign(input.x) * Mathf.InverseLerp(turnDeadZone, 1f, turnInput);
        Vector3 pivot = headTransform != null ? headTransform.position : transform.position;
        transform.RotateAround(pivot, Vector3.up, scaledInput * smoothTurnSpeedDegrees * Time.deltaTime);
    }

    private Vector2 ReadThumbstick(bool leftHand)
    {
        OVRInput.Controller controller = leftHand ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        OVRInput.Axis2D axis = leftHand ? OVRInput.Axis2D.PrimaryThumbstick : OVRInput.Axis2D.SecondaryThumbstick;
        Vector2 input = OVRInput.Get(axis, controller);

        if (input.sqrMagnitude >= inputDeadZone * inputDeadZone)
        {
            return input;
        }

        InputDevice device = GetInputDevice(leftHand);
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 xrInput))
        {
            return xrInput;
        }

        return Vector2.zero;
    }

    private InputDevice GetInputDevice(bool leftHand)
    {
        InputDevice cachedDevice = leftHand ? leftDevice : rightDevice;
        if (cachedDevice.isValid)
        {
            return cachedDevice;
        }

        devices.Clear();
        InputDeviceCharacteristics hand =
            leftHand ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Controller | hand,
            devices);

        cachedDevice = devices.Count > 0 ? devices[0] : default;

        if (leftHand)
        {
            leftDevice = cachedDevice;
        }
        else
        {
            rightDevice = cachedDevice;
        }

        return cachedDevice;
    }

    private void ResolveHeadTransform()
    {
        if (headTransform != null)
        {
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            headTransform = mainCamera.transform;
            return;
        }

        GameObject centerEye = GameObject.Find("CenterEyeAnchor");
        if (centerEye != null)
        {
            headTransform = centerEye.transform;
        }
    }
}
