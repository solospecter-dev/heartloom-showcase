using System.Collections.Generic;
using PixelMyth.Combat;
using PixelMyth.Core;
using UnityEngine;

namespace PixelMyth.Player
{
    /// <summary>
    /// Rook's sword. Hold the attack button to chain the equipped weapon's combo. Each swing is Windup -> Active -> Recover;
    /// hits are only checked in Active and every enemy is hit at most once per swing. Swings lunge slightly toward the aim,
    /// and enemy projectiles inside the arc during Active are destroyed (so melee still works against Thornlings).
    /// Gated by CombatGate and PlayerCombat.AllowAttacks. Attack speed upgrades shorten every phase; reach upgrades lengthen the arc.
    /// Also draws the placeholder blade, slash arc and the always-present needle (it glows while World Stitch is ready).
    /// </summary>
    public sealed class SwordCombat : MonoBehaviour
    {
        public static SwordCombat Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        private enum State { Idle, Windup, Active, Recover, Charge }

        /// <summary>
        /// Phase 23: two moves on top of every weapon's combo, both on the attack button (no new bindings, works on pad
        /// and touch):
        ///  Threadpierce - attack during a dash or within 0.2 s after it: a long, narrow lunge along the aim that
        ///                 pierces the whole line (1.6x the first combo hit, 2.2 s cooldown).
        ///  Rending Circle - keep holding attack after a combo's finisher: Rook crouches and gathers (0.55 s, slowed,
        ///                 release to cancel), then spins a full circle (1.8x, heavy knockback, deflects every shot).
        /// </summary>
        public enum Special { None, Threadpierce, RendingCircle, Counter }
        // Phase 27: Backstep Counter - dash AWAY from where you aim, then attack within 0.35 s of the dash ending:
        // Rook springs back in with a quick 110 deg slash (1.4x). If an enemy was striking at you within 3.5 u while
        // you dashed, it is a Perfect Counter: 2.2x, heavier knockback, a gold slash and a longer hit-stop.
        public const float CounterWindow = 0.35f, CounterCooldown = 1.2f, CounterArc = 110f, CounterDamage = 1.4f, PerfectDamage = 2.2f, PerfectRadius = 3.5f;
        private float _nextCounter, _dashSeenAt;
        private bool _perfect, _dashWasBack, _dodgedStrike;
        public bool LastCounterPerfect => _perfect;
        public const float PierceWindow = 0.2f, PierceCooldown = 2.2f, PierceArc = 40f, PierceReachScale = 1.6f, PierceDamage = 1.6f;
        public const float ChargeTime = 0.55f, RendDamage = 1.8f, RendReachScale = 1.15f;
        private Special _special;
        private float _nextPierce;
        private bool _finisherDone;
        public Special CurrentSpecial => _special;

        private static readonly Collider2D[] Buffer = new Collider2D[64];

        private GameServices _gs;
        private PlayerCombat _combat;
        private PlayerMotor _motor;
        private PlayerStats _stats;
        private NeedleFrenzy _frenzy;

        private State _state = State.Idle;
        private int _step;
        private float _phaseStart, _phaseEnd, _comboUntil, _sweepSign = 1f;
        private Vector2 _aim = Vector2.right;
        private readonly HashSet<Damageable> _hit = new HashSet<Damageable>();

        private SpriteRenderer _slash, _blade, _needle, _needleGlow;

        public WeaponDef Weapon { get; private set; }
        public bool IsAttacking => _state != State.Idle;

        // ---------------------------------------------------------------- setup

