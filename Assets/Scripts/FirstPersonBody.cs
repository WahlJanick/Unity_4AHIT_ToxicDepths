using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ToxicDepths
{
    // One skeleton drives the view, the world model and its shadows. The imported asset stays intact.
    internal sealed class FirstPersonBody : IDisposable
    {
        private readonly Transform model;
        private readonly Camera camera;
        private readonly Vector3 eyeRest;
        private readonly SkinnedMeshRenderer skin, head;
        private readonly Mesh original, bodyMesh, headMesh;
        private readonly Limb left, right;
        private readonly Transform spine;
        private readonly Quaternion spineRest;
        private readonly Vector3 hipsRest;
        private readonly Transform hips;
        private readonly bool originalOffscreen;
        private float phase, gait, sprint;
        private Vector3 direction;
        private const float ReleaseDuration = 0.28f;
        internal bool IsReleasing => Time.time - releaseAt < ReleaseDuration;
        private float releaseAt = float.NegativeInfinity;
        private bool twoHandThrow;

        internal FirstPersonBody(Transform model, Camera camera)
        {
            this.model = model;
            this.camera = camera;
            eyeRest = camera.transform.localPosition;
            skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable)
                throw new InvalidOperationException("MushroomPlayer needs a readable skinned mesh.");

            var bones = model.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => Array.Find(bones, t => t.name == "DEF-" + name)
                ?? throw new InvalidOperationException("Missing MushroomPlayer bone DEF-" + name);
            hips = Bone("spine");
            hipsRest = hips.localPosition;
            spine = Bone("spine.002");
            spineRest = spine.localRotation;
            left = new Limb(model, Bone, -1);
            right = new Limb(model, Bone, 1);

            original = skin.sharedMesh;
            int cap = Array.IndexOf(skin.bones, Bone("spine.006"));
            if (cap < 0) throw new InvalidOperationException("MushroomPlayer head has no skin weights.");
            bodyMesh = Object.Instantiate(original);
            headMesh = Object.Instantiate(original);
            bodyMesh.name = "MushroomPlayer Body";
            headMesh.name = "MushroomPlayer Head and Cap";
            // Unity sorts the four influences by descending weight. Classify in bind pose,
            // so raised arms and the pickaxe never disappear when crossing eye level.
            var weights = original.boneWeights;
            var bodyFaces = new List<int>();
            var headFaces = new List<int>();
            for (int sub = 0; sub < original.subMeshCount; sub++)
            {
                bodyFaces.Clear();
                headFaces.Clear();
                int[] faces = original.GetTriangles(sub);
                for (int i = 0; i < faces.Length; i += 3)
                {
                    bool isHead = weights[faces[i]].boneIndex0 == cap ||
                                  weights[faces[i + 1]].boneIndex0 == cap ||
                                  weights[faces[i + 2]].boneIndex0 == cap;
                    var part = isHead ? headFaces : bodyFaces;
                    part.Add(faces[i]);
                    part.Add(faces[i + 1]);
                    part.Add(faces[i + 2]);
                }
                bodyMesh.SetTriangles(bodyFaces, sub, false);
                headMesh.SetTriangles(headFaces, sub, false);
            }

            head = new GameObject(headMesh.name).AddComponent<SkinnedMeshRenderer>();
            head.gameObject.layer = skin.gameObject.layer;
            head.transform.SetParent(skin.transform, false);
            head.sharedMesh = headMesh;
            head.bones = skin.bones;
            head.rootBone = skin.rootBone;
            head.localBounds = skin.localBounds;
            head.sharedMaterials = skin.sharedMaterials;
            head.shadowCastingMode = skin.shadowCastingMode;
            originalOffscreen = skin.updateWhenOffscreen;
            skin.sharedMesh = bodyMesh;
            skin.updateWhenOffscreen = head.updateWhenOffscreen = true;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        private void BeginCamera(ScriptableRenderContext context, Camera view)
        {
            if (head != null && view == camera) head.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        private void EndCamera(ScriptableRenderContext context, Camera view)
        {
            if (head != null && view == camera) head.shadowCastingMode = skin.shadowCastingMode;
        }

        internal void LookDown(float pitch)
        {
            // Lean over the round torso without inheriting the walking motion of the rig.
            float lean = Mathf.SmoothStep(0f, 0.225f, Mathf.InverseLerp(30f, 80f, pitch));
            camera.transform.localPosition = eyeRest + Vector3.forward * lean;
        }

        internal void Animate(CharacterController controller, float walkSpeed, float runSpeed)
        {
            Vector3 planar = Vector3.ProjectOnPlane(controller.velocity, Vector3.up);
            float speed = planar.magnitude;
            float dt = Time.deltaTime;
            bool grounded = controller.isGrounded;
            gait = Mathf.MoveTowards(gait, grounded ? Mathf.Clamp01(speed / walkSpeed) : 0f, dt * 8f);
            sprint = Mathf.MoveTowards(sprint, Mathf.InverseLerp(walkSpeed, runSpeed, speed), dt * 6f);
            if (speed > 0.05f) direction = model.InverseTransformDirection(planar / speed);
            phase = (phase + dt * gait * Mathf.Lerp(10f, 15f, sprint)) % (2f * Mathf.PI);
            float stride = Mathf.Sin(phase) * gait;
            float bob = Mathf.Abs(Mathf.Cos(phase)) * gait;
            hips.localPosition = hipsRest;
            hips.position += model.up * (0.012f * bob);
            spine.localRotation = spineRest;
            spine.rotation = model.rotation * Quaternion.Euler(5f * gait + 6f * sprint,
                stride * 6f, Mathf.Sin(Time.time * 2f) * 0.9f) * Quaternion.Inverse(model.rotation) * spine.rotation;
            left.Step(direction, stride, gait, sprint, phase, grounded);
            right.Step(direction, stride, gait, sprint, phase, grounded);

            if (IsReleasing)
            {
                float progress = (Time.time - releaseAt) / ReleaseDuration;
                float reach = Mathf.Sin(progress * Mathf.PI);
                Vector3 follow = new Vector3(0.21f, -0.21f + 0.08f * reach, 0.41f + 0.13f * reach);
                right.Reach(camera.transform.TransformPoint(follow), camera.transform.rotation);
                if (twoHandThrow)
                {
                    follow.x = -follow.x;
                    left.Reach(camera.transform.TransformPoint(follow), camera.transform.rotation);
                }
            }
        }

        internal void Release(bool bothHands)
        {
            releaseAt = Time.time;
            twoHandThrow = bothHands;
        }

        internal void Hold(Transform item, Vector3 viewPosition, Quaternion viewRotation, Vector3 contact)
        {
            Transform eye = camera.transform;
            Quaternion rotation = eye.rotation * viewRotation;
            viewPosition.x += 0.012f * gait * Mathf.Sin(phase);
            viewPosition.y += 0.009f * gait * Mathf.Cos(2f * phase);
            Vector3 point = eye.TransformPoint(viewPosition) + rotation * contact;
            float depth = Vector3.Dot(point - model.position, model.forward);
            point += model.forward * Mathf.Max(0f, 0.34f - depth);
            // Keep the handle attached to the palm even at extreme pitch or full extension.
            Vector3 palm = right.Reach(point, rotation);
            if (item.parent != right.Hand) item.SetParent(right.Hand, true);
            item.SetPositionAndRotation(palm - rotation * contact, rotation);
        }

        internal void Carry(Transform grip, Vector3 contact)
        {
            releaseAt = float.NegativeInfinity;
            right.Reach(grip.TransformPoint(contact), grip.rotation);
            contact.x = -contact.x;
            left.Reach(grip.TransformPoint(contact), grip.rotation);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            if (camera != null) camera.transform.localPosition = eyeRest;
            if (skin != null)
            {
                skin.sharedMesh = original;
                skin.updateWhenOffscreen = originalOffscreen;
            }
            if (head != null) Object.Destroy(head.gameObject);
            Object.Destroy(headMesh);
            Object.Destroy(bodyMesh);
        }

        private sealed class Limb
        {
            private readonly Transform model, shoulder, arm, elbow, thigh, knee, foot;
            internal readonly Transform Hand;
            private readonly Transform[] joints;
            private readonly Quaternion[] rest;
            private readonly int side;
            private readonly Quaternion handBind;
            private readonly Vector3 palmOffset;

            internal Limb(Transform model, Func<string, Transform> bone, int side)
            {
                this.model = model;
                this.side = side;
                string suffix = side < 0 ? ".L" : ".R";
                shoulder = bone("shoulder" + suffix);
                arm = bone("upper_arm" + suffix);
                elbow = bone("forearm" + suffix);
                Hand = bone("hand" + suffix);
                thigh = bone("thigh" + suffix);
                knee = bone("shin" + suffix);
                foot = bone("foot" + suffix);
                joints = new[] { shoulder, arm, elbow, Hand, thigh, knee, foot };
                rest = Array.ConvertAll(joints, joint => joint.localRotation);
                // The wrist pivot is on the inner edge of the mushroom's mitten.
                palmOffset = new Vector3(side * 0.077f, -0.006f, 0.026f);
                handBind = Quaternion.Inverse(model.rotation) * Hand.rotation;
            }

            internal void Step(Vector3 direction, float stride, float gait, float sprint, float phase, bool grounded)
            {
                for (int i = 0; i < joints.Length; i++) joints[i].localRotation = rest[i];
                float step = side * stride;
                float lift = Mathf.Max(0f, side * Mathf.Cos(phase)) * gait;
                Vector3 axis = model.TransformDirection(Vector3.Cross(Vector3.up, direction));
                Quaternion footPose = foot.rotation;
                if (axis.sqrMagnitude > 0.01f)
                    thigh.rotation = Quaternion.AngleAxis(-step * (24f + 13f * sprint), axis) * thigh.rotation;
                knee.rotation = Quaternion.AngleAxis(30f * lift + (grounded ? 0f : 20f), model.right) * knee.rotation;
                foot.rotation = Quaternion.AngleAxis(12f * lift, model.right) * footPose;
                arm.rotation = Quaternion.AngleAxis(-side * 26f, model.forward) * arm.rotation;
                arm.rotation = Quaternion.AngleAxis(step * (25f + 12f * sprint), model.right) * arm.rotation;
                elbow.rotation = Quaternion.AngleAxis(-12f - sprint * 24f, model.right) * elbow.rotation;
            }

            internal Vector3 Reach(Vector3 point, Quaternion rotation)
            {
                // Each solve starts at the same bind rotations, including the scanner's second aim pass.
                for (int i = 0; i < 4; i++) joints[i].localRotation = rest[i];
                Quaternion fist = rotation * Quaternion.Euler(0f, -side * 66f, 0f);
                Vector3 offset = fist * palmOffset;
                Vector3 wrist = point - offset;
                Vector3 toWrist = wrist - shoulder.position;
                float upper = Vector3.Distance(arm.position, elbow.position);
                float lower = Vector3.Distance(elbow.position, Hand.position);
                float collar = Vector3.Distance(shoulder.position, arm.position);
                // Roll the shoulder forward only as far as required to reach the target.
                Vector3 aim = toWrist.normalized;
                Vector3 outside = Vector3.ProjectOnPlane(model.right * side, aim).normalized;
                float distance = Mathf.Max(0.001f, toWrist.magnitude);
                float reach = (upper + lower) * 0.97f;
                float along = Mathf.Clamp((distance * distance + collar * collar - reach * reach) /
                    (2f * distance), 0f, collar);
                Vector3 shoulderDir = along * aim + outside * Mathf.Sqrt(Mathf.Max(0f, collar * collar - along * along));
                Turn(shoulder, arm, shoulderDir);

                Vector3 delta = wrist - arm.position;
                float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
                Vector3 forward = delta.normalized;
                Vector3 pole = model.right * side * 0.85f - model.up - model.forward * 0.25f;
                Vector3 bend = Vector3.ProjectOnPlane(pole, forward).normalized;
                float x = (upper * upper + length * length - lower * lower) / (2f * length);
                float y = Mathf.Sqrt(Mathf.Max(0f, upper * upper - x * x));
                Turn(arm, elbow, forward * x + bend * y);
                Turn(elbow, Hand, arm.position + forward * length - elbow.position);
                Hand.rotation = fist * handBind;
                return Hand.position + offset;
            }

            private static void Turn(Transform from, Transform to, Vector3 direction)
            {
                from.rotation = Quaternion.FromToRotation(to.position - from.position, direction) * from.rotation;
            }
        }
    }
}
