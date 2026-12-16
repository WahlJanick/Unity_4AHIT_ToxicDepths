using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace ToxicDepths
{
    [AddComponentMenu("Toxic Depths/Frog Greeting")]
    [DisallowMultipleComponent]
    public sealed class FrogGreeting : MonoBehaviour, IConversation
    {
        private const float PullDuration = 0.50f;

        [SerializeField] private Canvas speechBubble;
        [SerializeField, FormerlySerializedAs("tipChoice")] private Button firstChoice;
        [SerializeField, FormerlySerializedAs("goodbyeChoice")] private Button secondChoice;

        [SerializeField] private Transform animatedVisual;
        private Vector3 restScale;
        private Quaternion restRotation;
        private Vector3 mouthInVisual;
        private readonly List<Morsel> morsels = new();
        private float biteTime = -1f;

        private RectTransform dialogue;
        private Vector3 headOffset;
        private float dialogueScale;
        private Camera viewer;
        private PlayerMovement player;

        private readonly struct Morsel
        {
            public readonly Transform Visual;
            public readonly Vector3 Start;
            public readonly Quaternion Rotation;
            public readonly Vector3 Scale;
            public readonly float StartedAt;
            public readonly ShredderShop Seller;
            public readonly ShredderOutputPickup.Kind Kind;

            public Morsel(Transform visual, ShredderShop seller, ShredderOutputPickup.Kind kind)
            {
                Visual = visual;
                Start = visual.position;
                Rotation = visual.rotation;
                Scale = visual.localScale;
                StartedAt = Time.time;
                Seller = seller;
                Kind = kind;
            }
        }

        private void Awake()
        {
            if (animatedVisual != null)
            {
                restScale = animatedVisual.localScale;
                restRotation = animatedVisual.localRotation;
                mouthInVisual = animatedVisual.InverseTransformPoint(transform.TransformPoint(new Vector3(0f, 1.04f, 0.19f)));
            }
            if (speechBubble == null || firstChoice == null || secondChoice == null)
                return;

            dialogue = (RectTransform)speechBubble.transform;
            headOffset = dialogue.localPosition;
            dialogueScale = dialogue.localScale.x;
            firstChoice.onClick.AddListener(OpenShop);
            secondChoice.onClick.AddListener(Close);
        }

        public bool Show(Camera playerCamera, PlayerMovement listener)
        {
            if (dialogue == null || playerCamera == null || listener == null ||
                !listener.TryBeginConversation(this))
                return false;

            player = listener;
            viewer = playerCamera;
            speechBubble.worldCamera = viewer;

            if (EventSystem.current == null)
                new GameObject("Gameplay EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            PositionDialogue();
            dialogue.gameObject.SetActive(true);
            return true;
        }

        private void LateUpdate()
        {
            AnimateBite();
            AnimateMorsels();
            if (dialogue == null || !dialogue.gameObject.activeSelf) return;
            if (viewer == null || !viewer.isActiveAndEnabled || player == null)
            {
                Close();
                return;
            }

            PositionDialogue();
        }

        private void PositionDialogue()
        {
            const float margin = 0.025f;
            Vector3 anchor = viewer.WorldToViewportPoint(transform.TransformPoint(headOffset));
            float minDepth = viewer.nearClipPlane + 0.05f;
            if (anchor.z < minDepth)
                anchor = new Vector3(0.5f, 1f, minDepth);

            // Fit both columns inside the view even when the player is close to the frog.
            Vector3 viewSize = viewer.ViewportToWorldPoint(new Vector3(1f, 1f, anchor.z)) -
                viewer.ViewportToWorldPoint(new Vector3(0f, 0f, anchor.z));
            float viewWidth = Vector3.Dot(viewSize, viewer.transform.right);
            float viewHeight = Vector3.Dot(viewSize, viewer.transform.up);
            Rect bounds = dialogue.rect;
            float scale = Mathf.Min(dialogueScale, Mathf.Min(viewWidth * 0.67f / bounds.width, viewHeight * 0.32f / bounds.height));

            float horizontal = scale / viewWidth;
            float vertical = scale / viewHeight;
            anchor.x = Mathf.Clamp(anchor.x, margin - bounds.xMin * horizontal, 1f - margin - bounds.xMax * horizontal);
            anchor.y = Mathf.Clamp(anchor.y, margin - bounds.yMin * vertical, 1f - margin - bounds.yMax * vertical);
            // Project the bubble a little closer so the frog's head cannot cover the text.
            float planeDepth = Mathf.Max(minDepth, anchor.z * 0.6f);
            float drawingScale = viewer.orthographic ? scale : scale * (planeDepth / anchor.z);
            dialogue.localScale = Vector3.one * drawingScale;
            anchor.z = planeDepth;
            dialogue.SetPositionAndRotation(viewer.ViewportToWorldPoint(anchor), viewer.transform.rotation);
        }

        internal bool TryEat(ShredderShop seller, ShredderOutputPickup product, Vector3 from)
        {
            if (!isActiveAndEnabled || animatedVisual == null) return false;
            var source = product.GetComponentInChildren<MeshFilter>(true);
            if (source == null || source.sharedMesh == null || !source.TryGetComponent(out MeshRenderer surface))
                return false;

            var visual = new GameObject("Morsel", typeof(MeshFilter), typeof(MeshRenderer));
            visual.layer = source.gameObject.layer;
            visual.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            visual.GetComponent<MeshRenderer>().sharedMaterials = surface.sharedMaterials;

            Vector3 position = from + (source.transform.position - product.transform.position);
            visual.transform.SetPositionAndRotation(position, source.transform.rotation);
            visual.transform.localScale = source.transform.lossyScale;
            visual.transform.SetParent(transform, true);
            morsels.Add(new Morsel(visual.transform, seller, product.ItemKind));
            biteTime = 0f;
            return true;
        }

        private void AnimateMorsels()
        {
            for (int i = 0; i < morsels.Count;)
            {
                Morsel morsel = morsels[i];
                float flight = Mathf.Clamp01((Time.time - morsel.StartedAt) / PullDuration);
                if (flight >= 1f || morsel.Visual == null)
                {
                    morsels.RemoveAt(i);
                    FinishMorsel(morsel);
                    continue;
                }

                Vector3 mouth = animatedVisual.TransformPoint(mouthInVisual);
                Vector3 control = Vector3.Lerp(morsel.Start, mouth, 0.55f) + Vector3.up * 0.32f + transform.forward * 0.15f;
                float pull = Mathf.Lerp(flight, flight * flight, 0.7f);
                morsel.Visual.position = Vector3.Lerp(Vector3.Lerp(morsel.Start, control, pull),
                    Vector3.Lerp(control, mouth, pull), pull);
                morsel.Visual.rotation = Quaternion.AngleAxis(150f * pull, transform.up) * morsel.Rotation;
                float shrink = Mathf.Lerp(1f, 0.02f, Mathf.SmoothStep(0f, 1f, flight));
                morsel.Visual.localScale = morsel.Scale * shrink;
                i++;
            }
        }

        private void FinishMorsel(Morsel morsel)
        {
            if (morsel.Visual != null)
            {
                morsel.Visual.gameObject.SetActive(false);
                Destroy(morsel.Visual.gameObject);
            }
            if (gameObject.scene.isLoaded && morsel.Seller != null && morsel.Seller.isActiveAndEnabled)
                morsel.Seller.CreditProductSale(morsel.Kind);
        }

        private void AnimateBite()
        {
            if (biteTime < 0f) return;
            biteTime += Time.deltaTime;
            float flight = Mathf.Clamp01(biteTime / PullDuration);
            float reach = Mathf.Sin(Mathf.PI * flight);
            float chew = Mathf.Clamp01((biteTime - PullDuration) / 0.62f);
            float gulp = Mathf.Sin(chew * Mathf.PI * 3f) * (1f - chew);
            animatedVisual.localScale = Vector3.Scale(restScale,
                new Vector3(1f + 0.20f * gulp, 1f + 0.10f * reach - 0.13f * gulp, 1f + 0.15f * gulp));
            animatedVisual.localRotation = restRotation * Quaternion.Euler(9f * reach - 6f * gulp, 0f, 0f);
            if (chew >= 1f) ResetBite();
        }

        private void ResetBite()
        {
            if (biteTime < 0f) return;
            biteTime = -1f;
            if (animatedVisual != null)
            {
                animatedVisual.localScale = restScale;
                animatedVisual.localRotation = restRotation;
            }
        }

        private void OpenShop()
        {
            if (player == null || !player.TryGetComponent(out ShredderShop shop)) return;
            Close();
            shop.SetOpen(true);
        }

        public void Close()
        {
            if (dialogue != null) dialogue.gameObject.SetActive(false);
            if (speechBubble != null) speechBubble.worldCamera = null;
            viewer = null;
            if (player != null) player.EndConversation(this);
            player = null;
        }

        private void OnDisable()
        {
            foreach (Morsel morsel in morsels) FinishMorsel(morsel);
            morsels.Clear();
            ResetBite();
            Close();
        }
    }
}