        private void Awake()
        {
            Current = this;
            _gs = GameServices.Ensure();
            _combat = GetComponent<PlayerCombat>();
            _motor = GetComponent<PlayerMotor>();
            _stats = GetComponent<PlayerStats>();

            string id = _gs.Run != null && _gs.Run.IsActive ? _gs.Run.Current.WeaponId : WeaponCatalog.DefaultId;
            Weapon = WeaponCatalog.Get(id);

            _slash = MakeSprite("Slash (placeholder art)", null, 7);
            _blade = MakeSprite("Blade", SwordArt.Blade, 6);
            ApplyBladeArt();
            // Phase 38: drawn needle (long silver body, cyan glint in the eye, a loose end of thread); the old bar is the fallback
            _needleArt = PixelMyth.Art.ArtLibrary.Has("rook_needle");
            _needle = MakeSprite("Needle", _needleArt ? PixelMyth.Art.ArtLibrary.First("rook_needle", null) : SwordArt.Needle, 6);
            _needle.transform.localPosition = new Vector3(-0.38f, -0.28f, 0f);
            _needle.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            if (_needleArt) _needle.transform.localScale = new Vector3(NeedleScale, NeedleScale, 1f);
            _needleGlow = MakeSprite("Needle glow", CombatArt.Ring, 5);
            // the glow sits on the needle's tip: along the needle's own (rotated) axis
            float tipUp = _needleArt ? 1.05f * NeedleScale : 0.5f;
            Vector2 tip = Quaternion.Euler(0f, 0f, 25f) * new Vector2(0f, tipUp);
            _needleGlow.transform.localPosition = new Vector3(-0.38f + tip.x, -0.28f + tip.y, 0f);
            _needleGlow.transform.localScale = new Vector3(0.3f, 0.3f, 1f);
            if (PixelMyth.Art.ArtLibrary.Has("rook_hand")) _hand = MakeSprite("Hand", PixelMyth.Art.ArtLibrary.First("rook_hand", null), 7);
            _slash.enabled = false;
        }

        private void OnDestroy() { if (Current == this) Current = null; }

        // ---------------------------------------------------------------- Phase 38: drawn weapons

        public const float BladeScale = 0.75f, NeedleScale = 0.8f, HandReach = 0.3f;
        private static readonly Vector2 Shoulder = new Vector2(0f, 0.08f);
        private bool _bladeArt, _needleArt;
        private SpriteRenderer _hand;                     // Rook's glove over the grip, so the sword is held, not floating

        /// <summary>The clip key of a weapon's drawn sprite (weapon_sabre, weapon_rapier, ...).</summary>
        public static string ArtKey(string weaponId) => "weapon_" + (string.IsNullOrEmpty(weaponId) ? WeaponCatalog.DefaultId : weaponId);

        /// <summary>Drawn weapons keep their own colours (white); the placeholder bar is tinted with the weapon colour.</summary>
        private Color BladeRest => _bladeArt ? Color.white : Weapon.Tint;

        private void ApplyBladeArt()
        {
            if (_blade == null || Weapon == null) return;
            string key = ArtKey(Weapon.Id);
            _bladeArt = PixelMyth.Art.ArtLibrary.Has(key);
            _blade.sprite = _bladeArt ? PixelMyth.Art.ArtLibrary.First(key, null) : SwordArt.Blade;
            _blade.transform.localScale = _bladeArt ? new Vector3(BladeScale, BladeScale, 1f) : Vector3.one;
            _blade.color = BladeRest;
        }

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Equips a weapon (unknown ids fall back to the Stitch Sabre). In a run the choice is remembered by the run.</summary>
        public void Equip(string id, bool toast)
        {
            Weapon = WeaponCatalog.Get(id);
            ApplyBladeArt();
            CancelSwing();
            _step = 0;
            if (_gs.Run != null && _gs.Run.IsActive) _gs.Run.Current.WeaponId = Weapon.Id;
            if (toast) _gs.Hud.ShowToast(Weapon.Name, 1.5f);
        }

        public void CancelSwing()
        {
            _state = State.Idle;
            _special = Special.None;
            _finisherDone = false;
            _comboUntil = 0f;
            _hit.Clear();
            if (_slash != null) _slash.enabled = false;
        }

        // ---------------------------------------------------------------- math (static, tested)

        /// <summary>True when a point is within reach of the origin and inside the arc centred on the (normalised) aim direction.</summary>
        public static bool InArc(Vector2 origin, Vector2 aim, float arcDegrees, float reach, Vector2 point)
        {
            Vector2 v = point - origin;
            float d = v.magnitude;
            if (d > reach) return false;
            if (d < 0.0001f) return true;
            return Vector2.Angle(aim, v) <= arcDegrees * 0.5f;
        }

        // ---------------------------------------------------------------- per frame

        private int _swingSerial;
        private float Speed => Mathf.Max(0.5f, _stats != null ? _stats.FireRateMult : 1f) * (PlayerEffects.Current != null ? PlayerEffects.Current.MomentumSpeed() : 1f);
        private SwingDef Swing => Weapon.Combo[_step % Weapon.Combo.Length];
        private float Reach => Weapon.Reach * (_special == Special.Threadpierce ? PierceReachScale : _special == Special.RendingCircle ? RendReachScale
                               : _special == Special.Counter ? 1.3f : Swing.ReachScale)
                               * (_stats != null ? _stats.ReachMult : 1f);
        private float Arc => _special == Special.Threadpierce ? PierceArc : _special == Special.RendingCircle ? 360f : _special == Special.Counter ? CounterArc : Swing.ArcDegrees;

