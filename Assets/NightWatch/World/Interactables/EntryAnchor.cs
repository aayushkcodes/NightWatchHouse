using UnityEngine;

namespace NightWatch.World
{
    [DisallowMultipleComponent]
    public sealed class EntryAnchor : MonoBehaviour
    {
        [Header("Stable map IDs")]
        [SerializeField, Tooltip("Location identifier shared with presentation and simulation.")]
        private string _id;

        [SerializeField, Tooltip("Unique placement socket identifier for this entry.")]
        private string _trapSocketId;

        [Header("Indoor interaction positions")]
        [SerializeField] private Transform _repairStand;
        [SerializeField] private Transform _trapStand;
        [SerializeField] private Collider _trapSocket;

        public string Id => _id;
        public string TrapSocketId => _trapSocketId;
        public Transform RepairStand => _repairStand;
        public Transform TrapStand => _trapStand;
        public Collider TrapSocket => _trapSocket;
    }
}
