using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ToxicDepths;
using ToxicDepths.Mining;
using ToxicDepths.UI;

[RequireComponent(typeof(CharacterController), typeof(PlayerVitals))]
[DisallowMultipleComponent]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 8.5f;
    [Tooltip("Downward acceleration in meters per second squared.")]
    [SerializeField] private float gravity = -20f;

    [Header("Jumping")]
    [Tooltip("Jump height in meters. Set to 0 to disable jumping.")]
    [SerializeField, Min(0f)] private float jumpHeight = 1.5f;

    [Header("Mouse Look")]
    [Tooltip("The camera must be a child of the player.")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("Rigged MushroomPlayer. Only the head and cap are hidden from the player camera.")]
    [SerializeField] private Transform playerModel;
    [Tooltip("Pickaxe root. Its camera-relative pose is transferred to the right hand.")]
    [SerializeField] private GameObject firstPersonHeldItem;
    [Tooltip("Rotation in degrees per pixel of mouse movement.")]
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.1f;
    [SerializeField, Range(0f, 89f)] private float maxLookAngle = 85f;

    private CharacterController controller;
    private PlayerVitals vitals;
    private PlayerMining mining;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private float verticalVelocity;
    private float cameraPitch;
    private float cameraYaw;
    private Vector2 mouseAxes;
    internal FirstPersonBody Body { get; private set; }
    private bool controlsPaused;
    private float pauseTimeScale;
    private PauseMenu pauseMenu;
    private readonly List<Canvas> playerHud = new();
    private InteractionHUD interactionHud;
    private bool shopOpen;
    private IConversation activeConversation;
    private readonly List<Canvas> hiddenHud = new();
    private int controlsResumedFrame;

    internal bool IsInConversation => activeConversation != null;
    private bool HasModalInput => shopOpen || IsInConversation;

    public bool CanUseTools => isActiveAndEnabled && Application.isFocused &&
        !controlsPaused && !HasModalInput && Time.timeScale > 0f && Cursor.lockState == CursorLockMode.Locked &&
        Time.frameCount > controlsResumedFrame;

    private void OnValidate()
    {
        // Die Schwerkraft muss nach unten wirken, damit die Sprungberechnung gueltig bleibt.
        gravity = -Mathf.Max(Mathf.Abs(gravity), 0.01f);
        jumpHeight = Mathf.Max(0f, jumpHeight);
        sprintSpeed = Mathf.Max(moveSpeed, sprintSpeed);
    }

    private bool InitializePlayer()
    {
        controller = GetComponent<CharacterController>();
        vitals = GetComponent<PlayerVitals>();
        TryGetComponent(out mining);

        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>();
        }

        if (playerCamera == null || playerCamera.transform == transform ||
            !playerCamera.transform.IsChildOf(transform))
        {
            Debug.LogError("PlayerMovement: Weise eine Kamera auf einem Kindobjekt des Spielers zu.", this);
            return false;
        }

        ApplyLookSettings();
        cameraPitch = Mathf.DeltaAngle(0f, playerCamera.transform.localEulerAngles.x);
        cameraYaw = playerCamera.transform.localEulerAngles.y;

        if (playerModel != null && Body == null)
        {
            try { Body = new FirstPersonBody(playerModel, playerCamera); }
            catch (System.InvalidOperationException error)
            {
                Debug.LogError(error.Message, playerModel);
                playerModel.gameObject.SetActive(false);
            }
        }

        // Bindings direkt im Code: kein zusaetzliches Input-Actions-Asset erforderlich.
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");

        lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        sprintAction.AddBinding("<Keyboard>/rightShift");
        return true;
    }

    private void Start()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>())
        {
            if (canvas.gameObject.scene != gameObject.scene || !canvas.enabled) continue;
            if (canvas.TryGetComponent(out InteractionHUD tooltipHud)) interactionHud = tooltipHud;
            if (canvas.TryGetComponent<StaminaBar>(out _) || canvas.TryGetComponent<EnergyBar>(out _) ||
                canvas.TryGetComponent<CurrencyCount>(out _) || canvas.TryGetComponent<HotbarController>(out _) ||
                canvas.GetComponentInChildren<DynamicCrosshair>(true) != null)
                playerHud.Add(canvas);
        }
        ApplyPauseSettings();
    }

    private void ApplyLookSettings()
    {
        mouseAxes = new Vector2(GameSettings.Sensitivity("XSensitivity"), GameSettings.Sensitivity("YSensitivity"))
            / GameSettings.DefaultSensitivity;
        if (GameSettings.Inverted) mouseAxes.y *= -1f;
        playerCamera.fieldOfView = GameSettings.FieldOfView;
        GameSettings.ApplyAntiAliasing(playerCamera);
    }

    private void ApplyPauseSettings()
    {
        ApplyLookSettings();
        bool showHud = GameSettings.ShowHud;
        foreach (Canvas canvas in playerHud)
            if (canvas != null) canvas.enabled = showHud;
        if (interactionHud != null) interactionHud.ApplyTooltipPreference();
        vitals.ApplyStatusEffectPreference();
    }

    private void OnEnable()
    {
        // Auch ohne Scene-/Domain-Reload die Eingaben bei jedem Play-Start neu anlegen.
        if (!InitializePlayer())
        {
            enabled = false;
            return;
        }

        moveAction.Enable();
        lookAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
        controlsPaused = false;
        shopOpen = false;
        controlsResumedFrame = Time.frameCount;
        if (firstPersonHeldItem != null)
            firstPersonHeldItem.SetActive(mining == null || mining.ShouldShowPickaxe);
        SetCursorLocked(Application.isFocused);
    }

    private void OnDisable()
    {
        DisposeInputActions();
        ClosePause();
        if (activeConversation != null) activeConversation.Close();
        if (vitals != null) vitals.StopSprint();
        verticalVelocity = 0f;
        if (firstPersonHeldItem != null) firstPersonHeldItem.SetActive(false);
        SetCursorLocked(false);
    }

    private void OnDestroy()
    {
        DisposeInputActions();
        Body?.Dispose();
        pauseMenu?.Dispose();
    }

    private void DisposeInputActions()
    {
        moveAction?.Dispose();
        lookAction?.Dispose();
        jumpAction?.Dispose();
        sprintAction?.Dispose();
        moveAction = null;
        lookAction = null;
        jumpAction = null;
        sprintAction = null;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        controlsResumedFrame = Time.frameCount;

        if (!hasFocus)
        {
            SetCursorLocked(false);
        }
        else if (!controlsPaused && !HasModalInput)
        {
            SetCursorLocked(true);
        }
    }

    internal void SetShopOpen(bool open)
    {
        shopOpen = open;
        UpdateInteractionCursor();
    }

    internal bool TryBeginConversation(IConversation conversation)
    {
        if (!isActiveAndEnabled || controlsPaused || HasModalInput) return false;

        activeConversation = conversation;
        RefreshConversationPresentation();
        UpdateInteractionCursor();
        return true;
    }

    internal void EndConversation(IConversation conversation)
    {
        if (activeConversation != conversation) return;

        activeConversation = null;
        RefreshConversationPresentation();
        UpdateInteractionCursor();
    }

    private void RefreshConversationPresentation()
    {
        if (IsInConversation)
        {
            foreach (var canvas in FindObjectsByType<Canvas>())
            {
                if (canvas.gameObject.scene == gameObject.scene && canvas.enabled &&
                    canvas.rootCanvas.renderMode != RenderMode.WorldSpace)
                    hiddenHud.Add(canvas);
            }

            foreach (var canvas in hiddenHud) canvas.enabled = false;
        }
        else
        {
            foreach (var canvas in hiddenHud)
            {
                if (canvas != null) canvas.enabled = true;
            }

            hiddenHud.Clear();
        }

        if (firstPersonHeldItem != null)
            firstPersonHeldItem.SetActive(isActiveAndEnabled && !IsInConversation &&
                (mining == null || mining.ShouldShowPickaxe));
        if (mining != null && mining.isActiveAndEnabled) mining.RefreshHeldItemVisibility();
    }

    private void UpdateInteractionCursor()
    {
        controlsResumedFrame = Time.frameCount;
        SetCursorLocked(!HasModalInput && !controlsPaused && isActiveAndEnabled && Application.isFocused);
    }

    internal void Collapse()
    {
        enabled = false;
        if (mining != null) mining.enabled = false;
        if (TryGetComponent(out ShredderShop shop)) shop.enabled = false;
        gameObject.AddComponent<PlayerDefeat>().Begin(playerCamera, controller);
    }

    private void OpenPause()
    {
        pauseMenu ??= new PauseMenu(gameObject.scene, ClosePause, LeavePausedScene, ApplyPauseSettings);
        pauseTimeScale = Time.timeScale;
        controlsPaused = true;
        Time.timeScale = 0f;
        vitals.StopSprint();
        UpdateInteractionCursor();
        pauseMenu.SetVisible(true);
    }

    private void ClosePause()
    {
        if (!controlsPaused) return;

        controlsPaused = false;
        Time.timeScale = pauseTimeScale;
        pauseMenu.SetVisible(false);
        PlayerPrefs.Save();
        UpdateInteractionCursor();
    }

    private void LeavePausedScene(string scene)
    {
        if (!controlsPaused) return;

        ClosePause();
        SetCursorLocked(false);
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
    }

    private void Update()
    {
        bool escape = Keyboard.current?.escapeKey.wasPressedThisFrame ?? false;
        if (controlsPaused)
        {
            if (escape) pauseMenu.Back();
            return;
        }
        if (HasModalInput)
        {
            if (activeConversation != null && escape) activeConversation.Close();
            if (Time.deltaTime > 0f) Move(false);
            return;
        }
        if (escape && Time.timeScale > 0f && Application.isFocused && Time.frameCount > controlsResumedFrame)
        {
            OpenPause();
            return;
        }

        bool controlsActive = Application.isFocused;
        if (controlsActive && Cursor.lockState != CursorLockMode.Locked)
        {
            SetCursorLocked(true);
            controlsResumedFrame = Time.frameCount;
        }
        if (Time.deltaTime <= 0f) return;
        if (controlsActive && Time.frameCount > controlsResumedFrame && Cursor.lockState == CursorLockMode.Locked)
            Look();
        Move(controlsActive);
    }

    private void Look()
    {
        // Mausdelta ist bereits die Bewegung dieses Frames: kein Time.deltaTime.
        Vector2 look = Vector2.Scale(lookAction.ReadValue<Vector2>(), mouseAxes) * mouseSensitivity;
        transform.Rotate(Vector3.up, look.x, Space.World);

        cameraPitch = Mathf.Clamp(cameraPitch - look.y, -maxLookAngle, maxLookAngle);
        // Die im Inspector eingestellte Blickrichtung des Modells beibehalten.
        playerCamera.transform.localRotation = Quaternion.Euler(cameraPitch, cameraYaw, 0f);
        Body?.LookDown(cameraPitch);
    }

    private void Move(bool controlsActive)
    {
        Vector2 input = controlsActive ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        input = Vector2.ClampMagnitude(input, 1f);
        // Auch bei einer um 180 Grad gedrehten Kamera bewegt W nach vorne.
        Vector3 forward = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        bool wantsToSprint = controlsActive && input.sqrMagnitude > 0.01f && sprintAction.IsPressed() &&
            (mining == null || !mining.IsCarryingOre);
        float sprintFraction = vitals.UpdateSprint(wantsToSprint, Time.deltaTime);
        if (vitals.IsDefeated) return;
        float speed = Mathf.Lerp(moveSpeed, Mathf.Max(moveSpeed, sprintSpeed), sprintFraction);
        Vector3 velocity = (right * input.x + forward * input.y) * speed;

        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        float downwardGravity = -Mathf.Max(Mathf.Abs(gravity), 0.01f);
        if (controlsActive && grounded && verticalVelocity <= 0f &&
            jumpHeight > 0f && jumpAction.WasPressedThisFrame())
        {
            // v = sqrt(2 * g * h): die Inspector-Einstellung bestimmt die Sprunghoehe.
            verticalVelocity = Mathf.Sqrt(2f * -downwardGravity * jumpHeight);
        }

        verticalVelocity += downwardGravity * Time.deltaTime;
        velocity.y = verticalVelocity;
        CollisionFlags collisions = controller.Move(velocity * Time.deltaTime);
        if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }
    }

    // Scanner and mining apply the active hand grips after the walking pose.
    private void LateUpdate()
    {
        Body?.Animate(controller, moveSpeed, sprintSpeed);
    }

    internal void HoldTool(Transform item, Vector3 position, Quaternion rotation, Vector3 contact)
    {
        if (Body != null) Body.Hold(item, position, rotation, contact);
        else item.SetLocalPositionAndRotation(position, rotation);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
