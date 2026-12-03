
using Game;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
public class BombermanPlayer : NetworkBehaviour
{
    [SerializeField] private float moveSpeed = 4.5f;
    [SerializeField] private float playerspriteWorldHeight = 0.85f;

    [Header("Keybinding")]
    [SerializeField] private KeyCode upKey = KeyCode.W;
    [SerializeField] private KeyCode downKey = KeyCode.S;
    [SerializeField] private KeyCode leftKey = KeyCode.A;
    [SerializeField] private KeyCode rightKey = KeyCode.D;
    [SerializeField] private KeyCode bombKey = KeyCode.Space;

    private const int FramesPerAnimation = 3;

    private readonly NetworkVariable<int> _playerSlot = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> _alive = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private BombermanGame _gm;

    private Vector2Int _currentCell;
    private Vector2Int _moveFrom;
    private Vector2Int _moveTo;
    private Vector2Int _requestedDirection;
    private Vector2Int _lastSentDirection;

    private bool _moving;
    private float _moveTimer;

    private SpriteRenderer _spriteRenderer;
    private Transform _spriteTransform;

    private BombermanFacingDirection _facingDirection = BombermanFacingDirection.Front;

    private Vector3 _previousAnimationPosition;

    private bool _hasPreviousPosition;

    private float _animationTimer;
    private int _animationFrameIndex;

    public int PlayerId => _playerSlot.Value + 1;

    public bool IsAlive => _alive.Value;

    public override void OnNetworkSpawn()
    {
        _gm = FindFirstObjectByType<BombermanGame>();

        _playerSlot.OnValueChanged += OnPlayerSlotChanged;
        _alive.OnValueChanged += OnAliveChanged;

        CreateVisual();

        _previousAnimationPosition = transform.position;
        _hasPreviousPosition = true;

        UpdateAppearance();
    }

    public override void OnNetworkDespawn()
    {
        _playerSlot.OnValueChanged -= OnPlayerSlotChanged;
        _alive.OnValueChanged -= OnAliveChanged;

        if (IsServer && _gm != null)
            _gm.UnregisterPlayer(this);
    }

    public void ServerInitialize(BombermanGame manager, int slot, Vector2Int spawn)
    {
        if (!IsServer)
            return;

        _gm = manager;
        _playerSlot.Value = slot;
        _alive.Value = true;
        _currentCell = spawn;
        _moveFrom = spawn;
        _moveTo = spawn;
        _requestedDirection = Vector2Int.zero;
        _lastSentDirection = Vector2Int.zero;
        _moving = false;
        _moveTimer = 0f;
        _facingDirection = BombermanFacingDirection.Front;
        _animationFrameIndex = 0;
        _animationTimer = 0f;
        transform.position = _gm.CellToWorld(spawn);
        _previousAnimationPosition = transform.position;
        _hasPreviousPosition = true;
        UpdateAppearance();
        _gm.RegisterPlayer(this);
    }
    private void Update()
    {
        if (!IsSpawned)
            return;

        if (_gm == null)
            _gm = FindFirstObjectByType<BombermanGame>();

        if (_gm == null)
            return;

        if (IsOwner && IsClient && IsAlive && !_gm.IsRoundOver)
        {
            HandleInput();
        }

        if (IsServer && IsAlive && !_gm.IsRoundOver)
        {
            UpdateServerMovement();
        }
    }

