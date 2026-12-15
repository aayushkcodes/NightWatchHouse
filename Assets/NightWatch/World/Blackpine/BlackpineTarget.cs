using UnityEngine;

namespace NightWatch.Blackpine
{
    public sealed class BlackpineTarget : MonoBehaviour
    {
        [SerializeField] private string item;
        [SerializeField] private string action;
        [SerializeField] private Transform door;
        [SerializeField] private Light practical;
        private Quaternion closed;
        private bool open;

        public string Prompt => item + "   ·   " + (door != null && open ? "Close" : action) + " [E]";

        public void Configure(string label, string verb, Transform doorPivot, Light lamp)
        {
            item = label;
            action = verb;
            door = doorPivot;
            practical = lamp;
        }

        private void Awake()
        {
            if (door != null) closed = door.localRotation;
        }

        private void Update()
        {
            if (door == null) return;
            var to = open ? Quaternion.AngleAxis(91f, Vector3.up) * closed : closed;
            door.localRotation = Quaternion.RotateTowards(door.localRotation, to, Time.deltaTime * 160f);
        }

        public string Activate()
        {
            if (door != null)
            {
                open = !open;
                return item + (open ? " opened" : " closed");
            }
            if (practical != null)
            {
                practical.enabled = !practical.enabled;
                return item + (practical.enabled ? " lit" : " extinguished");
            }
            return item + " examined";
        }
    }
}