using System;
using System.Collections;
using PixelMyth.Core;
using PixelMyth.Narrative;
using PixelMyth.Player;
using UnityEngine;

namespace PixelMyth.Combat
{
    /// <summary>
    /// Region II boss: a brass warden who kept the capital wound for a century. He fights from range and with area control:
    ///  Cannon Volley - fan of red lines (0.9s, aim locks the last 0.3s), then slow shells you can walk around.
    ///  Gear Sweep    - red blade lanes appear (0.9s), then rotate 150 degrees over ~1.6s; keep moving around the pivot.
    ///  Phase 2 (below 50%): shorter windups, wider volley and a third blade, and he summons Clocklings and a Brassguard.
    /// Death is idempotent: callback, drops and boss-bar clearing happen exactly once.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Damageable))]
    public sealed class ClockworkMarshal : MonoBehaviour
    {
        public static ClockworkMarshal Current { get; private set; }

        private enum Phase { Intro, Reposition, CannonWindup, SweepWindup, Sweep, Summon, Recover, Barrage }

        public const float CannonWindupSeconds = 0.9f, SweepWindupSeconds = 0.9f, Phase2PaceScale = 0.8f;
        public const float BarrageWindupSeconds = 1.0f, BarrageRadius = 1.9f;
        private const float BaseHealth = 700f, LaneLength = 8f, LaneHalfWidth = 0.55f;
        private static readonly Color DangerColor = new Color(1f, 0.25f, 0.2f, 0.4f);

        private GameServices _gs;
        private Rigidbody2D _rb;
        private Damageable _hp, _targetHp;
        private SpriteRenderer _sr;
        private SpriteRenderer[] _lanes = new SpriteRenderer[7];
        private Transform _target;
        private EnemyModifiers _mod;
        private Action _onDefeated;

        private Phase _phase = Phase.Intro;
        private float _phaseEnd, _sweepStart, _sweepSign = 1f, _baseAngle;
        private Vector2 _aim = Vector2.right;
        private bool _phase2, _phase3, _dead;
        private int _attackCount, _last1 = -1;

        public bool IsDead => _dead;
        private float Pace => _phase2 ? Phase2PaceScale : 1f;
        private float Tempo => _phase3 ? BossPhases.Phase3Tempo : 1f;

        public static ClockworkMarshal Spawn(Vector2 position, Transform target, EnemyModifiers mod, Action onDefeated)
        {
            var go = new GameObject("The Clockwork Marshal (placeholder art)");
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = CombatArt.Marshal;
            sr.sortingOrder = 3;
            PixelMyth.Art.BossVisual.Attach(go, "boss_marshal", true);   // Phase 13: phase 2 / 3 sprites (colliders unchanged)
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f; rb.freezeRotation = true; rb.mass = 40f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            go.AddComponent<CircleCollider2D>().radius = 1.7f;   // Phase 16: 75 px sprite

            var m = go.AddComponent<ClockworkMarshal>();
            m.Setup(sr, rb, target, mod, onDefeated);
            return m;
        }

        private void Setup(SpriteRenderer sr, Rigidbody2D rb, Transform target, EnemyModifiers mod, Action onDefeated)
        {
            mod = PixelMyth.Core.Difficulty.Apply(mod);   // Phase 17: Settings > Difficulty (Brutal: x10 health and damage)
            Current = this;
            _gs = GameServices.Ensure();
            _sr = sr; _rb = rb; _target = target; _mod = mod; _onDefeated = onDefeated;
            _targetHp = target != null ? target.GetComponent<Damageable>() : null;

            _hp = GetComponent<Damageable>();
            _hp.Init(Team.Enemy, BaseHealth * mod.Hp);
            _hp.Died += OnDied;

            for (int i = 0; i < _lanes.Length; i++)
            {
                var go = new GameObject("Lane" + i);
                go.transform.SetParent(transform, false);
                _lanes[i] = go.AddComponent<SpriteRenderer>();
                _lanes[i].sprite = CombatArt.Square;
                _lanes[i].sortingOrder = 1;
                _lanes[i].enabled = false;
            }

            _phaseEnd = Time.time + 1.6f;
            _hp.InvulnerableUntil = _phaseEnd;
            _gs.Hud.BossName = "The Clockwork Marshal";
            _gs.Hud.Boss01 = 1f;
        }

