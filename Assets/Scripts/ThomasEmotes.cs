using UnityEngine;

namespace ToxicDepths
{
    // This Mixamo rig is authored in a T-pose, facing local +Z, with its palms down.
    public sealed class ThomasEmotes : MonoBehaviour
    {
        [System.Serializable]
        private sealed class Limb
        {
            public Transform upperArm, forearm, hand, thigh, shin, foot;
            private Quaternion upperRest, forearmRest, handRest, thighRest, shinRest, footRest;

            internal void Cache(Quaternion inverseRoot)
            {
                upperRest = inverseRoot * upperArm.rotation;
                forearmRest = inverseRoot * forearm.rotation;
                handRest = inverseRoot * hand.rotation;
                thighRest = inverseRoot * thigh.rotation;
                shinRest = inverseRoot * shin.rotation;
                footRest = inverseRoot * foot.rotation;
            }

            internal void Pose(Quaternion root, float side, float gesture, float beat, float leap, float bend)
            {
                var outwards = Vector3.right * side;
                var upper = new Vector3(side * 0.30f, -1f, 0.08f);
                var lower = new Vector3(side * 0.06f, -1f, 0.34f);
                // Alternate the two open palms vertically, like balancing two weights.
                upper = Vector3.Lerp(upper, new Vector3(side * 0.52f, -0.85f, 0.4f), gesture);
                lower = Vector3.Lerp(lower, new Vector3(side * 0.32f, 0.55f + side * beat, 0.95f), gesture);
                upper = Vector3.Slerp(upper, new Vector3(side, 0.42f, 0.1f), leap);
                lower = Vector3.Slerp(lower, new Vector3(side * 0.45f, 1f, 0.35f), leap);

                upperArm.rotation = root * Quaternion.FromToRotation(outwards, upper) * upperRest;
                var turn = Quaternion.FromToRotation(outwards, lower);
                forearm.rotation = root * turn * Quaternion.AngleAxis(side * gesture * 95f, outwards) * forearmRest;
                var palm = Vector3.Lerp(lower, new Vector3(side * 0.25f, side * beat * 0.32f, 1f), gesture);
                hand.rotation = root * Quaternion.FromToRotation(outwards, palm) *
                    Quaternion.AngleAxis(side * gesture * 170f, outwards) * handRest;

                thigh.rotation = root * Quaternion.Euler(-bend, 0, 0) * thighRest;
                shin.rotation = root * Quaternion.Euler(bend, 0, 0) * shinRest;
                foot.rotation = root * Quaternion.Euler(12f * leap, 0, 0) * footRest;
            }
        }

        [SerializeField] private Transform rig, chest, head;
        [SerializeField] private Limb left, right;
        private Quaternion chestRest, headRest;
        private Vector3 origin;
        private float clock;

        private void Awake()
        {
            origin = rig.localPosition;
            var inverse = Quaternion.Inverse(rig.rotation);
            left.Cache(inverse);
            right.Cache(inverse);
            chestRest = chest.localRotation;
            headRest = head.localRotation;
        }

        internal void Celebrate() => clock = 7f;

        private void LateUpdate()
        {
            clock = (clock + Time.deltaTime) % 12f;
            float gesture = Ramp(clock, 1.4f, 1.9f) * (1f - Ramp(clock, 4.6f, 5.1f));
            float beat = Mathf.Sin((clock - 1.9f) * 7f);
            float breathing = Mathf.Sin(clock * 2.4f);

            // Compress, push off, follow a ballistic arc and absorb the landing.
            float flight = Mathf.Clamp01((clock - 7.3f) / 0.62f);
            float arc = 4f * flight * (1f - flight);
            float crouch = Ramp(clock, 7f, 7.2f) - Ramp(clock, 7.2f, 7.3f)
                         + Ramp(clock, 7.92f, 8.04f) - Ramp(clock, 8.04f, 8.37f);
            float leap = Ramp(clock, 7.18f, 7.5f) * (1f - Ramp(clock, 7.75f, 8.2f));
            float bend = 36f * crouch + 23f * arc;
            float drop = (1f - Mathf.Cos(bend * Mathf.Deg2Rad)) * 0.34f * rig.localScale.y;
            rig.localPosition = origin + Vector3.up * (0.47f * arc - drop);

            chest.localRotation = chestRest * Quaternion.Euler(breathing * 2f + crouch * 12f, 0f, beat * gesture * 5f);
            head.localRotation = headRest * Quaternion.Euler(3f * breathing - leap * 8f,
                12f * Mathf.Sin(clock * 1.32f), -beat * gesture * 6f);
            left.Pose(rig.rotation, -1f, gesture, beat, leap, bend);
            right.Pose(rig.rotation, 1f, gesture, beat, leap, bend);
        }

        private static float Ramp(float t, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
    }
}
