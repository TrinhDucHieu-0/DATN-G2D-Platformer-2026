/// <summary>
/// Common lifecycle callbacks invoked by EnemyHealth on any enemy or boss AI controller.
/// </summary>
public interface IEnemyAIController
{
    void SetHitState(bool isHit);
    void Die();
}
