using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// The camp findings stand near the spawn: eight pedestals, each showing its unique finding only after the player
    /// has collected it in the mountain. Refreshed by GameSession on collect / network pickup / save load.
    /// </summary>
    public sealed class ArtifactStandView : MonoBehaviour
    {
        [SerializeField] private GameObject[] _displays = new GameObject[ArtifactCatalog.Count];

        public int DisplayCount => _displays != null ? _displays.Length : 0;

        public void Configure(GameObject[] displays)
        {
            _displays = displays ?? new GameObject[ArtifactCatalog.Count];
        }

        public void Refresh(ArtifactView[] artifacts)
        {
            if (_displays == null)
            {
                return;
            }

            for (int i = 0; i < _displays.Length; i++)
            {
                GameObject display = _displays[i];
                if (display == null)
                {
                    continue;
                }

                bool collected = artifacts != null && i < artifacts.Length && artifacts[i] != null && artifacts[i].IsCollected;
                if (display.activeSelf != collected)
                {
                    display.SetActive(collected);
                }
            }
        }

        public bool IsShown(int index)
        {
            return _displays != null && index >= 0 && index < _displays.Length && _displays[index] != null && _displays[index].activeSelf;
        }
    }
}
