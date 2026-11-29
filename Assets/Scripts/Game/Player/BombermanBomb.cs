
using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(NetworkObject))]
public class BombermanBomb : NetworkBehaviour
{
    [Header("Sprite Size")]
    [SerializeField] private float spriteWorldHeight = 0.72f;

    private Transform spriteTransform;
    
    public Vector2Int Cell { get; private set; }

    public BombermanPlayer Owner { get; private set; }

    public int BlastRange { get; private set; }

    public bool HasExploded { get; private set; }

    private BombermanGame game;

    private float fuseTimer;

    private SpriteRenderer spriteRenderer;

    private Vector3 originalScale;

    public void ServerInitialize(
        BombermanGame manager,
        BombermanPlayer owner,
        Vector2Int cell,
        float fuseDuration,
        int blastRange)
    {
        game = manager;

        Owner = owner;
        Cell = cell;

        fuseTimer = fuseDuration;
        BlastRange = Mathf.Max(1, blastRange);

        HasExploded = false;

        transform.position = game.CellToWorld(cell);
    }

    public override void OnNetworkSpawn()
    {
        game = FindFirstObjectByType<BombermanGame>();

        CreateVisual();
    }

    private void Update()
    {
        if (!IsSpawned || HasExploded)
            return;

        if (spriteRenderer != null)
        {
            float pulse =
                1f + Mathf.Sin(Time.time * 12f) * 0.07f;

            spriteRenderer.transform.localScale =
                originalScale * pulse;
        }

        if (game == null)
        {
            game = FindFirstObjectByType<BombermanGame>();

            UpdateBombAppearance();
        }
        
        // Fuse is controlled exclusively by the server.
        if (!IsServer || game == null || game.IsRoundOver)
            return;

        fuseTimer -= Time.deltaTime;

        if (fuseTimer <= 0f)
        {
            game.ExplodeBomb(this);
        }
    }

    public void MarkExploded()
    {
        HasExploded = true;
    }

    private void CreateVisual()
    {
        GameObject visual = new GameObject("Bomb Sprite");

        visual.transform.SetParent(transform, false);

        spriteTransform = visual.transform;

        spriteRenderer =
            visual.AddComponent<SpriteRenderer>();

        spriteRenderer.sortingOrder = 20;

        visual.AddComponent<SpriteBillboard>();

        UpdateBombAppearance();
    }
    
    private void UpdateBombAppearance()
    {
        if (spriteRenderer == null || game == null)
            return;

        Sprite selectedSprite = game.GetBombSprite();

        spriteRenderer.sprite = selectedSprite;

        if (selectedSprite == null)
            return;

        float originalHeight = selectedSprite.bounds.size.y;

        if (originalHeight <= 0.0001f)
            return;

        float scale = spriteWorldHeight / originalHeight;

        spriteTransform.localScale = Vector3.one * scale;

        spriteTransform.localPosition =
            new Vector3(0f, spriteWorldHeight * 0.5f, 0f);

        originalScale = spriteTransform.localScale;
    }
}
