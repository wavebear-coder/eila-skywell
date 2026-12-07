using System.Collections.Generic;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Runs the 각성 passives of one character and shows its 칭호 · 오라 (temporary code art). Added and refreshed by
    /// <see cref="PlayerProgression"/>; <see cref="CombatService"/> and <see cref="SkillCaster"/> ask it per hit / cast.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class AwakeningController : MonoBehaviour
    {
        private Combatant _self;
        private ClassId _class;
        private int _stage;
        private float _hasteUntil = float.NegativeInfinity;
        private int _casts;
        private readonly Dictionary<SkillData, SkillData> _boosted = new Dictionary<SkillData, SkillData>();
        private static bool _countering;

        private GameObject _visual;
        private Transform _titleRoot;
        private SpriteRenderer _aura;

        public int Stage => _stage;
        public bool Has(ClassId cls, int stage) => _class == cls && _stage >= stage;
        /// <summary>칭호 shown above the head ("" before 1차).</summary>
        public string Title => AwakeningCatalog.Name(_class, _stage);

        private void Awake()
        {
            _self = GetComponent<Combatant>();
            _self.Awakening = this;
        }

        private void OnEnable() => _self.Damaged += OnDamaged;
        private void OnDisable() => _self.Damaged -= OnDamaged;

        private void OnDestroy()
        {
            foreach (var s in _boosted.Values) if (s != null) Destroy(s);
        }

        public void Apply(ClassId cls, int stage)
        {
            if (cls == _class && stage == _stage) return;
            _class = cls;
            _stage = stage;
            _casts = 0;
            BuildVisual();
        }

        // ---------- passives ----------

        /// <summary>방벽수 1차: 받는 피해 감소 while a 보호막 is up.</summary>
        public float IncomingReduction() =>
            Has(ClassId.Bulwark, 1) && _self.ShieldAmount > 0f ? AwakeningCatalog.BulwarkShieldGuard : 0f;

        public float AttackSpeedBonus => Has(ClassId.BladeDancer, 1) && Time.time < _hasteUntil ? AwakeningCatalog.DancerHaste : 0f;
        public float ManaCostScale => Has(ClassId.Astromancer, 1) ? 1f - AwakeningCatalog.AstroManaDiscount : 1f;
        public float MarkExtension => Has(ClassId.Tracker, 1) ? AwakeningCatalog.TrackerMarkSeconds : 0f;
        public float HealScale => Has(ClassId.Wellkeeper, 1) ? 1f + AwakeningCatalog.KeeperHeal : 1f;

        private bool EmpowerReady => Has(ClassId.BladeDancer, 2) && _casts >= AwakeningCatalog.DancerEmpowerEvery;

        /// <summary>The skill as this cast should run it: a stronger copy when a damage passive applies.</summary>
        public SkillData Empower(SkillData skill)
        {
            float scale = 1f;
            if (EmpowerReady) scale = 1f + AwakeningCatalog.DancerEmpower;
            else if (Has(ClassId.Wellkeeper, 2) && skill.WellEmpowered) scale = 1f + AwakeningCatalog.KeeperWellDamage;
            if (scale == 1f) return skill;
            if (!_boosted.TryGetValue(skill, out var copy) || copy == null)
            {
                copy = Instantiate(skill);
                copy.DamageMultiplier = skill.DamageMultiplier * scale;
                _boosted[skill] = copy;
            }
            return copy;
        }

        /// <summary>A skill was cast successfully.</summary>
        public void OnSkillCast()
        {
            if (Has(ClassId.BladeDancer, 1)) _hasteUntil = Time.time + AwakeningCatalog.DancerHasteSeconds;
            if (Has(ClassId.BladeDancer, 2)) _casts = EmpowerReady ? 0 : _casts + 1;
        }

        /// <summary>방벽수 2차: 반격 (never off a 반사 or another 반격).</summary>
        private void OnDamaged(DamageResult result, Combatant source)
        {
            if (!Has(ClassId.Bulwark, 2) || _countering || Combatant.IsReflecting || result.IsMiss) return;
            if (_self.IsDead || source == null || source.IsDead || !_self.IsEnemyOf(source)) return;
            if (CombatService.Random.NextFloat() >= AwakeningCatalog.BulwarkCounterChance) return;
            _countering = true;
            try { CombatService.Hit(_self, source, AwakeningCatalog.BulwarkCounterDamage, HitKind.Basic); }
            finally { _countering = false; }
        }

        // ---------- 칭호 · 오라 ----------

        private void BuildVisual()
        {
            if (_visual != null) Destroy(_visual);
            _visual = null;
            if (_stage <= 0) return;
            _visual = new GameObject("Awakening");
            _visual.transform.SetParent(transform, false);
            var color = AwakeningCatalog.AuraColor(_stage);
            _aura = GroundDecal.Disc(_visual.transform, transform.position, _stage >= 2 ? 2.3f : 1.8f,
                new Color(color.r, color.g, color.b, 0.55f), PlaceholderSprites.Ring);

            _titleRoot = new GameObject("Title").transform;
            _titleRoot.SetParent(_visual.transform, false);
            _titleRoot.localPosition = new Vector3(0f, 2.3f, 0f);
            var text = _titleRoot.gameObject.AddComponent<TextMesh>();
            text.font = GameFonts.Ui;
            text.fontSize = 48;
            text.characterSize = 0.045f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = color;
            text.text = Title;
            var renderer = _titleRoot.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GameFonts.Ui.material;
            renderer.sortingOrder = 12;
        }

        private void LateUpdate()
        {
            if (_visual == null) return;
            bool visible = !_self.IsDead;
            if (_visual.activeSelf != visible) _visual.SetActive(visible);
            if (!visible) return;
            CameraFacing.Billboard(_titleRoot);
            if (_aura != null)
            {
                var c = _aura.color;
                c.a = 0.4f + 0.2f * Mathf.Sin(Time.time * 3f);
                _aura.color = c;
            }
        }
    }
}
