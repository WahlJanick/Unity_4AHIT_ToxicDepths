using ToxicDepths.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace ToxicDepths.Mining
{
    [System.Serializable]
    internal sealed class PickaxeTier
    {
        public string name;
        public Mesh mesh;
        public Material material;
        public Sprite icon;

        internal void ApplyTo(MeshFilter model)
        {
            model.sharedMesh = mesh;
            model.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    [AddComponentMenu("Toxic Depths/Mining/Player Mining")]
    [RequireComponent(typeof(PlayerVitals), typeof(PlayerMovement))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class PlayerMining : MonoBehaviour
    {
        internal const float SpeedPerTier = 0.2f;
        private const int PickaxeItem = 5;
        private const string ShopCounterLayer = "Shop Counter";

        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform heldPickaxe;
        [SerializeField] private HotbarController hotbar;
        [SerializeField] private DynamicCrosshair crosshair;
        [SerializeField] private Material oreOutlineMaterial;
        [SerializeField] private Sprite fallbackOreIcon;
        [SerializeField] private Sprite pickaxeIcon;
        [SerializeField] private GameObject droppedPickaxePrefab;

        [SerializeField] private PickaxeTier[] pickaxeUpgrades = System.Array.Empty<PickaxeTier>();

        [Header("Mining")]
        [SerializeField, Min(0.1f)] private float reach = 3f;
        [SerializeField, Min(1)] private int damagePerHit = 1;
        [Tooltip("Also consumes energy according to PlayerVitals.energyPerStamina.")]
        [SerializeField, Min(0f)] private float staminaPerSwing = 12f;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;

        [Header("Carrying and Throwing")]
        [SerializeField, Min(0.1f)] private float tapThrowSpeed = 3.2f;
        [FormerlySerializedAs("throwSpeed")]
        [SerializeField, Min(0.1f)] private float chargedThrowSpeed = 9f;
        [SerializeField, Min(0.05f)] private float throwChargeTime = 1.25f;
        [SerializeField] private Vector3 carryOffset = new Vector3(0f, -0.165f, 0.51f);

        [Header("Swing Animation")]
        [SerializeField, Min(0.1f)] private float swingDuration = 0.7f;
        [SerializeField, Range(0.3f, 0.7f)] private float impactTime = 0.45f;
        [SerializeField] private Vector3 windupEuler = new Vector3(-30f, 10f, -18f);
        [SerializeField] private Vector3 strikeEuler = new Vector3(48f, -12f, 25f);
        [SerializeField] private Vector3 windupOffset = new Vector3(0.035f, 0.085f, -0.09f);
        [SerializeField] private Vector3 strikeOffset = new Vector3(-0.135f, -0.065f, 0.115f);

        private PlayerVitals vitals;
        private PlayerMovement movement;
        private ShredderShop shop;
        private int shopCounterLayer;
        private ShredderPlacement placement;
        private Rigidbody displayedOutput;
        private PlayerItemThrower thrower;
        private static readonly Vector3 OutputPosition = new Vector3(0.21f, -0.165f, 0.46f);
        private static readonly Quaternion OutputRotation = Quaternion.Euler(-6f, -20f, -12f);
        private Transform outputGrip;
        private Vector3 outputContact;
        private MeshFilter outputMesh;
        private MeshRenderer outputRenderer;
        private OreChunk heldOre;
        private OreChunk outlinedOre;
        private Shredder outlinedShredder;
        private Transform carryGrip;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private bool poseCaptured;
        private bool holdToMine;
        private bool impactApplied;
        private float swingElapsed;
        private float retryAt;
        private bool hasPickaxe = true;
        private int interactionFrame = -1;

        private int pickaxeTier;
        private MeshFilter heldModel;
        private PickaxeTier standardPickaxe;
        internal PickaxeTier CurrentPickaxe => pickaxeTier == 0 ? null : pickaxeUpgrades[pickaxeTier - 1];
        internal PickaxeTier NextPickaxe => pickaxeTier < pickaxeUpgrades.Length ? pickaxeUpgrades[pickaxeTier] : null;
        internal string PickaxeName => CurrentPickaxe?.name ?? "Standard";
        internal float SwingRate => 1f + pickaxeTier * SpeedPerTier;
        internal float SwingDuration => swingDuration / SwingRate;
        internal int HitDamage => damagePerHit + pickaxeTier;
        public bool IsSwinging { get; private set; }
        public bool IsCarryingOre => heldOre != null;
        public bool HasPickaxe => hasPickaxe;
        internal bool CanUpgradePickaxe => hasPickaxe && NextPickaxe != null && heldModel != null;
        internal Camera ViewCamera => playerCamera;
        internal DynamicCrosshair AimCrosshair => crosshair;
        internal float ThrowChargeTime => throwChargeTime;
        internal bool InteractionUsedThisFrame => interactionFrame == Time.frameCount;
        internal void MarkInteractionUsed() => interactionFrame = Time.frameCount;
        internal float GetThrowSpeed(float charge) => Mathf.Lerp(tapThrowSpeed, chargedThrowSpeed, Mathf.Clamp01(charge));
        internal bool ShouldShowPickaxe => hasPickaxe && !IsCarryingOre &&
            (hotbar == null || hotbar.SelectedItem == PickaxeItem);
        public float SwingProgress => IsSwinging ? Mathf.Clamp01(swingElapsed / SwingDuration) : 0f;
        private bool CanInteract => isActiveAndEnabled && movement != null && movement.CanUseTools &&
            playerCamera != null;
        private float ImpactTime => crosshair != null ? crosshair.ImpactTime : impactTime;
        private bool HeldItemsVisible => movement.isActiveAndEnabled && !movement.IsInConversation;

        private void Awake()
        {
            if (heldPickaxe != null && droppedPickaxePrefab != null)
            {
                var baseModel = droppedPickaxePrefab.GetComponentInChildren<MeshFilter>(true);
                foreach (var model in heldPickaxe.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (baseModel == null || model.sharedMesh != baseModel.sharedMesh) continue;
                    heldModel = model;
                    standardPickaxe = new PickaxeTier
                    {
                        name = "Standard", mesh = model.sharedMesh, material = model.GetComponent<MeshRenderer>().sharedMaterial,
                        icon = pickaxeIcon
                    };
                    break;
                }
            }
            if (standardPickaxe == null) standardPickaxe = new PickaxeTier { icon = pickaxeIcon };
            vitals = GetComponent<PlayerVitals>();
            movement = GetComponent<PlayerMovement>();
            TryGetComponent(out shop);
            TryGetComponent(out thrower);
            shopCounterLayer = LayerMask.NameToLayer(ShopCounterLayer);
            TryGetComponent(out placement);
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        }

        private void Start()
        {
            if (hasPickaxe) EquipPickaxe(pickaxeTier, chooseFreeSlot: true);
        }

        private void OnEnable()
        {
            if (!poseCaptured && heldPickaxe != null)
            {
                restPosition = heldPickaxe.localPosition;
                restRotation = heldPickaxe.localRotation;
                poseCaptured = true;
            }

            if (hotbar != null) hotbar.OnSelectionChanged.AddListener(OnHotbarSelectionChanged);
            UpdatePickaxeVisibility();
        }

        private void Update()
        {
            if (!movement.isActiveAndEnabled || playerCamera == null)
                ReturnHeldOre();
            else if (!IsCarryingOre && carryGrip != null && carryGrip.gameObject.activeSelf)
                ReturnHeldOre();

            if (!CanInteract)
            {
                ClearPickupOutlines();
                holdToMine = false;
                CancelSwing();
                return;
            }

            var keyboard = Keyboard.current;
            bool interactPressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;
            if (IsCarryingOre)
            {
                ClearPickupOutlines();
                if (interactPressed && TryAim(out var carriedAim)) TryGreet(carriedAim.collider);
                return;
            }

            var pickup = UpdatePickupOutlines();
            if (interactPressed && pickup != null && TryPickUp(pickup))
                return;

            if (pickup == null && interactPressed && TryAim(out RaycastHit itemHit))
            {
                var tool = itemHit.collider.GetComponentInParent<PickaxePickup>();
                if (tool != null && tool.TryCollect(this)) return;
                if (TryGreet(itemHit.collider)) return;
            }

            if (keyboard != null && keyboard.qKey.isPressed)
            {
                holdToMine = false;
                CancelSwing();
                return;
            }

            if (!CanControlTool()) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (!mouse.leftButton.isPressed) holdToMine = false;
            if (mouse.leftButton.wasPressedThisFrame) holdToMine = true;
            if (holdToMine && !IsSwinging && Time.time >= retryAt) TryStartSwing();
        }

        private bool CanControlTool()
        {
            return CanInteract && ShouldShowPickaxe && heldPickaxe != null && heldPickaxe.gameObject.activeInHierarchy;
        }

        public bool TryStartSwing()
        {
            if (IsSwinging || !CanControlTool()) return false;
            if (!vitals.TrySpendStamina(staminaPerSwing) || vitals.IsDefeated)
            {
                retryAt = Time.time + 0.2f;
                return false;
            }

            IsSwinging = true;
            swingElapsed = 0f;
            impactApplied = false;
            return true;
        }

        private void LateUpdate()
        {
            UpdatePickaxeVisibility();
            RefreshOutputView();
            if (IsCarryingOre) UpdateCarryPose();
            if (IsSwinging && !CanControlTool()) CancelSwing();
            if (!IsSwinging)
            {
                if (heldPickaxe != null && heldPickaxe.gameObject.activeInHierarchy)
                    AnimateTool(0f);
                return;
            }

            swingElapsed += Time.deltaTime;
            float progress = SwingProgress;
            AnimateTool(progress);
            if (crosshair != null) crosshair.SetSwingProgress(progress);

            if (!impactApplied && progress >= ImpactTime)
            {
                impactApplied = true;
                // Resolve the nearest surface now: moving away or aiming behind a wall cannot hit.
                ApplyAimedHit();
            }

            if (progress >= 1f) CancelSwing();
        }

        public OreDeposit FindTarget()
        {
            return TryAim(out RaycastHit hit) ? GetDeposit(hit.collider) : null;
        }

        private void ApplyAimedHit()
        {
            if (!TryAim(out RaycastHit hit)) return;
            var deposit = GetDeposit(hit.collider);
            if (deposit != null)
            {
                deposit.ApplyHit(HitDamage, hit.point);
                return;
            }
            var machine = Shredder.Find(hit.collider);
            if (machine != null) machine.ApplyPickaxeHit(HitDamage);
        }

        internal bool TryAim(out RaycastHit hit) => TryAimOnLayers(hitLayers, out hit);

        private bool TryAimOnLayers(int layers, out RaycastHit hit)
        {
            hit = default;
            return playerCamera != null && Physics.Raycast(playerCamera.transform.position,
                playerCamera.transform.forward, out hit, reach, layers, QueryTriggerInteraction.Ignore);
        }

        internal bool CanPickUpTarget(Collider collider)
        {
            if (IsCarryingOre || collider == null) return false;
            var ore = collider.GetComponentInParent<OreChunk>();
            if (ore != null && ore.isActiveAndEnabled && !ore.IsHeld) return true;
            var tool = collider.GetComponentInParent<PickaxePickup>();
            if (tool != null && tool.CanCollect(this)) return true;
            var body = collider.attachedRigidbody;
            if (shop != null && body != null && body.TryGetComponent(out ShredderOutputPickup output) && output.isActiveAndEnabled)
                return true;
            var machine = Shredder.Find(collider);
            return placement != null && placement.CanStoreShredder && machine != null && machine.CanPickUp;
        }

        private static OreDeposit GetDeposit(Collider collider)
        {
            var ore = collider.GetComponentInParent<OreDeposit>();
            return ore != null && ore.isActiveAndEnabled && !ore.IsDepleted ? ore : null;
        }

        private OreChunk UpdatePickupOutlines()
        {
            OreChunk chunk = null;
            Shredder machine = null;
            if (TryAim(out RaycastHit hit))
            {
                var candidate = hit.collider.GetComponentInParent<OreChunk>();
                if (candidate != null && candidate.isActiveAndEnabled && !candidate.IsHeld) chunk = candidate;
                if (chunk == null && placement != null && placement.CanStoreShredder)
                {
                    var target = Shredder.Find(hit.collider);
                    if (target != null && target.CanPickUp) machine = target;
                }
            }
            SetOutlinedOre(chunk);
            SetOutlinedShredder(machine);
            return chunk;
        }

        private void SetOutlinedShredder(Shredder machine)
        {
            if (outlinedShredder == machine) return;
            if (outlinedShredder != null) outlinedShredder.SetOutline(null);
            outlinedShredder = machine;
            if (outlinedShredder != null) outlinedShredder.SetOutline(oreOutlineMaterial);
        }

        private void ClearPickupOutlines()
        {
            SetOutlinedOre(null);
            SetOutlinedShredder(null);
        }

        private bool TryGreet(Collider collider)
        {
            if (collider != null && collider.gameObject.layer == shopCounterLayer)
            {
                int greetingLayers = hitLayers.value & ~(1 << shopCounterLayer);
                if (!TryAimOnLayers(greetingLayers, out var greetingHit)) return false;
                collider = greetingHit.collider;
            }

            var npc = collider != null ? collider.GetComponentInParent<IConversation>() : null;
            return npc is MonoBehaviour { isActiveAndEnabled: true } && npc.Show(playerCamera, movement);
        }

        private void SetOutlinedOre(OreChunk chunk)
        {
            if (outlinedOre == chunk) return;
            if (outlinedOre != null) outlinedOre.SetOutline(null);
            outlinedOre = chunk;
            if (outlinedOre != null) outlinedOre.SetOutline(oreOutlineMaterial);
        }

        private bool TryPickUp(OreChunk chunk)
        {
            if (IsCarryingOre || !chunk.TryPickUp()) return false;
            ClearPickupOutlines();
            heldOre = chunk;
            MarkInteractionUsed();
            if (hotbar != null) hotbar.SetCarriedItem(chunk.HotbarIcon != null ? chunk.HotbarIcon : fallbackOreIcon, true);
            holdToMine = false;
            CancelSwing();
            vitals.StopSprint();
            SetCarryView(true);
            return true;
        }

        internal bool TryThrowHeldOre(float charge)
        {
            if (!IsCarryingOre || playerCamera == null) return false;
            var cameraTransform = playerCamera.transform;
            var shredder = TryAim(out RaycastHit hit) ? Shredder.Find(hit.collider) : null;
            bool fed = charge < 0.15f && shredder != null && shredder.TryFeed(heldOre);
            if (!fed && !TryThrowNormally(cameraTransform, charge)) return false;

            if (!fed) movement.Body?.Release(true);
            heldOre = null;
            if (hotbar != null) hotbar.SetCarriedItem(null, false);
            SetCarryView(false);
            return true;
        }

        internal bool TryDropPickaxe(float charge)
        {
            if (!ShouldShowPickaxe || droppedPickaxePrefab == null || playerCamera == null) return false;
            var box = droppedPickaxePrefab.GetComponent<BoxCollider>();
            if (box == null || !ItemDropPhysics.TryGetPose(playerCamera, new Bounds(box.center, box.size), out Pose pose)) return false;
            var item = Instantiate(droppedPickaxePrefab, pose.position, pose.rotation);
            item.GetComponent<PickaxePickup>().SetTier(pickaxeTier, CurrentPickaxe);
            ItemDropPhysics.Launch(item.GetComponent<Rigidbody>(), playerCamera, GetThrowSpeed(charge), charge);
            movement.Body?.Release(false);
            hasPickaxe = false;
            holdToMine = false;
            CancelSwing();
            if (hotbar != null) hotbar.SetSlot(PickaxeItem, null, 0);
            UpdatePickaxeVisibility();
            return true;
        }

        internal bool GivePickaxe(int tier)
        {
            if (hasPickaxe || IsCarryingOre || tier < 0 || tier > pickaxeUpgrades.Length) return false;
            hasPickaxe = true;
            MarkInteractionUsed();
            EquipPickaxe(tier, chooseFreeSlot: true);
            return true;
        }

        internal bool TryUpgradePickaxe()
        {
            if (!CanUpgradePickaxe) return false;
            EquipPickaxe(pickaxeTier + 1);
            return true;
        }

        private void EquipPickaxe(int tier, bool chooseFreeSlot = false)
        {
            pickaxeTier = tier;
            var variant = CurrentPickaxe ?? standardPickaxe;
            if (heldModel != null) variant.ApplyTo(heldModel);
            if (hotbar != null)
            {
                if (chooseFreeSlot) hotbar.PlaceItemInFreeSlot(PickaxeItem, variant.icon);
                else
                {
                    hotbar.SetSlot(PickaxeItem, variant.icon);
                    hotbar.SelectItem(PickaxeItem);
                }
            }
            UpdatePickaxeVisibility();
        }

        private bool TryThrowNormally(Transform cameraTransform, float charge)
        {
            Vector3 velocity = ItemDropPhysics.Velocity(playerCamera, GetThrowSpeed(charge), charge);
            // Keep the full-size physics hull clear of the player when it leaves the hands.
            Vector3 size = heldOre.Size;
            Vector3 offset = new Vector3(0f, -0.3f, Mathf.Max(1.24f, Mathf.Max(size.x, size.z) * 0.5f + 0.9f));
            offset.y = Mathf.Max(offset.y, size.y * 0.5f + 0.12f - (cameraTransform.position.y - transform.position.y));
            if (heldOre.TryThrow(cameraTransform.position, cameraTransform.TransformPoint(offset), cameraTransform.rotation, velocity))
                return true;

            // A steep view angle can put the held pose inside the floor or ceiling.
            Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
            Quaternion upright = Quaternion.LookRotation(forward);
            Vector3 releasePosition = cameraTransform.position + upright * offset;
            return heldOre.TryThrow(cameraTransform.position, releasePosition, upright, velocity);
        }

        private void ReturnHeldOre()
        {
            if (IsCarryingOre)
            {
                heldOre.ReturnToPickupSpot();
                heldOre = null;
            }

            if (hotbar != null) hotbar.SetCarriedItem(null, false);

            if (carryGrip != null && carryGrip.gameObject.activeSelf) SetCarryView(false);
        }

        private void UpdateCarryPose()
        {
            Vector3 offset = carryOffset;
            float charge = thrower != null ? thrower.Charge : 0f;
            offset += new Vector3(0f, 0.045f, -0.075f) * charge;
            // Keep the chunk outside the chest when looking down.
            float pitch = Mathf.DeltaAngle(0f, playerCamera.transform.localEulerAngles.x);
            Quaternion pose = transform.rotation * Quaternion.Euler(Mathf.Clamp(pitch, -8f, 19f), 0f, 0f);
            Vector3 center = playerCamera.transform.position + pose * offset;
            float depth = Vector3.Dot(center - transform.position, transform.forward);
            center += transform.forward * (Mathf.Clamp(depth, 0.46f, 0.55f) - depth);
            carryGrip.SetPositionAndRotation(center, pose);
            heldOre.SetCarryPose(carryGrip);
            if (HeldItemsVisible)
            {
                Vector3 size = heldOre.HeldSize;
                movement.Body?.Carry(carryGrip, new Vector3(size.x * 0.42f, -size.y * 0.22f, -size.z * 0.19f));
            }
        }

        private void SetCarryView(bool carrying)
        {
            if (carrying && carryGrip == null)
            {
                carryGrip = new GameObject("Ore Grip").transform;
                carryGrip.SetParent(playerCamera.transform, false);
            }
            if (carryGrip != null) carryGrip.gameObject.SetActive(carrying);
            RefreshCarryModelVisibility();
            UpdatePickaxeVisibility();
        }

        internal void RefreshHeldItemVisibility()
        {
            UpdatePickaxeVisibility();
            RefreshCarryModelVisibility();
            RefreshOutputView();
        }

        private void RefreshCarryModelVisibility()
        {
            if (!IsCarryingOre) return;

            heldOre.SetHeldModelVisible(HeldItemsVisible);
        }

        private void RefreshOutputView()
        {
            bool visible = HeldItemsVisible && !IsCarryingOre && playerCamera != null && shop != null;
            var output = visible ? shop.SelectedOutput : null;
            SetOutputView(movement.Body?.IsReleasing == true ? null : output);
            if (outputGrip == null || !outputGrip.gameObject.activeSelf) return;
            float charge = thrower != null ? thrower.Charge : 0f;
            movement.HoldTool(outputGrip, OutputPosition + new Vector3(0.055f, 0.05f, -0.09f) * charge,
                OutputRotation * Quaternion.Euler(-32f * charge, 0f, 12f * charge), outputContact);
        }

        private void SetOutputView(Rigidbody output)
        {
            if (displayedOutput == output) return;

            if (output != null)
            {
                if (outputGrip == null) CreateOutputGrip();
                if (output.TryGetComponent(out Dynamite dynamite))
                {
                    dynamite.ApplyModel(outputMesh, outputRenderer);
                    outputContact = new Vector3(0f, -0.045f, 0f);
                }
                else if (!TrySetMaterialModel(output)) output = null;
            }

            if (outputGrip != null) outputGrip.gameObject.SetActive(output != null);
            displayedOutput = output;
        }

        private bool TrySetMaterialModel(Rigidbody output)
        {
            var source = output.GetComponentInChildren<MeshRenderer>();
            if (source == null || !source.TryGetComponent(out MeshFilter mesh)) return false;
            outputMesh.sharedMesh = mesh.sharedMesh;
            outputRenderer.sharedMaterials = source.sharedMaterials;
            bool emerald = output.TryGetComponent(out ShredderOutputPickup pickup) &&
                pickup.ItemKind == ShredderOutputPickup.Kind.Emerald;
            Vector3 position = mesh.transform.localPosition;
            Quaternion rotation = mesh.transform.localRotation;
            Vector3 scale = mesh.transform.localScale;
            if (emerald)
            {
                position.y = 0.02f;
                rotation = Quaternion.Euler(-89.3f, 197.68f, 0f);
                scale = Vector3.one * 26.1f;
            }

            outputMesh.transform.SetLocalPositionAndRotation(position, rotation);
            outputMesh.transform.localScale = scale;

            outputContact = emerald ? new Vector3(0.055f, -0.08f, -0.035f) : new Vector3(0.03f, -0.078f, 0.01f);
            return true;
        }

        private void CreateOutputGrip()
        {
            outputGrip = new GameObject("Held Material").transform;
            outputGrip.SetParent(playerCamera.transform, false);

            var model = new GameObject("Material Model", typeof(MeshFilter), typeof(MeshRenderer));
            model.layer = Physics.IgnoreRaycastLayer;
            model.transform.SetParent(outputGrip, false);
            outputMesh = model.GetComponent<MeshFilter>();
            outputRenderer = model.GetComponent<MeshRenderer>();
        }

        private void UpdatePickaxeVisibility()
        {
            if (heldPickaxe == null) return;
            bool show = HeldItemsVisible && ShouldShowPickaxe && movement.Body?.IsReleasing != true;
            if (heldPickaxe.gameObject.activeSelf != show) heldPickaxe.gameObject.SetActive(show);
        }

        private void OnHotbarSelectionChanged(int _)
        {
            if (!ShouldShowPickaxe)
            {
                holdToMine = false;
                CancelSwing();
            }

            UpdatePickaxeVisibility();
        }

        private void AnimateTool(float progress)
        {
            float impact = ImpactTime;
            float windupEnd = impact * 0.55f;
            Vector3 offset;
            Vector3 rotation;
            if (progress < windupEnd)
            {
                float t = Mathf.SmoothStep(0f, 1f, progress / windupEnd);
                offset = Vector3.Lerp(Vector3.zero, windupOffset, t);
                rotation = Vector3.Lerp(Vector3.zero, windupEuler, t);
            }
            else if (progress < impact)
            {
                float t = (progress - windupEnd) / (impact - windupEnd);
                t = 1f - (1f - t) * (1f - t);
                offset = Vector3.Lerp(windupOffset, strikeOffset, t);
                rotation = Vector3.Lerp(windupEuler, strikeEuler, t);
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (progress - impact) / (1f - impact));
                offset = Vector3.Lerp(strikeOffset, Vector3.zero, t);
                rotation = Vector3.Lerp(strikeEuler, Vector3.zero, t);
            }
            float charge = thrower != null ? thrower.Charge : 0f;
            offset += new Vector3(0.035f, 0.07f, -0.09f) * charge;
            rotation.x -= 23f * charge;
            movement.HoldTool(heldPickaxe, restPosition + offset, Quaternion.Euler(rotation) * restRotation,
                new Vector3(0.01f, 0f, 0f));
        }

        private void CancelSwing()
        {
            if (!IsSwinging) return;
            IsSwinging = false;
            if (crosshair != null) crosshair.ResetCrosshair();
        }

        private void OnDisable()
        {
            if (hotbar != null) hotbar.OnSelectionChanged.RemoveListener(OnHotbarSelectionChanged);
            ClearPickupOutlines();
            holdToMine = false;
            CancelSwing();
            ReturnHeldOre();
            SetOutputView(null);
        }

        private void OnDestroy()
        {
            if (carryGrip != null) Destroy(carryGrip.gameObject);
            if (outputGrip != null) Destroy(outputGrip.gameObject);
        }

        private void OnValidate()
        {
            reach = Mathf.Max(0.1f, reach);
            swingDuration = Mathf.Max(0.1f, swingDuration);
            damagePerHit = Mathf.Max(1, damagePerHit);
            tapThrowSpeed = Mathf.Max(0.1f, tapThrowSpeed);
            chargedThrowSpeed = Mathf.Max(tapThrowSpeed, chargedThrowSpeed);
            throwChargeTime = Mathf.Max(0.05f, throwChargeTime);
        }
    }
}
