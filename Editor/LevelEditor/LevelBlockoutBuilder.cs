#if UNITY_EDITOR
using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using TappyTale.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TappyTale.LevelEditor
{
    /// <summary>Copies only renderable geometry. Never instantiates a source prefab or its behaviours.</summary>
    public sealed class LevelBlockoutBuilder : System.IDisposable
    {
        internal const string Folder = GameAssetUtility.ProjectRoot + "/GeneratedBlockout";
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private readonly Dictionary<PrimitiveType, Mesh> primitives = new Dictionary<PrimitiveType, Mesh>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        public Mesh Primitive(PrimitiveType type)
        {
            if (primitives.TryGetValue(type, out var mesh)) return mesh;
            var go = GameObject.CreatePrimitive(type);
            mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go); primitives[type] = mesh; return mesh;
        }
        public Material Material(Color color, bool persistent)
        {
            color.a = 1;
            string path = Folder + "/Color_" + ColorUtility.ToHtmlStringRGBA(color) + ".mat";
            if (persistent)
            {
                EnsureFolder(); var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) return existing;
            }
            else if (materials.TryGetValue(color, out var cached)) return cached;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = "Blockout " + ColorUtility.ToHtmlStringRGBA(color) };
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (persistent) AssetDatabase.CreateAsset(material, path);
            else { material.hideFlags = HideFlags.HideAndDontSave; materials[color] = material; }
            return material;
        }
        private static void EnsureFolder()
        {
            GameAssetUtility.EnsurePath(Folder);
        }
        private static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.hideFlags = parent.gameObject.hideFlags;
            return go;
        }
        private static void Render(GameObject go, Mesh mesh, Material[] materials)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        public GameObject Representation(Transform parent, LevelDefinition level, HotspotPlacement placement, HotspotDefinition definition, bool persistent)
        {
            var holder = Child(HotspotEditorStyle.Title(definition, placement) + $" [{placement.x},{placement.y}]", parent);
            holder.transform.position = LevelEditingSession.CellPosition(level, placement.x, placement.y);
            holder.transform.rotation = Quaternion.Euler(0, placement.rotationQuarterTurns * 90, 0);
            if (definition != null && definition.prefab != null)
            {
                holder.transform.position += definition.worldOffset;
                // Copy the transform tree to retain arbitrary nested rotations/nonuniform scales.
                CopyVisuals(definition.prefab.transform, holder.transform, true);
            }
            else
            {
                holder.transform.position += Vector3.up;
                var kind = definition != null ? definition.Kind : HotspotKind.Trigger;
                bool character = kind == HotspotKind.Player || kind == HotspotKind.Enemy || kind == HotspotKind.Boss;
                float width = Mathf.Min(.8f, level.cellSize * .7f);
                holder.transform.localScale = character ? new Vector3(width, 1, width) : Vector3.one * width;
                Render(holder, Primitive(character ? PrimitiveType.Capsule : PrimitiveType.Sphere), new[] { Material(HotspotEditorStyle.Color(definition, placement), persistent) });
            }
            if (!placement.enabled)
                foreach (var renderer in holder.GetComponentsInChildren<Renderer>()) renderer.sharedMaterials = GreyMaterials(renderer.sharedMaterials.Length, persistent);
            return holder;
        }
        private Material[] GreyMaterials(int count, bool persistent)
        {
            var result = new Material[count]; for (int i = 0; i < count; i++) result[i] = Material(new Color(.35f, .35f, .35f), persistent); return result;
        }
        private static void CopyVisuals(Transform source, Transform parent, bool root)
        {
            if (!source.gameObject.activeSelf) return;
            var copy = Child(source.name, parent);
            copy.transform.localPosition = root ? Vector3.zero : source.localPosition;
            copy.transform.localRotation = root ? Quaternion.identity : source.localRotation;
            copy.transform.localScale = source.localScale;
            var filter = source.GetComponent<MeshFilter>(); var renderer = source.GetComponent<MeshRenderer>();
            if (filter != null && filter.sharedMesh != null && renderer != null && renderer.enabled)
                Render(copy, filter.sharedMesh, renderer.sharedMaterials);
            var skinned = source.GetComponent<SkinnedMeshRenderer>();
            if (skinned != null && skinned.enabled && skinned.sharedMesh != null)
            {
                // Static bind-pose mesh; no Animator, bones, scripts, particles or physics are executed.
                var skin = Child("Bind pose", copy.transform); Render(skin, skinned.sharedMesh, skinned.sharedMaterials);
            }
            foreach (Transform child in source) CopyVisuals(child, copy.transform, false);
        }
        public void Floor(Transform parent, LevelDefinition level, bool persistent)
        {
            string key = level.columns + "x" + level.rows + "_" + level.cellSize.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            string path = Folder + "/Grid_" + key + ".asset";
            Mesh mesh = persistent ? AssetDatabase.LoadAssetAtPath<Mesh>(path) : null;
            if (mesh == null)
            {
                var combines = new CombineInstance[level.columns * level.rows];
                var cube = Primitive(PrimitiveType.Cube);
                for (int y = 0; y < level.rows; y++)
                for (int x = 0; x < level.columns; x++)
                    combines[y * level.columns + x] = new CombineInstance { mesh = cube,
                        transform = Matrix4x4.TRS(new Vector3(x * level.cellSize, -.055f, y * level.cellSize), Quaternion.identity,
                            new Vector3(level.cellSize * .96f, .1f, level.cellSize * .96f)) };
                mesh = new Mesh { name = "Blockout Grid " + key, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(combines, true, true);
                if (persistent) { EnsureFolder(); AssetDatabase.CreateAsset(mesh, path); }
                else { mesh.hideFlags = HideFlags.HideAndDontSave; ownedMeshes.Add(mesh); }
            }
            var floor = Child("Cell slabs", parent); floor.transform.position = level.origin;
            Render(floor, mesh, new[] { Material(new Color(.23f, .25f, .29f), persistent) });
        }
        public static LevelBlockout Find(GameDatabase database, LevelDefinition level)
        {
            foreach (var binding in Resources.FindObjectsOfTypeAll<LevelBlockout>())
                if (binding != null && binding.gameObject.scene == SceneManager.GetActiveScene() && binding.database == database && binding.level == level && !EditorUtility.IsPersistent(binding)) return binding;
            return null;
        }
        public LevelBlockout Generate(GameDatabase database, LevelDefinition level)
        {
            if (database == null || level == null || EditorApplication.isPlayingOrWillChangePlaymode) return null;
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) { Debug.LogWarning("Open a regular scene to generate a blockout."); return null; }
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Generate Level Blockout");
            var binding = Find(database, level);
            if (binding == null)
            {
                var root = new GameObject("Blockout · " + level.displayName) { tag = "EditorOnly" };
                Undo.RegisterCreatedObjectUndo(root, "Create Blockout");
                binding = Undo.AddComponent<LevelBlockout>(root);
            }
            Undo.RecordObject(binding, "Update Blockout");
            binding.database = database; binding.level = level;
            Undo.RecordObject(binding.gameObject, "Tag Blockout"); binding.gameObject.tag = "EditorOnly";
            if (binding.generatedContent != null && binding.generatedContent.transform.parent == binding.transform)
                Undo.DestroyObjectImmediate(binding.generatedContent);
            var content = Child("Generated visuals (replaceable)", binding.transform);
            content.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            content.transform.localScale = Vector3.one;
            Floor(content.transform, level, true);
            foreach (var p in level.placements)
                if (p != null && p.x >= 0 && p.y >= 0 && p.x < level.columns && p.y < level.rows)
                    Representation(content.transform, level, p, database.FindHotspot(p.definitionId), true);
            Undo.RegisterCreatedObjectUndo(content, "Generate Visuals");
            binding.generatedContent = content; EditorUtility.SetDirty(binding);
            EditorSceneManager.MarkSceneDirty(binding.gameObject.scene); AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group); return binding;
        }
        public static void Remove(GameDatabase database, LevelDefinition level)
        {
            var binding = Find(database, level); if (binding == null) return;
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Remove Level Blockout");
            if (binding.generatedContent != null && binding.generatedContent.transform.parent == binding.transform) Undo.DestroyObjectImmediate(binding.generatedContent);
            if (binding.transform.childCount == 0) Undo.DestroyObjectImmediate(binding.gameObject);
            else Undo.DestroyObjectImmediate(binding); // Keep any user-authored children.
            Undo.CollapseUndoOperations(group);
        }
        public void Dispose()
        {
            foreach (var material in materials.Values) if (material != null) Object.DestroyImmediate(material);
            foreach (var mesh in ownedMeshes) if (mesh != null) Object.DestroyImmediate(mesh);
            materials.Clear(); ownedMeshes.Clear(); primitives.Clear();
        }
    }
}
#endif
