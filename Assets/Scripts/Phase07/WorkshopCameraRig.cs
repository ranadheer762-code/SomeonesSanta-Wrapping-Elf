using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SomeoneSanta.Phase07
{
    /// <summary>
    /// Phase 07 gameplay camera: a stable fixed composition inside the workshop that
    /// frames the whole wrapping line, the elf and the gift storage rack. The camera
    /// never leaves the room, never clips into props and does not chase the player
    /// through walls. ValidateFraming() exposes objective projection and line-of-sight checks.
    /// </summary>
    public class WorkshopCameraRig : MonoBehaviour
    {
        public Camera cam;
        public Vector3 cameraPosition = new Vector3(1.6f, 3.4f, 2.6f);
        public Vector3 lookAtPoint = new Vector3(1.55f, 0.8f, -3.0f);
        public float fieldOfView = 58f;
        public float nearClip = 0.1f;
        public float farClip = 40f;
        public float viewportMargin = 0.02f;
        public Transform elf;

        [Header("Room bounds (camera must stay inside)")]
        public Vector3 roomMin = new Vector3(-5.7f, 0.6f, -5.7f);
        public Vector3 roomMax = new Vector3(5.7f, 3.85f, 5.7f);

        [Header("Reachable play-area samples used by validation")]
        public Vector3[] playSamples = new Vector3[]
        {
            new Vector3(2.2f, 0f, -1.9f),    // start (camera side of the conveyor; Phase 08 D7)
            new Vector3(-2.25f, 0f, -5.0f),  // far-left corner
            new Vector3(3.4f, 0f, -5.0f),    // far-right (left of blocked rack rear)
            new Vector3(-2.25f, 0f, -1.75f), // near-left
            new Vector3(5.1f, 0f, -1.75f),   // storage rack approach
            new Vector3(0.6f, 0f, -2.6f),    // wrapping station
            new Vector3(-2.2f, 0f, -3.2f),   // conveyor entry
            new Vector3(4.8f, 0f, -1.85f)    // rack slots
        };

        private void Awake()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (elf == null)
            {
                var elfGo = GameObject.Find("Elf");
                if (elfGo != null) elf = elfGo.transform;
            }
            ApplyFraming();
        }

        public void ApplyFraming()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) return;
            transform.position = cameraPosition;
            transform.rotation = Quaternion.LookRotation((lookAtPoint - cameraPosition).normalized, Vector3.up);
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = nearClip;
            cam.farClipPlane = farClip;
        }

        public Rect ViewportRect(Vector3 worldPoint)
        {
            Vector3 vp = cam.WorldToViewportPoint(worldPoint);
            return new Rect(vp.x, vp.y, vp.z, 0f);
        }

        public string DescribeViewport(Vector3 worldPoint)
        {
            Vector3 vp = cam.WorldToViewportPoint(worldPoint);
            return $"({vp.x:F3},{vp.y:F3},z={vp.z:F2})";
        }

        public List<string> ValidateFraming()
        {
            var issues = new List<string>();
            if (cam == null) { issues.Add("Camera reference missing"); return issues; }
            if (!cam.enabled || !cam.gameObject.activeInHierarchy) issues.Add("Camera is disabled");
            if (fieldOfView < 35f || fieldOfView > 75f) issues.Add("Field of view outside sane range: " + fieldOfView);

            Vector3 p = transform.position;
            if (p.x < roomMin.x || p.x > roomMax.x || p.y < roomMin.y || p.y > roomMax.y || p.z < roomMin.z || p.z > roomMax.z)
                issues.Add($"Camera {p} is outside the room interior {roomMin}..{roomMax}");
            if (p.y > 3.9f) issues.Add("Camera is too close to the ceiling");
            if (Physics.CheckSphere(p, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                issues.Add("Camera near volume overlaps solid geometry");

            // Static gameplay landmarks.
            var landmarks = new List<(string label, Vector3 pos)>();
            AddNamed(landmarks, "Entry", new Vector3(0f, 0.2f, 0f));
            AddNamed(landmarks, "WrapPoint", new Vector3(0f, 0.2f, 0f));
            AddNamed(landmarks, "Exit", new Vector3(0f, 0.2f, 0f));
            for (int i = 0; i < 4; i++) AddNamed(landmarks, $"GiftStorage/Slot_{i}", Vector3.zero);
            var rack = GameObject.Find("StorageRack");
            if (rack != null)
            {
                var r = rack.GetComponent<Renderer>();
                Bounds b = r != null ? r.bounds : new Bounds(rack.transform.position, new Vector3(2.4f, 2f, 0.2f));
                landmarks.Add(("RackTopLeft", new Vector3(b.min.x, b.max.y, b.center.z)));
                landmarks.Add(("RackTopRight", new Vector3(b.max.x, b.max.y, b.center.z)));
                landmarks.Add(("RackBottomLeft", new Vector3(b.min.x, b.min.y, b.center.z)));
                landmarks.Add(("RackBottomRight", new Vector3(b.max.x, b.min.y, b.center.z)));
            }
            var belt = GameObject.Find("BeltSurface");
            if (belt != null)
            {
                var r = belt.GetComponent<Renderer>();
                Bounds b = r != null ? r.bounds : new Bounds(belt.transform.position, new Vector3(7f, 0.08f, 0.8f));
                landmarks.Add(("BeltEntry", new Vector3(-3f, 0.85f, -3f)));
                landmarks.Add(("BeltExit", new Vector3(3.4f, 0.85f, -3f)));
                landmarks.Add(("BeltLeft", new Vector3(b.min.x, b.center.y, b.center.z)));
                landmarks.Add(("BeltRight", new Vector3(b.max.x, b.center.y, b.center.z)));
            }
            landmarks.Add(("ReachableCenter", new Vector3(1.5f, 0f, -3f)));
            landmarks.Add(("ReachableRackFront", new Vector3(5.1f, 0f, -2.0f)));

            foreach (var (label, pos) in landmarks)
            {
                Vector3 vp = cam.WorldToViewportPoint(pos);
                if (vp.z <= nearClip) issues.Add($"{label} is behind the camera");
                else if (vp.x < viewportMargin || vp.x > 1f - viewportMargin || vp.y < viewportMargin || vp.y > 1f - viewportMargin)
                    issues.Add($"{label} outside frame: viewport ({vp.x:F2},{vp.y:F2})");
            }

            // Reachable elf positions (feet and head).
            foreach (Vector3 sample in playSamples)
            {
                if (sample == Vector3.zero) continue;
                Vector3 feet = new Vector3(sample.x, 0.05f, sample.z);
                Vector3 head = new Vector3(sample.x, 1.72f, sample.z);
                Vector3 vf = cam.WorldToViewportPoint(feet);
                Vector3 vh = cam.WorldToViewportPoint(head);
                if (vf.z <= nearClip || InFrame(vf) == false)
                    issues.Add($"Elf feet at {sample} outside frame: ({vf.x:F2},{vf.y:F2})");
                if (vh.z <= nearClip || InFrame(vh) == false)
                    issues.Add($"Elf head at {sample} outside frame: ({vh.x:F2},{vh.y:F2})");
                if (IsOccluded(feet + Vector3.up * 0.9f))
                    issues.Add($"Elf at {sample} is occluded from the camera");
            }

            if (elf != null)
            {
                Vector3 center = elf.position + Vector3.up * 0.9f;
                Vector3 vp = cam.WorldToViewportPoint(center);
                if (vp.z <= nearClip || !InFrame(vp)) issues.Add($"Current elf position outside frame: ({vp.x:F2},{vp.y:F2})");
                if (IsOccluded(center)) issues.Add("Current elf position is occluded from the camera");
            }
            return issues;
        }

        public static bool InFrame(Vector3 vp) => vp.z > 0.05f && vp.x >= 0.02f && vp.x <= 0.98f && vp.y >= 0.02f && vp.y <= 0.98f;

        private static void AddNamed(List<(string, Vector3)> list, string path, Vector3 offset)
        {
            var go = GameObject.Find(path);
            if (go != null) list.Add((path, go.transform.position + offset));
        }

        private bool IsOccluded(Vector3 target)
        {
            Vector3 origin = transform.position;
            Vector3 dir = target - origin;
            float dist = dir.magnitude;
            if (dist < 0.05f) return false;
            if (Physics.Linecast(origin, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null) return false;
                if (elf != null && hit.collider.transform.IsChildOf(elf)) return false;
                if (hit.distance < dist - 0.25f)
                {
                    string n = hit.collider.name;
                    // The checked target points are allowed to lie on the storage rack.
                    if (n.StartsWith("Slot_") || n == "StorageRack") return false;
                    return true;
                }
            }
            return false;
        }

        public string BuildCoverageReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"WorkshopCameraRig pos={cameraPosition} lookAt={lookAtPoint} fov={fieldOfView}");
            if (cam == null) return sb.ToString();
            foreach (var name in new[] { "Entry", "WrapPoint", "Exit", "GiftStorage/Slot_0", "GiftStorage/Slot_1", "GiftStorage/Slot_2", "GiftStorage/Slot_3", "StorageRack", "Elf" })
            {
                var go = GameObject.Find(name);
                if (go != null) sb.AppendLine($"  {name}: {DescribeViewport(go.transform.position)}");
            }
            foreach (Vector3 s in playSamples)
                if (s != Vector3.zero) sb.AppendLine($"  Sample {s}: feet {DescribeViewport(new Vector3(s.x, 0.05f, s.z))} head {DescribeViewport(new Vector3(s.x, 1.72f, s.z))}");
            return sb.ToString();
        }
    }
}
