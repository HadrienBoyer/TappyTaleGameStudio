using TappyTale.GameEditor.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace TappyTale.Runtime.Prototype
{
    [AddComponentMenu("")]
    public sealed class PrototypeMapMarker : MonoBehaviour
    {
        private GameObject visual;
        private LineRenderer outline;
        private Color color;
        private float speed;

        internal static void Create(PrototypeMapMarkersSO profile, HotspotDefinition definition,
            Transform hotspot, Vector3 cell, float cellSize)
        {
            var style = profile.For(definition);
            if (style == null || !style.visible || (style.prefab == null && profile.outlineMaterial == null)) return;

            // A sibling stays fixed on the tile while the hotspot bobs, spins or changes scale.
            var marker = hotspot.gameObject.AddComponent<PrototypeMapMarker>();
            Vector3 position = cell + Vector3.up * profile.height;
            if (style.prefab != null)
            {
                marker.visual = Instantiate(style.prefab, position, Quaternion.identity, hotspot.parent);
            }
            else
            {
                marker.visual = new GameObject("Map Marker — " + hotspot.name);
                marker.visual.transform.SetParent(hotspot.parent, false);
                marker.visual.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f));
                marker.ConfigureOutline(profile, style, cellSize);
            }
            marker.visual.SetActive(marker.isActiveAndEnabled);
        }

        private void OnEnable()
        {
            if (visual != null) visual.SetActive(true);
        }

        private void OnDisable()
        {
            if (visual != null) visual.SetActive(false);
        }

        private void OnDestroy()
        {
            if (visual != null) Destroy(visual);
        }

        private void ConfigureOutline(PrototypeMapMarkersSO profile, PrototypeMapMarkersSO.Marker style, float cellSize)
        {
            outline = visual.AddComponent<LineRenderer>();
            color = style.color;
            speed = profile.pulseSpeed;
            outline.sharedMaterial = profile.outlineMaterial;
            outline.shadowCastingMode = ShadowCastingMode.Off;
            outline.receiveShadows = false;
            outline.useWorldSpace = false;
            outline.alignment = LineAlignment.TransformZ;
            outline.loop = true;
            outline.widthMultiplier = profile.lineWidth;
            outline.numCornerVertices = 2;

            int sides = style.shape switch
            {
                PrototypeMapMarkersSO.Shape.Diamond => 4,
                PrototypeMapMarkersSO.Shape.Square => 4,
                PrototypeMapMarkersSO.Shape.Hexagon => 6,
                _ => 32
            };
            float offset = style.shape == PrototypeMapMarkersSO.Shape.Square ? Mathf.PI * 0.25f : 0f;
            float radius = style.cellRadius * cellSize;
            outline.positionCount = sides;
            for (int i = 0; i < sides; i++)
            {
                float angle = offset + i * 2f * Mathf.PI / sides;
                outline.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
            outline.startColor = outline.endColor = color;
        }

        private void Update()
        {
            if (outline == null || speed <= 0f) return;
            Color pulse = color;
            pulse.a *= Mathf.Lerp(0.70f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed * 2f * Mathf.PI));
            outline.startColor = outline.endColor = pulse;
        }
    }
}