        private void Update()
        {
            if (_frenzy == null) _frenzy = GetComponent<NeedleFrenzy>();
            bool frenzy = _frenzy != null && _frenzy.Active;

            if (!CombatGate.IsRunning || !_combat.AllowAttacks || frenzy)
            {
                if (_state != State.Idle)
                {
                    GameState gs = _gs.State.Current;
                    bool frozen = gs == GameState.Paused || gs == GameState.LevelUp;   // pause/level-up freeze a swing instead of cancelling it
                    if (!frozen) CancelSwing();
                }
                return;
            }

            float t = Time.time;
            bool fire = _gs.Controls.FireHeld;
            WatchDash(t);                                             // Phase 27: back-dash + perfect-dodge tracking
            switch (_state)
            {
                case State.Idle:
                    _finisherDone = false;
                    if (fire && CanCounter(t)) BeginSpecial(Special.Counter, t);
                    else if (fire && CanPierce(t)) BeginSpecial(Special.Threadpierce, t);
                    else if (fire) BeginSwing(t);
                    else if (t > _comboUntil) _step = 0;
                    break;

                case State.Charge:                                   // Phase 23: gathering the Rending Circle
                    _aim = _combat.AimDirection;
                    if (_motor != null) _motor.ApplySlow(0.35f, 0.08f);
                    if (!fire) { CancelSwing(); break; }              // released early: nothing happens
                    if (t >= _phaseEnd) BeginActive(t);
                    break;

                case State.Windup:
                    _aim = _combat.AimDirection;                 // tracks the cursor until the swing becomes active
                    if (t >= _phaseEnd) BeginActive(t);
                    break;

                case State.Active:
                    DoHits();
                    if (t >= _phaseEnd) BeginRecover(t);
                    break;

                case State.Recover:
                    if (t >= _phaseEnd)
                    {
                        bool rend = _finisherDone && fire && _special == Special.None;
                        _special = Special.None;
                        _state = State.Idle; _comboUntil = t + Weapon.ComboWindow;
                        if (rend) BeginSpecial(Special.RendingCircle, t);    // still holding after the finisher
                    }
                    break;
            }
        }

        private bool CanPierce(float t) =>
            _motor != null && t >= _nextPierce && (_motor.IsDashing || t - _motor.DashEndTime <= PierceWindow) && _motor.DashEndTime > 0f && !_dashWasBack;

        private bool CanCounter(float t) =>
            _motor != null && _dashWasBack && t >= _nextCounter && !_motor.IsDashing && t - _motor.DashEndTime <= CounterWindow && _motor.DashEndTime > 0f;

        /// <summary>Phase 27: watches each dash - was it away from the aim, and did it dodge a strike?</summary>
        private void WatchDash(float t)
        {
            if (_motor == null || !_motor.IsDashing) return;
            if (_motor.DashEndTime != _dashSeenAt)                    // a new dash began
            {
                _dashSeenAt = _motor.DashEndTime;
                _dashWasBack = Vector2.Dot(_motor.DashDirection, _combat.AimDirection) < -0.3f;
                _dodgedStrike = false;
            }
            if (_dodgedStrike) return;
            Vector2 me = transform.position;
            foreach (Enemy e in Enemy.Alive)
                if (e != null && e.IsStriking && ((Vector2)e.transform.position - me).sqrMagnitude <= PerfectRadius * PerfectRadius) { _dodgedStrike = true; break; }
        }

