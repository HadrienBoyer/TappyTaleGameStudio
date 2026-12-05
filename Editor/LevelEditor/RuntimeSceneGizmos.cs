using TappyTale.EditorStudio;
using TappyTale.Runtime;
using TappyTale.Runtime.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TappyTale.LevelEditor
{
    [InitializeOnLoad]
    internal static class RuntimeSceneGizmos
    {
        static RuntimeSceneGizmos() => SceneView.duringSceneGui += Draw;

        private static void Draw(SceneView view)
        {
            if (!view.drawGizmos || Event.current.type != EventType.Repaint) return;
            var depth = Handles.zTest;
            Handles.zTest = CompareFunction.LessEqual;
            try
            {
                foreach (var gameObject in Selection.gameObjects)
                {
                    if (!gameObject.scene.IsValid() || !gameObject.activeInHierarchy
                        || SceneVisibilityManager.instance.IsHidden(gameObject)) continue;
                    if (gameObject.TryGetComponent(out HotspotTriggerSensor sensor)) DrawSensor(view, sensor);
                    if (gameObject.TryGetComponent(out PrototypePlayerController player)) DrawMelee(view, player);
                }
            }
            finally { Handles.zTest = depth; }
        }

        private static void DrawSensor(SceneView view, HotspotTriggerSensor sensor)
        {
            if (!sensor.enabled) return;
            bool interact = sensor.Mode == HotspotSensorMode.InteractPrompt;
            Color color = sensor.PlayerInRange ? StudioBrand.Mandarin : StudioBrand.Paper;
            string label = interact ? "Interaction volume" : "Automatic trigger volume";
            string icon = interact ? "InteractionRange" : "TriggerRange";
            foreach (var collider in sensor.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || !collider.isTrigger || SceneVisibilityManager.instance.IsHidden(collider.gameObject)) continue;
                if (collider.GetComponentInParent<HotspotTriggerSensor>() != sensor) continue;
                using (new Handles.DrawingScope(color))
                {
                    switch (collider)
                    {
                        case BoxCollider box:
                            using (new Handles.DrawingScope(box.transform.localToWorldMatrix))
                                Handles.DrawWireCube(box.center, box.size);
                            break;
                        case SphereCollider sphere:
                            Vector3 scale = AbsoluteScale(sphere.transform);
                            DrawSphere(sphere.transform.TransformPoint(sphere.center),
                                sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)));
                            break;
                        case CapsuleCollider capsule:
                            DrawCapsule(capsule);
                            break;
                        default:
                            Handles.DrawWireCube(collider.bounds.center, collider.bounds.size);
                            break;
                    }
                }

                bool exactShape = collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider;
                Bounds bounds = collider.bounds;
                LevelGizmos.DrawWorldIcon(view.camera, bounds.center + Vector3.up * bounds.extents.y,
                    icon, exactShape ? label : label + " · Collider bounds");
            }
        }

        private static void DrawMelee(SceneView view, PrototypePlayerController player)
        {
            if (!player.enabled) return;
            var (center, radius) = player.GetMeleeGizmo();
            if (radius <= 0) return;
            using (new Handles.DrawingScope(StudioBrand.Mandarin))
                DrawSphere(center, radius);
            LevelGizmos.DrawWorldIcon(view.camera, center + Vector3.up * radius, "MeleeRange", "Prototype melee hit volume");
        }

        private static void DrawSphere(Vector3 center, float radius)
        {
            Handles.DrawWireDisc(center, Vector3.up, radius);
            Handles.DrawWireDisc(center, Vector3.right, radius);
            Handles.DrawWireDisc(center, Vector3.forward, radius);
        }

        private static void DrawCapsule(CapsuleCollider capsule)
        {
            Transform transform = capsule.transform;
            Vector3 scale = AbsoluteScale(transform);
            int axis = capsule.direction;
            int first = (axis + 1) % 3;
            int second = (axis + 2) % 3;
            Vector3 along = Vector3.zero;
            Vector3 tangent = Vector3.zero;
            along[axis] = 1;
            tangent[first] = 1;
            along = transform.TransformDirection(along);
            tangent = transform.TransformDirection(tangent);
            Vector3 bitangent = Vector3.Cross(along, tangent);
            float radius = capsule.radius * Mathf.Max(scale[first], scale[second]);
            float halfSegment = Mathf.Max(0, capsule.height * scale[axis] * .5f - radius);
            Vector3 center = transform.TransformPoint(capsule.center);
            Vector3 top = center + along * halfSegment;
            Vector3 bottom = center - along * halfSegment;
            Handles.DrawWireDisc(top, along, radius);
            Handles.DrawWireDisc(bottom, along, radius);
            DrawCapsuleProfile(top, bottom, along, tangent, radius);
            DrawCapsuleProfile(top, bottom, along, bitangent, radius);
        }

        private static void DrawCapsuleProfile(Vector3 top, Vector3 bottom, Vector3 axis, Vector3 side, float radius)
        {
            Vector3 normal = Vector3.Cross(side, axis);
            Handles.DrawWireArc(top, normal, side, 180, radius);
            Handles.DrawWireArc(bottom, -normal, side, 180, radius);
            Handles.DrawLine(top + side * radius, bottom + side * radius);
            Handles.DrawLine(top - side * radius, bottom - side * radius);
        }

        private static Vector3 AbsoluteScale(Transform transform)
        {
            Vector3 scale = transform.lossyScale;
            return new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        }
    }
}
