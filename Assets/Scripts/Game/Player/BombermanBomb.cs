using Game;
using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(NetworkObject))]
public class BombermanBomb : NetworkBehaviour
{
    [SerializeField] private float bombspriteWorldHeight = 0.72f;

    private Transform _spriteTransform;
    
    public Vector2Int Cell { get; private set; }
    public BombermanPlayer Owner { get; private set; }

    public int BlastRange { get; private set; }

    public bool HasExploded { get; private set; }

    private BombermanGame _game;

    private float _fuseTimer;

    private SpriteRenderer _spriteRenderer;

    private Vector3 _originalScale;

    public void ServerInitialize(BombermanGame manager, BombermanPlayer owner, Vector2Int cell, float fuseDuration, int blastRange)
    {
        _game = manager;
        Owner = owner;
        Cell = cell;
        _fuseTimer = fuseDuration;
        BlastRange = Mathf.Max(1, blastRange);
        HasExploded = false;
        transform.position = _game.CellToWorld(cell);
    }

    public override void OnNetworkSpawn()
    {
        _game = FindFirstObjectByType<BombermanGame>();
        CreateVisual();
    }

    private void Update()
    {
        if (!IsSpawned || HasExploded)
            return;

        if (_spriteRenderer != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 12f) * 0.07f;
            _spriteRenderer.transform.localScale = _originalScale * pulse;
        }

        if (_game == null)
        {
            _game = FindFirstObjectByType<BombermanGame>();
            UpdateBombAppearance();
        }
        
        if (!IsServer || _game == null || _game.IsRoundOver)
            return;

        _fuseTimer -= Time.deltaTime;

        if (_fuseTimer <= 0f)
        {
            _game.ExplodeBomb(this);
        }
    }

    public void MarkExploded()
    {
        HasExploded = true;
    }

    private void CreateVisual()
    {
        GameObject visual = new GameObject("VisualSprite_Bomb");

        visual.transform.SetParent(transform, false);
        _spriteTransform = visual.transform;
        _spriteRenderer = visual.AddComponent<SpriteRenderer>();
        _spriteRenderer.sortingOrder = 20;
        visual.AddComponent<SpriteBillboard>();
        UpdateBombAppearance();
    }
    
    private void UpdateBombAppearance()
    {
        if (_spriteRenderer == null || _game == null)
            return;

        Sprite selectedSprite = _game.GetBombSprite();
        _spriteRenderer.sprite = selectedSprite;

        if (selectedSprite == null)
            return;

        float originalHeight = selectedSprite.bounds.size.y;

        if (originalHeight <= 0.0001f)
            return;

        float scale = bombspriteWorldHeight / originalHeight;
        _spriteTransform.localScale = Vector3.one * scale;
        _spriteTransform.localPosition = new Vector3(0f, bombspriteWorldHeight * 0.5f, 0f);
        _originalScale = _spriteTransform.localScale;
    }
}