        private void OnDestroy()
        {
            if (_hp != null) _hp.Died -= OnDied;
            if (Current == this) Current = null;
        }

        private void Update()
        {
            if (_dead || _gs == null) return;
            _gs.Hud.Boss01 = Mathf.Clamp01(_hp.Health / _hp.MaxHealth);
        }

        private void FixedUpdate()
        {
            if (_dead) return;
            if (!CombatGate.IsRunning || _target == null) { _rb.velocity = Vector2.zero; return; }

            Vector2 pos = _rb.position;
            Vector2 to = (Vector2)_target.position - pos;
            float dist = to.magnitude;
            Vector2 dir = dist > 0.001f ? to / dist : Vector2.right;
            float t = Time.time;

            if (!_phase2 && _hp.Health <= _hp.MaxHealth * 0.5f) EnterPhase2(t);
            if (!_phase3 && _hp.Health <= _hp.MaxHealth * BossPhases.Phase3Fraction) EnterPhase3(t);

            Vector2 vel = Vector2.zero;
            switch (_phase)
            {
                case Phase.Intro:
                    if (t >= _phaseEnd) BeginReposition(t);
                    break;

                case Phase.Reposition:
                    if (dist > 8f) vel = dir * 2.6f;
                    else if (dist < 5f) vel = -dir * 2.4f;
                    else vel = new Vector2(-dir.y, dir.x) * 1.2f;
                    if (t >= _phaseEnd) ChooseAttack(t, dir);
                    break;

                case Phase.CannonWindup:
                    if (_phaseEnd - t > 0.3f) _aim = dir;
                    ShowVolleyLines(_aim, _phase2 ? 7 : 5);
                    if (t >= _phaseEnd) { FireVolley(pos, _phase2 ? 7 : 5); HideLanes(); BeginRecover(t, 0.9f); }
                    break;

                case Phase.SweepWindup:
                    ShowSweepLanes(pos, _baseAngle, LaneCount, 0.55f);
                    if (t >= _phaseEnd) { _phase = Phase.Sweep; _sweepStart = t; }
                    break;

                case Phase.Sweep:
                {
                    float duration = 1.6f * Pace;
                    float k = Mathf.Clamp01((t - _sweepStart) / duration);
                    float angle = _baseAngle + _sweepSign * 150f * k;
                    ShowSweepLanes(pos, angle, LaneCount, 0.85f);
                    CheckSweepHit(pos, angle);
                    if (k >= 1f) { HideLanes(); BeginRecover(t, 0.8f); }
                    break;
                }

                case Phase.Barrage:
                    if (t >= _phaseEnd) BeginRecover(t, 0.7f);
                    break;

                case Phase.Summon:
                    if (t >= _phaseEnd) { DoSummon(pos); BeginRecover(t, 0.6f); }
                    break;

                case Phase.Recover:
                    if (t >= _phaseEnd) BeginReposition(t);
                    break;
            }
            _rb.velocity = vel;
        }

        private int LaneCount => _phase2 ? 3 : 2;

        private void BeginReposition(float t)
        {
            _phase = Phase.Reposition;
            _phaseEnd = t + UnityEngine.Random.Range(0.8f, 1.2f) * Pace * Tempo;
            HideLanes();
        }

        private void BeginRecover(float t, float seconds) { _phase = Phase.Recover; _phaseEnd = t + seconds * Tempo; HideLanes(); }

