using System.Collections.Generic;
using ToxicDepths.UI;
using ToxicDepths.Mining;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ToxicDepths
{
    [RequireComponent(typeof(PlayerMovement))]
    [DisallowMultipleComponent]
    public sealed class IndustrialScanner : MonoBehaviour
    {
        private const int ScannerItem = 7;

        [SerializeField] private HotbarController hotbar;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private GameObject scannerModel;
        [SerializeField] private GameObject enhancedScannerModel;
        [SerializeField] private Sprite enhancedScannerIcon;
        [SerializeField] private MeshRenderer rightHand;

        [Header("Scan")]
        [SerializeField, Min(0.1f)] private float scanRange = 5f;
        [SerializeField, Min(0.1f)] private float scanDuration = 1.5f;
        [SerializeField, Min(0.1f)] private float enhancedScanDuration = 1.2f;
        [SerializeField, Range(0f, 15f)] private float aimAssistAngle = 6f;
        [SerializeField] private LayerMask scanLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private Material wireframeMaterial;
        [SerializeField] private Material beamMaterial;
        [SerializeField] private Texture2D oreTypeIcon;
        [SerializeField] private Texture2D poisonIcon;

        [Header("Scan Audio")]
        [SerializeField] private AudioClip scanStart;
        [SerializeField] private AudioClip scanLoop;
        [SerializeField] private AudioClip scanComplete;
        [SerializeField] private AudioClip scanCancelled;

        private struct Scan
        {
            internal OreDeposit ore;
            internal float elapsed;
            internal float fadeRemaining;
        }

        private PlayerMovement movement;
        private GameObject equippedModel;
        private Vector3 muzzle;
        private OreScanEffects effects;
        private readonly List<Scan> scans = new List<Scan>();
        private readonly HashSet<OreDeposit> inBeam = new HashSet<OreDeposit>();
        private Collider[] areaHits = new Collider[32];
        private int activeCount;
        private float progress;
        private OreDeposit hoveredScan;
        private bool scanReady;
        private float resultRemaining;
        private float beamWeight;
        private float beamExtension;
        private Vector3 beamHit;
        private Vector3 steeredHit;
        private Collider lockedCollider;
        private Vector3 lockedPoint;
        private readonly RaycastHit[] aimHits = new RaycastHit[32];
        private AudioSource cues;
        private AudioSource loop;
        private OreScanHUD hud;

        private const float FadeDuration = 0.32f;
        private const float FlashDuration = 0.24f;
        private static readonly Quaternion RestPose = Quaternion.Euler(8f, -34f, 8f);

        internal bool HasEnhancedScanner { get; private set; }
        internal bool CanUpgradeScanner => !HasEnhancedScanner && hotbar != null &&
            scannerModel != null && enhancedScannerModel != null && enhancedScannerIcon != null;

        internal void UpgradeScanner()
        {
            if (!CanUpgradeScanner) return;
            ClearScan(false);
            HasEnhancedScanner = true;
            if (effects != null) effects.Enhanced = true;
            hotbar.SetSlot(ScannerItem, enhancedScannerIcon);
            if (equippedModel != null)
            {
                equippedModel.SetActive(false);
                Destroy(equippedModel);
                equippedModel = null;
            }
        }

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            hud = new OreScanHUD(oreTypeIcon, poisonIcon);
        }

        private void OnEnable()
        {
            if (playerCamera == null || wireframeMaterial == null || beamMaterial == null) return;
            effects = new OreScanEffects(playerCamera, wireframeMaterial, beamMaterial) { Enhanced = HasEnhancedScanner };
            foreach (var ore in FindObjectsByType<OreDeposit>()) PrepareOre(ore);
            OreDeposit.Available += PrepareOre;
        }

        private void PrepareOre(OreDeposit ore) => effects.Prepare(ore);

        private void LateUpdate()
        {
            bool equipped = movement.isActiveAndEnabled && hotbar != null && playerCamera != null &&
                scannerModel != null && hotbar.SelectedItem == ScannerItem && !hotbar.SelectionLocked;

            if (equipped && equippedModel == null) CreateHeldModel();
            if (equippedModel != null && equippedModel.activeSelf != equipped) equippedModel.SetActive(equipped);

            if (!equipped || !movement.CanUseTools || effects == null)
            {
                if (scanReady) ClearScan(true);
            }
            else
            {
                scanReady = true;
                UpdateScan(Time.deltaTime, Mouse.current != null && Mouse.current.leftButton.isPressed);
            }
            effects?.DrawScanned();
            hoveredScan = GetHoveredScan();
        }

        private OreDeposit GetHoveredScan()
        {
            if (activeCount > 0 || resultRemaining > 0f || playerCamera == null || !movement.CanUseTools)
                return null;
            Transform view = playerCamera.transform;
            if (!Physics.Raycast(view.position, view.forward, out RaycastHit hit,
                scanRange, scanLayers, QueryTriggerInteraction.Ignore)) return null;
            var ore = hit.collider.GetComponentInParent<OreDeposit>();
            return Valid(ore) && ore.WasScanned ? ore : null;
        }

        private void UpdateScan(float step, bool held)
        {
            inBeam.Clear();
            var view = playerCamera.transform;
            OreDeposit aimedOre = null;
            if (held)
            {
                if (HasEnhancedScanner)
                {
                    // Keep the field centred on the crosshair instead of snapping to one deposit.
                    beamHit = Physics.Raycast(view.position, view.forward, out var hit, scanRange,
                        scanLayers, QueryTriggerInteraction.Ignore) ? hit.point : view.position + view.forward * scanRange;
                    if (beamWeight <= 0f) steeredHit = beamHit;
                }
                else aimedOre = ResolveAim(view, beamWeight <= 0f);
            }
            else lockedCollider = null;

            beamWeight = Mathf.MoveTowards(beamWeight, held ? 1f : 0f, step * (held ? 9f : 6f));
            if (held) beamExtension = Mathf.MoveTowards(beamExtension, 1f, step * 4.5f);
            else if (beamWeight <= 0f) beamExtension = 0f;
            Vector3 origin = equippedModel.transform.TransformPoint(muzzle);
            if (aimedOre != null)
            {
                if (TryReachOre(origin, beamHit, aimedOre, out RaycastHit reached) ||
                    TryReachOre(origin, lockedCollider.bounds.center, aimedOre, out reached))
                    beamHit = reached.point;
                else
                {
                    aimedOre = null;
                    lockedCollider = null;
                }
            }
            if (held) steeredHit = Vector3.Lerp(steeredHit, beamHit, 1f - Mathf.Exp(-25f * step));
            UpdateAimPose(held, step);
            origin = equippedModel.transform.TransformPoint(muzzle);
            if (HasEnhancedScanner)
            {
                Vector3 direction = (steeredHit - origin).normalized;
                if (held && Vector3.Dot(view.forward, direction) > 0f)
                    FindOresInBeam(view, origin, direction);
                // Depth testing clips each part of the wide beam at its own surface.
                effects.DrawBeam(origin, origin + direction * scanRange, beamWeight, scanRange, beamExtension);
            }
            else
            {
                if (aimedOre != null) inBeam.Add(aimedOre);
                DrawSingleBeam(origin);
            }
            UpdateTargets(step);
        }

        private void DrawSingleBeam(Vector3 origin)
        {
            Vector3 visualHit = steeredHit;
            Vector3 visualDirection = visualHit - origin;
            if (beamWeight > 0f && visualDirection.sqrMagnitude > 0.0001f &&
                Physics.Raycast(origin, visualDirection.normalized, out RaycastHit visualSurface,
                    Mathf.Min(visualDirection.magnitude + 0.025f, scanRange), scanLayers, QueryTriggerInteraction.Ignore))
                visualHit = visualSurface.point;
            effects.DrawBeam(origin, visualHit, beamWeight, scanRange, beamExtension);
        }

        private void FindOresInBeam(Transform view, Vector3 origin, Vector3 direction)
        {
            Quaternion rotation = Quaternion.LookRotation(direction, view.up);
            Quaternion inverse = Quaternion.Inverse(rotation);
            float radius = OreScanEffects.EnhancedBeamWidth(scanRange) * 0.5f;
            Vector3 halfSize = new Vector3(radius, radius, scanRange * 0.5f);
            Vector3 center = origin + direction * halfSize.z;
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(center, halfSize, areaHits, rotation,
                scanLayers, QueryTriggerInteraction.Ignore)) == areaHits.Length)
                System.Array.Resize(ref areaHits, areaHits.Length * 2);

            for (int i = 0; i < count; i++)
            {
                Collider candidate = areaHits[i];
                var ore = candidate.GetComponentInParent<OreDeposit>();
                if (!Valid(ore) || ore.WasScanned || inBeam.Contains(ore)) continue;

                Bounds bounds = candidate.bounds;
                Vector3 axisPoint = origin + direction * Vector3.Dot(bounds.center - origin, direction);
                // Sample the near edge too, so a partially illuminated vein can be scanned.
                if (CanScanPoint(bounds.center) || CanScanPoint(Vector3.Lerp(bounds.ClosestPoint(axisPoint), bounds.center, 0.2f)))
                    inBeam.Add(ore);

                bool CanScanPoint(Vector3 point)
                {
                    Vector3 ray = point - origin;
                    if (!Physics.Raycast(origin, ray, out var hit, scanRange, scanLayers, QueryTriggerInteraction.Ignore) ||
                        hit.collider.GetComponentInParent<OreDeposit>() != ore) return false;
                    Vector3 local = inverse * (hit.point - origin);
                    float halfWidth = OreScanEffects.EnhancedBeamWidth(local.z) * 0.5f;
                    return local.z > 0f && Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y)) <= halfWidth &&
                        TryReachOre(view.position, hit.point, ore, out _);
                }
            }
        }

        private void UpdateTargets(float step)
        {
            float duration = HasEnhancedScanner ? enhancedScanDuration : scanDuration;
            int previousCount = activeCount;
            activeCount = 0;
            progress = 0f;
            bool completed = false;
            resultRemaining = Mathf.Max(0f, resultRemaining - step);
            foreach (var ore in inBeam)
            {
                int index = 0;
                while (index < scans.Count && scans[index].ore != ore) index++;
                if (index == scans.Count) scans.Add(new Scan { ore = ore });
                else if (scans[index].fadeRemaining > 0f) scans[index] = new Scan { ore = ore };
            }

            if (previousCount == 0 && inBeam.Count > 0)
            {
                resultRemaining = 0f;
                hud.Begin();
                PlayCue(scanStart);
                if (scanLoop != null)
                {
                    loop ??= CreateAudioSource(true);
                    loop.clip = scanLoop;
                    loop.Play();
                }
            }

            for (int i = scans.Count - 1; i >= 0; i--)
            {
                Scan scan = scans[i];
                var ore = scan.ore;
                if (!Valid(ore))
                {
                    scans.RemoveAt(i);
                    continue;
                }

                if (inBeam.Contains(ore))
                {
                    scan.elapsed += step;
                    float fraction = Mathf.Clamp01(scan.elapsed / duration);
                    effects.DrawOre(ore, fraction, Mathf.SmoothStep(0f, 1f, scan.elapsed * 10f), 0f);
                    if (fraction >= 1f)
                    {
                        ore.MarkScanned();
                        hud.Complete(ore.ScanName, ore.ReleasesPoison);
                        scan.fadeRemaining = FadeDuration + FlashDuration;
                        completed = true;
                    }
                    else
                    {
                        activeCount++;
                        progress = Mathf.Max(progress, fraction);
                    }
                }
                else
                {
                    if (scan.fadeRemaining <= 0f) scan.fadeRemaining = FadeDuration;
                    scan.fadeRemaining -= step;
                    if (scan.fadeRemaining <= 0f)
                    {
                        scans.RemoveAt(i);
                        continue;
                    }
                    float glow = Mathf.Clamp01((scan.fadeRemaining - FadeDuration) / FlashDuration);
                    effects.DrawOre(ore, Mathf.Clamp01(scan.elapsed / duration),
                        Mathf.SmoothStep(0f, 1f, scan.fadeRemaining / FadeDuration), glow);
                }
                scans[i] = scan;
            }
            if (completed) PlayCue(scanComplete);
            if (activeCount == 0 && (previousCount > 0 || completed))
            {
                if (loop != null) loop.Stop();
                if (hud.HasResults) resultRemaining = 2.5f;
                if (!completed) PlayCue(scanCancelled);
            }
        }

        private static bool Valid(OreDeposit ore) => ore != null && ore.isActiveAndEnabled && !ore.IsDepleted;

        private OreDeposit ResolveAim(Transform view, bool beginBeam)
        {
            bool hitSomething = Physics.Raycast(view.position, view.forward, out RaycastHit straight,
                scanRange, scanLayers, QueryTriggerInteraction.Ignore);
            beamHit = hitSomething ? straight.point : view.position + view.forward * scanRange;
            if (beginBeam) steeredHit = beamHit;
            if (hitSomething)
            {
                var directOre = straight.collider.GetComponentInParent<OreDeposit>();
                if (Valid(directOre))
                {
                    if (!directOre.WasScanned) return LockOre(directOre, straight);
                    lockedCollider = null;
                    return null;
                }
            }

            if (aimAssistAngle <= 0f) return null;
            if (lockedCollider != null && lockedCollider.enabled)
            {
                var previous = lockedCollider.GetComponentInParent<OreDeposit>();
                Vector3 previousPoint = lockedCollider.transform.TransformPoint(lockedPoint);
                if (Valid(previous) && !previous.WasScanned && InAimCone(view, previousPoint, aimAssistAngle + 3f) &&
                    TryReachOre(view.position, previousPoint, previous, out RaycastHit retained))
                    return LockOre(previous, retained);
            }

            lockedCollider = null;
            float radius = Mathf.Sin(aimAssistAngle * Mathf.Deg2Rad) * scanRange;
            int count = Physics.SphereCastNonAlloc(view.position, radius, view.forward, aimHits,
                scanRange, scanLayers, QueryTriggerInteraction.Ignore);
            OreDeposit bestOre = null;
            RaycastHit bestSurface = default;
            float bestAlignment = 0f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = aimHits[i];
                var ore = candidate.collider.GetComponentInParent<OreDeposit>();
                if (!Valid(ore) || ore.WasScanned || !InAimCone(view, candidate.point, aimAssistAngle)) continue;
                float alignment = Vector3.Dot(view.forward, (candidate.point - view.position).normalized);
                if (alignment <= bestAlignment || !TryReachOre(view.position, candidate.point, ore, out RaycastHit surface))
                    continue;
                bestOre = ore;
                bestSurface = surface;
                bestAlignment = alignment;
            }
            return bestOre != null ? LockOre(bestOre, bestSurface) : null;
        }

        private OreDeposit LockOre(OreDeposit ore, RaycastHit surface)
        {
            beamHit = surface.point;
            lockedCollider = surface.collider;
            lockedPoint = lockedCollider.transform.InverseTransformPoint(beamHit);
            return ore;
        }

        private static bool InAimCone(Transform view, Vector3 point, float angle)
        {
            Vector3 direction = point - view.position;
            return Vector3.Dot(view.forward, direction.normalized) >= Mathf.Cos(angle * Mathf.Deg2Rad);
        }

        private bool TryReachOre(Vector3 origin, Vector3 point, OreDeposit ore, out RaycastHit surface)
        {
            Vector3 direction = point - origin;
            float distance = direction.magnitude;
            surface = default;
            return distance > 0.01f && distance <= scanRange &&
                Physics.Raycast(origin, direction / distance, out surface, Mathf.Min(distance + 0.025f, scanRange),
                    scanLayers, QueryTriggerInteraction.Ignore) && surface.collider.GetComponentInParent<OreDeposit>() == ore;
        }

        private void UpdateAimPose(bool aiming, float step)
        {
            Transform grip = equippedModel.transform;
            Quaternion pose = RestPose;
            if (aiming)
            {
                Transform view = playerCamera.transform;
                Vector3 direction = view.InverseTransformPoint(steeredHit) -
                    (grip.localPosition + grip.localRotation * muzzle);
                if (direction.z > 0.025f) pose = Quaternion.LookRotation(direction, Vector3.up);
            }
            grip.localRotation = Quaternion.Slerp(grip.localRotation, pose, 1f - Mathf.Exp(-24f * step));
        }

        private void ClearScan(bool playCancel)
        {
            bool interrupted = activeCount > 0;
            if (loop != null) loop.Stop();
            if (cues != null) cues.Stop();
            scans.Clear();
            inBeam.Clear();
            activeCount = 0;
            hoveredScan = null;
            lockedCollider = null;
            progress = resultRemaining = beamWeight = beamExtension = 0f;
            scanReady = false;
            if (playCancel && interrupted) PlayCue(scanCancelled);
        }

        private AudioSource CreateAudioSource(bool looping)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = looping;
            source.spatialBlend = 0f;
            return source;
        }

        private void PlayCue(AudioClip clip)
        {
            if (clip == null) return;
            cues ??= CreateAudioSource(false);
            cues.PlayOneShot(clip);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !GameSettings.ShowHud) return;
            if (activeCount > 0) hud.DrawProgress(progress, activeCount, HasEnhancedScanner);
            else if (resultRemaining > 0f) hud.DrawResult();
            else if (Valid(hoveredScan)) hud.DrawHovered(hoveredScan.ScanName, hoveredScan.ReleasesPoison);
        }

        private void CreateHeldModel()
        {
            equippedModel = new GameObject(HasEnhancedScanner ? "Enhanced Scanner (Held)" : "Industrial Scanner (Held)");
            Transform grip = equippedModel.transform;
            grip.SetParent(playerCamera.transform, false);
            grip.SetLocalPositionAndRotation(new Vector3(0.36f, -0.33f, 0.77f), RestPose);

            Transform model = Instantiate(HasEnhancedScanner ? enhancedScannerModel : scannerModel, grip, false).transform;
            Transform hand = null;
            if (rightHand != null)
            {
                hand = Instantiate(rightHand.gameObject, grip, false).transform;
                hand.name = "Mushroom Player (Right Hand)";
                hand.localScale *= 0.75f;
            }

            foreach (Transform part in grip.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = Physics.IgnoreRaycastLayer;

            var filter = model.GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer renderer)) return;

            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Mesh mesh = filter.sharedMesh;
            Bounds bounds = mesh.bounds;
            Vector3 size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            model.localScale *= (HasEnhancedScanner ? 0.46f : 0.41f) / Mathf.Max(size[axis] * filter.transform.lossyScale.x, 0.0001f);

            // The narrow handle and wide scanner body identify the two ends in imported mesh space.
            Vector3[] vertices = mesh.vertices;
            Bounds lower = Slice(vertices, bounds, axis, 0.24f);
            Bounds upper = Slice(vertices, bounds, axis, 0.76f);
            bool handleAtMinimum = lower.size.sqrMagnitude < upper.size.sqrMagnitude;
            Vector3 handle = handleAtMinimum ? lower.center : upper.center;
            Vector3 shoulder = Slice(vertices, bounds, axis, handleAtMinimum ? 0.33f : 0.67f).center;
            Vector3 bodyUp = Vector3.zero;
            bodyUp[axis] = handleAtMinimum ? 1f : -1f;
            Vector3 headDirection = bounds.center - handle;
            headDirection[axis] = 0f;

            Quaternion scannerPose = Quaternion.LookRotation(filter.transform.TransformDirection(headDirection),
                filter.transform.TransformDirection(bodyUp));
            model.rotation = grip.rotation * Quaternion.Inverse(scannerPose) * model.rotation;
            Vector3 handContact = Vector3.zero;
            if (hand != null)
            {
                Vector3 handleAxis = grip.InverseTransformDirection(filter.transform.TransformDirection(shoulder - handle));
                hand.localRotation = Quaternion.FromToRotation(hand.localRotation * Vector3.up, handleAxis) * hand.localRotation;
                handContact = grip.InverseTransformPoint(hand.TransformPoint(new Vector3(0.015f, -0.045f, -0.025f)));
            }
            model.localPosition += handContact - grip.InverseTransformPoint(filter.transform.TransformPoint(handle));

            // The optical window is recessed behind the front rim of the FBX head.
            const float lensHeightFromCenter = 0.219f;
            float lensDepthFromFront = HasEnhancedScanner ? 0.026f : 0.123f;
            Vector3 forward = headDirection.normalized;
            var forwardAxes = new Vector3(Mathf.Abs(forward.x), Mathf.Abs(forward.y), Mathf.Abs(forward.z));
            float forwardExtent = Vector3.Dot(bounds.extents, forwardAxes);
            Vector3 lens = bounds.center +
                bodyUp * (size[axis] * lensHeightFromCenter) +
                forward * (forwardExtent * (1f - 2f * lensDepthFromFront));
            muzzle = grip.InverseTransformPoint(filter.transform.TransformPoint(lens)) + Vector3.forward * 0.002f;
        }

        private static Bounds Slice(Vector3[] vertices, Bounds bounds, int axis, float fraction)
        {
            float height = Mathf.Lerp(bounds.min[axis], bounds.max[axis], fraction);
            float tolerance = bounds.size[axis] * 0.035f;
            var slice = new Bounds(bounds.center, Vector3.zero);
            bool found = false;
            foreach (Vector3 vertex in vertices)
            {
                if (Mathf.Abs(vertex[axis] - height) > tolerance) continue;
                if (!found) slice.center = vertex;
                slice.Encapsulate(vertex);
                found = true;
            }
            return slice;
        }

        private void OnDisable()
        {
            OreDeposit.Available -= PrepareOre;
            ClearScan(false);
            effects?.Dispose();
            effects = null;
            if (equippedModel != null) equippedModel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (equippedModel != null) Destroy(equippedModel);
            if (cues != null) Destroy(cues);
            if (loop != null) Destroy(loop);
        }
    }
}
