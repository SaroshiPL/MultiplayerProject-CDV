
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
public class BombermanPlayer : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4.5f;

    [Header("Sprite Size")]
    [SerializeField] private float spriteWorldHeight = 0.85f;

    [Header("Controls")]
    [SerializeField] private KeyCode upKey = KeyCode.W;
    [SerializeField] private KeyCode downKey = KeyCode.S;
    [SerializeField] private KeyCode leftKey = KeyCode.A;
    [SerializeField] private KeyCode rightKey = KeyCode.D;
    [SerializeField] private KeyCode bombKey = KeyCode.Space;

    private const int FramesPerAnimation = 3;

    private readonly NetworkVariable<int> playerSlot =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> alive =
        new NetworkVariable<bool>(
            true,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private BombermanGame game;

    private Vector2Int currentCell;
    private Vector2Int moveFrom;
    private Vector2Int moveTo;
    private Vector2Int requestedDirection;
    private Vector2Int lastSentDirection;

    private bool moving;
    private float moveTimer;

    // Sprite animation.
    private SpriteRenderer spriteRenderer;
    private Transform spriteTransform;

    private BombermanFacingDirection facingDirection =
        BombermanFacingDirection.Front;

    private Vector3 previousAnimationPosition;

    private bool hasPreviousPosition;

    private float animationTimer;
    private int animationFrameIndex;

    public int PlayerId => playerSlot.Value + 1;

    public bool IsAlive => alive.Value;

    // --------------------------------------------
    // NETWORK SPAWN
    // --------------------------------------------

    public override void OnNetworkSpawn()
    {
        game = FindFirstObjectByType<BombermanGame>();

        playerSlot.OnValueChanged += OnPlayerSlotChanged;
        alive.OnValueChanged += OnAliveChanged;

        CreateVisual();

        previousAnimationPosition = transform.position;
        hasPreviousPosition = true;

        UpdateAppearance();
    }

    public override void OnNetworkDespawn()
    {
        playerSlot.OnValueChanged -= OnPlayerSlotChanged;
        alive.OnValueChanged -= OnAliveChanged;

        if (IsServer && game != null)
            game.UnregisterPlayer(this);
    }

    public void ServerInitialize(
        BombermanGame manager,
        int slot,
        Vector2Int spawn)
    {
        if (!IsServer)
            return;

        game = manager;

        playerSlot.Value = slot;
        alive.Value = true;

        currentCell = spawn;
        moveFrom = spawn;
        moveTo = spawn;

        requestedDirection = Vector2Int.zero;
        lastSentDirection = Vector2Int.zero;

        moving = false;
        moveTimer = 0f;

        facingDirection = BombermanFacingDirection.Front;
        animationFrameIndex = 0;
        animationTimer = 0f;

        transform.position = game.CellToWorld(spawn);

        previousAnimationPosition = transform.position;
        hasPreviousPosition = true;

        UpdateAppearance();

        game.RegisterPlayer(this);
    }

    // --------------------------------------------
    // INPUT AND MOVEMENT
    // --------------------------------------------

    private void Update()
    {
        if (!IsSpawned)
            return;

        if (game == null)
            game = FindFirstObjectByType<BombermanGame>();

        if (game == null)
            return;

        // Only the owner reads local keyboard input.
        if (IsOwner && IsClient && IsAlive && !game.IsRoundOver)
        {
            HandleInput();
        }

        // Server controls actual movement.
        if (IsServer && IsAlive && !game.IsRoundOver)
        {
            UpdateServerMovement();
        }
    }

    private void HandleInput()
    {
        Vector2Int direction = ReadDirection();

        if (direction != lastSentDirection)
        {
            lastSentDirection = direction;

            if (IsServer)
            {
                requestedDirection = direction;
            }
            else
            {
                SetDirectionServerRpc(
                    direction.x,
                    direction.y
                );
            }
        }

        if (Input.GetKeyDown(bombKey))
        {
            if (IsServer)
            {
                game.TryPlaceBomb(this, GetOccupiedCell());
            }
            else
            {
                PlaceBombServerRpc();
            }
        }
    }

    private Vector2Int ReadDirection()
    {
        if (Input.GetKey(upKey))
            return Vector2Int.up;

        if (Input.GetKey(downKey))
            return Vector2Int.down;

        if (Input.GetKey(leftKey))
            return Vector2Int.left;

        if (Input.GetKey(rightKey))
            return Vector2Int.right;

        return Vector2Int.zero;
    }

    [ServerRpc]
    private void SetDirectionServerRpc(
        int x,
        int y,
        ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (Mathf.Abs(x) + Mathf.Abs(y) > 1)
            return;

        requestedDirection = new Vector2Int(x, y);
    }

    [ServerRpc]
    private void PlaceBombServerRpc(
        ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!IsAlive || game == null)
            return;

        game.TryPlaceBomb(this, GetOccupiedCell());
    }

    private void UpdateServerMovement()
    {
        if (moving)
        {
            moveTimer += Time.deltaTime;

            float duration = game.CellSize / moveSpeed;

            float progress = Mathf.Clamp01(
                moveTimer / duration
            );

            transform.position = Vector3.Lerp(
                game.CellToWorld(moveFrom),
                game.CellToWorld(moveTo),
                progress
            );

            if (progress >= 1f)
            {
                currentCell = moveTo;

                transform.position =
                    game.CellToWorld(currentCell);

                moving = false;
            }
        }

        if (!moving && requestedDirection != Vector2Int.zero)
        {
            Vector2Int target =
                currentCell + requestedDirection;

            if (game.CanEnterCell(target))
            {
                moveFrom = currentCell;
                moveTo = target;

                moveTimer = 0f;
                moving = true;
            }
        }
    }

    public Vector2Int GetOccupiedCell()
    {
        if (game == null)
            return currentCell;

        return game.WorldToCell(transform.position);
    }

    // --------------------------------------------
    // PLAYER DEATH
    // --------------------------------------------

    public void Die()
    {
        if (!IsServer || !IsAlive)
            return;

        alive.Value = false;

        requestedDirection = Vector2Int.zero;
        moving = false;

        game.OnPlayerDied(this);
    }

    // --------------------------------------------
    // SPRITE CREATION
    // --------------------------------------------

    private void CreateVisual()
    {
        GameObject visual = new GameObject("Sprite Visual");

        visual.transform.SetParent(transform, false);

        spriteTransform = visual.transform;

        spriteRenderer =
            visual.AddComponent<SpriteRenderer>();

        spriteRenderer.sortingOrder = 10;

        visual.AddComponent<SpriteBillboard>();

        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (spriteRenderer == null || game == null)
            return;

        Sprite selectedSprite =
            game.GetPlayerAnimationFrame(
                playerSlot.Value,
                facingDirection,
                animationFrameIndex
            );

        if (spriteRenderer.sprite != selectedSprite)
        {
            spriteRenderer.sprite = selectedSprite;

            if (selectedSprite != null)
            {
                float originalHeight =
                    selectedSprite.bounds.size.y;

                if (originalHeight > 0.0001f)
                {
                    float scale =
                        spriteWorldHeight / originalHeight;

                    spriteTransform.localScale =
                        Vector3.one * scale;

                    spriteTransform.localPosition =
                        new Vector3(
                            0f,
                            spriteWorldHeight * 0.5f,
                            0f
                        );
                }
            }
        }

        spriteRenderer.enabled = IsAlive;
    }

    private void OnPlayerSlotChanged(int oldValue, int newValue)
    {
        UpdateAppearance();
    }

    private void OnAliveChanged(bool oldValue, bool newValue)
    {
        UpdateAppearance();
    }

    // --------------------------------------------
    // ANIMATION
    // --------------------------------------------

    private void LateUpdate()
    {
        if (!IsSpawned || spriteRenderer == null)
            return;

        if (game == null)
            game = FindFirstObjectByType<BombermanGame>();

        if (game == null)
            return;

        if (!IsAlive)
        {
            spriteRenderer.enabled = false;
            previousAnimationPosition = transform.position;
            return;
        }

        Vector3 currentPosition = transform.position;

        if (!hasPreviousPosition)
        {
            previousAnimationPosition = currentPosition;
            hasPreviousPosition = true;
            UpdateAppearance();
            return;
        }

        Vector3 delta =
            currentPosition - previousAnimationPosition;

        previousAnimationPosition = currentPosition;

        Vector2 movementDelta =
            new Vector2(delta.x, delta.z);

        bool isMoving =
            movementDelta.sqrMagnitude > 0.0000005f;

        int previousFrame = animationFrameIndex;

        BombermanFacingDirection previousDirection =
            facingDirection;

        if (isMoving)
        {
            // Determine the direction from actual replicated movement.
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.z))
            {
                facingDirection = delta.x > 0f
                    ? BombermanFacingDirection.Right
                    : BombermanFacingDirection.Left;
            }
            else
            {
                facingDirection = delta.z > 0f
                    ? BombermanFacingDirection.Back
                    : BombermanFacingDirection.Front;
            }

            // Start the animation from frame zero when direction changes.
            if (facingDirection != previousDirection)
            {
                animationFrameIndex = 0;
                animationTimer = 0f;
            }

            animationTimer += Time.deltaTime;

            float frameDuration =
                1f / game.PlayerAnimationFPS;

            if (animationTimer >= frameDuration)
            {
                int framesToAdvance =
                    Mathf.FloorToInt(animationTimer / frameDuration);

                animationTimer -=
                    framesToAdvance * frameDuration;

                animationFrameIndex =
                    (animationFrameIndex + framesToAdvance)
                    % FramesPerAnimation;
            }
        }
        else
        {
            // First frame is our idle pose.
            animationFrameIndex = 0;
            animationTimer = 0f;
        }

        if (previousFrame != animationFrameIndex ||
            previousDirection != facingDirection ||
            spriteRenderer.sprite == null)
        {
            UpdateAppearance();
        }
    }
}
