using UnityEngine;

/// <summary>
/// Forwards exact Animation Events from Boss Magnus's animation clips onto MagnusBossAI and EnemyHealth.
/// </summary>
public class MagnusAnimationEvent : MonoBehaviour
{
    private MagnusBossAI bossAI;
    private EnemyHealth enemyHealth;

    private void Awake()
    {
        bossAI = GetComponentInParent<MagnusBossAI>();
        enemyHealth = GetComponentInParent<EnemyHealth>();
    }

    public void OnAttack1Hit(int hitIndex)
    {
        if (bossAI != null)
            bossAI.OnAttack1Hit(hitIndex);
    }

    public void OnAttack2Windup()
    {
        if (bossAI != null)
            bossAI.OnAttack2Windup();
    }

    public void OnAttack2Impact()
    {
        if (bossAI != null)
            bossAI.OnAttack2Impact();
    }

    public void OnUltimateCharge()
    {
        if (bossAI != null)
            bossAI.OnUltimateCharge();
    }

    public void OnUltimateImpact()
    {
        if (bossAI != null)
            bossAI.OnUltimateImpact();
    }

    public void OnBossAttackEnd()
    {
        if (bossAI != null)
            bossAI.OnBossAttackEnd();
    }

    public void HitAnimationEnd()
    {
        if (enemyHealth != null)
            enemyHealth.HitAnimationEnd();
    }
}
