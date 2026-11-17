using ProjectJ.Core.Spatial;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Per-direction sprites for a billboard character. Rows: S, SW, W, NW, N (east side is mirrored).
    /// Phase 1 uses one idle frame per row; animation frames come with real art.
    /// </summary>
    [CreateAssetMenu(menuName = "ProjectJ/Directional Sprite Set", fileName = "DirectionalSpriteSet")]
    public sealed class DirectionalSpriteSet : ScriptableObject
    {
        public Sprite[] Rows = new Sprite[Direction8Util.SpriteRowCount];

        public bool IsValid => Rows != null && Rows.Length == Direction8Util.SpriteRowCount && System.Array.TrueForAll(Rows, s => s != null);
    }
}
