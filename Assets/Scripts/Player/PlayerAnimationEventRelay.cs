
    using UnityEngine;

    public class PlayerAnimationEventRelay : MonoBehaviour
    {
        private PlayerKnightController player;

        private void Awake()
        {
            player = GetComponentInParent<PlayerKnightController>();

            if (player == null)
            {
                Debug.LogError(
                    "PlayerAnimationEventRelay: Không tìm thấy " +
                    "PlayerKnightController ở object cha!",
                    this
                );
            }
        }

        public void AttackHit()
        {
            if (player != null)
                player.AttackHit();
        }

        public void AttackAnimationEnd()
        {
            if (player != null)
                player.AttackAnimationEnd();
        }

        public void Attack2AnimationEnd()
        {
            if (player != null)
                player.Attack2AnimationEnd();
        }

        public void CrouchAttackAnimationEnd()
        {
            if (player != null)
                player.CrouchAttackAnimationEnd();
        }

        public void RollAnimationEnd()
        {
            if (player != null)
                player.RollAnimationEnd();
        }

        public void HitAnimationEnd()
        {
            if (player != null)
                player.HitAnimationEnd();
        }
    }
