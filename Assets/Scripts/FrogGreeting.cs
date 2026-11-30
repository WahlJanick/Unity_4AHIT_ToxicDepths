using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace ToxicDepths
{
    [AddComponentMenu("Toxic Depths/Frog Greeting")]
    [DisallowMultipleComponent]
    public sealed class FrogGreeting : MonoBehaviour
    {
        [SerializeField] private Canvas speechBubble;
        [SerializeField, FormerlySerializedAs("tipChoice")] private Button firstChoice;
        [SerializeField, FormerlySerializedAs("goodbyeChoice")] private Button secondChoice;

        [SerializeField] private Transform animatedVisual;
        private Vector3 restScale;
        private Quaternion restRotation;
        private Transform morsel;
        private Vector3 biteStart;
        private Vector3 morselScale;
        private float biteTime = -1f;

        private RectTransform dialogue;
        private Vector3 headOffset;
        private float dialogueScale;
        private Camera viewer;
        private PlayerMovement player;

        private void Awake()
        {
            if (animatedVisual != null)
            {
                restScale = animatedVisual.localScale;
                restRotation = animatedVisual.localRotation;
            }
            if (speechBubble == null || firstChoice == null || secondChoice == null)
                return;

            dialogue = (RectTransform)speechBubble.transform;
            headOffset = dialogue.localPosition;
            dialogueScale = dialogue.localScale.x;
            firstChoice.onClick.AddListener(OpenShop);
            secondChoice.onClick.AddListener(Close);
        }

        internal bool Show(Camera playerCamera, PlayerMovement listener)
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
            float scale = Mathf.Min(dialogueScale, Mathf.Min(viewWidth * 0.67f / bounds.width, viewHeight * 0.27f / bounds.height));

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

        internal void Eat(ShredderOutputPickup product, Vector3 from)
        {
            if (!isActiveAndEnabled || animatedVisual == null) return;
            biteTime = 0f;
            var source = product.GetComponentInChildren<MeshFilter>(true);
            if (source == null || !source.TryGetComponent(out MeshRenderer surface)) return;
            if (morsel == null)
            {
                morsel = new GameObject("Happen", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                morsel.SetParent(transform, false);
            }

            morsel.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            morsel.GetComponent<MeshRenderer>().sharedMaterials = surface.sharedMaterials;
            biteStart = from;
            morselScale = source.transform.lossyScale;
            morsel.SetPositionAndRotation(from, source.transform.rotation);
            morsel.localScale = morselScale;
            morsel.gameObject.SetActive(true);
        }

        private void AnimateBite()
        {
            if (biteTime < 0f) return;
            biteTime += Time.deltaTime;
            const float catchTime = 0.32f;
            float flight = Mathf.Clamp01(biteTime / catchTime);
            if (morsel != null && morsel.gameObject.activeSelf)
            {
                Vector3 mouth = transform.TransformPoint(new Vector3(0f, 1.04f, 0.19f));
                morsel.position = Vector3.Lerp(biteStart, mouth, flight) +
                    Vector3.up * (0.28f * Mathf.Sin(Mathf.PI * flight));
                morsel.localScale = morselScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, flight)));
                if (flight >= 1f) morsel.gameObject.SetActive(false);
            }

            float reach = Mathf.Sin(Mathf.PI * flight);
            float chew = Mathf.Clamp01((biteTime - catchTime) / 0.62f);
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
            if (morsel != null) morsel.gameObject.SetActive(false);
        }

        private void OpenShop()
        {
            if (player == null || !player.TryGetComponent(out ShredderShop shop)) return;
            Close();
            shop.SetOpen(true);
        }

        internal void Close()
        {
            if (dialogue != null) dialogue.gameObject.SetActive(false);
            if (speechBubble != null) speechBubble.worldCamera = null;
            viewer = null;
            if (player != null) player.EndConversation(this);
            player = null;
        }

        private void OnDisable()
        {
            ResetBite();
            Close();
        }
    }
}
