using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Tilemaps;

namespace TurnRPG.Network
{
    public class ProceduralWorldTilemap : MonoBehaviour
    {
        public static ProceduralWorldTilemap Instance { get; private set; }

        [System.Serializable]
        private struct NodeFootprintDebugColor
        {
            public NodeType nodeType;
            public Color color;
        }

        private enum TerrainLayerMode
        {
            Patch,
            MountainProgression
        }

        [Header("Tilemaps")]
        [SerializeField] private Tilemap groundTilemap;
        [SerializeField] private Tilemap waterUnderCoastTilemap;
        [SerializeField] private Tilemap upperTerrainTilemap;
        [SerializeField] private Tilemap cliffTilemap;
        [SerializeField] private Tilemap eventTilemap;
        [SerializeField] private Tilemap decorationTilemap;

        [Header("Rule Terrain Tiles")]
        [FormerlySerializedAs("firstFloorRuleTile")]
        [SerializeField] private TileBase terrainRuleTile;
        [SerializeField] private TileBase upperTerrainRuleTile;
        [SerializeField] private TileBase thirdFloorTerrainRuleTile;
        [SerializeField] private TileBase cliffRuleTile;
        [Header("Cliff Shape Tiles")]
        [SerializeField] private TileBase cliffFrontSingleTile;
        [SerializeField] private TileBase cliffFrontLeftEndTile;
        [SerializeField] private TileBase cliffFrontCenterTile;
        [SerializeField] private TileBase cliffFrontRightEndTile;
        [SerializeField] private TileBase cliffFrontLeftCornerTile;
        [SerializeField] private TileBase cliffFrontRightCornerTile;
        [SerializeField, HideInInspector] private TileBase stairTile;

        [Header("Stair Tiles")]
        [SerializeField] private TileBase leftStairUpperTile;
        [SerializeField] private TileBase leftStairLowerTile;
        [SerializeField] private TileBase rightStairUpperTile;
        [SerializeField] private TileBase rightStairLowerTile;

        [Header("Third Floor Stair Tiles")]
        [SerializeField] private TileBase thirdFloorLeftStairUpperTile;
        [SerializeField] private TileBase thirdFloorLeftStairLowerTile;
        [SerializeField] private TileBase thirdFloorRightStairUpperTile;
        [SerializeField] private TileBase thirdFloorRightStairLowerTile;

        [Header("Water Under Coast")]
        [SerializeField] private TileBase waterUnderCoastTile;
        [SerializeField] private bool autoCreateWaterUnderCoastTilemap = true;
        [SerializeField] private int waterUnderCoastSortingOrderOffset = -1;
        [SerializeField] private bool autoCreateLayeredTerrainTilemaps = true;
        [SerializeField] private int upperTerrainSortingOrderOffset = 1;
        [SerializeField] private int cliffSortingOrderOffset = 2;
        [SerializeField] private int eventTileSortingOrderOffset = 3;

        [Header("Coast Decorations")]
        [SerializeField] private TileBase[] bottomRockTiles;
        [SerializeField, Range(0f, 1f)] private float bottomRockChance = 0.55f;

        [Header("Land Decorations")]
        [SerializeField] private GameObject[] landDecorationPrefabs;
        [SerializeField] private Transform landDecorationRoot;
        [SerializeField, Range(0f, 1f)] private float landDecorationChance = 0.08f;
        [SerializeField] private int landDecorationNodeSafeRadius = 1;
        [SerializeField] private bool landDecorationsOnlyInside = true;
        [SerializeField] private int landDecorationSortingBaseOrder = 10000;
        [SerializeField] private int landDecorationSortingOrderPerCell = 10;

        [Header("Water Decorations")]
        [SerializeField] private GameObject[] waterDecorationPrefabs;
        [SerializeField] private Transform waterDecorationRoot;
        [SerializeField, Range(0f, 1f)] private float waterDecorationChance = 0.06f;
        [SerializeField] private bool waterDecorationsOnlyNearCoast = true;
        [SerializeField] private int waterDecorationSortingBaseOrder = 9000;
        [SerializeField] private int waterDecorationSortingOrderPerCell = 10;

        [Header("Spawners")]
        [SerializeField] private MapMonsterSpawner monsterSpawner;

        [SerializeField, HideInInspector] private GameObject[] monsterPrefabs;
        [SerializeField, HideInInspector] private EnemyDataSO[] monsterEncounterEnemies;
        [SerializeField, HideInInspector] private Transform monsterRoot;
        [SerializeField, HideInInspector] private int monsterCount = 8;
        [SerializeField, HideInInspector] private int monsterNodeSafeRadius = 2;
        [SerializeField, HideInInspector] private int monsterSpacing = 4;
        [SerializeField, HideInInspector] private bool monstersOnlyInside = true;

        [Header("Event Tiles")]
        [SerializeField] private TileBase startTile;
        [SerializeField] private TileBase battleTile;
        [SerializeField] private TileBase restTile;
        [SerializeField] private TileBase upgradeTile;
        [SerializeField] private TileBase bossTile;
        [SerializeField] private TileBase eventTile;

        [Header("Generation")]
        [SerializeField] private int pathBrushRadius = 2;

        [Header("Blocked Holes")]
        [SerializeField] private int blockedHoleCount = 7;
        [SerializeField] private int blockedHoleMinRadius = 1;
        [SerializeField] private int blockedHoleMaxRadius = 2;
        [SerializeField] private int blockedHoleNodeSafeRadius = 3;
        [SerializeField] private float blockedHoleNoiseStrength = 0.35f;
        [SerializeField] private int elevatedPatchBlockedHoleSafeRadius = 2;

        [Header("Layered Terrain")]
        [SerializeField] private bool enableLayeredTerrain = true;
        [SerializeField] private TerrainLayerMode terrainLayerMode = TerrainLayerMode.MountainProgression;
        [SerializeField] private int elevatedPatchCount = 5;
        [SerializeField] private int elevatedPatchMinWidth = 4;
        [SerializeField] private int elevatedPatchMaxWidth = 7;
        [SerializeField] private int elevatedPatchMinHeight = 3;
        [SerializeField] private int elevatedPatchMaxHeight = 5;
        [SerializeField] private int maxTerrainHeight = 2;
        [SerializeField] private int elevatedPatchNodeSafeRadius = 3;
        [SerializeField, Range(0f, 1f)] private float secondFloorStartProgress = 0.35f;
        [SerializeField, Range(0f, 1f)] private float thirdFloorStartProgress = 0.68f;
        [SerializeField, Range(0.15f, 1f)] private float mountainWidthFalloff = 0.58f;
        [SerializeField, Range(0f, 1f)] private float mountainNoiseStrength = 0.18f;
        [SerializeField] private int mountainNodeSafeRadius = 2;
        [SerializeField] private int firstFloorHoleCount = 4;
        [SerializeField] private int secondFloorHoleCount = 2;
        [SerializeField] private int thirdFloorHoleCount = 1;
        [SerializeField] private int layeredHoleMinRadius = 1;
        [SerializeField] private int layeredHoleMaxRadius = 2;
        [SerializeField] private int layeredHoleSafeRadius = 2;
        [SerializeField] private TileBase[] cliffTiles;

        [Header("Debug")]
        [SerializeField] private bool showNodeFootprintDebug;
        [SerializeField] private NodeFootprintDebugColor[] nodeFootprintDebugColors =
        {
            new NodeFootprintDebugColor { nodeType = NodeType.Start, color = new Color(0.2f, 1f, 0.35f, 0.9f) },
            new NodeFootprintDebugColor { nodeType = NodeType.Battle, color = new Color(1f, 0.25f, 0.2f, 0.9f) },
            new NodeFootprintDebugColor { nodeType = NodeType.Rest, color = new Color(0.25f, 0.65f, 1f, 0.9f) },
            new NodeFootprintDebugColor { nodeType = NodeType.Upgrade, color = new Color(0.75f, 0.35f, 1f, 0.9f) },
            new NodeFootprintDebugColor { nodeType = NodeType.Boss, color = new Color(1f, 0.1f, 0.75f, 0.9f) },
            new NodeFootprintDebugColor { nodeType = NodeType.Event, color = new Color(1f, 0.85f, 0.15f, 0.9f) }
        };
        [SerializeField, Range(0.05f, 1f)] private float clearedNodeFootprintDebugAlpha = 0.25f;
        [SerializeField] private float nodeFootprintDebugLineWidth = 0.05f;
        [SerializeField] private float nodeFootprintDebugZOffset = -0.1f;

        private bool[,] landMap;
        private int[,] heightMap;
        private int width = MapGenerationSettings.Default.MapWidth;
        private int height = MapGenerationSettings.Default.MapHeight;
        private Vector2 landCenterNormalized = MapGenerationSettings.Default.LandCenterNormalized;
        private Vector2 landRadiusNormalized = MapGenerationSettings.Default.LandRadiusNormalized;
        private float landNoiseScale = MapGenerationSettings.Default.LandNoiseScale;
        private float landNoiseStrength = MapGenerationSettings.Default.LandNoiseStrength;
        private int lastGeneratedSeed;
        private HashSet<Vector2Int> protectedNodeCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> occupiedObjectCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> playerHideCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> rockBlockedCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> cliffBlockedCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> blockedHoleCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> stairCells = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, TileBase> stairTilesByCell = new Dictionary<Vector2Int, TileBase>();
        private readonly HashSet<Vector2Int> cliffCandidateCells = new HashSet<Vector2Int>();
        private readonly List<GameObject> spawnedLandDecorations = new List<GameObject>();
        private readonly List<GameObject> spawnedWaterDecorations = new List<GameObject>();
        private readonly List<LineRenderer> nodeFootprintDebugLines = new List<LineRenderer>();
        private Transform nodeFootprintDebugRoot;
        private bool lastShowNodeFootprintDebug;
        private TilemapRenderer waterUnderCoastTilemapRenderer;
        private TilemapRenderer upperTerrainTilemapRenderer;
        private TilemapRenderer cliffTilemapRenderer;
        private TilemapRenderer eventTilemapRenderer;

        public int Width => width;
        public int Height => height;
        public Vector3 CellSize => groundTilemap != null ? groundTilemap.cellSize : Vector3.one;

        public int GetTerrainTier(Vector2Int cell)
        {
            // heightMap은 0부터 시작하므로 인스펙터에서 쓰기 쉬운 1~3단계 티어로 변환한다.
            return Mathf.Clamp(GetTerrainHeight(cell.x, cell.y) + 1, 1, 3);
        }

        private void Awake()
        {
            Instance = this;
            EnsureMonsterSpawner();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                RefreshNodeFootprintDebug();
            }
        }