        private void BeginSpecial(Special kind, float t)
        {
            _special = kind;
            _finisherDone = false;
            _aim = _combat.AimDirection;
            _hit.Clear();
            _swingSerial++;
            var anim = GetComponent<PixelMyth.Art.SpriteAnimator>();
            if (kind == Special.Counter)
            {
                _nextCounter = t + CounterCooldown;
                _perfect = _dodgedStrike;
                _dashWasBack = false;
                _state = State.Windup; _phaseStart = t; _phaseEnd = t + 0.04f;
                if (anim != null && !(_perfect && anim.PlayAction("dashstrike", 0.35f))) anim.PlayAction("attack", 0.3f);
                if (_perfect && PixelMyth.Art.CombatFx.Instance != null) PixelMyth.Art.CombatFx.Instance.HitStop(0.08f);
                if (_perfect && PixelMyth.Audio.AudioService.Instance != null) PixelMyth.Audio.AudioService.Instance.Caption("[perfect counter]", null, 1f);
            }
            else if (kind == Special.Threadpierce)
            {
                _nextPierce = t + PierceCooldown;
                _state = State.Windup; _phaseStart = t; _phaseEnd = t + 0.05f;          // almost no windup: it rides the dash
                if (anim != null && !anim.PlayAction("dashstrike", 0.4f)) anim.PlayAction("attack", 0.3f);
            }
            else
            {
                _state = State.Charge; _phaseStart = t; _phaseEnd = t + ChargeTime / Speed;
                if (anim != null) anim.PlayAction("charge", ChargeTime / Speed + 0.05f);
                PixelMyth.Audio.GameAudio.Play(PixelMyth.Audio.Sfx.FrenzyClose, transform.position, 0.35f, 1.6f);
            }
        }

        private void BeginSwing(float t)
        {
            _state = State.Windup;
            _phaseStart = t;
            _phaseEnd = t + Weapon.Windup / Speed;
            _aim = _combat.AimDirection;
            _hit.Clear();
            _swingSerial++;
            // Phase 13: Rook's attack clip, stretched to this swing's windup + strike time
            var anim = GetComponent<PixelMyth.Art.SpriteAnimator>();
            if (anim != null)
            {
                // Phase 16: each weapon has its own attack family (rook_attack_<family>_<dir>); the plain clip is the fallback
                float dur = (Weapon.Windup + Weapon.Active) / Speed + 0.06f;
                string family = AttackFamily(Weapon.Id, _step % Weapon.Combo.Length, Weapon.Combo.Length);
                if (!anim.PlayAction("attack_" + family, dur)) anim.PlayAction("attack", dur);
            }
        }

        /// <summary>Animation family per weapon. The Seam Ripper's last combo hit is a full spin (see its description).</summary>
        public static string AttackFamily(string weaponId, int comboIndex, int comboLength)
        {
            switch (weaponId)
            {
                case "shears": return "heavy";
                case "rapier": return "thrust";
                case "needles": return "twin";
                case "ripper": return comboIndex == comboLength - 1 ? "spin" : "slash";
                default: return "slash";                       // sabre, loomblade
            }
        }

        private void BeginActive(float t)
        {
            _state = State.Active;
            _phaseStart = t;
            _phaseEnd = t + (_special == Special.RendingCircle ? 0.22f : _special == Special.Threadpierce ? 0.16f : _special == Special.Counter ? 0.12f : Weapon.Active) / Speed;
            _sweepSign = -_sweepSign;                              // swings alternate direction
            PixelMyth.Audio.GameAudio.Play(PixelMyth.Audio.Sfx.Swing, transform.position, _special == Special.None ? 0.9f : 1f, _special == Special.RendingCircle ? 0.75f : _special == Special.Threadpierce ? 1.25f : 1f);
            if (_special == Special.Threadpierce) { if (_motor != null) _motor.Knock(_aim * 11f); }
            else if (_special == Special.Counter) { if (_motor != null) _motor.Knock(_aim * 9f); }
            else if (_special == Special.RendingCircle)
            {
                var anim = GetComponent<PixelMyth.Art.SpriteAnimator>();
                if (anim != null && !anim.PlayAction("attack_spin", 0.36f)) anim.PlayAction("attack", 0.3f);
                if (PixelMyth.Art.CombatFx.Instance != null) PixelMyth.Art.CombatFx.Instance.Shockwave(transform.position, new Color(0.6f, 1f, 1f, 0.8f));
            }
            else if (_motor != null && Weapon.LungeSpeed > 0f) _motor.Knock(_aim * Weapon.LungeSpeed);
        }

        private void BeginRecover(float t)
        {
            _state = State.Recover;
            _phaseStart = t;
            if (_special != Special.None)
            {
                _phaseEnd = t + (_special == Special.RendingCircle ? 0.45f : 0.25f) / Speed;      // specials don't advance the combo
                _step = 0;
                if (_slash != null) _slash.enabled = false;
                return;
            }
            _phaseEnd = t + (Weapon.Recover + Swing.RecoverExtra) / Speed;
            _finisherDone = (_step % Weapon.Combo.Length) == Weapon.Combo.Length - 1;   // Phase 23: hold on for the Rending Circle
            _step++;
            if (_slash != null) _slash.enabled = false;
        }

