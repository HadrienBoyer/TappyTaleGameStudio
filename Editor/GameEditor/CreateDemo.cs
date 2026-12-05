using System;
using TappyTale.GameEditor.Data;
using TappyTale.LevelEditor;
using UnityEditor;
using UnityEngine;

namespace TappyTale.GameEditor
{
    public static class CreateDemo
    {
        [MenuItem("Tools/Tappy Tale/Create Demo Game Data")]
        public static void Generate()
        {
            if (!EditorUtility.DisplayDialog("Create Demo", "Generate a separate sample database, 10 levels and 6 hotspot definitions?", "Create", "Cancel")) return;
            var db = GameAssetUtility.Create<GameDatabase>("GameDemoDatabase");
            db.gameTitle = "Sword Grid Demo";
            foreach (HotspotKind kind in Enum.GetValues(typeof(HotspotKind)))
            {
                var def = GameAssetUtility.Create(kind);
                def.displayName = kind.ToString();
                def.editorColor = ColorFor(kind);
                GameAssetUtility.Add(db, def);
                EditorUtility.SetDirty(def);
            }
            for (int i = 0; i < 10; i++)
            {
                var level = GameAssetUtility.Create<LevelDefinition>($"Level {i + 1:00}");
                level.displayName = $"Level {i + 1:00}";
                level.description = "Demo grid — drag definitions from the hotbar.";
                level.columns = 10;
                level.rows = 10;
                level.placements.Add(new HotspotPlacement { definitionId = db.players[0].Id, x = 1, y = 5 });
                level.placements.Add(new HotspotPlacement { definitionId = db.enemies[0].Id, x = 7, y = 5 });
                if (i % 3 == 2) level.placements.Add(new HotspotPlacement { definitionId = db.bosses[0].Id, x = 8, y = 3 });
                db.levels.Add(level);
                EditorUtility.SetDirty(level);
            }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Selection.activeObject = db;
            EditorGUIUtility.PingObject(db);
            Debug.Log("Demo database created. Open Tools > Tappy Tale > Game Editor and assign it.", db);
        }

        private static Color ColorFor(HotspotKind kind)
        {
            switch (kind)
            {
                case HotspotKind.Player: return new Color(.2f, .65f, 1f);
                case HotspotKind.Enemy: return new Color(.9f, .3f, .3f);
                case HotspotKind.Boss: return new Color(.7f, .25f, .85f);
                case HotspotKind.Interactable: return new Color(1f, .7f, .2f);
                case HotspotKind.Pickable: return new Color(.25f, .8f, .45f);
                default: return new Color(.35f, .85f, .9f);
            }
        }
    }
}
