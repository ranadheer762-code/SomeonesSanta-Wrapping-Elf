using System;
using UnityEngine;

namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// Trigger zone placed on the conveyor. Fires when a gift collider enters
    /// the zone and tags the gift as detected at a designated position.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class GiftDetector : MonoBehaviour
    {
        public enum ZoneType { Detection, Wrapping, Exit }

        [SerializeField] private ZoneType zoneType = ZoneType.Detection;

        public ZoneType Zone => zoneType;
        public event Action<Gift> GiftEntered;

        public void SetZoneType(ZoneType type) => zoneType = type;

        private void OnTriggerEnter(Collider other)
        {
            Gift gift = other.GetComponentInParent<Gift>();
            if (gift == null) return;

            if (zoneType == ZoneType.Detection && gift.State == GiftState.Waiting)
                gift.State = GiftState.Detected;

            GiftEntered?.Invoke(gift);
        }
    }
}
