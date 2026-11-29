using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class BombermanGame : NetworkBehaviour
{
    [Header("Arena")]
    [Min(9)] public int arenaWidth = 13;
    [Min(9)] public int arenaHeight = 11;
    public float cellSize = 1f;
    [Range(0f, 1f)] public float softWallChance = 0.58f;

    [Header("Bomb Settings")]
    public float bombFuse = 2.5f;
    public int explosionRange = 2;
    public float explosionDuration = 0.3f;
    public int bombsPerPlayer = 1;
    
    [Header("3D Model Prefabs")]
    public GameObject arenaFloorPrefab;
    public GameObject floorTilePrefab;

    public GameObject hardWallPrefab;
    public GameObject softWallPrefab;

    public GameObject explosionPrefab;
    
    [Header("Network Prefabs")]
    public GameObject networkPlayerPrefab;
    public GameObject networkBombPrefab;

    [Header("Fallback Player Sprites")]
    public Sprite playerOneSprite;
    public Sprite playerTwoSprite;
    public Sprite playerThreeSprite;
    public Sprite playerFourSprite;
    
    [Header("Player Animations")]
    public BombermanPlayerAnimationSet[] playerAnimationSets =
    {
        new BombermanPlayerAnimationSet(),
        new BombermanPlayerAnimationSet(),
        new BombermanPlayerAnimationSet(),
        new BombermanPlayerAnimationSet()
    };

    [Min(1f)]
    public float playerAnimationFPS = 8f;

    public float PlayerAnimationFPS =>
        Mathf.Max(1f, playerAnimationFPS);
    
    public Sprite bombSprite;
    
    
    private enum TileType
    {
        Empty,
        HardWall,
        SoftWall
    }
    
    private TileType[,] tiles;
    private GameObject[,] tileObjects;

    private readonly Dictionary<Vector2Int, BombermanBomb> activeBombs = new();
    private readonly List<BombermanPlayer> players = new();

    private Transform roundRoot;

    private Material floorMaterial;
    private Material hardWallMaterial;
    private Material softWallMaterial;
    private Material explosionMaterial;
    
    private readonly NetworkVariable<int> arenaSeed =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> roundOverState =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<int> winnerPlayerId =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private System.Random mapRandom;

    private bool arenaInitialized;

    public bool IsRoundOver => roundOverState.Value;
    
    public float CellSize => cellSize;
    
    
    private void Update()
    {
        
        // Only the host can restart the round.
        if (IsSpawned && IsServer &&
            IsRoundOver && Input.GetKeyDown(KeyCode.R))
        {
            RestartRoundServer();
        }
    }
    
    private void LogNetworkPrefabHash(
        GameObject prefab,
        string prefabName)
    {
        if (prefab == null)
        {
            Debug.LogError(
                $"[NETWORK] {prefabName} is missing!"
            );

            return;
        }

        NetworkObject networkObject =
            prefab.GetComponent<NetworkObject>();

        if (networkObject == null)
        {
            Debug.LogError(
                $"[NETWORK] {prefabName} has no NetworkObject!"
            );

            return;
        }

        //Debug.Log(
        //    $"[NETWORK] {prefabName} Hash: " +
        //    networkObject.GlobalObjectIdHash
        //);
    }
    
    private void RestartRoundServer()
    {
        if (!IsServer)
            return;

        foreach (BombermanBomb bomb in
                 new List<BombermanBomb>(activeBombs.Values))
        {
            if (bomb != null && bomb.IsSpawned)
                bomb.NetworkObject.Despawn(true);
        }

        foreach (BombermanPlayer player in
                 new List<BombermanPlayer>(players))
        {
            if (player != null && player.IsSpawned)
                player.NetworkObject.Despawn(true);
        }

        activeBombs.Clear();
        players.Clear();

        arenaInitialized = false;

        roundOverState.Value = false;
        winnerPlayerId.Value = 0;

        int newSeed = Random.Range(1, int.MaxValue);

        if (newSeed == arenaSeed.Value)
            newSeed++;

        arenaSeed.Value = newSeed;

        if (!arenaInitialized)
            InitializeRound(newSeed);

        SpawnPlayers();
    }
    
    public override void OnNetworkSpawn()
    {
        CreateMaterials();
        CreateSprites();
        CreateLighting();

        arenaSeed.OnValueChanged += OnArenaSeedChanged;

        if (IsServer)
        {
            roundOverState.Value = false;
            winnerPlayerId.Value = 0;

            int seed = Random.Range(1, int.MaxValue);

            arenaSeed.Value = seed;

            if (!arenaInitialized)
                InitializeRound(seed);

            SpawnPlayers();
        }
        else if (arenaSeed.Value != 0)
        {
            InitializeRound(arenaSeed.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        arenaSeed.OnValueChanged -= OnArenaSeedChanged;
    }

    private void OnArenaSeedChanged(int oldValue, int newValue)
    {
        if (newValue > 0)
            InitializeRound(newValue);
    }

    private void InitializeRound(int seed)
    {
        if (roundRoot != null)
            Destroy(roundRoot.gameObject);

        activeBombs.Clear();
        players.Clear();

        arenaWidth = Mathf.Max(9, arenaWidth);
        arenaHeight = Mathf.Max(9, arenaHeight);

        if (arenaWidth % 2 == 0)
            arenaWidth++;

        if (arenaHeight % 2 == 0)
            arenaHeight++;

        tiles = new TileType[arenaWidth, arenaHeight];
        tileObjects = new GameObject[arenaWidth, arenaHeight];

        roundRoot = new GameObject("Generated Arena").transform;
        roundRoot.SetParent(transform, false);

        mapRandom = new System.Random(seed);

        BuildArena();
        PositionCamera();

        arenaInitialized = true;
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

    public Sprite GetPlayerAnimationFrame(
        int slot,
        BombermanFacingDirection direction,
        int frameIndex)
    {
        if (playerAnimationSets != null &&
            slot >= 0 &&
            slot < playerAnimationSets.Length &&
            playerAnimationSets[slot] != null)
        {
            Sprite animatedSprite =
                playerAnimationSets[slot].GetFrame(
                    direction,
                    frameIndex
                );

            if (animatedSprite != null)
                return animatedSprite;
        }

        return GetPlayerSprite(slot);
    }

    public Sprite GetBombSprite()
    {
        return bombSprite;
    }
    
    // --------------------------------------------------
    // ROUND MANAGEMENT
    // --------------------------------------------------
    
    // --------------------------------------------------
    // ARENA GENERATION
    // --------------------------------------------------

    private void BuildArena()
    {
        // Create the floor.
        if (arenaFloorPrefab != null)
        {
            Vector3 floorPosition = new Vector3(
                (arenaWidth - 1) * cellSize / 2f,
                0f,
                (arenaHeight - 1) * cellSize / 2f
            );

            CreatePrefabInstance(
                arenaFloorPrefab,
                "Arena Floor",
                new Vector3(floorPosition.x,-2f,floorPosition.z)
            );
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
        Vector2Int p2 = new Vector2Int(
            arenaWidth - 2,
            arenaHeight - 2
        );

        MarkSafeSpawnArea(safeCells, p1, 1);
        MarkSafeSpawnArea(safeCells, p2, -1);

        for (int x = 0; x < arenaWidth; x++)
        {
            for (int z = 0; z < arenaHeight; z++)
            {
                Vector2Int cell = new Vector2Int(x, z);

                bool border =
                    x == 0 ||
                    z == 0 ||
                    x == arenaWidth - 1 ||
                    z == arenaHeight - 1;

                bool pillar = x % 2 == 0 && z % 2 == 0;

                if (border || pillar)
                {
                    tiles[x, z] = TileType.HardWall;

                    tileObjects[x, z] = CreateBlock(
                        "Indestructible Wall",
                        cell,
                        hardWallPrefab,
                        hardWallMaterial
                    );
                }
                else if (!safeCells[x, z] &&
                         mapRandom.NextDouble() < softWallChance)
                {
                    tiles[x, z] = TileType.SoftWall;

                    tileObjects[x, z] = CreateBlock(
                        "Destructible Crate",
                        cell,
                        softWallPrefab,
                        softWallMaterial
                    );
                }
                else
                {
                    tiles[x, z] = TileType.Empty;
                }
            }
        }
    }

    private void MarkSafeSpawnArea(
        bool[,] safeCells,
        Vector2Int spawn,
        int direction)
    {
        MarkSafe(safeCells, spawn);

        MarkSafe(safeCells,
            spawn + new Vector2Int(direction, 0));

        MarkSafe(safeCells,
            spawn + new Vector2Int(0, direction));

        MarkSafe(safeCells,
            spawn + new Vector2Int(direction, direction));
    }

    private void MarkSafe(bool[,] safeCells, Vector2Int cell)
    {
        if (cell.x >= 0 && cell.x < arenaWidth &&
            cell.y >= 0 && cell.y < arenaHeight)
        {
            safeCells[cell.x, cell.y] = true;
        }
    }

    private GameObject CreateFloorTile(Vector2Int cell)
    {
        Vector3 position = new Vector3(
            cell.x * cellSize,
            0f,
            cell.y * cellSize
        );

        if (floorTilePrefab != null)
        {
            return CreatePrefabInstance(
                floorTilePrefab,
                "Floor Tile",
                position
            );
        }

        // Fallback if no custom model is assigned.
        position.y = -0.1f * cellSize;

        return CreateCube(
            "Floor Tile",
            position,
            new Vector3(cellSize, 0.2f * cellSize, cellSize),
            floorMaterial
        );
    }

    private GameObject CreateBlock(
        string blockName,
        Vector2Int cell,
        GameObject modelPrefab,
        Material fallbackMaterial)
    {
        Vector3 position = new Vector3(
            cell.x * cellSize,
            0f,
            cell.y * cellSize
        );

        if (modelPrefab != null)
        {
            return CreatePrefabInstance(
                modelPrefab,
                blockName,
                position
            );
        }

        // Fallback cube.
        position.y = 0.45f * cellSize;

        return CreateCube(
            blockName,
            position,
            new Vector3(
                0.94f * cellSize,
                0.9f * cellSize,
                0.94f * cellSize
            ),
            fallbackMaterial
        );
    }

    private GameObject CreatePrefabInstance(
        GameObject prefab,
        string objectName,
        Vector3 position)
    {
        GameObject instance = Instantiate(
            prefab,
            position,
            prefab.transform.rotation,
            roundRoot
        );

        instance.name = objectName;

        return instance;
    }

    // --------------------------------------------------
    // PLAYER SPAWNING
    // --------------------------------------------------

    
    private void SpawnPlayers()
    {
        
        LogNetworkPrefabHash(
            networkPlayerPrefab,
            "PlayerPrefab"
        );

        LogNetworkPrefabHash(
            networkBombPrefab,
            "BombPrefab"
        );
        
        if (!IsServer)
            return;

        if (networkPlayerPrefab == null)
        {
            Debug.LogError(
                "[BombermanGame] Network Player Prefab is missing!"
            );
            return;
        }

        List<ulong> clientIds =
            new List<ulong>(NetworkManager.Singleton.ConnectedClientsIds);

        clientIds.Sort();

        int playerCount = Mathf.Min(clientIds.Count, 2);

        if (playerCount < 2)
        {
            Debug.LogWarning(
                "[BombermanGame] Starting with fewer than two players."
            );
        }

        for (int i = 0; i < playerCount; i++)
        {
            Vector2Int spawn = i == 0
                ? new Vector2Int(1, 1)
                : new Vector2Int(arenaWidth - 2, arenaHeight - 2);

            GameObject playerObject = Instantiate(
                networkPlayerPrefab,
                CellToWorld(spawn),
                Quaternion.identity
            );

            NetworkObject networkObject =
                playerObject.GetComponent<NetworkObject>();

            BombermanPlayer player =
                playerObject.GetComponent<BombermanPlayer>();

            if (networkObject == null || player == null)
            {
                Debug.LogError(
                    "[BombermanGame] Player prefab is missing required components!"
                );

                Destroy(playerObject);
                continue;
            }

            networkObject.SpawnWithOwnership(clientIds[i]);

            player.ServerInitialize(
                this,
                i,
                spawn
            );

            Debug.Log(
                $"Spawned Player {i + 1} for client {clientIds[i]}"
            );
        }
    }

    public void RegisterPlayer(BombermanPlayer player)
    {
        if (IsServer && player != null && !players.Contains(player))
            players.Add(player);
    }

    public void UnregisterPlayer(BombermanPlayer player)
    {
        if (IsServer && player != null)
            players.Remove(player);
    }

    
    
    
    // --------------------------------------------------
    // GRID
    // --------------------------------------------------

    public Vector3 CellToWorld(Vector2Int cell)
    {
        return new Vector3(
            cell.x * cellSize,
            0.035f,
            cell.y * cellSize
        );
    }

    public Vector2Int WorldToCell(Vector3 position)
    {
        return new Vector2Int(
            Mathf.RoundToInt(position.x / cellSize),
            Mathf.RoundToInt(position.z / cellSize)
        );
    }

    private bool IsInsideArena(Vector2Int cell)
    {
        return cell.x >= 0 &&
               cell.x < arenaWidth &&
               cell.y >= 0 &&
               cell.y < arenaHeight;
    }

    public bool CanEnterCell(Vector2Int cell)
    {
        if (!IsInsideArena(cell))
            return false;

        if (tiles[cell.x, cell.y] != TileType.Empty)
            return false;

        if (activeBombs.ContainsKey(cell))
            return false;

        return true;
    }

    // --------------------------------------------------
    // BOMB MANAGEMENT
    // --------------------------------------------------

    
    public bool TryPlaceBomb(
        BombermanPlayer owner,
        Vector2Int cell)
    {
        if (!IsServer || IsRoundOver)
            return false;

        if (owner == null || !owner.IsAlive)
            return false;

        if (!IsInsideArena(cell))
            return false;

        if (tiles[cell.x, cell.y] != TileType.Empty)
            return false;

        if (activeBombs.ContainsKey(cell))
            return false;

        int ownedBombs = 0;

        foreach (BombermanBomb bomb in activeBombs.Values)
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

        GameObject bombObject = Instantiate(
            networkBombPrefab,
            CellToWorld(cell),
            Quaternion.identity
        );

        BombermanBomb newBomb =
            bombObject.GetComponent<BombermanBomb>();

        NetworkObject networkObject =
            bombObject.GetComponent<NetworkObject>();

        if (newBomb == null || networkObject == null)
        {
            Debug.LogError("Invalid Network Bomb Prefab!");

            Destroy(bombObject);
            return false;
        }

        newBomb.ServerInitialize(
            this,
            owner,
            cell,
            bombFuse,
            explosionRange
        );

        networkObject.Spawn();

        activeBombs.Add(cell, newBomb);

        return true;
    }
    
    
public void ExplodeBomb(BombermanBomb bomb)
{
    if (!IsServer || bomb == null ||
        bomb.HasExploded || roundRoot == null)
        return;

    bomb.MarkExploded();

    if (activeBombs.TryGetValue(
        bomb.Cell,
        out BombermanBomb registeredBomb))
    {
        if (registeredBomb == bomb)
            activeBombs.Remove(bomb.Cell);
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

            TileType tile = tiles[cell.x, cell.y];

            if (tile == TileType.HardWall)
                break;

            AddBlastCell(cell, blastCells);

            if (tile == TileType.SoftWall)
            {
                if (tileObjects[cell.x, cell.y] != null)
                {
                    Destroy(tileObjects[cell.x, cell.y]);
                    tileObjects[cell.x, cell.y] = null;
                }

                tiles[cell.x, cell.y] = TileType.Empty;

                destroyedCellIds.Add(EncodeCell(cell));

                break;
            }

            // Chain reactions.
            if (activeBombs.TryGetValue(
                cell,
                out BombermanBomb chainBomb))
            {
                if (chainBomb != null &&
                    !chainBomb.HasExploded)
                {
                    ExplodeBomb(chainBomb);
                }
            }
        }
    }

    // Server checks player damage.
    foreach (BombermanPlayer player in players)
    {
        if (player == null || !player.IsAlive)
            continue;

        Vector2Int playerCell = player.GetOccupiedCell();

        if (blastCells.Contains(playerCell))
            player.Die();
    }

    // Convert affected cells into network-friendly integers.
    int[] blastIds = new int[blastCells.Count];

    int index = 0;

    foreach (Vector2Int cell in blastCells)
    {
        blastIds[index++] = EncodeCell(cell);
    }

    ApplyExplosionClientRpc(
        blastIds,
        destroyedCellIds.ToArray()
    );

    if (bomb.NetworkObject != null &&
        bomb.NetworkObject.IsSpawned)
    {
        bomb.NetworkObject.Despawn(true);
    }
}

private int EncodeCell(Vector2Int cell)
{
    return cell.y * arenaWidth + cell.x;
}

private Vector2Int DecodeCell(int value)
{
    return new Vector2Int(
        value % arenaWidth,
        value / arenaWidth
    );
}

[ClientRpc]
private void ApplyExplosionClientRpc(
    int[] blastIds,
    int[] destroyedIds)
{
    // Host already applied this explosion locally.
    if (IsServer)
        return;

    // Destroy the same crates on the client.
    foreach (int id in destroyedIds)
    {
        Vector2Int cell = DecodeCell(id);

        if (!IsInsideArena(cell))
            continue;

        if (tileObjects[cell.x, cell.y] != null)
        {
            Destroy(tileObjects[cell.x, cell.y]);
            tileObjects[cell.x, cell.y] = null;
        }

        tiles[cell.x, cell.y] = TileType.Empty;
    }

    // Display the same explosion on the client.
    foreach (int id in blastIds)
    {
        CreateExplosionVisual(DecodeCell(id));
    }
}


    private void AddBlastCell(
        Vector2Int cell,
        HashSet<Vector2Int> blastCells)
    {
        if (!blastCells.Add(cell))
            return;

        CreateExplosionVisual(cell);
    }

    private void CreateExplosionVisual(Vector2Int cell)
    {
        Vector3 position = new Vector3(
            cell.x * cellSize,
            0.05f,
            cell.y * cellSize
        );

        GameObject visual;

        if (explosionPrefab != null)
        {
            visual = CreatePrefabInstance(
                explosionPrefab,
                "Explosion",
                position
            );
        }
        else
        {
            visual = CreateCube(
                "Explosion",
                position,
                new Vector3(
                    cellSize * 0.82f,
                    0.16f,
                    cellSize * 0.82f
                ),
                explosionMaterial
            );
        }

        StartCoroutine(
            DestroyAfter(visual, explosionDuration)
        );
    }
    
    private IEnumerator DestroyAfter(
        GameObject target,
        float delay)
    {
        yield return new WaitForSeconds(delay);

        if (target != null)
            Destroy(target);
    }

    // --------------------------------------------------
    // PLAYER DEATH / ROUND END
    // --------------------------------------------------

    public void OnPlayerDied(BombermanPlayer player)
    {
        if (!IsServer || IsRoundOver)
            return;

        int alivePlayers = 0;
        int lastPlayerId = -1;

        foreach (BombermanPlayer currentPlayer in players)
        {
            if (currentPlayer != null && currentPlayer.IsAlive)
            {
                alivePlayers++;
                lastPlayerId = currentPlayer.PlayerId;
            }
        }

        if (alivePlayers <= 1)
        {
            roundOverState.Value = true;

            winnerPlayerId.Value =
                alivePlayers == 0 ? -1 : lastPlayerId;
        }
    }

    // --------------------------------------------------
    // 3D OBJECT CREATION
    // --------------------------------------------------

    private GameObject CreateCube(
        string objectName,
        Vector3 position,
        Vector3 scale,
        Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(
            PrimitiveType.Cube
        );

        cube.name = objectName;
        cube.transform.SetParent(roundRoot, true);
        cube.transform.position = position;
        cube.transform.localScale = scale;

        cube.GetComponent<Renderer>().sharedMaterial = material;

        return cube;
    }

    private void CreateFlatSprite(
        Transform parent,
        Sprite sprite,
        float size,
        int sortingOrder)
    {
        GameObject visual = new GameObject("Sprite Visual");

        visual.transform.SetParent(parent, false);

        // Stand upright above the ground.
        visual.transform.localPosition =
            new Vector3(0f, size * 0.5f, 0f);

        visual.transform.localRotation = Quaternion.identity;

        visual.transform.localScale =
            Vector3.one * size;

        SpriteRenderer renderer =
            visual.AddComponent<SpriteRenderer>();

        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;

        visual.AddComponent<SpriteBillboard>();
    }

    // --------------------------------------------------
    // MATERIALS
    // --------------------------------------------------

    private void CreateMaterials()
    {
        floorMaterial = MakeMaterial(
            "Arena Floor",
            new Color(0.18f, 0.20f, 0.24f)
        );

        hardWallMaterial = MakeMaterial(
            "Hard Wall",
            new Color(0.23f, 0.27f, 0.34f)
        );

        softWallMaterial = MakeMaterial(
            "Destructible Crate",
            new Color(0.55f, 0.31f, 0.13f)
        );

        explosionMaterial = MakeMaterial(
            "Explosion",
            new Color(1f, 0.38f, 0.04f),
            true
        );
    }

    private Material MakeMaterial(
        string materialName,
        Color color,
        bool emission = false)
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
            material.SetColor("_EmissionColor", color * 1.5f);
        }

        return material;
    }

    // --------------------------------------------------
    // PROCEDURAL 2D SPRITES
    // --------------------------------------------------

    public int WinnerPlayerId => winnerPlayerId.Value;

    public string GetRoundResult()
    {
        if (winnerPlayerId.Value == -1)
            return "DRAW!";

        return $"PLAYER {winnerPlayerId.Value} WINS!";
    }

    public void RequestRestart()
    {
        if (!IsSpawned || !IsServer || !IsRoundOver)
            return;

        RestartRoundServer();
    }
    
    
    private void CreateSprites()
    {
        if (playerOneSprite == null)
            playerOneSprite = CreatePlayerSprite(
                new Color(0.12f, 0.65f, 1f)
            );

        if (playerTwoSprite == null)
            playerTwoSprite = CreatePlayerSprite(
                new Color(1f, 0.20f, 0.22f)
            );

        if (playerThreeSprite == null)
            playerThreeSprite = CreatePlayerSprite(
                new Color(0.2f, 0.85f, 0.35f)
            );

        if (playerFourSprite == null)
            playerFourSprite = CreatePlayerSprite(
                new Color(1f, 0.8f, 0.15f)
            );

        if (bombSprite == null)
            bombSprite = CreateBombSprite();
    }

    private Sprite CreatePlayerSprite(Color bodyColor)
    {
        const int size = 64;

        Texture2D texture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false
        );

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

                // Eyes.
                if (InsideCircle(x, y, 23, 39, 4) ||
                    InsideCircle(x, y, 41, 39, 4))
                {
                    pixel = Color.white;
                }

                if (InsideCircle(x, y, 23, 39, 2) ||
                    InsideCircle(x, y, 41, 39, 2))
                {
                    pixel = eyeColor;
                }

                pixels[y * size + x] = pixel;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);

        return Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            64
        );
    }

    private Sprite CreateBombSprite()
    {
        const int size = 64;

        Texture2D texture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false
        );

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

                // Fuse.
                if (x >= 39 && x <= 49 &&
                    Mathf.Abs(y - (x + 8)) <= 1.5f)
                {
                    pixel = fuse;
                }

                // Fuse flame.
                if (InsideCircle(x, y, 50, 57, 7))
                    pixel = flame;

                if (InsideCircle(x, y, 50, 57, 3))
                    pixel = flameCenter;

                pixels[y * size + x] = pixel;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);

        return Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            64
        );
    }

    private bool InsideCircle(
        int x,
        int y,
        int centerX,
        int centerY,
        int radius)
    {
        int dx = x - centerX;
        int dy = y - centerY;

        return dx * dx + dy * dy <= radius * radius;
    }

    // --------------------------------------------------
    // CAMERA AND LIGHTING
    // --------------------------------------------------

    private void CreateLighting()
    {
        Light sceneLight = FindFirstObjectByType<Light>();

        if (sceneLight == null)
        {
            GameObject lightObject = new GameObject("Directional Light");

            sceneLight = lightObject.AddComponent<Light>();
            sceneLight.type = LightType.Directional;
            sceneLight.intensity = 1.2f;

            lightObject.transform.rotation =
                Quaternion.Euler(50f, -30f, 0f);
        }
    }

    private void PositionCamera()
    {
        Camera cam = Camera.main;

        if (cam == null)
        {
            GameObject cameraObject =
                new GameObject("Main Camera");

            cameraObject.tag = "MainCamera";

            cam = cameraObject.AddComponent<Camera>();
        }

        Vector3 center = new Vector3(
            (arenaWidth - 1) * cellSize / 2f,
            0.35f,
            (arenaHeight - 1) * cellSize / 2f
        );

        cam.orthographic = false;
        cam.fieldOfView = 50f;

        float fovRadians =
            cam.fieldOfView * Mathf.Deg2Rad;

        float distanceByHeight =
            arenaHeight * cellSize /
            (2f * Mathf.Tan(fovRadians / 2f));

        float distanceByWidth =
            arenaWidth * cellSize /
            (2f * Mathf.Tan(fovRadians / 2f) *
             Mathf.Max(cam.aspect, 0.1f));

        float distance =
            Mathf.Max(distanceByHeight, distanceByWidth) * 1.2f;

        Vector3 cameraDirection =
            new Vector3(0f, 0.9f, -1f).normalized;

        Vector3 cameraPosition =
            center + cameraDirection * distance;

        cam.transform.SetPositionAndRotation(
            cameraPosition,
            Quaternion.LookRotation(
                center - cameraPosition,
                Vector3.up
            )
        );

        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = distance * 4f;

        cam.clearFlags = CameraClearFlags.SolidColor;

        cam.backgroundColor =
            new Color(0.055f, 0.065f, 0.09f);
    }
    
    // --------------------------------------------------
    // SIMPLE HUD
    // --------------------------------------------------

    private void OnGUI()
    {
        GUI.Box(
            new Rect(12, 12, 390, 112),
            "BOMB IT"
        );

        GUI.Label(
            new Rect(25, 42, 360, 20),
            "MOVEMENT: WASD"
        );

        GUI.Label(
            new Rect(25, 64, 360, 20),
            "PLACE BOMB: SPACE"
        );

        if (IsRoundOver)
        {
            string result = winnerPlayerId.Value == -1
                ? "DRAW!"
                : $"PLAYER {winnerPlayerId.Value} WINS!";

            string restartMessage = IsServer
                ? "\nPress R to play again."
                : "\nWaiting for host to restart.";

            GUI.Box(
                new Rect(12, 135, 390, 65),
                result + restartMessage
            );
        }
    }
}