using System.Collections;
using System.Collections.Generic;
using Online;
using Unity.Netcode;
using UnityEngine;

namespace Game
{
    public class BombermanGame : NetworkBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Header("Arena")]
        [Min(9)] public int arenaWidth = 13;
        [Min(9)] public int arenaHeight = 11;
        public float cellSize = 1f;
        [Range(0f, 1f)] public float softWallChance = 0.58f;

        public float bombFuse = 2.5f;
        public int explosionRange = 2;
        public float explosionDuration = 0.3f;
        public int bombsPerPlayer = 1;
    
        public GameObject arenaFloorPrefab;
        public GameObject floorTilePrefab;

        public GameObject hardWallPrefab;
        public GameObject softWallPrefab;

        public GameObject explosionPrefab;
    
        public GameObject networkPlayerPrefab;
        public GameObject networkBombPrefab;

        public Sprite playerOneSprite;
        public Sprite playerTwoSprite;
        public Sprite playerThreeSprite;
        public Sprite playerFourSprite;
        public bool restartInProgress;

        public BombermanPlayerAnimationSet[] playerAnimationSets =
        {
            new BombermanPlayerAnimationSet(),
            new BombermanPlayerAnimationSet(),
            new BombermanPlayerAnimationSet(),
            new BombermanPlayerAnimationSet()
        };

        [Min(1f)]
        public float playerAnimationFPS = 8f;

        public float PlayerAnimationFPS => Mathf.Max(1f, playerAnimationFPS);
    
        public Sprite bombSprite;
    
    
        private enum TileType
        {
            Empty,
            HardWall,
            SoftWall
        }
    
        private TileType[,] _tiles;
        private GameObject[,] _tileObjects;

        private readonly Dictionary<Vector2Int, BombermanBomb> _activeBombs = new();
        private readonly List<BombermanPlayer> _players = new();

        private Transform _roundRoot;

        private Material _floorMaterial;
        private Material _hardWallMaterial;
        private Material _softWallMaterial;
        private Material _explosionMaterial;
    
        private readonly NetworkVariable<int> _arenaSeed = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<bool> _roundOverState = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> _winnerPlayerId = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private System.Random _mapRandom;

        private bool _arenaInitialized;

        public bool IsRoundOver => _roundOverState.Value;
    
        public float CellSize => cellSize;
    
        private void LogNetworkPrefabHash(GameObject prefab, string prefabName)
        {
            if (prefab == null)
            {
                Debug.LogError($"[NETWORK] {prefabName} is missing!");

                return;
            }

            NetworkObject networkObject = prefab.GetComponent<NetworkObject>();

            if (networkObject == null)
            {
                Debug.LogError($"[NETWORK] {prefabName} has no NetworkObject!");
            }
        }
    
    
        private void RestartRoundServer()
        {
        
            if (!IsServer || restartInProgress)
                return;

            restartInProgress = true;

            foreach (BombermanBomb bomb in
                     new List<BombermanBomb>(_activeBombs.Values))
            {
                if (bomb != null && bomb.IsSpawned)
                    bomb.NetworkObject.Despawn();
            }

            foreach (BombermanPlayer player in new List<BombermanPlayer>(_players))
            {
                if (player != null && player.IsSpawned)
                    player.NetworkObject.Despawn();
            }

            _activeBombs.Clear();
            _players.Clear();

            _arenaInitialized = false;

            _roundOverState.Value = false;
            _winnerPlayerId.Value = 0;

            int newSeed = Random.Range(1, int.MaxValue);

            if (newSeed == _arenaSeed.Value)
                newSeed++;

            _arenaSeed.Value = newSeed;

            if (!_arenaInitialized)
                InitializeRound(newSeed);

            SpawnPlayers();
        }
    
        public override void OnNetworkSpawn()
        {
            CreateMaterials();
            CreateSprites();
            CreateLighting();

            _arenaSeed.OnValueChanged += OnArenaSeedChanged;

            if (IsServer)
            {
                _roundOverState.Value = false;
                _winnerPlayerId.Value = 0;

                int seed = Random.Range(1, int.MaxValue);

                _arenaSeed.Value = seed;

                if (!_arenaInitialized)
                    InitializeRound(seed);

                SpawnPlayers();
            }
            else if (_arenaSeed.Value != 0)
            {
                InitializeRound(_arenaSeed.Value);
            }
        
            if (SessionMenagers.Instance != null)
            {
                SessionMenagers.Instance.BeginGameMonitoring();
            }
        }

        public override void OnNetworkDespawn()
        {
            _arenaSeed.OnValueChanged -= OnArenaSeedChanged;
        }

        private void OnArenaSeedChanged(int oldValue, int newValue)
        {
            if (newValue > 0)
                InitializeRound(newValue);
        }

        private void InitializeRound(int seed)
        {
            if (_roundRoot != null)
                Destroy(_roundRoot.gameObject);

            _activeBombs.Clear();
            _players.Clear();

            arenaWidth = Mathf.Max(9, arenaWidth);
            arenaHeight = Mathf.Max(9, arenaHeight);

            if (arenaWidth % 2 == 0)
                arenaWidth++;

            if (arenaHeight % 2 == 0)
                arenaHeight++;

            _tiles = new TileType[arenaWidth, arenaHeight];
            _tileObjects = new GameObject[arenaWidth, arenaHeight];
            _roundRoot = new GameObject("Generated Arena").transform;
            _roundRoot.SetParent(transform, false);
            _mapRandom = new System.Random(seed);
            BuildArena();
            PositionCamera();
            _arenaInitialized = true;
        }
    
        public Sprite GetPlayerSprite(int slot)
        {
            switch (slot)
            {
                case 0: return playerOneSprite;
                case 1: return playerTwoSprite;
                case 2: return playerThreeSprite;
                case 3: return playerFourSprite;
                default: return playerOneSprite;
            }
        }

        public Sprite GetPlayerAnimationFrame(int slot, BombermanFacingDirection direction, int frameIndex)
        {
            if (playerAnimationSets != null && slot >= 0 && slot < playerAnimationSets.Length && playerAnimationSets[slot] != null)
            {
                Sprite animatedSprite = playerAnimationSets[slot].GetFrame(direction, frameIndex);

                if (animatedSprite != null)
                    return animatedSprite;
            }

            return GetPlayerSprite(slot);
        }

        public Sprite GetBombSprite()
        {
            return bombSprite;
        }

        private void BuildArena()
        {
            if (arenaFloorPrefab != null)
            {
                Vector3 floorPosition = new Vector3((arenaWidth - 1) * cellSize / 2f, 0f, (arenaHeight - 1) * cellSize / 2f);

                CreatePrefabInstance(arenaFloorPrefab, "Arena Floor", new Vector3(floorPosition.x,-2f,floorPosition.z));
            }
            else
            {
                for (int x = 0; x < arenaWidth; x++)
                {
                    for (int z = 0; z < arenaHeight; z++)
                    {
                        CreateFloorTile(new Vector2Int(x, z));
                    }
                }
            }

            bool[,] safeCells = new bool[arenaWidth, arenaHeight];

            Vector2Int p1 = new Vector2Int(1, 1);
            Vector2Int p2 = new Vector2Int(arenaWidth - 2, arenaHeight - 2);

            MarkSafeSpawnArea(safeCells, p1, 1);
            MarkSafeSpawnArea(safeCells, p2, -1);

            for (int x = 0; x < arenaWidth; x++)
            {
                for (int z = 0; z < arenaHeight; z++)
                {
                    Vector2Int cell = new Vector2Int(x, z);
                
                    bool border = x == 0 || z == 0 || x == arenaWidth - 1 || z == arenaHeight - 1;
                    bool pillar = x % 2 == 0 && z % 2 == 0;

                    if (border || pillar)
                    {
                        _tiles[x, z] = TileType.HardWall;
                        _tileObjects[x, z] = CreateBlock("Indestructible Wall", cell, hardWallPrefab, _hardWallMaterial);
                    }
                    else if (!safeCells[x, z] && _mapRandom.NextDouble() < softWallChance)
                    {
                        _tiles[x, z] = TileType.SoftWall;
                        _tileObjects[x, z] = CreateBlock("Destructible Crate", cell, softWallPrefab, _softWallMaterial);
                    }
                    else
                    {
                        _tiles[x, z] = TileType.Empty;
                    }
                }
            }
        }

        private void MarkSafeSpawnArea(bool[,] safeCells, Vector2Int spawn, int direction)
        {
            MarkSafe(safeCells, spawn);
            MarkSafe(safeCells, spawn + new Vector2Int(direction, 0));
            MarkSafe(safeCells, spawn + new Vector2Int(0, direction));
            MarkSafe(safeCells, spawn + new Vector2Int(direction, direction));
        }

        private void MarkSafe(bool[,] safeCells, Vector2Int cell)
        {
            if (cell.x >= 0 && cell.x < arenaWidth && cell.y >= 0 && cell.y < arenaHeight)
                safeCells[cell.x, cell.y] = true;
        }

        private GameObject CreateFloorTile(Vector2Int cell)
        {
            Vector3 position = new Vector3(cell.x * cellSize, 0f, cell.y * cellSize);

            if (floorTilePrefab != null)
                return CreatePrefabInstance(floorTilePrefab, "Floor Tile", position);

            position.y = -0.1f * cellSize;

            return CreateCube("Floor Tile", position, new Vector3(cellSize, 0.2f * cellSize, cellSize), _floorMaterial);
        }

        private GameObject CreateBlock(string blockName, Vector2Int cell, GameObject modelPrefab, Material fallbackMaterial)
        {
            Vector3 position = new Vector3(cell.x * cellSize, 0f, cell.y * cellSize);

            if (modelPrefab != null)
                return CreatePrefabInstance(modelPrefab, blockName, position);
        
            position.y = 0.45f * cellSize;
            return CreateCube(blockName, position, new Vector3(0.94f * cellSize, 0.9f * cellSize, 0.94f * cellSize), fallbackMaterial);
        }

        private GameObject CreatePrefabInstance(GameObject prefab, string objectName, Vector3 position)
        {
            GameObject instance = Instantiate(prefab, position, prefab.transform.rotation, _roundRoot);
            instance.name = objectName;
            return instance;
        }
    
        private void SpawnPlayers()
        {
        
            LogNetworkPrefabHash(networkPlayerPrefab, "PlayerPrefab");
            LogNetworkPrefabHash(networkBombPrefab, "BombPrefab");
        
            if (!IsServer)
                return;

            if (networkPlayerPrefab == null)
            {
                Debug.LogError("[BombermanGame] Network Player Prefab is missing!");
                return;
            }

            List<ulong> clientIds = new List<ulong>(NetworkManager.Singleton.ConnectedClientsIds);

            clientIds.Sort();

            int playerCount = Mathf.Min(clientIds.Count, 2);

            if (playerCount < 2)
            {
                Debug.LogWarning("[BombermanGame] Starting with fewer than two players.");
            }

            for (int i = 0; i < playerCount; i++)
            {
                Vector2Int spawn = i == 0
                    ? new Vector2Int(1, 1)
                    : new Vector2Int(arenaWidth - 2, arenaHeight - 2);

                GameObject playerObject = Instantiate(networkPlayerPrefab, CellToWorld(spawn), Quaternion.identity);
                NetworkObject networkObject = playerObject.GetComponent<NetworkObject>();
                BombermanPlayer player = playerObject.GetComponent<BombermanPlayer>();

                if (networkObject == null || player == null)
                {
                    Debug.LogError("[BombermanGame] Player prefab is missing required components!");
                    Destroy(playerObject); 
                    continue;
                }

                networkObject.SpawnWithOwnership(clientIds[i]);
                player.ServerInitialize(this, i, spawn);
                Debug.Log($"Spawned Player {i + 1} for client {clientIds[i]}");
            }
        }

        public void RegisterPlayer(BombermanPlayer player)
        {
            if (IsServer && player != null && !_players.Contains(player))
                _players.Add(player);
        }

        public void UnregisterPlayer(BombermanPlayer player)
        {
            if (IsServer && player != null)
                _players.Remove(player);
        }
    
        public Vector3 CellToWorld(Vector2Int cell)
        {
            return new Vector3(cell.x * cellSize, 0.035f, cell.y * cellSize);
        }

        public Vector2Int WorldToCell(Vector3 position)
        {
            return new Vector2Int(Mathf.RoundToInt(position.x / cellSize), Mathf.RoundToInt(position.z / cellSize));
        }

        private bool IsInsideArena(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < arenaWidth && cell.y >= 0 && cell.y < arenaHeight;
        }

        public bool CanEnterCell(Vector2Int cell)
        {
            if (!IsInsideArena(cell))
                return false;

            if (_tiles[cell.x, cell.y] != TileType.Empty)
                return false;

            if (_activeBombs.ContainsKey(cell))
                return false;

            return true;
        }
    
        public bool TryPlaceBomb(BombermanPlayer owner, Vector2Int cell)
        {
            if (!IsServer || IsRoundOver)
                return false;

            if (owner == null || !owner.IsAlive)
                return false;

            if (!IsInsideArena(cell))
                return false;

            if (_tiles[cell.x, cell.y] != TileType.Empty)
                return false;

            if (_activeBombs.ContainsKey(cell))
                return false;

            int ownedBombs = 0;

            foreach (BombermanBomb bomb in _activeBombs.Values)
            {
                if (bomb != null && bomb.Owner == owner)
                    ownedBombs++;
            }

            if (ownedBombs >= bombsPerPlayer)
                return false;

            if (networkBombPrefab == null)
            {
                Debug.LogError("Network Bomb Prefab is missing!");
                return false;
            }

            GameObject bombObject = Instantiate(networkBombPrefab, CellToWorld(cell), Quaternion.identity);

            BombermanBomb newBomb = bombObject.GetComponent<BombermanBomb>();
            NetworkObject networkObject = bombObject.GetComponent<NetworkObject>();

            if (newBomb == null || networkObject == null)
            {
                Debug.LogError("Invalid Network Bomb Prefab!");
                Destroy(bombObject);
                return false;
            }

            newBomb.ServerInitialize(this, owner, cell, bombFuse, explosionRange);

            networkObject.Spawn();
            _activeBombs.Add(cell, newBomb);
            return true;
        }
    
        public void ExplodeBomb(BombermanBomb bomb)
        {
            if (!IsServer || bomb == null || bomb.HasExploded || _roundRoot == null)
                return;

            bomb.MarkExploded();

            if (_activeBombs.TryGetValue(bomb.Cell, out BombermanBomb registeredBomb))
            {
                if (registeredBomb == bomb)
                    _activeBombs.Remove(bomb.Cell);
            }

            HashSet<Vector2Int> blastCells = new();
            List<int> destroyedCellIds = new();

            AddBlastCell(bomb.Cell, blastCells);

            Vector2Int[] directions =
            {
                Vector2Int.up,
                Vector2Int.down,
                Vector2Int.left,
                Vector2Int.right
            };

            foreach (Vector2Int direction in directions)
            {
                for (int step = 1; step <= bomb.BlastRange; step++)
                {
                    Vector2Int cell = bomb.Cell + direction * step;

                    if (!IsInsideArena(cell))
                        break;

                    TileType tile = _tiles[cell.x, cell.y];

                    if (tile == TileType.HardWall)
                        break;

                    AddBlastCell(cell, blastCells);

                    if (tile == TileType.SoftWall)
                    {
                        if (_tileObjects[cell.x, cell.y] != null)
                        {
                            Destroy(_tileObjects[cell.x, cell.y]);
                            _tileObjects[cell.x, cell.y] = null;
                        }
                        _tiles[cell.x, cell.y] = TileType.Empty;
                        destroyedCellIds.Add(EncodeCell(cell));
                        break;
                    }
                
                    if (_activeBombs.TryGetValue(cell, out BombermanBomb chainBomb))
                    {
                        if (chainBomb != null && !chainBomb.HasExploded) 
                            ExplodeBomb(chainBomb);
                    }
                }
            }

            foreach (BombermanPlayer player in _players)
            {
                if (player == null || !player.IsAlive)
                    continue;

                Vector2Int playerCell = player.GetOccupiedCell();

                if (blastCells.Contains(playerCell))
                    player.Die();
            }

            int[] blastIds = new int[blastCells.Count];
            int index = 0;
            foreach (Vector2Int cell in blastCells)
            {
                blastIds[index++] = EncodeCell(cell);
            }
        
            ApplyExplosionClientRpc(blastIds, destroyedCellIds.ToArray());

            if (bomb.NetworkObject != null && bomb.NetworkObject.IsSpawned)
                bomb.NetworkObject.Despawn();
        }

        private int EncodeCell(Vector2Int cell)
        {
            return cell.y * arenaWidth + cell.x;
        }

        private Vector2Int DecodeCell(int value)
        {
            return new Vector2Int(value % arenaWidth, value / arenaWidth);
        }

        [ClientRpc]
        private void ApplyExplosionClientRpc(int[] blastIds, int[] destroyedIds)
        {
            if (IsServer)
                return;

            foreach (int id in destroyedIds)
            {
                Vector2Int cell = DecodeCell(id);

                if (!IsInsideArena(cell))
                    continue;

                if (_tileObjects[cell.x, cell.y] != null)
                {
                    Destroy(_tileObjects[cell.x, cell.y]);
                    _tileObjects[cell.x, cell.y] = null;
                }
                _tiles[cell.x, cell.y] = TileType.Empty;
            }

            foreach (int id in blastIds)
            {
                CreateExplosionVisual(DecodeCell(id));
            }
        
        }

        private void AddBlastCell(Vector2Int cell, HashSet<Vector2Int> blastCells)
        {
            if (!blastCells.Add(cell))
                return;

            CreateExplosionVisual(cell);
        }

        private void CreateExplosionVisual(Vector2Int cell)
        {
            Vector3 position = new Vector3(cell.x * cellSize, 0.05f, cell.y * cellSize);

            GameObject visual;

            if (explosionPrefab != null)
            {
                visual = CreatePrefabInstance(explosionPrefab, "Explosion", position);
            }
            else
            {
                visual = CreateCube("Explosion", position, new Vector3(cellSize * 0.82f, 0.16f, cellSize * 0.82f), _explosionMaterial);
            }

            StartCoroutine(DestroyAfter(visual, explosionDuration));
        }
    
        private IEnumerator DestroyAfter(GameObject target, float delay)
        {
            yield return new WaitForSeconds(delay);

            if (target != null)
                Destroy(target);
        }

        public void OnPlayerDied(BombermanPlayer player)
        {
            if (!IsServer || IsRoundOver)
                return;

            int alivePlayers = 0;
            int lastPlayerId = -1;

            foreach (BombermanPlayer currentPlayer in _players)
            {
                if (currentPlayer != null && currentPlayer.IsAlive)
                {
                    alivePlayers++;
                    lastPlayerId = currentPlayer.PlayerId;
                }
            }

            if (alivePlayers <= 1)
            {
                _roundOverState.Value = true;
                _winnerPlayerId.Value = alivePlayers == 0 ? -1 : lastPlayerId;
            }
        }
    
        private GameObject CreateCube(string objectName, Vector3 position, Vector3 scale, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = objectName;
            cube.transform.SetParent(_roundRoot, true);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;

            return cube;
        }

        private void CreateFlatSprite(Transform parent, Sprite sprite, float size, int sortingOrder)
        {
            GameObject visual = new GameObject("Sprite Visual");

            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = new Vector3(0f, size * 0.5f, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * size;

            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;

            visual.AddComponent<SpriteBillboard>();
        }

        private void CreateMaterials()
        {
            _floorMaterial = MakeMaterial("Floor", new Color(0.18f, 0.20f, 0.24f));
            _hardWallMaterial = MakeMaterial("Wall", new Color(0.23f, 0.27f, 0.34f));
            _softWallMaterial = MakeMaterial("Destructible Object", new Color(0.55f, 0.31f, 0.13f));
            _explosionMaterial = MakeMaterial("Explosion", new Color(1f, 0.38f, 0.04f), true);
        }

        private Material MakeMaterial(string materialName, Color color, bool emission = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader == null)
                shader = Shader.Find("Unlit/Color");

            Material material = new Material(shader);
            material.name = materialName;
            material.color = color;
        
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor(EmissionColor, color * 1.5f);
            }
            return material;
        }
    
        public int WinnerPlayerId => _winnerPlayerId.Value;

        public string GetRoundResult()
        {
            if (_winnerPlayerId.Value == -1)
                return "DRAW!";

            return $"PLAYER {_winnerPlayerId.Value} WINS!";
        }

        public void RequestRestart()
        {
            if (!IsSpawned || !IsServer || restartInProgress)
                return;

            RestartRoundServer();
        }
    
        private void CreateSprites()
        {
            if (playerOneSprite == null) playerOneSprite = CreatePlayerSprite(new Color(0.12f, 0.65f, 1f));

            if (playerTwoSprite == null) playerTwoSprite = CreatePlayerSprite(new Color(1f, 0.20f, 0.22f));

            if (playerThreeSprite == null) playerThreeSprite = CreatePlayerSprite(new Color(0.2f, 0.85f, 0.35f));

            if (playerFourSprite == null) playerFourSprite = CreatePlayerSprite(new Color(1f, 0.8f, 0.15f));

            if (bombSprite == null)
                bombSprite = CreateBombSprite();
        }

        private Sprite CreatePlayerSprite(Color bodyColor)
        {
            const int size = 64;

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;

            Color[] pixels = new Color[size * size];
            Color outline = new Color(0.04f, 0.05f, 0.08f);
            Color eyeColor = new Color(0.04f, 0.05f, 0.08f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 32;
                    float dy = y - 32;

                    float distance = dx * dx + dy * dy;

                    Color pixel = Color.clear;

                    if (distance <= 28 * 28)
                        pixel = outline;

                    if (distance <= 23 * 23)
                        pixel = bodyColor;
                
                    if (InsideCircle(x, y, 23, 39, 4) || InsideCircle(x, y, 41, 39, 4))
                        pixel = Color.white;

                    if (InsideCircle(x, y, 23, 39, 2) || InsideCircle(x, y, 41, 39, 2))
                        pixel = eyeColor;
                
                    pixels[y * size + x] = pixel;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);

            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64);
        }

        private Sprite CreateBombSprite()
        {
            const int size = 64;
        
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
        
            Color[] pixels = new Color[size * size];
            Color outline = new Color(0.025f, 0.03f, 0.045f);
            Color bombBody = new Color(0.12f, 0.14f, 0.18f);
            Color highlight = new Color(0.42f, 0.45f, 0.5f);
            Color fuse = new Color(0.75f, 0.43f, 0.13f);
            Color flame = new Color(1f, 0.35f, 0.02f);
            Color flameCenter = new Color(1f, 0.85f, 0.1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 30;
                    float dy = y - 29;
                    float distance = dx * dx + dy * dy;
                    Color pixel = Color.clear;

                    if (distance <= 27 * 27)
                        pixel = outline;

                    if (distance <= 23 * 23)
                        pixel = bombBody;

                    if (InsideCircle(x, y, 23, 40, 5))
                        pixel = highlight;

                    if (x >= 39 && x <= 49 && Mathf.Abs(y - (x + 8)) <= 1.5f)
                        pixel = fuse;

                    if (InsideCircle(x, y, 50, 57, 7))
                        pixel = flame;

                    if (InsideCircle(x, y, 50, 57, 3))
                        pixel = flameCenter;
                
                    pixels[y * size + x] = pixel;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);

            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64);
        }

        private bool InsideCircle(int x, int y, int centerX, int centerY, int radius)
        {
            int dx = x - centerX;
            int dy = y - centerY;
            return dx * dx + dy * dy <= radius * radius;
        }

        private void CreateLighting()
        {
            Light sceneLight = FindFirstObjectByType<Light>();

            if (sceneLight == null)
            {
                GameObject lightObject = new GameObject("Directional Light");
                sceneLight = lightObject.AddComponent<Light>();
                sceneLight.type = LightType.Directional;
                sceneLight.intensity = 1.2f;
                lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
        }

        private void PositionCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                cam = cameraObject.AddComponent<Camera>();
            }

            Vector3 center = new Vector3((arenaWidth - 1) * cellSize / 2f, 0.25f, (arenaHeight - 1) * cellSize / 2f);

            cam.orthographic = false;
            cam.fieldOfView = 50f;

            float fovRadians = cam.fieldOfView * Mathf.Deg2Rad;
            float distanceByHeight = arenaHeight * cellSize / (2f * Mathf.Tan(fovRadians / 2f));
            float distanceByWidth = arenaWidth * cellSize / (2f * Mathf.Tan(fovRadians / 2f) * Mathf.Max(cam.aspect, 0.1f));
            float distance = Mathf.Max(distanceByHeight, distanceByWidth) * 1.2f;

            Vector3 cameraDirection = new Vector3(0f, 1.20f, -1f).normalized;
            Vector3 cameraPosition = center + cameraDirection * distance;

            cam.transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(center - cameraPosition, Vector3.up));
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = distance * 4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.065f, 0.09f);
        }
    }
}