        // ---------------------------------------------------------------- hits

        private void DoHits()
        {
            SwingDef sw = Swing;
            float reach = Reach;
            Vector2 origin = transform.position;

            int n = Physics2D.OverlapCircleNonAlloc(origin, reach, Buffer);
            var victims = new List<(Damageable d, Vector2 dir)>();
            for (int i = 0; i < n; i++)               // collect first: damage can trigger death callbacks
            {
                Collider2D col = Buffer[i];
                if (col == null || col.isTrigger) continue;
                Damageable d = col.GetComponentInParent<Damageable>();
                if (d == null || d.Side != Team.Enemy || d.IsDead || _hit.Contains(d)) continue;

                Vector2 p = col.ClosestPoint(origin);
                if (!InArc(origin, _aim, Arc, reach, p)) continue;
                if (WallCheck.Blocked(origin, p)) continue;          // Phase 25: the blade doesn't cut through walls

                _hit.Add(d);
                Vector2 dir = (Vector2)d.transform.position - origin;
                victims.Add((d, dir.sqrMagnitude < 0.0001f ? _aim : dir.normalized));
            }
            // The last hit of a combo is the finisher (single-hit weapons: every swing). Upgrades hook in here.
            PlayerEffects fx = PlayerEffects.Current;
            bool finisher = _special != Special.None || (_step % Weapon.Combo.Length) == Weapon.Combo.Length - 1;
            float specialMult = _special == Special.Threadpierce ? PierceDamage : _special == Special.RendingCircle ? RendDamage
                              : _special == Special.Counter ? (_perfect ? PerfectDamage : CounterDamage) : 1f;
            float baseDamage = _special == Special.None ? sw.Damage : Weapon.Combo[0].Damage * specialMult;
            float knock = Weapon.Knockback * (_special == Special.RendingCircle ? 2.2f : _special == Special.Threadpierce ? 1.4f
                        : _special == Special.Counter ? (_perfect ? 1.8f : 1.2f) : 1f);
            foreach (var v in victims)
            {
                if (v.d == null) continue;
                float dmg = baseDamage * _stats.DamageMult * PixelMyth.Core.Difficulty.Active.SwordDamage;   // Phase 17: Brutal halves the sword
                if (fx != null) dmg = fx.ModifyDamage(v.d, dmg, out _);
                if (v.d.TakeDamage(new DamageInfo(dmg, v.dir, knock, Team.Player, _special == Special.None ? "Sword" : _special.ToString())) && fx != null)
                    fx.AfterHit(v.d, v.dir, dmg, finisher, origin, _aim, _swingSerial);
            }

            // Deflect enemy projectiles inside the arc.
            for (int i = Projectile.Active.Count - 1; i >= 0; i--)
            {
                Projectile p = Projectile.Active[i];
                if (p == null || p.Side != Team.Enemy) continue;
                if (InArc(origin, _aim, Arc, reach * 1.1f, p.transform.position) && !WallCheck.Blocked(origin, p.transform.position))
                {
                    Destroy(p.gameObject);
                    if (fx != null) fx.OnDeflect();
                }
            }
        }

        // ---------------------------------------------------------------- visuals

