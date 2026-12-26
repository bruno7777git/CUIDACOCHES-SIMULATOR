using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// Drives a child Humanoid Animator from NpcBrain movement/state and Damageable events.
    /// Keeps visual animation completely decoupled from core AI logic.
    /// </summary>
    public class NpcAnimatorBridge : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsWorkingHash = Animator.StringToHash("IsWorking");
        private static readonly int IsHangoutHash = Animator.StringToHash("IsHangout");
        private static readonly int PunchHash = Animator.StringToHash("Punch");
        private static readonly int HitHash = Animator.StringToHash("Hit");

        [SerializeField] private Animator animator;
        [SerializeField] private float punchAnimCooldown = 1.05f;
        [SerializeField] private float speedDamp = 10f;

        private NpcBrain _brain;
        private Damageable _damageable;
        private Vector3 _lastPosition;
        private float _smoothedSpeed;
        private float _nextPunchTime;

        public Animator CurrentAnimator => animator;

        public void SetAnimator(Animator targetAnimator)
        {
            animator = targetAnimator;
        }

        private void Awake()
        {
            _brain = GetComponent<NpcBrain>();
            _damageable = GetComponent<Damageable>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
            _lastPosition = transform.position;
        }

        private void OnEnable()
        {
            if (_damageable != null)
            {
                _damageable.OnDamaged += HandleDamaged;
            }
        }

        private void OnDisable()
        {
            if (_damageable != null)
            {
                _damageable.OnDamaged -= HandleDamaged;
            }
        }

        private void Update()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
                if (animator == null) return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            Vector3 delta = transform.position - _lastPosition;
            delta.y = 0f;
            float rawSpeed = delta.magnitude / dt;
            _lastPosition = transform.position;

            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, rawSpeed, dt * speedDamp);
            animator.SetFloat(SpeedHash, _smoothedSpeed);

            if (_brain == null) return;

            NpcBrainState state = _brain.CurrentState;
            animator.SetBool(IsWorkingHash, state == NpcBrainState.WorkStreet && _smoothedSpeed < 0.25f);
            animator.SetBool(IsHangoutHash, state == NpcBrainState.Hangout && _smoothedSpeed < 0.25f);

            if (state == NpcBrainState.Combat && Time.time >= _nextPunchTime)
            {
                animator.SetTrigger(PunchHash);
                _nextPunchTime = Time.time + punchAnimCooldown;
            }
        }

        private void HandleDamaged(float amount, string attackerId)
        {
            if (animator != null)
            {
                animator.SetTrigger(HitHash);
            }
        }
    }
}