        private void ChooseAttack(float t, Vector2 dir)
        {
            _attackCount++;
            if (_phase2 && _attackCount % BossPhases.SummonEvery(_phase3) == 0 && Enemy.Alive.Count < 4) { _phase = Phase.Summon; _phaseEnd = t + 0.9f; return; }

            if (UnityEngine.Random.value < BossPhases.BarrageChance(_phase2, _phase3)) { StartBarrage(t); return; }
            int choice = UnityEngine.Random.value < 0.5f ? 0 : 1;
            if (choice == _last1 && UnityEngine.Random.value < 0.6f) choice = 1 - choice;   // varied, not rigid
            _last1 = choice;

            if (choice == 0) { _phase = Phase.CannonWindup; PixelMyth.Art.BossVisual.Telegraph(gameObject); _phaseEnd = t + CannonWindupSeconds * Pace; _aim = dir; }
            else
            {
                _phase = Phase.SweepWindup; PixelMyth.Art.BossVisual.Telegraph(gameObject); _phaseEnd = t + SweepWindupSeconds * Pace;
                _baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _sweepSign = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            }
        }

        /// <summary>Barrage: telegraphed circles drop around Rook (1.0s warning). More of them in phase 3.</summary>
        private void StartBarrage(float t)
        {
            _phase = Phase.Barrage;
            _phaseEnd = t + BarrageWindupSeconds + 0.5f;
            HideLanes();
            HazardCircle.Volley(_target, BossPhases.BarrageCircles(_phase3), 5.5f, BarrageRadius, BarrageWindupSeconds, 13f * _mod.Damage, "Mortar shell", new Color(1f, 0.6f, 0.2f, 1f));
        }

        /// <summary>Phase 3 (below 25%): pauses between attacks halve and summons come more often. Windups stay as long as ever.</summary>
        private void EnterPhase3(float t)
        {
            _phase3 = true;
            _phase = Phase.Summon;
            _phaseEnd = t + 1.0f;
            _hp.InvulnerableUntil = Mathf.Max(_hp.InvulnerableUntil, _phaseEnd);
            HideLanes();
            CinematicCues.Fire("marshal_rage");
        }

        private void EnterPhase2(float t)
        {
            _phase2 = true;
            _phase = Phase.Summon;
            _phaseEnd = t + 1.0f;
            _hp.InvulnerableUntil = Mathf.Max(_hp.InvulnerableUntil, _phaseEnd);
            HideLanes();
            CinematicCues.Fire("marshal_enrage");
        }

        // ---------------------------------------------------------------- attacks

        private void ShowVolleyLines(Vector2 aim, int count)
        {
            float step = 80f / (count - 1);
            for (int i = 0; i < _lanes.Length; i++)
            {
                if (i >= count) { _lanes[i].enabled = false; continue; }
                Vector2 d = Rotate(aim, -40f + step * i);
                PlaceLane(_lanes[i], d, 12f, 0.3f);
            }
        }

        private void FireVolley(Vector2 pos, int count)
        {
            float step = 80f / (count - 1);
            for (int i = 0; i < count; i++)
            {
                Vector2 d = Rotate(_aim, -40f + step * i);
                Projectile.Spawn(pos + d * 1.4f, d, 6.5f, 10f * _mod.Damage, Team.Enemy, 0, 14f, 0.2f, 4f,
                    CombatArt.Thorn, new Color(1f, 0.7f, 0.3f), "Marshal shell");
            }
        }

        private void ShowSweepLanes(Vector2 pos, float baseAngleDeg, int laneCount, float alpha)
        {
            for (int i = 0; i < _lanes.Length; i++)
            {
                if (i >= laneCount) { _lanes[i].enabled = false; continue; }
                float a = baseAngleDeg + i * (360f / laneCount);
                Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                PlaceLane(_lanes[i], d, LaneLength, LaneHalfWidth * 2f);
                Color c = DangerColor; c.a = Mathf.Clamp01(Mathf.Max(0.45f, alpha * 1.8f * (0.6f + 0.4f * Mathf.Sin(Time.time * 18f))));
                _lanes[i].color = c;
            }
        }

        private void CheckSweepHit(Vector2 pos, float baseAngleDeg)
        {
            if (_targetHp == null) return;
            Vector2 v = (Vector2)_target.position - pos;
            for (int i = 0; i < LaneCount; i++)
            {
                float a = (baseAngleDeg + i * (360f / LaneCount)) * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float along = Vector2.Dot(v, d);
                float across = Mathf.Abs(v.x * d.y - v.y * d.x);
                if (along > 0f && along < LaneLength && across < LaneHalfWidth + 0.4f)
                {
                    _targetHp.TakeDamage(new DamageInfo(14f * _mod.Damage, v, 7f, Team.Enemy, "Marshal gear sweep"));
                    return;
                }
            }
        }

