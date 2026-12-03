
using UnityEngine;

public class EnemyAnimationEvent : MonoBehaviour
{
    private EnemyPatrolAI enemyAI;
    private EnemyFlyAI flyAI;
    private EnemyBatAI batAI;
    private GolemBossAI golemBossAI;
    private EnemyHealth enemyHealth;

    private void Awake()
    {
        enemyAI = GetComponentInParent<EnemyPatrolAI>();
        flyAI = GetComponentInParent<EnemyFlyAI>();
        batAI = GetComponentInParent<EnemyBatAI>();
        golemBossAI = GetComponentInParent<GolemBossAI>();
        enemyHealth = GetComponentInParent<EnemyHealth>();
    }

    // Animation Event: frame Enemy đánh trúng Player
    public void AttackHit()
    {
        if (enemyAI != null)
            enemyAI.AttackHit();
        if (flyAI != null)
            flyAI.OnDiveHitFrame();
        if (batAI != null)
            batAI.AttackHit();
        if (golemBossAI != null)
            golemBossAI.PerformMeleeHit();
    }

    // Animation Event: frame cuối animation Attack
    public void AttackAnimationEnd()
    {
        if (enemyAI != null)
            enemyAI.AttackAnimationEnd();
        if (flyAI != null)
            flyAI.OnDiveRecoverEnd();
        if (batAI != null)
            batAI.AttackAnimationEnd();
    }

    // Animation Event: frame cuối animation Hit
    public void HitAnimationEnd()
    {
        if (enemyHealth != null)
            enemyHealth.HitAnimationEnd();
    }
}