        private void EnsureMonsterSpawner()
        {
            if (monsterSpawner == null)
            {
                monsterSpawner = GetComponent<MapMonsterSpawner>();
            }

            if (monsterSpawner == null)
            {
                monsterSpawner = gameObject.AddComponent<MapMonsterSpawner>();
            }

            // 기존 씬에 저장된 몬스터 설정을 새 스포너로 넘겨 씬 파일 수정 없이 동작을 유지한다.
            monsterSpawner.BindWorld(this);
            monsterSpawner.ApplyLegacySettingsIfEmpty(
                monsterPrefabs,
                monsterEncounterEnemies,
                monsterRoot,
                monsterCount,
                monsterNodeSafeRadius,
                monsterSpacing,
                monstersOnlyInside);
        }

        private void OnEnable()
        {
            Subscribe();
            RequestGenerate();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ClearNodeFootprintDebug();
        }

        private void Update()
        {
            if (lastShowNodeFootprintDebug == showNodeFootprintDebug)
            {
                return;
            }

            lastShowNodeFootprintDebug = showNodeFootprintDebug;
            RefreshNodeFootprintDebug();
        }

        private void OnDrawGizmos()
        {
            if (!showNodeFootprintDebug)
            {
                return;
            }

            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.MapNodes == null || manager.MapNodes.Count == 0 || groundTilemap == null)
            {
                return;
            }

            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                DrawNodeFootprintGizmo(manager, manager.MapNodes[i]);
            }
        }

        public void RequestGenerate()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.MapSeed.Value == 0)
            {
                return;
            }

            Generate(manager.MapSeed.Value);
        }

        private void Subscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.MapStateChanged += RequestGenerate;
        }

        private void Unsubscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.MapStateChanged -= RequestGenerate;
        }

        private void Generate(int seed)
        {
            if (groundTilemap == null)
            {
                Debug.Log("[WorldTilemap] Ground Tilemap이 없어 맵 배경을 생성하지 못했습니다.");
                return;
            }

            lastGeneratedSeed = seed;
            ApplyMapGenerationSettings();
            System.Random random = new System.Random(seed);
            landMap = new bool[width, height];
            heightMap = new int[width, height];
            blockedHoleCells.Clear();
            protectedNodeCells = BuildProtectedNodeCellSet();

            BuildLargeLandMass();
            if (terrainLayerMode == TerrainLayerMode.MountainProgression)
            {
                EnsureNodeLand();
                BuildLayeredTerrain(random);
                CarveLayeredBlockedHoles(random);
                EnsureNodeLand();
                RebuildStairsForElevatedAreas();
            }
            else
            {
                CarveBlockedHoles(random);
                EnsureNodeLand();
                BuildLayeredTerrain(random);
            }

            PaintTilemaps(random);
            PaintEventTiles();
            monsterSpawner?.Spawn(random);
            RefreshNodeFootprintDebug();

            Debug.Log($"[WorldTilemap] 랜덤 월드 타일맵 생성 완료 - Seed: {lastGeneratedSeed}, Size: {width}x{height}");
        }

        private void ApplyMapGenerationSettings()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            MapGenerationSettings settings = manager != null ? manager.GetMapGenerationSettings() : MapGenerationSettings.Default;

            // 맵 크기와 랜드마스크는 노드 생성 기준과 같은 설정을 사용한다.
            width = Mathf.Max(5, settings.MapWidth);
            height = Mathf.Max(4, settings.MapHeight);
            landCenterNormalized = settings.LandCenterNormalized;
            landRadiusNormalized = settings.LandRadiusNormalized;
            landNoiseScale = settings.LandNoiseScale;
            landNoiseStrength = settings.LandNoiseStrength;
        }

        private void BuildLargeLandMass()
        {
            Vector2 center = new Vector2(width * landCenterNormalized.x, height * landCenterNormalized.y);
            float radiusX = width * landRadiusNormalized.x;
            float radiusY = height * landRadiusNormalized.y;
            float noiseOffset = GetMapNoiseOffset();

            for (int x = 1; x < width - 1; x++)
            {
                for (int y = 1; y < height - 1; y++)
                {
                    float normalizedX = (x - center.x) / radiusX;
                    float normalizedY = (y - center.y) / radiusY;
                    float ellipseDistance = normalizedX * normalizedX + normalizedY * normalizedY;
                    float noise = Mathf.PerlinNoise((x + noiseOffset) * landNoiseScale, (y + noiseOffset) * landNoiseScale);
                    float threshold = 1f + (noise - 0.5f) * landNoiseStrength;

                    if (ellipseDistance < threshold)
                    {
                        landMap[x, y] = true;
                    }
                }
            }

        }

        private void CarveBlockedHoles(System.Random random)
        {
            if (blockedHoleCount <= 0 || width <= 6 || height <= 6)
            {
                return;
            }

            int minRadius = Mathf.Max(1, blockedHoleMinRadius);
            int maxRadius = Mathf.Max(minRadius, blockedHoleMaxRadius);
            List<Vector2Int> protectedCells = GetProtectedNodeCells();
            int carvedCount = 0;

            // 우선 노드와 해안을 넉넉히 피하고, 부족하면 조건을 완화해 설정한 덩어리 수에 최대한 맞춘다.
            carvedCount += TryCarveBlockedHoles(random, protectedCells, minRadius, maxRadius, blockedHoleCount - carvedCount, blockedHoleNodeSafeRadius, true);
            carvedCount += TryCarveBlockedHoles(random, protectedCells, minRadius, maxRadius, blockedHoleCount - carvedCount, Mathf.Max(1, blockedHoleNodeSafeRadius / 2), true);
            carvedCount += TryCarveBlockedHoles(random, protectedCells, minRadius, minRadius, blockedHoleCount - carvedCount, 0, false);

            if (carvedCount < blockedHoleCount)
            {
                Debug.Log($"[WorldTilemap] 막힌 구멍 생성 수 부족 - Requested: {blockedHoleCount}, Created: {carvedCount}");
            }
        }

        private int TryCarveBlockedHoles(System.Random random, List<Vector2Int> protectedCells, int minRadius, int maxRadius, int targetCount, int nodeSafeRadius, bool requireInteriorPadding)
        {
            if (targetCount <= 0)
            {
                return 0;
            }

            List<Vector2Int> candidates = CollectBlockedHoleCandidates(protectedCells, minRadius, nodeSafeRadius, requireInteriorPadding);
            Shuffle(candidates, random);
            int carvedCount = 0;

            for (int i = 0; i < candidates.Count && carvedCount < targetCount; i++)
            {
                Vector2Int center = candidates[i];
                if (!TryGetBlockedHoleRadius(center, minRadius, maxRadius, protectedCells, random, nodeSafeRadius, requireInteriorPadding, out int radius))
                {
                    continue;
                }

                CarveBlockedHole(center, radius);
                carvedCount++;
            }

            return carvedCount;
        }

        private List<Vector2Int> CollectBlockedHoleCandidates(List<Vector2Int> protectedCells, int minRadius, int nodeSafeRadius, bool requireInteriorPadding)
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int x = 2; x < width - 2; x++)
            {
                for (int y = 2; y < height - 2; y++)
                {
                    Vector2Int center = new Vector2Int(x, y);
                    if (CanCarveBlockedHole(center, minRadius, protectedCells, nodeSafeRadius, requireInteriorPadding))
                    {
                        candidates.Add(center);
                    }
                }
            }

            return candidates;
        }

        private bool TryGetBlockedHoleRadius(Vector2Int center, int minRadius, int maxRadius, List<Vector2Int> protectedCells, System.Random random, int nodeSafeRadius, bool requireInteriorPadding, out int radius)
        {
            int startRadius = random.Next(minRadius, maxRadius + 1);
            for (int offset = 0; offset <= maxRadius - minRadius; offset++)
            {
                int candidateRadius = startRadius - offset;
                if (candidateRadius < minRadius)
                {
                    candidateRadius = maxRadius - (offset - (startRadius - minRadius + 1));
                }

                if (candidateRadius >= minRadius && candidateRadius <= maxRadius && CanCarveBlockedHole(center, candidateRadius, protectedCells, nodeSafeRadius, requireInteriorPadding))
                {
                    radius = candidateRadius;
                    return true;
                }
            }

            radius = 0;
            return false;
        }

        private void Shuffle(List<Vector2Int> cells, System.Random random)
        {
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(0, i + 1);
                (cells[i], cells[swapIndex]) = (cells[swapIndex], cells[i]);
            }
        }

        private bool CanCarveBlockedHole(Vector2Int center, int radius, List<Vector2Int> protectedCells, int nodeSafeRadius, bool requireInteriorPadding)
        {
            if (!IsLand(center.x, center.y) || (requireInteriorPadding && IsCoast(center.x, center.y)))
            {
                return false;
            }

            int safeRadius = nodeSafeRadius + radius;
            for (int i = 0; i < protectedCells.Count; i++)
            {
                if (Vector2Int.Distance(center, protectedCells[i]) <= safeRadius)
                {
                    return false;
                }
            }

            int padding = requireInteriorPadding ? 1 : 0;
            for (int x = center.x - radius - padding; x <= center.x + radius + padding; x++)
            {
                for (int y = center.y - radius - padding; y <= center.y + radius + padding; y++)
                {
                    if (!IsInside(x, y) || !IsLand(x, y))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void CarveBlockedHole(Vector2Int center, int radius)
        {
            float noiseOffset = GetMapNoiseOffset() + center.x * 1.7f + center.y * 0.9f;
            for (int x = center.x - radius; x <= center.x + radius; x++)
            {
                for (int y = center.y - radius; y <= center.y + radius; y++)
                {
                    float distance = Vector2Int.Distance(center, new Vector2Int(x, y));
                    float noise = Mathf.PerlinNoise((x + noiseOffset) * 0.47f, (y + noiseOffset) * 0.47f);
                    float edgeJitter = (noise - 0.5f) * blockedHoleNoiseStrength;
                    if (distance <= radius + edgeJitter)
                    {
                        // 구멍은 육지 타일을 비워 물/장애물처럼 통과하지 못하는 칸으로 만든다.
                        landMap[x, y] = false;
                        if (heightMap != null && IsInside(x, y))
                        {
                            heightMap[x, y] = 0;
                        }

                        blockedHoleCells.Add(new Vector2Int(x, y));
                    }
                }
            }
        }

        private void CarveLayeredBlockedHoles(System.Random random)
        {
            int minRadius = Mathf.Max(1, layeredHoleMinRadius);
            int maxRadius = Mathf.Max(minRadius, layeredHoleMaxRadius);
            int safeRadius = Mathf.Max(0, layeredHoleSafeRadius);

            TryCarveLayeredBlockedHoles(random, 0, Mathf.Max(0, firstFloorHoleCount), minRadius, maxRadius, safeRadius);
            TryCarveLayeredBlockedHoles(random, 1, Mathf.Max(0, secondFloorHoleCount), minRadius, maxRadius, safeRadius);
            TryCarveLayeredBlockedHoles(random, 2, Mathf.Max(0, thirdFloorHoleCount), minRadius, maxRadius, safeRadius);
        }

        private int TryCarveLayeredBlockedHoles(System.Random random, int targetHeight, int targetCount, int minRadius, int maxRadius, int safeRadius)
        {
            if (targetCount <= 0)
            {
                return 0;
            }

            List<Vector2Int> candidates = CollectLayeredBlockedHoleCandidates(targetHeight, minRadius, safeRadius);
            Shuffle(candidates, random);
            int carvedCount = 0;

            for (int i = 0; i < candidates.Count && carvedCount < targetCount; i++)
            {
                Vector2Int center = candidates[i];
                if (!TryGetLayeredBlockedHoleRadius(center, targetHeight, minRadius, maxRadius, safeRadius, random, out int radius))
                {
                    continue;
                }

                CarveLayeredBlockedHole(center, radius);
                carvedCount++;
            }

            if (carvedCount < targetCount)
            {
                Debug.Log($"[WorldTilemap] 층별 구멍 생성 수 부족 - Height: {targetHeight}, Requested: {targetCount}, Created: {carvedCount}");
            }

            return carvedCount;
        }

        private List<Vector2Int> CollectLayeredBlockedHoleCandidates(int targetHeight, int minRadius, int safeRadius)
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int x = 2; x < width - 2; x++)
            {
                for (int y = 2; y < height - 2; y++)
                {
                    Vector2Int center = new Vector2Int(x, y);
                    if (CanCarveLayeredBlockedHole(center, minRadius, targetHeight, safeRadius))
                    {
                        candidates.Add(center);
                    }
                }
            }

            return candidates;
        }

        private bool TryGetLayeredBlockedHoleRadius(Vector2Int center, int targetHeight, int minRadius, int maxRadius, int safeRadius, System.Random random, out int radius)
        {
            int startRadius = random.Next(minRadius, maxRadius + 1);
            for (int offset = 0; offset <= maxRadius - minRadius; offset++)
            {
                int candidateRadius = startRadius - offset;
                if (candidateRadius < minRadius)
                {
                    candidateRadius = maxRadius - (offset - (startRadius - minRadius + 1));
                }

                if (candidateRadius >= minRadius
                    && candidateRadius <= maxRadius
                    && CanCarveLayeredBlockedHole(center, candidateRadius, targetHeight, safeRadius))
                {
                    radius = candidateRadius;
                    return true;
                }
            }

            radius = 0;
            return false;
        }

        private bool CanCarveLayeredBlockedHole(Vector2Int center, int radius, int targetHeight, int safeRadius)
        {
            if (!IsLand(center.x, center.y) || GetTerrainHeight(center.x, center.y) != targetHeight)
            {
                return false;
            }

            int checkRadius = radius + safeRadius;
            for (int x = center.x - checkRadius; x <= center.x + checkRadius; x++)
            {
                for (int y = center.y - checkRadius; y <= center.y + checkRadius; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (Vector2Int.Distance(center, cell) > checkRadius + 0.25f)
                    {
                        continue;
                    }

                    if (!IsInside(x, y))
                    {
                        return false;
                    }

                    if (!IsLand(x, y)
                        || GetTerrainHeight(x, y) != targetHeight
                        || blockedHoleCells.Contains(cell)
                        || IsNearProtectedNode(cell, blockedHoleNodeSafeRadius))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void CarveLayeredBlockedHole(Vector2Int center, int radius)
        {
            float noiseOffset = GetMapNoiseOffset() + center.x * 1.7f + center.y * 0.9f;
            for (int x = center.x - radius; x <= center.x + radius; x++)
            {
                for (int y = center.y - radius; y <= center.y + radius; y++)
                {
                    if (!IsInside(x, y))
                    {
                        continue;
                    }

                    float distance = Vector2Int.Distance(center, new Vector2Int(x, y));
                    float noise = Mathf.PerlinNoise((x + noiseOffset) * 0.47f, (y + noiseOffset) * 0.47f);
                    float edgeJitter = (noise - 0.5f) * blockedHoleNoiseStrength;
                    if (distance <= radius + edgeJitter)
                    {
                        // 층별 hole은 같은 높이 안에서만 뚫고, 이후 다른 hole 후보와 겹치지 않도록 기록한다.
                        landMap[x, y] = false;
                        heightMap[x, y] = 0;
                        blockedHoleCells.Add(new Vector2Int(x, y));
                    }
                }
            }
        }

        private List<Vector2Int> GetProtectedNodeCells()
        {
            List<Vector2Int> protectedCells = new List<Vector2Int>();
            foreach (Vector2Int protectedCell in protectedNodeCells)
            {
                protectedCells.Add(protectedCell);
            }

            return protectedCells;
        }

        private HashSet<Vector2Int> BuildProtectedNodeCellSet()
        {
            HashSet<Vector2Int> protectedCells = new HashSet<Vector2Int>();
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.MapNodes == null)
            {
                return protectedCells;
            }

            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                MapNodeState node = manager.MapNodes[i];
                RectInt footprintRect = manager.GetNodeFootprintRect(node);
                if (footprintRect.width > 0 && footprintRect.height > 0)
                {
                    for (int x = footprintRect.xMin; x < footprintRect.xMax; x++)
                    {
                        for (int y = footprintRect.yMin; y < footprintRect.yMax; y++)
                        {
                            protectedCells.Add(new Vector2Int(x, y));
                        }
                    }

                    continue;
                }

                Vector3Int cell = GetCellForNode(node);
                protectedCells.Add(new Vector2Int(cell.x, cell.y));
            }

            return protectedCells;
        }

        private float GetMapNoiseOffset()
        {
            return (lastGeneratedSeed % 10000) * 0.17f;
        }

        private void BuildLayeredTerrain(System.Random random)
        {
            cliffBlockedCells.Clear();
            stairCells.Clear();
            stairTilesByCell.Clear();
            if (heightMap == null || !enableLayeredTerrain)
            {
                return;
            }

            if (terrainLayerMode == TerrainLayerMode.MountainProgression)
            {
                BuildMountainProgressionTerrain(random);
                return;
            }

            if (elevatedPatchCount <= 0)
            {
                return;
            }

            List<Vector2Int> candidates = CollectElevatedPatchCandidates();
            Shuffle(candidates, random);

            int minWidth = Mathf.Max(3, elevatedPatchMinWidth);
            int maxWidth = Mathf.Max(minWidth, elevatedPatchMaxWidth);
            int minHeight = Mathf.Max(2, elevatedPatchMinHeight);
            int maxHeight = Mathf.Max(minHeight, elevatedPatchMaxHeight);
            int patchHeightLimit = Mathf.Max(1, maxTerrainHeight);
            int createdCount = 0;

            for (int i = 0; i < candidates.Count && createdCount < elevatedPatchCount; i++)
            {
                int patchWidth = random.Next(minWidth, maxWidth + 1);
                int patchHeightCells = random.Next(minHeight, maxHeight + 1);
                int patchHeight = random.Next(1, patchHeightLimit + 1);
                if (!TryPaintElevatedPatch(candidates[i], patchWidth, patchHeightCells, patchHeight))
                {
                    continue;
                }

                createdCount++;
            }

            RebuildStairsForElevatedAreas();

            if (createdCount < elevatedPatchCount)
            {
                Debug.Log($"[WorldTilemap] 고지대 생성 수 부족 - Requested: {elevatedPatchCount}, Created: {createdCount}");
            }
        }

        private List<Vector2Int> CollectElevatedPatchCandidates()
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            int safeRadius = Mathf.Max(0, elevatedPatchNodeSafeRadius);
            for (int x = 1; x < width - 1; x++)
            {
                for (int y = 1; y < height - 1; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (!IsLand(x, y)
                        || IsCoast(x, y)
                        || IsNearProtectedNode(cell, safeRadius)
                        || IsNearBlockedHole(cell, elevatedPatchBlockedHoleSafeRadius))
                    {
                        continue;
                    }

                    candidates.Add(cell);
                }
            }

            return candidates;
        }

        private void BuildMountainProgressionTerrain(System.Random random)
        {
            if (!TryGetNodeCell(NodeType.Start, out Vector2Int startCell))
            {
                startCell = FindNearestLandCell(new Vector2Int(2, 2));
            }

            if (!TryGetNodeCell(NodeType.Boss, out Vector2Int bossCell))
            {
                bossCell = FindNearestLandCell(new Vector2Int(width - 3, height - 3));
            }

            Vector2 axis = bossCell - startCell;
            if (axis.sqrMagnitude <= 0.01f)
            {
                axis = new Vector2(width - 4, height - 4);
            }

            Vector2 axisDirection = axis.normalized;
            Vector2 sideDirection = new Vector2(-axisDirection.y, axisDirection.x);
            float axisLength = Mathf.Max(1f, axis.magnitude);
            float maxSideWidth = Mathf.Max(3f, Mathf.Min(width, height) * mountainWidthFalloff);
            float secondStart = Mathf.Clamp01(secondFloorStartProgress);
            float thirdStart = Mathf.Clamp(thirdFloorStartProgress, secondStart, 1f);
            int mountainMaxHeight = Mathf.Min(2, Mathf.Max(1, maxTerrainHeight));

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    if (!IsLand(x, y))
                    {
                        continue;
                    }

                    Vector2Int cell = new Vector2Int(x, y);
                    Vector2 fromStart = cell - startCell;
                    float progress = Mathf.Clamp01(Vector2.Dot(fromStart, axisDirection) / axisLength);
                    float sideDistance = Mathf.Abs(Vector2.Dot(fromStart, sideDirection));
                    float noise = Mathf.PerlinNoise((x + GetMapNoiseOffset()) * 0.19f, (y + GetMapNoiseOffset()) * 0.19f);
                    float noiseOffset = (noise - 0.5f) * mountainNoiseStrength * maxSideWidth;
                    float thirdWidth = Mathf.Lerp(maxSideWidth * 0.58f, maxSideWidth * 0.28f, progress);
                    float effectiveSideDistance = sideDistance - noiseOffset;

                    int terrainHeight = 0;
                    if (mountainMaxHeight >= 1 && progress >= secondStart)
                    {
                        // 2층 진행 구간에 들어간 뒤에는 외곽 노이즈 때문에 1층이 다시 노출되지 않게 한다.
                        terrainHeight = 1;
                    }

                    if (mountainMaxHeight >= 2
                        && progress >= thirdStart
                        && effectiveSideDistance <= thirdWidth)
                    {
                        terrainHeight = 2;
                    }

                    heightMap[x, y] = terrainHeight;
                }
            }

            NormalizeNodeTerrainHeights();
        }

        private bool TryGetNodeCell(NodeType nodeType, out Vector2Int cell)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager != null && manager.MapNodes != null)
            {
                for (int i = 0; i < manager.MapNodes.Count; i++)
                {
                    MapNodeState node = manager.MapNodes[i];
                    if (node.Type == nodeType)
                    {
                        cell = new Vector2Int(node.Depth, node.RowIndex);
                        return true;
                    }
                }
            }

            cell = default;
            return false;
        }

        private void NormalizeNodeTerrainHeights()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.MapNodes == null)
            {
                return;
            }

            int safeRadius = Mathf.Max(0, mountainNodeSafeRadius);
            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                MapNodeState node = manager.MapNodes[i];
                int targetHeight = GetNodeTargetTerrainHeight(node);
                RectInt footprintRect = manager.GetNodeFootprintRect(node);
                if (footprintRect.width <= 0 || footprintRect.height <= 0)
                {
                    footprintRect = new RectInt(node.Depth, node.RowIndex, 1, 1);
                }

                for (int x = footprintRect.xMin - safeRadius; x < footprintRect.xMax + safeRadius; x++)
                {
                    for (int y = footprintRect.yMin - safeRadius; y < footprintRect.yMax + safeRadius; y++)
                    {
                        if (IsInside(x, y) && IsLand(x, y))
                        {
                            heightMap[x, y] = targetHeight;
                        }
                    }
                }
            }
        }

        private int GetNodeTargetTerrainHeight(MapNodeState node)
        {
            if (node.Type == NodeType.Start)
            {
                return 0;
            }

            if (node.Type == NodeType.Boss)
            {
                return Mathf.Min(2, Mathf.Max(1, maxTerrainHeight));
            }

            return GetTerrainHeight(node.Depth, node.RowIndex);
        }

        private bool TryPaintElevatedPatch(Vector2Int center, int patchWidth, int patchHeightCells, int patchHeight)
        {
            RectInt patchRect = BuildElevatedPatchRect(center, patchWidth, patchHeightCells);
            if (!CanPaintElevatedPatch(patchRect))
            {
                return false;
            }

            if (!TryGetSideStairCellForRect(patchRect, patchHeight, out _, out _))
            {
                return false;
            }

            for (int x = patchRect.xMin; x < patchRect.xMax; x++)
            {
                for (int y = patchRect.yMin; y < patchRect.yMax; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    // 노드 주변은 평지로 남겨 이벤트/전투 진입 셀이 절벽에 막히지 않게 한다.
                    if (IsNearProtectedNode(cell, elevatedPatchNodeSafeRadius))
                    {
                        continue;
                    }

                    heightMap[x, y] = Mathf.Max(heightMap[x, y], patchHeight);
                }
            }

            return true;
        }

        private void EnsureStairForElevatedPatch(Vector2Int stairLowerCell, bool stairOnLeftSide, int targetHeight)
        {
            Vector2Int stairUpperCell = stairLowerCell + Vector2Int.up;
            TileBase lowerTile = GetStairTile(stairOnLeftSide, targetHeight, false);
            TileBase upperTile = GetStairTile(stairOnLeftSide, targetHeight, true);

            // 계단은 방향별 상/하 2칸을 한 세트로 배치하고 두 칸 모두 높이 이동을 허용한다.
            AddStairCell(stairLowerCell, lowerTile);
            AddStairCell(stairUpperCell, upperTile);
        }

        private TileBase GetStairTile(bool stairOnLeftSide, int targetHeight, bool upperPart)
        {
            if (targetHeight >= 2)
            {
                TileBase thirdFloorTile = GetThirdFloorStairTile(stairOnLeftSide, upperPart);
                if (thirdFloorTile != null)
                {
                    return thirdFloorTile;
                }
            }

            return stairOnLeftSide
                ? (upperPart ? leftStairUpperTile : leftStairLowerTile)
                : (upperPart ? rightStairUpperTile : rightStairLowerTile);
        }

        private TileBase GetThirdFloorStairTile(bool stairOnLeftSide, bool upperPart)
        {
            return stairOnLeftSide
                ? (upperPart ? thirdFloorLeftStairUpperTile : thirdFloorLeftStairLowerTile)
                : (upperPart ? thirdFloorRightStairUpperTile : thirdFloorRightStairLowerTile);
        }

        private void AddStairCell(Vector2Int stairCell, TileBase stairDirectionTile)
        {
            stairCells.Add(stairCell);
            cliffBlockedCells.Remove(stairCell);
            if (stairDirectionTile != null)
            {
                stairTilesByCell[stairCell] = stairDirectionTile;
            }
        }

        private void RebuildStairsForElevatedAreas()
        {
            stairCells.Clear();
            stairTilesByCell.Clear();
            if (heightMap == null)
            {
                return;
            }

            int highestTerrainHeight = GetHighestTerrainHeight();
            for (int targetHeight = 1; targetHeight <= highestTerrainHeight; targetHeight++)
            {
                bool[,] visited = new bool[width, height];
                for (int x = 0; x < width; x++)
                {
                    for (int y = 0; y < height; y++)
                    {
                        if (visited[x, y] || GetTerrainHeight(x, y) < targetHeight)
                        {
                            continue;
                        }

                        List<Vector2Int> elevatedArea = CollectElevatedArea(new Vector2Int(x, y), visited, targetHeight);
                        if (TryGetLeftmostStairForElevatedArea(elevatedArea, targetHeight, out Vector2Int stairLowerCell, out bool stairOnLeftSide))
                        {
                            EnsureStairForElevatedPatch(stairLowerCell, stairOnLeftSide, targetHeight);
                        }
                    }
                }
            }
        }

        private int GetHighestTerrainHeight()
        {
            int highestTerrainHeight = 0;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    highestTerrainHeight = Mathf.Max(highestTerrainHeight, GetTerrainHeight(x, y));
                }
            }

            return highestTerrainHeight;
        }

        private List<Vector2Int> CollectElevatedArea(Vector2Int startCell, bool[,] visited, int targetHeight)
        {
            List<Vector2Int> area = new List<Vector2Int>();
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            queue.Enqueue(startCell);
            visited[startCell.x, startCell.y] = true;

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                area.Add(current);

                for (int i = 0; i < _cardinalDirs.Length; i++)
                {
                    Vector2Int next = current + _cardinalDirs[i];
                    if (!IsInside(next.x, next.y) || visited[next.x, next.y] || GetTerrainHeight(next.x, next.y) < targetHeight)
                    {
                        continue;
                    }

                    visited[next.x, next.y] = true;
                    queue.Enqueue(next);
                }
            }

            return area;
        }

        private bool TryGetLeftmostStairForElevatedArea(List<Vector2Int> elevatedArea, int targetHeight, out Vector2Int stairLowerCell, out bool stairOnLeftSide)
        {
            stairLowerCell = default;
            stairOnLeftSide = false;
            if (elevatedArea == null || elevatedArea.Count == 0)
            {
                return false;
            }

            HashSet<Vector2Int> areaCells = new HashSet<Vector2Int>(elevatedArea);
            float centerY = 0f;
            for (int i = 0; i < elevatedArea.Count; i++)
            {
                centerY += elevatedArea[i].y;
            }

            centerY /= elevatedArea.Count;
            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int i = 0; i < elevatedArea.Count; i++)
            {
                Vector2Int highCell = elevatedArea[i];
                candidates.Add(new Vector2Int(highCell.x - 1, highCell.y));
                candidates.Add(new Vector2Int(highCell.x + 1, highCell.y));
            }

            candidates.Sort((a, b) =>
            {
                int xCompare = a.x.CompareTo(b.x);
                if (xCompare != 0)
                {
                    return xCompare;
                }

                float aDistance = Mathf.Abs(a.y + 0.5f - centerY);
                float bDistance = Mathf.Abs(b.y + 0.5f - centerY);
                int distanceCompare = aDistance.CompareTo(bDistance);
                return distanceCompare != 0 ? distanceCompare : a.y.CompareTo(b.y);
            });

            for (int i = 0; i < candidates.Count; i++)
            {
                if (CanReserveSideStairForArea(candidates[i], areaCells, targetHeight, out bool isLeftSide))
                {
                    stairLowerCell = candidates[i];
                    stairOnLeftSide = isLeftSide;
                    return true;
                }
            }

            return false;
        }

        private bool TryGetSideStairCellForRect(RectInt patchRect, int patchHeight, out Vector2Int stairLowerCell, out bool stairOnLeftSide)
        {
            stairLowerCell = default;
            stairOnLeftSide = false;
            float centerY = patchRect.yMin + patchRect.height * 0.5f;
            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int y = patchRect.yMin; y < patchRect.yMax - 1; y++)
            {
                candidates.Add(new Vector2Int(patchRect.xMin - 1, y));
                candidates.Add(new Vector2Int(patchRect.xMax, y));
            }

            candidates.Sort((a, b) =>
            {
                float aDistance = Mathf.Abs(a.y + 0.5f - centerY);
                float bDistance = Mathf.Abs(b.y + 0.5f - centerY);
                int distanceCompare = aDistance.CompareTo(bDistance);
                return distanceCompare != 0 ? distanceCompare : a.x.CompareTo(b.x);
            });

            for (int i = 0; i < candidates.Count; i++)
            {
                if (CanReserveSideStairForPatch(candidates[i], patchRect, patchHeight, out bool isLeftSide))
                {
                    stairLowerCell = candidates[i];
                    stairOnLeftSide = isLeftSide;
                    return true;
                }
            }

            return false;
        }

        private bool CanReserveSideStairForPatch(Vector2Int stairLowerCell, RectInt patchRect, int patchHeight, out bool isLeftSide)
        {
            isLeftSide = stairLowerCell.x == patchRect.xMin - 1;
            bool isRightSide = stairLowerCell.x == patchRect.xMax;
            if (!isLeftSide && !isRightSide)
            {
                return false;
            }

            Vector2Int stairUpperCell = stairLowerCell + Vector2Int.up;
            if (!CanUseLowerStairCell(stairLowerCell, patchHeight, false) || !CanUseLowerStairCell(stairUpperCell, patchHeight, false))
            {
                return false;
            }

            int highX = isLeftSide ? stairLowerCell.x + 1 : stairLowerCell.x - 1;
            Vector2Int lowerHighCell = new Vector2Int(highX, stairLowerCell.y);
            Vector2Int upperHighCell = lowerHighCell + Vector2Int.up;

            // 계단은 고지대 좌/우 외곽에 붙여 타일 방향이 절벽면과 맞게 한다.
            return patchRect.Contains(lowerHighCell) && patchRect.Contains(upperHighCell);
        }

        private bool CanReserveSideStairForArea(Vector2Int stairLowerCell, HashSet<Vector2Int> areaCells, int targetHeight, out bool isLeftSide)
        {
            isLeftSide = false;
            Vector2Int stairUpperCell = stairLowerCell + Vector2Int.up;
            if (!CanUseLowerStairCell(stairLowerCell, targetHeight, true) || !CanUseLowerStairCell(stairUpperCell, targetHeight, true))
            {
                return false;
            }

            bool hasHighOnRight = areaCells.Contains(stairLowerCell + Vector2Int.right)
                                  && areaCells.Contains(stairUpperCell + Vector2Int.right);
            bool hasHighOnLeft = areaCells.Contains(stairLowerCell + Vector2Int.left)
                                 && areaCells.Contains(stairUpperCell + Vector2Int.left);
            if (hasHighOnRight == hasHighOnLeft)
            {
                return false;
            }

            // 연결된 고지대 덩어리 안에서 가장 왼쪽 후보 하나만 계단으로 사용한다.
            isLeftSide = hasHighOnRight;
            return true;
        }

        private bool CanUseLowerStairCell(Vector2Int stairCell, int targetHeight, bool requireExactLowerHeight)
        {
            int stairHeight = GetTerrainHeight(stairCell.x, stairCell.y);
            return IsInside(stairCell.x, stairCell.y)
                   && IsLand(stairCell.x, stairCell.y)
                   && !IsNearProtectedNode(stairCell, elevatedPatchNodeSafeRadius)
                   && !IsNearBlockedHole(stairCell, elevatedPatchBlockedHoleSafeRadius)
                   && (requireExactLowerHeight ? stairHeight == targetHeight - 1 : stairHeight < targetHeight);
        }

        private RectInt BuildElevatedPatchRect(Vector2Int center, int patchWidth, int patchHeightCells)
        {
            int xMin = center.x - patchWidth / 2;
            int yMin = center.y - patchHeightCells / 2;
            return new RectInt(xMin, yMin, patchWidth, patchHeightCells);
        }

        private bool CanPaintElevatedPatch(RectInt patchRect)
        {
            int safeRadius = Mathf.Max(0, elevatedPatchNodeSafeRadius);
            for (int x = patchRect.xMin; x < patchRect.xMax; x++)
            {
                for (int y = patchRect.yMin; y < patchRect.yMax; y++)
                {
                    if (!IsInside(x, y))
                    {
                        return false;
                    }

                    Vector2Int cell = new Vector2Int(x, y);
                    if (!IsLand(x, y)
                        || IsNearProtectedNode(cell, safeRadius)
                        || IsNearBlockedHole(cell, elevatedPatchBlockedHoleSafeRadius))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void PaintTilemaps(System.Random random)
        {
            BoundsInt bounds = new BoundsInt(-1, -1, 0, width + 2, height + 2, 1);
            Tilemap coastWaterTilemap = GetWaterUnderCoastTilemap();
            Tilemap upperTilemap = GetUpperTerrainTilemap();
            Tilemap cliffRuleTilemap = GetCliffTilemap();
            ConfigureEventTilemapRenderer();
            groundTilemap.ClearAllTiles();
            if (coastWaterTilemap != null)
            {
                coastWaterTilemap.ClearAllTiles();
            }

            if (upperTilemap != null)
            {
                upperTilemap.ClearAllTiles();
            }

            if (cliffRuleTilemap != null)
            {
                cliffRuleTilemap.ClearAllTiles();
            }

            if (terrainRuleTile == null)
            {
                Debug.LogWarning("[WorldTilemap] terrainRuleTile이 비어 있어 지형 타일을 그릴 수 없습니다.");
            }

            if (enableLayeredTerrain && upperTerrainRuleTile == null)
            {
                Debug.LogWarning("[WorldTilemap] upperTerrainRuleTile이 비어 있어 2층 지형은 1층 타일 위 tint로만 표시됩니다.");
            }

            if (enableLayeredTerrain && !HasAnyCliffTile() && (cliffTiles == null || cliffTiles.Length == 0))
            {
                Debug.LogWarning("[WorldTilemap] cliffRuleTile/cliffTiles가 비어 있어 절벽은 tint fallback으로만 표시됩니다.");
            }

            if (eventTilemap != null)
            {
                eventTilemap.ClearAllTiles();
            }

            if (decorationTilemap != null)
            {
                decorationTilemap.ClearAllTiles();
            }

            ClearSpawnedLandDecorations();
            ClearSpawnedWaterDecorations();
            monsterSpawner?.ClearSpawnedMonsters();
            occupiedObjectCells.Clear();
            playerHideCells.Clear();
            rockBlockedCells.Clear();
            cliffBlockedCells.Clear();
            cliffCandidateCells.Clear();

            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                {
                    Vector3Int cell = new Vector3Int(x, y, 0);
                    bool isInside = IsInside(x, y);
                    bool isLand = isInside && landMap[x, y];

                    if (isLand)
                    {
                        PaintWaterUnderCoast(cell, x, y, coastWaterTilemap);
                        int terrainHeight = GetTerrainHeight(x, y);
                        groundTilemap.SetTile(cell, terrainRuleTile);
                        PaintUpperTerrain(cell, terrainHeight, upperTilemap);
                        PaintCoastDecoration(x, y, random);
                        PaintStair(cell, x, y, cliffRuleTilemap);
                    }
                    else if (isInside)
                    {
                        // 육지가 아닌 수면 타일에 물 위 장식을 배치한다.
                        PaintWaterDecoration(x, y, random);
                    }
                }
            }

            PaintCliffDecorations(random, cliffRuleTilemap);

            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                {
                    if (IsInside(x, y) && landMap[x, y])
                    {
                        PaintLandDecoration(x, y, random);
                    }
                }
            }
        }

        private void PaintWaterUnderCoast(Vector3Int cell, int x, int y, Tilemap targetTilemap)
        {
            if (targetTilemap == null || waterUnderCoastTile == null || !IsCoast(x, y))
            {
                return;
            }

            // 육지 테두리와 같은 셀의 아래 레이어에 애니메이션 물 타일을 깔아 가장자리 틈으로 보이게 한다.
            targetTilemap.SetTile(cell, waterUnderCoastTile);
        }

        private void PaintUpperTerrain(Vector3Int cell, int terrainHeight, Tilemap targetTilemap)
        {
            if (targetTilemap == null || terrainHeight <= 0)
            {
                return;
            }

            TileBase tile = GetUpperTerrainTile(terrainHeight);
            if (tile == null)
            {
                return;
            }

            // 2층/3층 지형은 높이에 맞는 RuleTile로 그려 층별 모양을 분리한다.
            targetTilemap.SetTile(cell, tile);
        }

        private TileBase GetUpperTerrainTile(int terrainHeight)
        {
            if (terrainHeight >= 2 && thirdFloorTerrainRuleTile != null)
            {
                return thirdFloorTerrainRuleTile;
            }

            return upperTerrainRuleTile;
        }

        private void PaintStair(Vector3Int cell, int x, int y, Tilemap targetTilemap)
        {
            Vector2Int stairCell = new Vector2Int(x, y);
            if (targetTilemap == null || !stairCells.Contains(stairCell))
            {
                return;
            }

            TileBase tile = stairTilesByCell.TryGetValue(stairCell, out TileBase directionTile) ? directionTile : stairTile;
            if (tile != null)
            {
                targetTilemap.SetTile(cell, tile);
            }
        }

        private void PaintCoastDecoration(int x, int y, System.Random random)
        {
            if (decorationTilemap == null || bottomRockTiles == null || bottomRockTiles.Length == 0)
            {
                return;
            }

            // 아래쪽이 물인 해안 타일에는 바위 장식을 한 칸 아래에 붙인다.
            if (!IsLand(x, y - 1) && random.NextDouble() < bottomRockChance)
            {
                decorationTilemap.SetTile(new Vector3Int(x, y - 1, 0), PickTile(bottomRockTiles, random));
            }
        }

        private void PaintCliffDecorations(System.Random random, Tilemap cliffRuleTargetTilemap)
        {
            if (!enableLayeredTerrain || heightMap == null)
            {
                return;
            }

            CollectCliffCandidateCells();

            foreach (Vector2Int cliffCell in cliffCandidateCells)
            {
                PaintCliffCandidateCell(cliffCell, random, cliffRuleTargetTilemap);
            }
        }

        private void CollectCliffCandidateCells()
        {
            cliffCandidateCells.Clear();

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    if (TryGetCliffCandidateCell(x, y, out Vector2Int targetCell))
                    {
                        cliffCandidateCells.Add(targetCell);
                    }
                }
            }
        }

        private void PaintCliffCandidateCell(Vector2Int targetCell, System.Random random, Tilemap cliffRuleTargetTilemap)
        {
            if (cliffRuleTargetTilemap != null && HasAnyCliffTile())
            {
                TileBase tile = GetCliffRuleTileForCell(targetCell);
                if (tile != null)
                {
                    // 절벽 후보로 확정된 셀에만 절벽을 그려 물 칸에 직접 찍히지 않게 한다.
                    cliffRuleTargetTilemap.SetTile(new Vector3Int(targetCell.x, targetCell.y, 0), tile);
                }

                cliffBlockedCells.Add(targetCell);
                return;
            }

            TileBase cliffTile = PickCliffTile(random);
            if (decorationTilemap != null && cliffTile != null)
            {
                decorationTilemap.SetTile(new Vector3Int(targetCell.x, targetCell.y, 0), cliffTile);
            }

            cliffBlockedCells.Add(targetCell);
        }

        private void PaintCliffDecoration(int x, int y, System.Random random, Tilemap cliffRuleTargetTilemap)
        {
            if (GetTerrainHeight(x, y) <= 0)
            {
                return;
            }

            if (cliffRuleTargetTilemap != null && HasAnyCliffTile())
            {
                // 절벽은 지형 생성 완료 뒤 위/아래 높이 차를 보고 높은 지형의 아래쪽에만 붙인다.
                TryPaintCliffRuleEdge(x, y, x, y - 1, cliffRuleTargetTilemap);
                return;
            }

            TileBase cliffTile = PickCliffTile(random);
            if (decorationTilemap == null || cliffTile == null)
            {
                MarkCliffBlockedEdges(x, y);
                return;
            }

            TryPaintCliffEdge(x, y, x, y - 1, cliffTile);
        }

        private bool TryGetCliffCandidateCell(int highX, int highY, out Vector2Int targetCell)
        {
            targetCell = default;

            if (GetTerrainHeight(highX, highY) <= 0)
            {
                return false;
            }

            Vector2Int lowerCell = new Vector2Int(highX, highY - 1);
            if (!IsInside(lowerCell.x, lowerCell.y))
            {
                return false;
            }

            if (IsLand(lowerCell.x, lowerCell.y))
            {
                targetCell = lowerCell;
                return CanPlaceCliffAt(highX, highY, targetCell);
            }

            if (IsInteriorWaterCell(lowerCell))
            {
                return false;
            }

            targetCell = new Vector2Int(highX, highY);
            return CanReplaceLowerEdgeWithCliff(targetCell);
        }

        private void TryPaintCliffRuleEdge(int highX, int highY, int targetX, int targetY, Tilemap targetTilemap)
        {
            Vector2Int targetCell = new Vector2Int(targetX, targetY);
            if (!cliffCandidateCells.Contains(targetCell))
            {
                return;
            }

            // Compatible Tiles에 지형을 넣지 않고, 코드가 절벽 모양 타일을 직접 고른다.
            TileBase tile = GetCliffRuleTileForCell(targetCell);
            if (tile == null)
            {
                return;
            }

            targetTilemap.SetTile(new Vector3Int(targetX, targetY, 0), tile);
            cliffBlockedCells.Add(targetCell);
        }

        private void MarkCliffBlockedEdges(int x, int y)
        {
            MarkCliffBlockedEdge(x, y, x, y - 1);
        }

        private void MarkCliffBlockedEdge(int highX, int highY, int targetX, int targetY)
        {
            Vector2Int targetCell = new Vector2Int(targetX, targetY);
            if (cliffCandidateCells.Contains(targetCell))
            {
                cliffBlockedCells.Add(targetCell);
            }
        }

        private void TryPaintCliffEdge(int highX, int highY, int targetX, int targetY, TileBase cliffTile)
        {
            Vector2Int targetCell = new Vector2Int(targetX, targetY);
            if (!cliffCandidateCells.Contains(targetCell))
            {
                return;
            }

            // 고지대와 맞닿은 낮은 셀에는 절벽 장식을 놓고 이동 불가로 처리한다.
            decorationTilemap.SetTile(new Vector3Int(targetX, targetY, 0), cliffTile);
            cliffBlockedCells.Add(targetCell);
        }

        private bool CanPlaceCliffAt(int highX, int highY, Vector2Int targetCell)
        {
            if (!IsInside(targetCell.x, targetCell.y) || !IsLand(targetCell.x, targetCell.y))
            {
                return false;
            }

            if (GetTerrainHeight(highX, highY) <= 0)
            {
                return false;
            }

            if (GetTerrainHeight(highX, highY) <= GetTerrainHeight(targetCell.x, targetCell.y))
            {
                return false;
            }

            return !protectedNodeCells.Contains(targetCell) && !stairCells.Contains(targetCell);
        }

        private bool CanReplaceLowerEdgeWithCliff(Vector2Int targetCell)
        {
            // 고지대 아래가 물이면 물 칸이 아니라 고지대의 맨 아래 줄 셀을 절벽으로 대체한다.
            return IsLand(targetCell.x, targetCell.y)
                && !protectedNodeCells.Contains(targetCell)
                && !stairCells.Contains(targetCell);
        }

        private bool IsInteriorWaterCell(Vector2Int cell)
        {
            // 육지 내부에 판 구멍 물은 해안 절벽 규칙에서 제외한다.
            return blockedHoleCells.Contains(cell);
        }

        private TileBase GetCliffRuleTileForCell(Vector2Int cell)
        {
            bool hasLeft = cliffCandidateCells.Contains(new Vector2Int(cell.x - 1, cell.y));
            bool hasRight = cliffCandidateCells.Contains(new Vector2Int(cell.x + 1, cell.y));
            bool hasLowerLeftStep = cliffCandidateCells.Contains(new Vector2Int(cell.x - 1, cell.y - 1));
            bool hasLowerRightStep = cliffCandidateCells.Contains(new Vector2Int(cell.x + 1, cell.y - 1));

            if (!hasLeft && hasLowerLeftStep)
            {
                return cliffFrontLeftCornerTile != null ? cliffFrontLeftCornerTile : GetCliffFrontLeftEndTile(hasRight);
            }

            if (!hasRight && hasLowerRightStep)
            {
                return cliffFrontRightCornerTile != null ? cliffFrontRightCornerTile : GetCliffFrontRightEndTile(hasLeft);
            }

            if (hasLeft && hasRight)
            {
                return cliffFrontCenterTile != null ? cliffFrontCenterTile : GetDefaultCliffRuleTile();
            }

            if (hasRight)
            {
                return GetCliffFrontLeftEndTile(true);
            }

            if (hasLeft)
            {
                return GetCliffFrontRightEndTile(true);
            }

            return cliffFrontSingleTile != null ? cliffFrontSingleTile : GetDefaultCliffRuleTile();
        }

        private TileBase GetCliffFrontLeftEndTile(bool hasRight)
        {
            if (cliffFrontLeftEndTile != null)
            {
                return cliffFrontLeftEndTile;
            }

            return hasRight && cliffFrontCenterTile != null ? cliffFrontCenterTile : GetDefaultCliffRuleTile();
        }

        private TileBase GetCliffFrontRightEndTile(bool hasLeft)
        {
            if (cliffFrontRightEndTile != null)
            {
                return cliffFrontRightEndTile;
            }

            return hasLeft && cliffFrontCenterTile != null ? cliffFrontCenterTile : GetDefaultCliffRuleTile();
        }

        private bool HasAnyCliffTile()
        {
            return cliffRuleTile != null
                || cliffFrontSingleTile != null
                || cliffFrontLeftEndTile != null
                || cliffFrontCenterTile != null
                || cliffFrontRightEndTile != null
                || cliffFrontLeftCornerTile != null
                || cliffFrontRightCornerTile != null;
        }

        private TileBase GetDefaultCliffRuleTile()
        {
            if (cliffRuleTile != null)
            {
                return cliffRuleTile;
            }

            if (cliffFrontCenterTile != null)
            {
                return cliffFrontCenterTile;
            }

            if (cliffFrontSingleTile != null)
            {
                return cliffFrontSingleTile;
            }

            if (cliffFrontLeftEndTile != null)
            {
                return cliffFrontLeftEndTile;
            }

            if (cliffFrontRightEndTile != null)
            {
                return cliffFrontRightEndTile;
            }

            if (cliffFrontLeftCornerTile != null)
            {
                return cliffFrontLeftCornerTile;
            }

            return cliffFrontRightCornerTile;
        }

        private TileBase PickCliffTile(System.Random random)
        {
            TileBase tile = PickTile(cliffTiles, random);
            return tile != null ? tile : PickTile(bottomRockTiles, random);
        }

        private void PaintLandDecoration(int x, int y, System.Random random)
        {
            if (landDecorationPrefabs == null || landDecorationPrefabs.Length == 0)
            {
                return;
            }

            if (random.NextDouble() > landDecorationChance)
            {
                return;
            }

            Vector2Int cell = new Vector2Int(x, y);
            // 장식도 몬스터와 같은 점유 규칙을 사용해 한 타일에 겹쳐 생성되지 않게 한다.
            if (!CanPlaceWorldObject(cell, landDecorationNodeSafeRadius, landDecorationsOnlyInside))
            {
                return;
            }

            SpawnLandDecoration(x, y, random);
        }

        private void PaintEventTiles()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || eventTilemap == null || manager.MapNodes == null)
            {
                return;
            }

            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                MapNodeState node = manager.MapNodes[i];
                Vector3Int cell = GetCellForNode(node);

                // 노드 셀이 육지가 아니면(EnsureNodeLand 이후에도 예외 케이스) 가장 가까운 육지 셀로 대체한다.
                if (!IsLand(cell.x, cell.y))
                {
                    Vector2Int fallback = FindNearestLandCell(new Vector2Int(cell.x, cell.y));
                    cell = new Vector3Int(fallback.x, fallback.y, 0);
                    Debug.Log($"[WorldTilemap] 이벤트 타일 폴백 적용 - NodeId: {node.NodeId}, 원래 Cell: ({node.Depth},{node.RowIndex}), 보정 Cell: {cell}");
                }

                eventTilemap.SetTile(cell, GetEventTile(node.Type));
            }
        }

        private void EnsureNodeLand()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.MapNodes == null)
            {
                return;
            }

            // CarveBlockedHoles 이후 노드 셀이 물이 된 경우 landMap을 직접 패치해
            // PaintTilemaps와 PaintEventTiles가 항상 육지 위에 이벤트 타일을 놓도록 보장한다.
            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                Vector3Int cell = GetCellForNode(manager.MapNodes[i]);
                if (HasNodeLandMargin(cell.x, cell.y))
                {
                    continue;
                }

                Debug.Log($"[WorldTilemap] 노드 육지 보정 - NodeId: {manager.MapNodes[i].NodeId}, Cell: {cell}");
                PatchNodeCellAsLand(cell.x, cell.y);
            }
        }

        private bool HasNodeLandMargin(int cx, int cy)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = cx + dx;
                    int y = cy + dy;
                    if (!IsInside(x, y) || !IsLand(x, y))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // 노드 셀과 그 주변 한 칸을 육지로 채워 고립 섬이 생기지 않게 한다.
        private void PatchNodeCellAsLand(int cx, int cy)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = cx + dx;
                    int y = cy + dy;
                    if (IsInside(x, y))
                    {
                        landMap[x, y] = true;
                        blockedHoleCells.Remove(new Vector2Int(x, y));
                    }
                }
            }
        }

        // 지정 셀에서 BFS로 가장 가까운 육지 셀을 반환한다.
        private Vector2Int FindNearestLandCell(Vector2Int origin)
        {
            if (IsLand(origin.x, origin.y))
            {
                return origin;
            }

            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
            queue.Enqueue(origin);
            visited.Add(origin);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                if (IsLand(current.x, current.y))
                {
                    return current;
                }

                foreach (Vector2Int dir in _cardinalDirs)
                {
                    Vector2Int next = current + dir;
                    if (!visited.Contains(next) && IsInside(next.x, next.y))
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            return origin;
        }

        private static readonly Vector2Int[] _cardinalDirs =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        private Vector3Int GetCellForNode(MapNodeState node)
        {
            // MapNodeState의 Depth/RowIndex는 현재 랜덤 배치된 실제 타일 좌표로 사용한다.
            return new Vector3Int(node.Depth, node.RowIndex, 0);
        }

        private TileBase GetEventTile(NodeType type)
        {
            return type switch
            {
                NodeType.Start => startTile,
                NodeType.Battle => battleTile,
                NodeType.Rest => restTile,
                NodeType.Upgrade => upgradeTile,
                NodeType.Boss => bossTile,
                NodeType.Event => eventTile,
                _ => null
            };
        }

        private void PaintLandBrush(Vector2Int center)
        {
            for (int x = center.x - pathBrushRadius; x <= center.x + pathBrushRadius; x++)
            {
                for (int y = center.y - pathBrushRadius; y <= center.y + pathBrushRadius; y++)
                {
                    if (IsInside(x, y) && Vector2Int.Distance(center, new Vector2Int(x, y)) <= pathBrushRadius + 0.25f)
                    {
                        landMap[x, y] = true;
                        blockedHoleCells.Remove(new Vector2Int(x, y));
                    }
                }
            }
        }

        private bool IsCoast(int x, int y)
        {
            for (int offsetX = -1; offsetX <= 1; offsetX++)
            {
                for (int offsetY = -1; offsetY <= 1; offsetY++)
                {
                    int checkX = x + offsetX;
                    int checkY = y + offsetY;
                    if (!IsInside(checkX, checkY) || !landMap[checkX, checkY])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsNearProtectedNode(Vector2Int cell, int safeRadius)
        {
            if (safeRadius <= 0 || protectedNodeCells.Count == 0)
            {
                return false;
            }

            foreach (Vector2Int protectedCell in protectedNodeCells)
            {
                if (Vector2Int.Distance(cell, protectedCell) <= safeRadius)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsNearBlockedHole(Vector2Int cell, int safeRadius)
        {
            if (safeRadius <= 0 || blockedHoleCells.Count == 0)
            {
                return false;
            }

            foreach (Vector2Int blockedHoleCell in blockedHoleCells)
            {
                if (Vector2Int.Distance(cell, blockedHoleCell) <= safeRadius)
                {
                    return true;
                }
            }

            return false;
        }

        private void SpawnLandDecoration(int x, int y, System.Random random)
        {
            GameObject prefab = PickPrefab(landDecorationPrefabs, random);
            if (prefab == null)
            {
                return;
            }

            Transform parent = GetLandDecorationRoot();
            // 장식 오브젝트는 선택된 랜드 타일 한 칸의 중앙에 정확히 배치한다.
            Vector3 spawnPosition = groundTilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));

            // 내부 장식은 타일맵과 별도로 스프라이트 프리팹을 배치해 랜덤 월드에 입체감을 더한다.
            GameObject decorationObject = Instantiate(prefab, spawnPosition, Quaternion.identity, parent);
            decorationObject.name = $"{prefab.name}_{x}_{y}";
            ApplyLandDecorationSorting(decorationObject, spawnPosition.y);
            spawnedLandDecorations.Add(decorationObject);
            OccupyObjectCell(new Vector2Int(x, y));

            if (IsPlayerHideDecoration(prefab))
            {
                // Bushe 장식 칸에 파티가 있으면 적 감지에서 은신 상태로 취급한다.
                playerHideCells.Add(new Vector2Int(x, y));
            }

            if (IsRockDecoration(prefab))
            {
                // Rock 장식이 있는 타일은 이동 불가 처리한다.
                rockBlockedCells.Add(new Vector2Int(x, y));
            }
        }

        private bool IsPlayerHideDecoration(GameObject prefab)
        {
            return prefab != null && prefab.name.StartsWith("Bushe", System.StringComparison.OrdinalIgnoreCase);
        }

        private bool IsRockDecoration(GameObject prefab)
        {
            return prefab != null && prefab.name.StartsWith("Rock", System.StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyLandDecorationSorting(GameObject decorationObject, float worldY)
        {
            if (decorationObject == null)
            {
                return;
            }

            int yOrder = landDecorationSortingBaseOrder - Mathf.RoundToInt(worldY * landDecorationSortingOrderPerCell);
            Renderer[] renderers = decorationObject.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                // y가 낮은 장식일수록 더 높은 sortingOrder를 부여해 앞쪽에 보이게 한다.
                renderers[i].sortingOrder += yOrder;
            }
        }

        private Transform GetLandDecorationRoot()
        {
            if (landDecorationRoot != null)
            {
                return landDecorationRoot;
            }

            GameObject rootObject = new GameObject("LandDecorations");
            rootObject.transform.SetParent(transform, false);
            landDecorationRoot = rootObject.transform;
            return landDecorationRoot;
        }

        private void ClearSpawnedLandDecorations()
        {
            for (int i = spawnedLandDecorations.Count - 1; i >= 0; i--)
            {
                if (spawnedLandDecorations[i] != null)
                {
                    Destroy(spawnedLandDecorations[i]);
                }
            }

            spawnedLandDecorations.Clear();
        }

        private void PaintWaterDecoration(int x, int y, System.Random random)
        {
            if (waterDecorationPrefabs == null || waterDecorationPrefabs.Length == 0)
            {
                return;
            }

            if (random.NextDouble() > waterDecorationChance)
            {
                return;
            }

            // waterDecorationsOnlyNearCoast가 켜져 있으면 육지에 인접한 수면에만 배치한다.
            if (waterDecorationsOnlyNearCoast && !IsAdjacentToLand(x, y))
            {
                return;
            }

            SpawnWaterDecoration(x, y, random);
        }

        private bool IsAdjacentToLand(int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    if (IsLand(x + dx, y + dy))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void SpawnWaterDecoration(int x, int y, System.Random random)
        {
            GameObject prefab = PickPrefab(waterDecorationPrefabs, random);
            if (prefab == null)
            {
                return;
            }

            Transform parent = GetWaterDecorationRoot();
            Vector3 spawnPosition = groundTilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));

            GameObject decorationObject = Instantiate(prefab, spawnPosition, Quaternion.identity, parent);
            decorationObject.name = $"{prefab.name}_{x}_{y}";
            ApplyWaterDecorationSorting(decorationObject, spawnPosition.y);
            spawnedWaterDecorations.Add(decorationObject);
        }

        private void ApplyWaterDecorationSorting(GameObject decorationObject, float worldY)
        {
            if (decorationObject == null)
            {
                return;
            }

            int yOrder = waterDecorationSortingBaseOrder - Mathf.RoundToInt(worldY * waterDecorationSortingOrderPerCell);
            Renderer[] renderers = decorationObject.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sortingOrder += yOrder;
            }
        }

        private Transform GetWaterDecorationRoot()
        {
            if (waterDecorationRoot != null)
            {
                return waterDecorationRoot;
            }

            GameObject rootObject = new GameObject("WaterDecorations");
            rootObject.transform.SetParent(transform, false);
            waterDecorationRoot = rootObject.transform;
            return waterDecorationRoot;
        }

        private void ClearSpawnedWaterDecorations()
        {
            for (int i = spawnedWaterDecorations.Count - 1; i >= 0; i--)
            {
                if (spawnedWaterDecorations[i] != null)
                {
                    Destroy(spawnedWaterDecorations[i]);
                }
            }

            spawnedWaterDecorations.Clear();
        }

        private TileBase PickTile(TileBase[] tiles, System.Random random)
        {
            if (tiles == null || tiles.Length == 0)
            {
                return null;
            }

            return tiles[random.Next(0, tiles.Length)];
        }

        private Tilemap GetWaterUnderCoastTilemap()
        {
            if (waterUnderCoastTile == null)
            {
                return null;
            }

            if (waterUnderCoastTilemap != null)
            {
                ConfigureWaterUnderCoastRenderer();
                return waterUnderCoastTilemap;
            }

            if (!autoCreateWaterUnderCoastTilemap || groundTilemap == null)
            {
                return null;
            }

            Transform parent = groundTilemap.transform.parent != null ? groundTilemap.transform.parent : groundTilemap.transform;
            Transform existing = parent.Find("WaterUnderCoastTilemap");
            if (existing != null)
            {
                waterUnderCoastTilemap = existing.GetComponent<Tilemap>();
            }

            if (waterUnderCoastTilemap == null)
            {
                GameObject tilemapObject = new GameObject("WaterUnderCoastTilemap", typeof(Tilemap), typeof(TilemapRenderer));
                tilemapObject.transform.SetParent(parent, false);
                tilemapObject.transform.localPosition = groundTilemap.transform.localPosition;
                tilemapObject.transform.localRotation = groundTilemap.transform.localRotation;
                tilemapObject.transform.localScale = groundTilemap.transform.localScale;
                waterUnderCoastTilemap = tilemapObject.GetComponent<Tilemap>();
            }

            ConfigureWaterUnderCoastRenderer();
            return waterUnderCoastTilemap;
        }

        private void ConfigureWaterUnderCoastRenderer()
        {
            if (waterUnderCoastTilemap == null || groundTilemap == null)
            {
                return;
            }

            waterUnderCoastTilemapRenderer = waterUnderCoastTilemapRenderer != null
                ? waterUnderCoastTilemapRenderer
                : waterUnderCoastTilemap.GetComponent<TilemapRenderer>();
            TilemapRenderer groundRenderer = groundTilemap.GetComponent<TilemapRenderer>();
            if (waterUnderCoastTilemapRenderer == null || groundRenderer == null)
            {
                return;
            }

            waterUnderCoastTilemapRenderer.sortingLayerID = groundRenderer.sortingLayerID;
            waterUnderCoastTilemapRenderer.sortingOrder = groundRenderer.sortingOrder + waterUnderCoastSortingOrderOffset;
            waterUnderCoastTilemapRenderer.mode = groundRenderer.mode;
        }

        private Tilemap GetUpperTerrainTilemap()
        {
            if (upperTerrainRuleTile == null && thirdFloorTerrainRuleTile == null)
            {
                return null;
            }

            if (upperTerrainTilemap != null)
            {
                ConfigureLayeredTerrainRenderer(upperTerrainTilemap, ref upperTerrainTilemapRenderer, upperTerrainSortingOrderOffset);
                return upperTerrainTilemap;
            }

            if (!autoCreateLayeredTerrainTilemaps)
            {
                return null;
            }

            upperTerrainTilemap = GetOrCreateSiblingTilemap("UpperTerrainTilemap");
            ConfigureLayeredTerrainRenderer(upperTerrainTilemap, ref upperTerrainTilemapRenderer, upperTerrainSortingOrderOffset);
            return upperTerrainTilemap;
        }

        private Tilemap GetCliffTilemap()
        {
            if (!HasAnyCliffTile())
            {
                return null;
            }

            if (cliffTilemap != null)
            {
                ConfigureLayeredTerrainRenderer(cliffTilemap, ref cliffTilemapRenderer, cliffSortingOrderOffset);
                return cliffTilemap;
            }

            if (!autoCreateLayeredTerrainTilemaps)
            {
                return null;
            }

            cliffTilemap = GetOrCreateSiblingTilemap("CliffTilemap");
            ConfigureLayeredTerrainRenderer(cliffTilemap, ref cliffTilemapRenderer, cliffSortingOrderOffset);
            return cliffTilemap;
        }

        private Tilemap GetOrCreateSiblingTilemap(string tilemapName)
        {
            if (groundTilemap == null)
            {
                return null;
            }

            Transform parent = groundTilemap.transform.parent != null ? groundTilemap.transform.parent : groundTilemap.transform;
            Transform existing = parent.Find(tilemapName);
            if (existing != null)
            {
                Tilemap existingTilemap = existing.GetComponent<Tilemap>();
                if (existingTilemap != null)
                {
                    return existingTilemap;
                }
            }

            GameObject tilemapObject = new GameObject(tilemapName, typeof(Tilemap), typeof(TilemapRenderer));
            tilemapObject.transform.SetParent(parent, false);
            tilemapObject.transform.localPosition = groundTilemap.transform.localPosition;
            tilemapObject.transform.localRotation = groundTilemap.transform.localRotation;
            tilemapObject.transform.localScale = groundTilemap.transform.localScale;
            return tilemapObject.GetComponent<Tilemap>();
        }

        private void ConfigureLayeredTerrainRenderer(Tilemap tilemap, ref TilemapRenderer cachedRenderer, int sortingOrderOffset)
        {
            if (tilemap == null || groundTilemap == null)
            {
                return;
            }

            cachedRenderer = cachedRenderer != null ? cachedRenderer : tilemap.GetComponent<TilemapRenderer>();
            TilemapRenderer groundRenderer = groundTilemap.GetComponent<TilemapRenderer>();
            if (cachedRenderer == null || groundRenderer == null)
            {
                return;
            }

            cachedRenderer.sortingLayerID = groundRenderer.sortingLayerID;
            cachedRenderer.sortingOrder = groundRenderer.sortingOrder + sortingOrderOffset;
            cachedRenderer.mode = groundRenderer.mode;
        }

        private void ConfigureEventTilemapRenderer()
        {
            if (eventTilemap == null || groundTilemap == null)
            {
                return;
            }

            eventTilemapRenderer = eventTilemapRenderer != null ? eventTilemapRenderer : eventTilemap.GetComponent<TilemapRenderer>();
            TilemapRenderer groundRenderer = groundTilemap.GetComponent<TilemapRenderer>();
            if (eventTilemapRenderer == null || groundRenderer == null)
            {
                return;
            }

            // 이벤트 아이콘은 2/3층 지형과 절벽 위에 보여야 하므로 지형 레이어보다 높은 순서로 둔다.
            eventTilemapRenderer.sortingLayerID = groundRenderer.sortingLayerID;
            eventTilemapRenderer.sortingOrder = groundRenderer.sortingOrder + eventTileSortingOrderOffset;
            eventTilemapRenderer.mode = groundRenderer.mode;
        }

        public bool TryGetMonsterEncounter(Vector3Int cell, out MapMonsterEncounter encounter)
        {
            EnsureMonsterSpawner();
            return monsterSpawner.TryGetMonsterEncounter(cell, out encounter);
        }

        public bool RemoveMonsterAtCell(Vector3Int cell)
        {
            EnsureMonsterSpawner();
            return monsterSpawner.RemoveMonsterAtCell(cell);
        }

        public IEnumerator RunMonsterTurnRoutine(Vector3Int partyCell, System.Action<bool> onComplete)
        {
            EnsureMonsterSpawner();
            yield return monsterSpawner.RunEnemyTurnRoutine(partyCell, onComplete);
        }

        private GameObject PickPrefab(GameObject[] prefabs, System.Random random)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                return null;
            }

            return prefabs[random.Next(0, prefabs.Length)];
        }

        public bool CanPlaceWorldObject(Vector2Int cell, int nodeSafeRadius, bool onlyInside)
        {
            if (!IsLand(cell.x, cell.y)
                || protectedNodeCells.Contains(cell)
                || occupiedObjectCells.Contains(cell)
                || cliffBlockedCells.Contains(cell)
                || IsBelowHigherTerrain(cell))
            {
                return false;
            }

            if (IsNearProtectedNode(cell, nodeSafeRadius))
            {
                return false;
            }

            if (onlyInside && IsCoast(cell.x, cell.y))
            {
                return false;
            }

            return true;
        }

        public void OccupyObjectCell(Vector2Int cell)
        {
            occupiedObjectCells.Add(cell);
        }

        public void ReleaseObjectCell(Vector2Int cell)
        {
            occupiedObjectCells.Remove(cell);
        }

        public Vector3 GetCellCenterWorld(Vector2Int cell)
        {
            return groundTilemap.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));
        }

        public Bounds GetCellBoundsWorld(Vector3Int cell)
        {
            if (groundTilemap == null)
            {
                return new Bounds(cell, Vector3.one);
            }

            Vector3 center = groundTilemap.GetCellCenterWorld(cell);
            return new Bounds(center, groundTilemap.cellSize);
        }

        private void DrawNodeFootprintGizmo(CoopSessionManager manager, MapNodeState node)
        {
            RectInt footprintRect = manager.GetNodeFootprintRect(node);
            if (footprintRect.width <= 0 || footprintRect.height <= 0)
            {
                return;
            }

            Color debugColor = GetNodeFootprintDebugColor(node);
            Gizmos.color = debugColor;

            for (int x = footprintRect.xMin; x < footprintRect.xMax; x++)
            {
                for (int y = footprintRect.yMin; y < footprintRect.yMax; y++)
                {
                    Bounds bounds = GetCellBoundsWorld(new Vector3Int(x, y, 0));
                    bounds.center += Vector3.forward * 0.02f;
                    Gizmos.DrawCube(bounds.center, bounds.size);

                    Gizmos.color = new Color(debugColor.r, debugColor.g, debugColor.b, 0.9f);
                    Gizmos.DrawWireCube(bounds.center, bounds.size);
                    Gizmos.color = debugColor;
                }
            }
        }

        private void RefreshNodeFootprintDebug()
        {
            ClearNodeFootprintDebug();

            if (!showNodeFootprintDebug || groundTilemap == null)
            {
                return;
            }

            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.MapNodes == null || manager.MapNodes.Count == 0)
            {
                return;
            }

            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                CreateNodeFootprintDebugLine(manager, manager.MapNodes[i]);
            }
        }

        private void CreateNodeFootprintDebugLine(CoopSessionManager manager, MapNodeState node)
        {
            RectInt footprintRect = manager.GetNodeFootprintRect(node);
            if (footprintRect.width <= 0 || footprintRect.height <= 0)
            {
                return;
            }

            Bounds minBounds = GetCellBoundsWorld(new Vector3Int(footprintRect.xMin, footprintRect.yMin, 0));
            Bounds maxBounds = GetCellBoundsWorld(new Vector3Int(footprintRect.xMax - 1, footprintRect.yMax - 1, 0));
            float z = transform.position.z + nodeFootprintDebugZOffset;

            Vector3 bottomLeft = new Vector3(minBounds.min.x, minBounds.min.y, z);
            Vector3 topLeft = new Vector3(minBounds.min.x, maxBounds.max.y, z);
            Vector3 topRight = new Vector3(maxBounds.max.x, maxBounds.max.y, z);
            Vector3 bottomRight = new Vector3(maxBounds.max.x, minBounds.min.y, z);

            LineRenderer line = CreateNodeFootprintLine(node);
            line.positionCount = 5;
            line.SetPosition(0, bottomLeft);
            line.SetPosition(1, topLeft);
            line.SetPosition(2, topRight);
            line.SetPosition(3, bottomRight);
            line.SetPosition(4, bottomLeft);
        }

        private LineRenderer CreateNodeFootprintLine(MapNodeState node)
        {
            GameObject lineObject = new GameObject($"NodeFootprint_{node.NodeId}_{node.Type}", typeof(LineRenderer));
            lineObject.transform.SetParent(GetNodeFootprintDebugRoot(), false);

            LineRenderer line = lineObject.GetComponent<LineRenderer>();
            Color debugColor = GetNodeFootprintDebugColor(node);
            line.useWorldSpace = true;
            line.startWidth = nodeFootprintDebugLineWidth;
            line.endWidth = nodeFootprintDebugLineWidth;
            line.startColor = debugColor;
            line.endColor = debugColor;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.sortingLayerName = "Background";
            line.sortingOrder = 20000;
            nodeFootprintDebugLines.Add(line);
            return line;
        }

        private Color GetNodeFootprintDebugColor(MapNodeState node)
        {
            Color color = GetNodeTypeDebugColor(node.Type);
            if (node.IsCleared)
            {
                color.a = Mathf.Min(color.a, clearedNodeFootprintDebugAlpha);
            }

            return color;
        }

        private Color GetNodeTypeDebugColor(NodeType nodeType)
        {
            for (int i = 0; i < nodeFootprintDebugColors.Length; i++)
            {
                if (nodeFootprintDebugColors[i].nodeType == nodeType)
                {
                    return nodeFootprintDebugColors[i].color;
                }
            }

            return new Color(0.2f, 1f, 1f, 0.9f);
        }

        private Transform GetNodeFootprintDebugRoot()
        {
            if (nodeFootprintDebugRoot != null)
            {
                return nodeFootprintDebugRoot;
            }

            GameObject rootObject = new GameObject("NodeFootprintDebug");
            rootObject.transform.SetParent(transform, false);
            nodeFootprintDebugRoot = rootObject.transform;
            return nodeFootprintDebugRoot;
        }

        private void ClearNodeFootprintDebug()
        {
            for (int i = nodeFootprintDebugLines.Count - 1; i >= 0; i--)
            {
                if (nodeFootprintDebugLines[i] != null)
                {
                    Destroy(nodeFootprintDebugLines[i].gameObject);
                }
            }

            nodeFootprintDebugLines.Clear();

            if (nodeFootprintDebugRoot != null && nodeFootprintDebugRoot.childCount == 0)
            {
                Destroy(nodeFootprintDebugRoot.gameObject);
                nodeFootprintDebugRoot = null;
            }
        }

        public bool IsWalkableCell(Vector2Int cell)
        {
            if (!IsLand(cell.x, cell.y))
            {
                return false;
            }

            // Rock/절벽 장식이 놓인 타일은 이동 불가로 처리한다.
            return !rockBlockedCells.Contains(cell) && !cliffBlockedCells.Contains(cell);
        }

        public bool CanMoveBetweenCells(Vector2Int fromCell, Vector2Int toCell)
        {
            if (!IsWalkableCell(toCell))
            {
                return false;
            }

            int fromHeight = GetTerrainHeight(fromCell.x, fromCell.y);
            int toHeight = GetTerrainHeight(toCell.x, toCell.y);
            if (fromHeight == toHeight)
            {
                return true;
            }

            // 높이 차가 있는 이동은 계단 셀을 거칠 때만 허용한다.
            return Mathf.Abs(fromHeight - toHeight) == 1 && (stairCells.Contains(fromCell) || stairCells.Contains(toCell));
        }

        public bool IsPlayerHiddenAtCell(Vector2Int cell)
        {
            return playerHideCells.Contains(cell);
        }

        private bool IsInside(int x, int y)
        {
            return x >= 0 && x < width && y >= 0 && y < height;
        }

        private bool IsLand(int x, int y)
        {
            return landMap != null && IsInside(x, y) && landMap[x, y];
        }

        private int GetTerrainHeight(int x, int y)
        {
            if (heightMap == null || !IsInside(x, y) || !IsLand(x, y))
            {
                return 0;
            }

            return heightMap[x, y];
        }

        private bool IsBelowHigherTerrain(Vector2Int cell)
        {
            int currentHeight = GetTerrainHeight(cell.x, cell.y);
            return GetTerrainHeight(cell.x, cell.y + 1) > currentHeight;
        }
    }
}