        private void DoSummon(Vector2 center)
        {
            if (Enemy.Alive.Count >= 10) return;
            EnemyKind[] kinds = { EnemyKind.Clockling, EnemyKind.Clockling, EnemyKind.Clockling, EnemyKind.Clockling, EnemyKind.Brassguard };
            for (int i = 0; i < kinds.Length; i++)
            {
                float a = (i / (float)kinds.Length) * Mathf.PI * 2f + 0.4f;
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.8f;
                if (Physics2D.OverlapCircle(p, 0.5f) != null) continue;
                Enemy.Spawn(kinds[i], p, _target, _mod, null);
            }
        }

        // ---------------------------------------------------------------- contact / death

        private float _nextContact;
        private void OnCollisionStay2D(Collision2D c)
        {
            if (_dead || !CombatGate.IsRunning || Time.time < _nextContact) return;
            Damageable d = c.collider.GetComponentInParent<Damageable>();
            if (d == null || d.Side != Team.Player || d.IsDead) return;
            Vector2 away = (Vector2)(d.transform.position - transform.position);
            if (d.TakeDamage(new DamageInfo(9f * _mod.Damage, away, 9f, Team.Enemy, "Clockwork Marshal"))) _nextContact = Time.time + 0.8f;
        }

        private void OnDied(Damageable d) => Die();

        private void Die()
        {
            if (_dead) return;
            _dead = true;
            HazardCircle.ClearAll();
            _rb.velocity = Vector2.zero;
            foreach (Collider2D c in GetComponents<Collider2D>()) c.enabled = false;
            HideLanes();

            Enemy.KillAll();
            Projectile.ClearHostile(transform.position, 100f);
            for (int i = 0; i < 10; i++)
                XpShard.Spawn((Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 1.2f, 7);
            if (PlayerStats.Current != null) PlayerStats.Current.AddStitch(0.5f);

            _gs.Hud.BossName = "";
            CinematicCues.Fire("marshal_defeated");
            try { _onDefeated?.Invoke(); }
            catch (Exception e) { PMLog.Exception("Boss", "defeat callback", e); }

            StartCoroutine(FadeAndDestroy());
        }

        private IEnumerator FadeAndDestroy()
        {
            float t = 0f;
            while (t < 2f)
            {
                t += Time.unscaledDeltaTime;
                if (_sr != null) _sr.color = new Color(1f, 1f, 1f, 1f - t / 2f);
                yield return null;
            }
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- visuals

        private void PlaceLane(SpriteRenderer lane, Vector2 dir, float length, float width)
        {
            Color c = DangerColor; c.a = 0.28f + 0.17f * Mathf.Sin(Time.time * 22f);
            PixelMyth.Art.TelegraphArt.PlaceLane(lane, transform.position, dir, length, width, c);   // Phase 27
        }

        private void HideLanes() { foreach (SpriteRenderer l in _lanes) if (l != null) l.enabled = false; }

        private static Vector2 Rotate(Vector2 v, float degrees) => (Vector2)(Quaternion.Euler(0f, 0f, degrees) * v);

        private void LateUpdate()
        {
            if (_dead || _sr == null) return;
            Color baseColor = _phase3 ? new Color(1f, 0.6f, 0.6f) : _phase2 ? new Color(1f, 0.82f, 0.78f) : Color.white;
            if (_hp.IsFlashing) _sr.color = new Color(1f, 0.92f, 0.45f);
            else if (_phase == Phase.CannonWindup || _phase == Phase.SweepWindup || _phase == Phase.Summon)
                _sr.color = Color.Lerp(baseColor, new Color(1f, 0.45f, 0.45f), 0.5f + 0.5f * Mathf.Sin(Time.time * 22f));
            else _sr.color = baseColor;
        }
    }
}
