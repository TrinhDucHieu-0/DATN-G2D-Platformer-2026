
using UnityEngine;

public class EnemyAnimationEvent : MonoBehaviour
{
    private EnemyPatrolAI enemyAI;
    private EnemyHealth enemyHealth;

    private void Awake()
    {
        enemyAI = GetComponentInParent<EnemyPatrolAI>();
        enemyHealth = GetComponentInParent<EnemyHealth>();
    }

    // Animation Event: frame Enemy đánh trúng Player
    public void AttackHit()
    {
        if (enemyAI != null)
            enemyAI.AttackHit();
    }

    // Animation Event: frame cuối animation Attack
    public void AttackAnimationEnd()
    {
        if (enemyAI != null)
            enemyAI.AttackAnimationEnd();
    }

    // Animation Event: frame cuối animation Hit
    public void HitAnimationEnd()
    {
        if (enemyHealth != null)
            enemyHealth.HitAnimationEnd();
    }
}
