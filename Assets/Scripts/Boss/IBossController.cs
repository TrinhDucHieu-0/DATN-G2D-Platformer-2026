/// <summary>
/// Common event contract for any Arena Boss or Mini-boss so Arena managers can track
/// one or multiple bosses cleanly when deciding when to spawn the exit portal.
/// </summary>
public interface IBossController
{
    event System.Action OnBossDefeated;
    bool IsDead { get; }
}
