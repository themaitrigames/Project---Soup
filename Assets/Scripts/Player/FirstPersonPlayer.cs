using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>First-person walking and looking. Move, Look, Sprint and Jump come from the project's input actions.</summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonPlayer : MonoBehaviour
{
    const float WadeDepth = -0.95f; // The ground may not be lower than this. Keeps the player out of the river.

    [SerializeField] InputActionAsset actions;
    [SerializeField] Transform view;
    [SerializeField] float walkSpeed = 3.2f, runSpeed = 5.6f, jumpHeight = 0.9f;
    [SerializeField] float mouseSensitivity = 0.09f, stickSensitivity = 160f;

    CharacterController controller;
    InputAction move, look, sprint, jump;
    Vector3 velocity;
    float pitch, eyeHeight;
    Spring nudge;

    /// <summary>Metres walked so far, for swaying the hands and the view.</summary>
    public float Distance { get; private set; }

    /// <summary>0 when standing, 1 when walking, more when running.</summary>
    public float Pace { get; private set; }

    /// <summary>How fast the view is turning, in degrees per second.</summary>
    public Vector2 TurnSpeed { get; private set; }

    /// <summary>Gives the view a small push, in degrees per second. It springs back.</summary>
    public void Nudge(float down, float roll = 0f) => nudge.velocity += new Vector3(down, 0f, roll);

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        eyeHeight = view.localPosition.y;
        move = actions.FindAction("Player/Move", true);
        look = actions.FindAction("Player/Look", true);
        sprint = actions.FindAction("Player/Sprint", true);
        jump = actions.FindAction("Player/Jump", true);
    }

    void OnEnable()
    {
        actions.FindActionMap("Player", true).Enable();
        Cursor.lockState = CursorLockMode.Locked;
    }

    void OnDisable()
    {
        actions.FindActionMap("Player", true).Disable();
        Cursor.lockState = CursorLockMode.None;
    }

    void Update()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        Look();
        Walk();
    }

    void Look()
    {
        Vector2 input = look.ReadValue<Vector2>();
        bool stick = look.activeControl != null && look.activeControl.device is Gamepad;
        if (!stick && Cursor.lockState != CursorLockMode.Locked) input = Vector2.zero;
        Vector2 turn = input * (stick ? stickSensitivity * Time.deltaTime : mouseSensitivity);
        pitch = Mathf.Clamp(pitch - turn.y, -85f, 80f);
        transform.Rotate(0f, turn.x, 0f);
        TurnSpeed = turn / Mathf.Max(Time.deltaTime, 0.001f);
    }

    void Walk()
    {
        Vector2 input = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        float speed = sprint.IsPressed() && input.y > 0.1f ? runSpeed : walkSpeed;
        Vector3 wanted = (transform.right * input.x + transform.forward * input.y) * speed;
        Vector3 flat = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), wanted, 28f * Time.deltaTime);
        flat = AvoidDeepWater(flat);

        velocity = new Vector3(flat.x, velocity.y, flat.z);
        if (controller.isGrounded)
        {
            velocity.y = -3f;
            if (jump.WasPressedThisFrame()) velocity.y = Mathf.Sqrt(2f * 18f * jumpHeight);
        }
        else velocity.y -= 18f * Time.deltaTime;

        Vector3 before = transform.position;
        controller.Move(velocity * Time.deltaTime);
        Vector3 moved = transform.position - before;
        moved.y = 0f;
        if (controller.isGrounded) Distance += moved.magnitude;
        Pace = Mathf.Lerp(Pace, moved.magnitude / Mathf.Max(Time.deltaTime, 0.001f) / walkSpeed, 1f - Mathf.Exp(-10f * Time.deltaTime));

        float bob = Mathf.Sin(Distance * 4.2f) * 0.018f * Mathf.Min(Pace, 1.5f);
        view.localPosition = new Vector3(0f, eyeHeight + bob, 0f);
        nudge.Follow(Vector3.zero, 260f, 18f, Time.deltaTime);
        view.localRotation = Quaternion.Euler(pitch, 0f, 0f) * Quaternion.Euler(nudge.value);
    }

    // Slides along the shore instead of walking into the river or a lake. Bridges are fine.
    Vector3 AvoidDeepWater(Vector3 flat)
    {
        if (flat.sqrMagnitude < 0.01f || CanStand(flat)) return flat;
        var alongX = new Vector3(flat.x, 0f, 0f);
        var alongZ = new Vector3(0f, 0f, flat.z);
        if (Mathf.Abs(flat.x) > 0.3f && CanStand(alongX)) return alongX;
        if (Mathf.Abs(flat.z) > 0.3f && CanStand(alongZ)) return alongZ;
        return Vector3.zero;
    }

    bool CanStand(Vector3 direction)
    {
        Vector3 ahead = transform.position + direction.normalized * 0.5f + Vector3.up * 1f;
        // A ball, because a ray falls through the gaps between the planks of a bridge.
        return !Physics.SphereCast(ahead, 0.1f, Vector3.down, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.point.y > WadeDepth;
    }
}
