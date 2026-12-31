using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>Simple third-person follow camera with a fixed offset and damping.</summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(3.5f, 3.2f, -5.5f);
        public float followLerp = 5f;
        public float lookHeight = 0.9f;

        private void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            transform.position = Vector3.Lerp(transform.position, desired, followLerp * Time.deltaTime);
            transform.LookAt(target.position + Vector3.up * lookHeight);
        }
    }
}
