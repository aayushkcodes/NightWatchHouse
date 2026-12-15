using System;
using UnityEngine;

namespace NightWatch.CottageMap
{
    [CreateAssetMenu(fileName = "CottageMap", menuName = "Night Watch/Cottage Map")]
    public sealed class CMapCatalog : ScriptableObject
    {
        [Serializable]
        private struct Location
        {
            [SerializeField] private string _id;
            [SerializeField] private string _label;

            public string Id => _id;
            public string Label => _label;
        }

        [SerializeField] private Location[] _locations = Array.Empty<Location>();

        public string LabelFor(string id)
        {
            foreach (Location location in _locations)
            {
                if (string.Equals(location.Id, id, StringComparison.Ordinal))
                    return location.Label;
            }

            return id ?? string.Empty;
        }
    }
}
