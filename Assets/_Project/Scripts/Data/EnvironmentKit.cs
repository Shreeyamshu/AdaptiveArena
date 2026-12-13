using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveArena.Data
{
    [CreateAssetMenu(fileName = "EnvironmentKit", menuName = "Adaptive Arena/Environment Kit")]
    public class EnvironmentKit : ScriptableObject
    {
        public List<GameObject> ruinWalls = new List<GameObject>();
        public List<GameObject> brokenTowers = new List<GameObject>();
        public List<GameObject> arches = new List<GameObject>();
        public List<GameObject> pillars = new List<GameObject>();
        public List<GameObject> rubble = new List<GameObject>();
        public List<GameObject> rocks = new List<GameObject>();
        public List<GameObject> trees = new List<GameObject>();
        public List<GameObject> bushes = new List<GameObject>();
        public List<GameObject> grass = new List<GameObject>();
        public List<GameObject> props = new List<GameObject>();
    }
}
