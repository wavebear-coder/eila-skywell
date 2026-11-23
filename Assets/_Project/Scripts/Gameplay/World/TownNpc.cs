using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum NpcRole
    {
        /// <summary>잡화상: HP and buff potions.</summary>
        Shop,
        /// <summary>스킬서 상인: early skill books for every class.</summary>
        SkillBooks,
        /// <summary>창고지기: account storage.</summary>
        Storage,
        /// <summary>텔레포터: paid travel to the hunting grounds.</summary>
        Teleporter,
    }

    /// <summary>
    /// Town NPC: billboard placeholder body, name tag and a ground ring. Not a combatant. The HUD offers a
    /// "talk" button while the player is within <see cref="TalkRange"/> (see <see cref="NearestTo"/>).
    /// </summary>
    public sealed class TownNpc : MonoBehaviour
    {
        public const float TalkRange = 3f;
        private static readonly List<TownNpc> Active = new List<TownNpc>();

        public NpcRole Role;
        public string DisplayName;
        public string Title;
        /// <summary>Which way the NPC faces the town gate: players stand on this side to talk (travel target).</summary>
        public Vector3 FrontDirection = Vector3.back;

        /// <summary>Where a walker stops to talk: just in front of the NPC, towards the gate.</summary>
        public Vector3 FrontPoint => transform.position + FrontDirection * 1.6f;

        private Transform _body, _tag;

        public static IReadOnlyList<TownNpc> All => Active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        /// <summary>The closest NPC within talk range of <paramref name="position"/>, or null.</summary>
        public static TownNpc NearestTo(Vector3 position, float range = TalkRange)
        {
            TownNpc best = null;
            float bestSq = range * range;
            foreach (var n in Active)
            {
                float sq = CombatantRegistry.FlatSqrDistance(position, n.transform.position);
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = n;
                }
            }
            return best;
        }

        public static TownNpc Spawn(NpcRole role, string name, string title, Vector3 position, Color color, Transform parent)
        {
            var go = new GameObject($"NPC {name}");
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            var npc = go.AddComponent<TownNpc>();
            npc.Role = role;
            npc.DisplayName = name;
            npc.Title = title;

            var col = go.AddComponent<CapsuleCollider>(); // the player bumps into NPCs instead of walking through
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.35f;

            npc._body = new GameObject("Body").transform;
            npc._body.SetParent(go.transform, false);
            var sr = npc._body.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.CharacterRows(color)[0];
            npc._body.localScale = Vector3.one * 1.05f;

            npc._tag = new GameObject("NameTag").transform;
            npc._tag.SetParent(go.transform, false);
            npc._tag.localPosition = new Vector3(0f, 2.15f, 0f);
            var tm = npc._tag.gameObject.AddComponent<TextMesh>();
            tm.font = GameFonts.Ui;
            tm.GetComponent<MeshRenderer>().sharedMaterial = GameFonts.Ui.material;
            tm.fontSize = 48;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.richText = true;
            tm.text = $"<color=#FFD98A>{title}</color>\n{name}";

            GroundDecal.Disc(go.transform, position, 1.6f, new Color(1f, 0.85f, 0.45f, 0.5f), PlaceholderSprites.Ring);
            return npc;
        }

        private void LateUpdate()
        {
            // NPCs never move: billboarding is the only per-frame work.
            if (_body != null) CameraFacing.Billboard(_body);
            if (_tag != null) CameraFacing.Billboard(_tag);
        }
    }
}