        private void LateUpdate()
        {
            if (_gs == null) return;
            bool playing = CombatGate.IsRunning && _combat.AllowAttacks;
            _blade.enabled = playing;
            if (_hand != null && !playing) _hand.enabled = false;
            UpdateNeedle();
            PlaceNeedle();
            if (!playing) { if (_state == State.Idle) _slash.enabled = false; return; }

            if (_state == State.Idle || _state == State.Recover) _aim = _combat.AimDirection;
            float aimAngle = Mathf.Atan2(_aim.y, _aim.x) * Mathf.Rad2Deg;
            float t = Time.time;
            // Phase 38 (held, not floating): the grip sits in Rook's hand. At rest the blade hangs at his side, tip down and out;
            // while swinging, the hand travels a short arc around his shoulder and the blade extends from it.
            float side = _aim.x >= 0f ? 1f : -1f;
            float restAngle = side > 0f ? -55f : -125f;
            float angle = restAngle;
            float reachOut = HandReach;
            Vector2 hand = new Vector2(side * 0.3f, -0.1f);
            bool swinging = false;

            if (_state == State.Charge)
            {
                float k = Mathf.Clamp01((t - _phaseStart) / Mathf.Max(0.001f, _phaseEnd - _phaseStart));
                angle = aimAngle + 180f - 20f * k;                     // drawn back behind Rook, trembling as it fills
                reachOut = HandReach * 0.8f + 0.03f * Mathf.Sin(t * 40f);
                swinging = true;
                _blade.color = Color.Lerp(BladeRest, new Color(0.7f, 1f, 1f), k);
            }
            else if (_state == State.Windup)
            {
                float k = Mathf.Clamp01((t - _phaseStart) / Mathf.Max(0.001f, _phaseEnd - _phaseStart));
                float startAngle = aimAngle + (-_sweepSign) * (Arc * 0.5f);   // where the coming swing begins (the sign flips in BeginActive)
                angle = Mathf.LerpAngle(restAngle, startAngle, k);
                swinging = true;
            }
            else if (_state == State.Active)
            {
                float k = Mathf.Clamp01((t - _phaseStart) / Mathf.Max(0.001f, _phaseEnd - _phaseStart));
                float arc = Arc;
                if (Weapon.IsThrust || _special == Special.Threadpierce) { angle = aimAngle; reachOut = Mathf.Lerp(HandReach, Reach * 0.8f, k < 0.5f ? k * 2f : (1f - k) * 2f); }
                else angle = aimAngle + _sweepSign * (arc * 0.5f - arc * k);
                swinging = true;

                _slash.enabled = true;
                _slash.sprite = SwordArt.Arc(Mathf.RoundToInt(Mathf.Min(arc, 359f)));
                float s = Reach / 2f;
                _slash.transform.localScale = new Vector3(s, s, 1f);
                _slash.transform.localRotation = Quaternion.Euler(0f, 0f, aimAngle);
                Color c = _special == Special.Counter && _perfect ? new Color(1f, 0.85f, 0.4f) : Weapon.Tint;   // Phase 27: gold perfect counter
                c.a = 0.9f * (1f - k * k);
                _slash.color = c;
            }

            float rad = angle * Mathf.Deg2Rad;
            if (swinging) hand = Shoulder + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * reachOut;
            // behind Rook when the hand is up past his shoulder, or when he faces away holding it at rest
            bool behind = swinging ? hand.y > Shoulder.y + 0.12f : _aim.y > 0.6f;
            _blade.sortingOrder = behind ? 2 : 6;
            _blade.transform.localPosition = hand;
            _blade.transform.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
            if (_hand != null)
            {
                _hand.enabled = _bladeArt;
                _hand.sortingOrder = behind ? 3 : 7;
                _hand.transform.localPosition = hand;
            }
            if (_state != State.Charge) _blade.color = BladeRest;
        }

        /// <summary>
        /// Phase 38: the needle rides on Rook's back, slung diagonally behind the shoulder away from where he faces; it shows
        /// in front of him only when he faces away (his back toward us). Its glow sits on the tip.
        /// </summary>
        private void PlaceNeedle()
        {
            if (_combat == null) return;
            Vector2 aim = _combat.AimDirection;
            float side = aim.x >= 0f ? 1f : -1f;
            float tilt = 30f * side;                                           // tip leans toward his back
            Vector2 pos = new Vector2(-side * 0.18f, 0.12f);
            _needle.transform.localPosition = pos;
            _needle.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            bool facingAway = aim.y > 0.55f;
            _needle.sortingOrder = facingAway ? 5 : 3;
            _needleGlow.sortingOrder = facingAway ? 6 : 3;
            float tipUp = _needleArt ? 1.05f * NeedleScale : 0.5f;
            Vector2 tip = Quaternion.Euler(0f, 0f, tilt) * new Vector2(0f, tipUp);
            _needleGlow.transform.localPosition = pos + tip;
        }

        private void UpdateNeedle()
        {
            float charge = _gs.Hud.Stitch01;
            bool ready = charge >= 0.999f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            Color n = _needleArt ? Color.Lerp(new Color(0.62f, 0.66f, 0.72f, 1f), Color.white, charge)       // drawn: dim until charged
                                 : Color.Lerp(new Color(0.55f, 0.6f, 0.65f, 1f), new Color(0.6f, 1f, 1f, 1f), charge);
            if (ready) n = Color.Lerp(n, Color.white, pulse);
            _needle.color = n;
            _needleGlow.color = ready ? new Color(0.5f, 1f, 1f, 0.35f + 0.45f * pulse) : new Color(0.5f, 1f, 1f, 0f);
        }
    }
}
