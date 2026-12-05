#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TappyTale.GameEditor.Data;
using TappyTale.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TappyTale.LevelEditor
{
    /// <summary>Integration checks in a disposable additive scene; never edits the user's level assets.</summary>
    public static class LevelEditorValidation
    {
        [MenuItem("Tools/Tappy Tale/Validate Game Editor")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var results = new List<string>();
            var originalScene = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            string folder = GameAssetUtility.ProjectRoot + "/Validation_" + Guid.NewGuid().ToString("N");
            GameAssetUtility.EnsurePath(folder);
            string generatedFolder = LevelBlockoutBuilder.Folder;
            var existingAssets = new HashSet<string>(AssetDatabase.IsValidFolder(generatedFolder)
                ? AssetDatabase.FindAssets("", new[] { generatedFolder }).Select(AssetDatabase.GUIDToAssetPath)
                : Array.Empty<string>());
            Undo.IncrementCurrentGroup(); int undoStart = Undo.GetCurrentGroup();
            LevelEditingSession session = null;
            try
            {
                var database = ScriptableObject.CreateInstance<GameDatabase>(); database.EnsureId();
                var level = ScriptableObject.CreateInstance<LevelDefinition>(); level.EnsureId();
                level.columns = 8; level.rows = 5; level.cellSize = 2.375f; level.origin = new Vector3(-7, 4, 9);
                var player = ScriptableObject.CreateInstance<PlayerDefinition>(); player.EnsureId(); player.displayName = "Validation Player";
                player.editorColor = new Color(.17f, .63f, .81f);
                var pickup = ScriptableObject.CreateInstance<PickableDefinition>(); pickup.EnsureId(); pickup.displayName = "Validation Pickup";
                database.players.Add(player); database.pickables.Add(pickup); database.levels.Add(level);
                AssetDatabase.CreateAsset(database, folder + "/Database.asset");
                AssetDatabase.CreateAsset(level, folder + "/Level.asset");
                AssetDatabase.CreateAsset(player, folder + "/Player.asset");
                AssetDatabase.CreateAsset(pickup, folder + "/Pickup.asset");
                session = new LevelEditingSession(); session.Bind(database, level); session.Brush = player; session.Tool = LevelEditTool.Paint;
                session.Apply(0, 0); session.Apply(4, 0); session.EndStroke();
                Check(level.placements.Count == 5, "Continuous paint fills intermediate cells", results);
                Undo.PerformUndo(); session.Refresh();
                Check(level.placements.Count == 0, "One Undo removes the entire stroke", results);
                Undo.PerformRedo(); session.Refresh();
                Check(level.placements.Count == 5 && session.Brush == player, "Redo restores the stroke and brush survives selection", results);
                session.Place(pickup, 2, 0);
                Check(level.placements.Count == 5 && session.Definition(session.At(2, 0)) == pickup, "Replacement preserves one placement per cell", results);
                session.Tool = LevelEditTool.Erase; session.Apply(0, 0); session.Apply(4, 0); session.EndStroke();
                Check(level.placements.Count == 0, "Continuous eraser fills intermediate cells", results);
                Undo.PerformUndo(); session.Refresh(); Check(level.placements.Count == 5, "Erase stroke Undo", results);
                Check(LevelEditingSession.WorldToCell(level, LevelEditingSession.CellPosition(level, 3, 2)) == new Vector2Int(3, 2), "Offset origin and non-unit cell conversion", results);
                session.Place(player, 1, 1); var placement = session.At(1, 1); placement.rotationQuarterTurns = 1; placement.overrideLabel = "Overridden";
                using (var builder = new LevelBlockoutBuilder())
                {
                    var root = new GameObject("Validation preview");
                    var capsule = builder.Representation(root.transform, level, placement, player, false);
                    Check(Vector3.Distance(capsule.transform.position, LevelEditingSession.CellPosition(level, 1, 1) + Vector3.up) < .001f, "Fallback capsule at origin Y + 1", results);
                    Check(capsule.GetComponent<MeshFilter>().sharedMesh == builder.Primitive(PrimitiveType.Capsule), "Character fallback is a capsule", results);
                    var sphere = builder.Representation(root.transform, level, session.At(2, 0), pickup, false);
                    Check(sphere.GetComponent<MeshFilter>().sharedMesh == builder.Primitive(PrimitiveType.Sphere), "Non-character fallback is a sphere", results);
                    var source = GameObject.CreatePrimitive(PrimitiveType.Cube); source.AddComponent<LevelRuntime>();
                    source.transform.localScale = new Vector3(2, 3, 1);
                    player.prefab = PrefabUtility.SaveAsPrefabAsset(source, folder + "/Visual.prefab"); Object.DestroyImmediate(source);
                    player.worldOffset = new Vector3(.2f, .7f, -.3f);
                    var visual = builder.Representation(root.transform, level, placement, player, false);
                    Check(visual.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 && visual.GetComponentsInChildren<Collider>(true).Length == 0, "Prefab rendering copies no behaviours or physics", results);
                    Check(Vector3.Distance(visual.transform.position, LevelEditingSession.CellPosition(level, 1, 1) + player.worldOffset) < .001f, "Prefab uses worldOffset without fallback elevation", results);
                    Check(Mathf.Abs(Mathf.DeltaAngle(visual.transform.eulerAngles.y, 90)) < .001f, "Quarter-turn rotation", results);
                    Check(visual.GetComponentInChildren<MeshRenderer>().sharedMaterial == player.prefab.GetComponent<MeshRenderer>().sharedMaterial, "Prefab material retained", results);
                    Object.DestroyImmediate(root);
                    var binding = builder.Generate(database, level);
                    int count = binding.generatedContent.GetComponentsInChildren<MeshRenderer>().Length;
                    var userChild = new GameObject("User content"); userChild.transform.SetParent(binding.transform);
                    builder.Generate(database, level);
                    Check(binding.generatedContent.GetComponentsInChildren<MeshRenderer>().Length == count && scene.GetRootGameObjects().Count(g => g.GetComponent<LevelBlockout>() != null) == 1, "Repeated generation is idempotent", results);
                    Check(userChild != null && userChild.transform.parent == binding.transform, "Generation preserves user-authored siblings", results);
                    Check(binding.CompareTag("EditorOnly"), "Generated root excluded from builds by EditorOnly tag", results);
                    AssetDatabase.SaveAssets();
                    string path = folder + "/Validation.unity";
                    Check(EditorSceneManager.SaveScene(scene, path), "Blockout scene saves", results);
                    EditorSceneManager.CloseScene(scene, true);
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); SceneManager.SetActiveScene(scene);
                    binding = LevelBlockoutBuilder.Find(database, level);
                    Check(binding != null && binding.generatedContent != null && binding.generatedContent.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh != null), "Scene reload preserves generated geometry and binding", results);
                    LevelBlockoutBuilder.Remove(database, level);
                    Check(scene.GetRootGameObjects().Any(g => g.transform.Find("User content") != null), "Removal preserves user-authored content", results);
                    Undo.PerformUndo(); binding = LevelBlockoutBuilder.Find(database, level);
                    Check(binding != null && binding.generatedContent != null, "Remove blockout is undoable", results);
                    var largeRoot = new GameObject("128 grid"); level.columns = level.rows = 128;
                    var watch = System.Diagnostics.Stopwatch.StartNew(); builder.Floor(largeRoot.transform, level, false); watch.Stop();
                    Check(largeRoot.GetComponentsInChildren<MeshRenderer>().Length == 1 && largeRoot.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount > 65535, "128 × 128 slabs use one renderer and 32-bit indices (" + watch.ElapsedMilliseconds + " ms)", results);
                    Object.DestroyImmediate(largeRoot);
                    var missing = new HotspotPlacement { x = 0, y = 0, definitionId = "missing" };
                    Check(HotspotEditorStyle.Title(null, missing) == "Missing definition", "Missing references have a readable fallback", results);
                    Check(HotspotEditorStyle.Title(player, placement) == "Overridden", "Placement label overrides hotspot title", results);
                }
                results.Add("PASS: Integration checks complete.");
                Debug.Log("Tappy Tale Game Editor validation: " + (results.Count - 1) + " checks passed.");
            }
            catch (Exception exception) { results.Add("FAIL: " + exception); Debug.LogException(exception); }
            finally
            {
                session?.EndStroke();
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (originalScene.IsValid() && originalScene.isLoaded) SceneManager.SetActiveScene(originalScene);
                // Remove only assets created by this validation run.
                AssetDatabase.DeleteAsset(folder);
                if (AssetDatabase.IsValidFolder(generatedFolder))
                    foreach (var guid in AssetDatabase.FindAssets("", new[] { generatedFolder }))
                    {
                        string asset = AssetDatabase.GUIDToAssetPath(guid);
                        if (!existingAssets.Contains(asset) && !AssetDatabase.IsValidFolder(asset)) AssetDatabase.DeleteAsset(asset);
                    }
                File.WriteAllLines("Library/TappyTaleGameEditorValidation.txt", results);
            }
        }
        private static void Check(bool condition, string label, List<string> results)
        {
            if (!condition) throw new InvalidOperationException(label);
            results.Add("PASS: " + label);
        }
    }
}
#endif
