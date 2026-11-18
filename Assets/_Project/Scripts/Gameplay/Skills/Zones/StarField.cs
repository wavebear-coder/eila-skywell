using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>별자리술사: stars placed on the ground (max <see cref="MaxStars"/>, oldest replaced), linked in placement order.</summary>
    public sealed class StarField : MonoBehaviour
    {
        public const int MaxStars = 4;
        private static readonly Color StarColor = new Color(1f, 0.92f, 0.55f, 0.9f);
        private static readonly Color LinkColor = new Color(1f, 0.92f, 0.55f, 0.35f);

        private sealed class Star
        {
            public Vector3 Position;
            public float ExpiresAt;
            public GameObject View;
        }

        private readonly List<Star> _stars = new List<Star>();
        private readonly List<SpriteRenderer> _links = new List<SpriteRenderer>();
        private Transform _root;

        public int Count => _stars.Count;

        public void Place(Vector3 position, float lifetime)
        {
            if (_stars.Count >= MaxStars) Remove(0);
            var star = new Star { Position = position, ExpiresAt = Time.time + Mathf.Max(0.1f, lifetime) };
            star.View = GroundDecal.Disc(Root(), position, 0.9f, StarColor).gameObject;
            var core = GroundDecal.Disc(star.View.transform, position, 0.45f, Color.white);
            core.sortingOrder = 0;
            _stars.Add(star);
            RebuildLinks();
        }

        /// <summary>Copies star positions in placement order.</summary>
        public void GetPositions(List<Vector3> results)
        {
            results.Clear();
            foreach (var s in _stars) results.Add(s.Position);
        }

        public void Clear()
        {
            for (int i = _stars.Count - 1; i >= 0; i--) Destroy(_stars[i].View);
            _stars.Clear();
            RebuildLinks();
        }

        private void Update()
        {
            bool changed = false;
            for (int i = _stars.Count - 1; i >= 0; i--)
            {
                if (Time.time < _stars[i].ExpiresAt) continue;
                Remove(i, rebuild: false);
                changed = true;
            }
            if (changed) RebuildLinks();
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }

        private void Remove(int index, bool rebuild = true)
        {
            Destroy(_stars[index].View);
            _stars.RemoveAt(index);
            if (rebuild) RebuildLinks();
        }

        private void RebuildLinks()
        {
            int needed = _stars.Count < 2 ? 0 : _stars.Count >= 3 ? _stars.Count : 1;
            while (_links.Count < needed) _links.Add(GroundDecal.Line(Root(), Vector3.zero, Vector3.zero, 0.12f, LinkColor));
            for (int i = 0; i < _links.Count; i++)
            {
                bool on = i < needed;
                _links[i].enabled = on;
                if (on) GroundDecal.PlaceLine(_links[i].transform, _stars[i].Position, _stars[(i + 1) % _stars.Count].Position, 0.12f);
            }
        }

        // Stars live in world space, not under the moving player.
        private Transform Root()
        {
            if (_root == null) _root = new GameObject($"{name} Stars").transform;
            return _root;
        }
    }
}
