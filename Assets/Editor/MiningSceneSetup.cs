using System;
using System.Linq;
using ToxicDepths.Mining;
using ToxicDepths.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToxicDepths.Editor
{
    public static class MiningSceneSetup
    {
        [MenuItem("Tools/Toxic Depths/Set Up Mining in Current Scene")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Set up mining outside Play Mode.");

            var scene = SceneManager.GetActiveScene();
            var movement = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<PlayerMovement>(true)).FirstOrDefault();
            if (movement == null) throw new InvalidOperationException("PlayerMovement is missing from this scene.");
            var movementData = new SerializedObject(movement);
            var camera = movementData.FindProperty("playerCamera").objectReferenceValue as Camera;
            var heldItem = movementData.FindProperty("firstPersonHeldItem").objectReferenceValue as GameObject;
            var crosshair = UnityEngine.Object.FindAnyObjectByType<DynamicCrosshair>();
            if (camera == null || heldItem == null || crosshair == null)
                throw new InvalidOperationException("Assign the player camera, held pickaxe, and DynamicCrosshair.");

            var mining = movement.GetComponent<PlayerMining>();
            if (mining == null) mining = Undo.AddComponent<PlayerMining>(movement.gameObject);
            Assign(mining, "playerCamera", camera);
            Assign(mining, "heldPickaxe", heldItem.transform);
            Assign(mining, "hotbar", UnityEngine.Object.FindAnyObjectByType<HotbarController>());
            Assign(mining, "crosshair", crosshair);
            var handMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Prefabs/MushroomPlayer_RightHand.asset");
            var hand = heldItem.GetComponentsInChildren<MeshFilter>(true)
                .FirstOrDefault(filter => handMesh != null && filter.sharedMesh == handMesh);
            Assign(mining, "carryHand", hand);
            Assign(mining, "oreOutlineMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Assets/ores/OreOutline.mat"));
            foreach (var part in heldItem.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(part.gameObject, "Exclude held tools from mining raycasts");
                part.gameObject.layer = Physics.IgnoreRaycastLayer;
            }

            int nodes = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string asset = AssetDatabase.GetAssetPath(filter.sharedMesh);
                if (!asset.Contains("/ores/emerald_ore/")) continue;
                var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(filter.gameObject) ?? filter.gameObject;
                if (instance.GetComponent<OreDeposit>() != null) continue;
                Undo.AddComponent<OreDeposit>(instance);
                var collider = filter.GetComponent<MeshCollider>();
                if (collider == null) collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                Undo.RecordObject(collider, "Configure ore collider");
                collider.sharedMesh = filter.sharedMesh;
                collider.isTrigger = false;
                collider.enabled = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                nodes++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"Mining configured with {nodes} new ore deposits. Pickaxe, energy, and DynamicCrosshair are connected.");
        }

        private static void Assign(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }
    }
}