    private void HandleInput()
    {
        Vector2Int direction = ReadDirection();

        if (direction != _lastSentDirection)
        {
            _lastSentDirection = direction;

            if (IsServer)
            {
                _requestedDirection = direction;
            }
            else
            {
                SetDirectionServerRpc(direction.x, direction.y);
            }
        }

        if (Input.GetKeyDown(bombKey))
        {
            if (IsServer)
            {
                _gm.TryPlaceBomb(this, GetOccupiedCell());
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
    private void SetDirectionServerRpc(int x, int y, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (Mathf.Abs(x) + Mathf.Abs(y) > 1)
            return;

        _requestedDirection = new Vector2Int(x, y);
    }

    [ServerRpc]
    private void PlaceBombServerRpc(ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!IsAlive || _gm == null)
            return;

        _gm.TryPlaceBomb(this, GetOccupiedCell());
    }

    private void UpdateServerMovement()
    {
        if (_moving)
        {
            _moveTimer += Time.deltaTime;
            float duration = _gm.CellSize / moveSpeed;
            float progress = Mathf.Clamp01(_moveTimer / duration);
            transform.position = Vector3.Lerp(_gm.CellToWorld(_moveFrom), _gm.CellToWorld(_moveTo), progress);

            if (progress >= 1f)
            {
                _currentCell = _moveTo;
                transform.position = _gm.CellToWorld(_currentCell);
                _moving = false;
            }
        }

        if (!_moving && _requestedDirection != Vector2Int.zero)
        {
            Vector2Int target = _currentCell + _requestedDirection;

            if (_gm.CanEnterCell(target))
            {
                _moveFrom = _currentCell;
                _moveTo = target;
                _moveTimer = 0f;
                _moving = true;
            }
        }
    }

    public Vector2Int GetOccupiedCell()
    {
        if (_gm == null)
            return _currentCell;

        return _gm.WorldToCell(transform.position);
    }
    
    public void Die()
    {
        if (!IsServer || !IsAlive)
            return;
        
        _alive.Value = false;
        _requestedDirection = Vector2Int.zero;
        _moving = false;
        _gm.OnPlayerDied(this);
    }
    
    private void CreateVisual()
    {
        GameObject visual = new GameObject("VisualSprite_Player");
        visual.transform.SetParent(transform, false);
        _spriteTransform = visual.transform;
        _spriteRenderer = visual.AddComponent<SpriteRenderer>();
        _spriteRenderer.sortingOrder = 10;
        visual.AddComponent<SpriteBillboard>();
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (_spriteRenderer == null || _gm == null)
            return;

        Sprite selectedSprite = _gm.GetPlayerAnimationFrame(_playerSlot.Value,_facingDirection, _animationFrameIndex);

        if (_spriteRenderer.sprite != selectedSprite)
        {
            _spriteRenderer.sprite = selectedSprite;
            
            if (selectedSprite != null)
            {
                float originalHeight = selectedSprite.bounds.size.y;
                if (originalHeight > 0.0001f)
                {
                    float scale = playerspriteWorldHeight / originalHeight;
                    _spriteTransform.localScale = Vector3.one * scale;
                    _spriteTransform.localPosition = new Vector3(0f, playerspriteWorldHeight * 0.5f, 0f);
                }
            }
        }

        _spriteRenderer.enabled = IsAlive;
    }

    private void OnPlayerSlotChanged(int oldValue, int newValue)
    {
        UpdateAppearance();
    }

    private void OnAliveChanged(bool oldValue, bool newValue)
    {
        UpdateAppearance();
    }
    
    private void LateUpdate()
    {
        if (!IsSpawned || _spriteRenderer == null)
            return;

        if (_gm == null)
            _gm = FindFirstObjectByType<BombermanGame>();

        if (_gm == null)
            return;

        if (!IsAlive)
        {
            _spriteRenderer.enabled = false;
            _previousAnimationPosition = transform.position;
            return;
        }

        Vector3 currentPosition = transform.position;

        if (!_hasPreviousPosition)
        {
            _previousAnimationPosition = currentPosition;
            _hasPreviousPosition = true;
            UpdateAppearance();
            return;
        }

        Vector3 delta = currentPosition - _previousAnimationPosition;

        _previousAnimationPosition = currentPosition;

        Vector2 movementDelta = new Vector2(delta.x, delta.z);

        bool isMoving = movementDelta.sqrMagnitude > 0.0000005f;

        int previousFrame = _animationFrameIndex;

        BombermanFacingDirection previousDirection = _facingDirection;

        if (isMoving)
        {
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.z))
            {
                _facingDirection = delta.x > 0f
                    ? BombermanFacingDirection.Right
                    : BombermanFacingDirection.Left;
            }
            else
            {
                _facingDirection = delta.z > 0f
                    ? BombermanFacingDirection.Back
                    : BombermanFacingDirection.Front;
            }

            if (_facingDirection != previousDirection)
            {
                _animationFrameIndex = 0;
                _animationTimer = 0f;
            }

            _animationTimer += Time.deltaTime;

            float frameDuration = 1f / _gm.PlayerAnimationFPS;

            if (_animationTimer >= frameDuration)
            {
                int framesToAdvance = Mathf.FloorToInt(_animationTimer / frameDuration);
                _animationTimer -= framesToAdvance * frameDuration;
                _animationFrameIndex = (_animationFrameIndex + framesToAdvance) % FramesPerAnimation;
            }
        }
        else
        {
            _animationFrameIndex = 0;
            _animationTimer = 0f;
        }

        if (previousFrame != _animationFrameIndex || previousDirection != _facingDirection || _spriteRenderer.sprite == null)
            UpdateAppearance();
    }
}
