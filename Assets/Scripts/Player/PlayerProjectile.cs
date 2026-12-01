using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public sealed class PlayerProjectile : MonoBehaviour
{
    private static Sprite projectileSprite;

    private Transform owner;
    private float remainingLifetime;
    private int damage;
    private bool hasHit;

    public static PlayerProjectile Launch(
        Vector3 position,
        Vector2 direction,
        float speed,
        int damage,
        float lifetime,
        Transform owner)
    {
        GameObject projectileObject = new GameObject("Magic Projectile");
        projectileObject.transform.position = position;
        projectileObject.transform.right = direction;

        SpriteRenderer spriteRenderer =
            projectileObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = GetProjectileSprite();
        spriteRenderer.color = new Color(0.35f, 0.85f, 1f, 1f);
        spriteRenderer.sortingLayerName = "Player";
        spriteRenderer.sortingOrder = 20;

        PlayerProjectile projectile =
            projectileObject.AddComponent<PlayerProjectile>();
        projectile.Initialize(direction, speed, damage, lifetime, owner);

        return projectile;
    }

    private void Initialize(
        Vector2 direction,
        float speed,
        int projectileDamage,
        float lifetime,
        Transform projectileOwner)
    {
        this.owner = projectileOwner;
        damage = Mathf.Max(0, projectileDamage);
        remainingLifetime = Mathf.Max(0.1f, lifetime);

        Rigidbody2D body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.linearDamping = 0f;
        body.angularDamping = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.linearVelocity = direction.normalized * Mathf.Max(0f, speed);

        BoxCollider2D hitbox = GetComponent<BoxCollider2D>();
        hitbox.isTrigger = true;
        hitbox.size = new Vector2(0.36f, 0.18f);
    }

    private void FixedUpdate()
    {
        remainingLifetime -= Time.fixedDeltaTime;

        if (remainingLifetime <= 0f)
            Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || other == null)
            return;

        if (owner != null &&
            (other.transform == owner || other.transform.IsChildOf(owner)))
        {
            return;
        }

        EnemyHealth enemyHealth =
            other.GetComponentInParent<EnemyHealth>();

        if (enemyHealth != null)
        {
            hasHit = true;
            enemyHealth.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        if (!other.isTrigger)
        {
            hasHit = true;
            Destroy(gameObject);
        }
    }

    private static Sprite GetProjectileSprite()
    {
        if (projectileSprite != null)
            return projectileSprite;

        const int width = 12;
        const int height = 8;
        Texture2D texture = new Texture2D(
            width,
            height,
            TextureFormat.RGBA32,
            false
        );
        texture.name = "Runtime Magic Projectile";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float normalizedX = (x - 5.5f) / 5.5f;
                float normalizedY = (y - 3.5f) / 3.5f;
                bool insideBolt =
                    Mathf.Abs(normalizedX) + Mathf.Abs(normalizedY) <= 1.15f;

                pixels[y * width + x] = insideBolt
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        projectileSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            32f
        );

        return projectileSprite;
    }
}
