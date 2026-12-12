using UnityEngine;

/// <summary>
/// Replaces physical Left/Right walls and ceiling in SkillTreeHub with smooth position & velocity clamping,
/// keeping the pitch-black Neon Abyss horizon completely unobstructed.
/// </summary>
public class HubBoundsLimiter : MonoBehaviour
{
    [Header("Player Clamping Bounds")]
    [SerializeField] private float minPlayerX = -15.8f;
    [SerializeField] private float maxPlayerX = 15.8f;
    [SerializeField] private float minPlayerY = -1.2f;
    [SerializeField] private float maxPlayerY = 9.5f;

    private Transform playerTransform;
    private Rigidbody2D playerRb;

    public void Configure(float minX, float maxX, float minY, float maxY)
    {
        minPlayerX = minX;
        maxPlayerX = maxX;
        minPlayerY = minY;
        maxPlayerY = maxY;
    }

    private void LateUpdate()
    {
        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                playerRb = playerObj.GetComponent<Rigidbody2D>();
            }
        }

        if (playerTransform == null)
            return;

        Vector3 pos = playerTransform.position;
        bool clamped = false;

        if (pos.x < minPlayerX)
        {
            pos.x = minPlayerX;
            clamped = true;
            ZeroOutwardVelocityX(negativeBoundary: true);
        }
        else if (pos.x > maxPlayerX)
        {
            pos.x = maxPlayerX;
            clamped = true;
            ZeroOutwardVelocityX(negativeBoundary: false);
        }

        if (pos.y > maxPlayerY)
        {
            pos.y = maxPlayerY;
            clamped = true;
            if (playerRb != null && playerRb.linearVelocity.y > 0f)
                playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x, 0f);
        }
        else if (pos.y < minPlayerY)
        {
            pos.y = minPlayerY;
            clamped = true;
            if (playerRb != null && playerRb.linearVelocity.y < 0f)
                playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x, 0f);
        }

        if (clamped)
        {
            playerTransform.position = pos;
            if (playerRb != null)
                playerRb.position = new Vector2(pos.x, pos.y);
        }
    }

    private void ZeroOutwardVelocityX(bool negativeBoundary)
    {
        if (playerRb == null)
            return;

        Vector2 vel = playerRb.linearVelocity;
        if ((negativeBoundary && vel.x < 0f) || (!negativeBoundary && vel.x > 0f))
        {
            vel.x = 0f;
            playerRb.linearVelocity = vel;
        }
    }
}
