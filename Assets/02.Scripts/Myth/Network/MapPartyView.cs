using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace TurnRPG.Network
{
    public class MapPartyView : MonoBehaviour
    {
        private const string RendererChildName = "Renderer";

        [System.Serializable]
        private class PartyVisualConfig
        {
            [SerializeField] private CharacterRole role;
            [SerializeField] private Sprite fallbackSprite;
            [SerializeField] private RuntimeAnimatorController animatorController;

            public CharacterRole Role => role;
            public Sprite FallbackSprite => fallbackSprite;
            public RuntimeAnimatorController AnimatorController => animatorController;
        }

        [Header("References")]
        [SerializeField] private Tilemap groundTilemap;
        [SerializeField] private Tilemap moveRangeTilemap;
        [SerializeField] private Transform partyVisual;

        [Header("Party Visual")]
        [SerializeField] private Sprite partySprite;
        [SerializeField] private PartyVisualConfig[] partyVisuals;
        [SerializeField] private Vector3 partyWorldOffset = new Vector3(0f, 0.25f, 0f);
        [SerializeField] private string partySortingLayerName = "Background";
        [SerializeField] private int partySortingOrder = 50;
        [SerializeField] private float moveAnimationDuration = 0.25f;

        [Header("Move Range")]
        [SerializeField] private TileBase moveRangeTile;
        [SerializeField] private int moveRange = 3;
        [SerializeField] private bool useOutlineMoveRange = true;
        [SerializeField] private Material moveRangeLineMaterial;
        [SerializeField] private Color moveRangeLineColor = new Color(0.2f, 0.9f, 1f, 0.9f);
        [SerializeField] private float moveRangeLineWidth = 0.06f;
        [SerializeField] private float moveRangeLineZOffset = -0.05f;
        [SerializeField]
        private Vector3Int[] cardinalDirections =
        {
            new Vector3Int(0, 1, 0),
            new Vector3Int(1, 0, 0),
            new Vector3Int(0, -1, 0),
            new Vector3Int(-1, 0, 0)
        };

        private Vector3Int currentPartyCell;
        private readonly HashSet<Vector3Int> reachableCells = new HashSet<Vector3Int>();
        private readonly List<LineRenderer> moveRangeLines = new List<LineRenderer>();
        private static readonly int IsWalkingHash = Animator.StringToHash("isWalking");
        private bool isMoveRangeVisible;
        private bool hasPlacedParty;
        private CharacterRole appliedVisualRole = CharacterRole.None;
        private Coroutine moveCoroutine;
        private bool hasPendingArrivalNotification;
        private Vector3Int pendingArrivalCell;

        private void Awake()
        {
            EnsurePartyVisual();
        }

        private void Update()
        {
            if (TryGetPressedScreenPosition(out Vector2 screenPosition, out int pointerId))
            {
                HandleMapClick(screenPosition, pointerId);
            }
        }

        private void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
            StopMoveAnimation();
            ClearMoveRange();
        }

        public void Refresh()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || groundTilemap == null)
            {
                return;
            }

            if (manager.TryGetPartyCell(out Vector3Int syncedPartyCell))
            {
                currentPartyCell = syncedPartyCell;
            }
            else if (manager.TryGetNode(manager.CurrentNodeId.Value, out MapNodeState currentNode))
            {
                currentPartyCell = new Vector3Int(currentNode.Depth, currentNode.RowIndex, 0);
            }
            else
            {
                return;
            }

            ApplyHostPartyVisual(manager);
            PlaceParty(currentPartyCell);
            HideMoveRange();
        }

        public bool IsPartyVisualAtCell(Vector3Int cell)
        {
            if (groundTilemap == null || partyVisual == null || moveCoroutine != null)
            {
                return false;
            }

            Vector3 targetPosition = groundTilemap.GetCellCenterWorld(cell) + partyWorldOffset;
            return Vector3.Distance(partyVisual.position, targetPosition) <= 0.01f;
        }

        private void HandleMapClick(Vector2 screenPosition, int pointerId)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (groundTilemap == null || IsPointerOverUi(pointerId) || IsMapInputLocked(manager))
            {
                return;
            }

            Vector3Int clickedCell = GetScreenCell(screenPosition);
            if (clickedCell == currentPartyCell)
            {
                ToggleMoveRange();
                return;
            }

            if (isMoveRangeVisible && reachableCells.Contains(clickedCell))
            {
                MovePartyToCell(clickedCell);
            }
        }

        private void Subscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.MapStateChanged += Refresh;
            CoopSessionManager.Instance.PartyStateChanged += Refresh;
        }

        private void Unsubscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.MapStateChanged -= Refresh;
            CoopSessionManager.Instance.PartyStateChanged -= Refresh;
        }

        private void EnsurePartyVisual()
        {
            if (partyVisual == null)
            {
                GameObject partyObject = new GameObject("PartyVisual", typeof(Animator));
                partyObject.transform.SetParent(transform, false);
                partyVisual = partyObject.transform;
            }

            if (!partyVisual.TryGetComponent(out Animator _))
            {
                partyVisual.gameObject.AddComponent<Animator>();
            }

            SpriteRenderer spriteRenderer = EnsurePartyRenderer();
            spriteRenderer.sortingLayerName = partySortingLayerName;
            spriteRenderer.sortingOrder = partySortingOrder;
        }

        private SpriteRenderer EnsurePartyRenderer()
        {
            Transform rendererTransform = partyVisual.Find(RendererChildName);
            if (rendererTransform == null)
            {
                GameObject rendererObject = new GameObject(RendererChildName, typeof(SpriteRenderer));
                rendererTransform = rendererObject.transform;
                rendererTransform.SetParent(partyVisual, false);
            }

            SpriteRenderer renderer = rendererTransform.GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = rendererTransform.gameObject.AddComponent<SpriteRenderer>();
            }

            if (partyVisual.TryGetComponent(out SpriteRenderer rootRenderer))
            {
                if (renderer.sprite == null)
                {
                    renderer.sprite = rootRenderer.sprite != null ? rootRenderer.sprite : partySprite;
                }

                // 캐릭터 애니메이션 클립은 "Renderer" 자식의 SpriteRenderer를 대상으로 한다.
                rootRenderer.enabled = false;
            }
            else if (renderer.sprite == null)
            {
                renderer.sprite = partySprite;
            }

            return renderer;
        }

        private void PlaceParty(Vector3Int cell)
        {
            EnsurePartyVisual();
            if (partyVisual == null)
            {
                return;
            }

            // 현재 노드 좌표를 Tilemap 셀 좌표로 해석해 파티 스프라이트를 배치한다.
            partyVisual.gameObject.SetActive(true);
            Vector3 targetPosition = groundTilemap.GetCellCenterWorld(cell) + partyWorldOffset;
            bool shouldNotifyArrival = hasPlacedParty && Vector3.Distance(partyVisual.position, targetPosition) > 0.01f;
            if (!hasPlacedParty || moveAnimationDuration <= 0f)
            {
                StopMoveAnimation();
                partyVisual.position = targetPosition;
                SetWalking(false);
                hasPlacedParty = true;
                if (shouldNotifyArrival)
                {
                    NotifyArrivalAfterMove(cell);
                }

                PlayQueuedEnemyTurnIfReady();
                return;
            }

            StartMoveAnimation(cell, targetPosition);
            hasPlacedParty = true;
        }

        private void MovePartyToCell(Vector3Int targetCell)
        {
            HideMoveRange();
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null)
            {
                return;
            }

            manager.MovePartyToCell(targetCell);
            Debug.Log($"[MapPartyView] 파티 이동 요청 - Cell: {targetCell}");
        }

        private bool IsMapInputLocked(CoopSessionManager manager)
        {
            // 파티/적 이동 연출 중에는 다음 이동 입력을 받지 않는다.
            return moveCoroutine != null || (manager != null && manager.IsMapEnemyTurnPlaying);
        }

        private void ToggleMoveRange()
        {
            if (isMoveRangeVisible)
            {
                HideMoveRange();
            }
            else
            {
                ShowMoveRange();
            }
        }

        private void ShowMoveRange()
        {
            DrawMoveRange(currentPartyCell);
            isMoveRangeVisible = true;
        }

        private void HideMoveRange()
        {
            ClearMoveRange();
            reachableCells.Clear();
            isMoveRangeVisible = false;
        }

        private void DrawMoveRange(Vector3Int originCell)
        {
            ClearMoveRange();
            reachableCells.Clear();

            Queue<Vector3Int> openCells = new Queue<Vector3Int>();
            Dictionary<Vector3Int, int> distances = new Dictionary<Vector3Int, int>();
            openCells.Enqueue(originCell);
            distances[originCell] = 0;

            // 기본 이동은 상하좌우 기준이며, moveRange 안의 육지 타일만 표시한다.
            while (openCells.Count > 0)
            {
                Vector3Int currentCell = openCells.Dequeue();
                int distance = distances[currentCell];
                if (distance >= moveRange)
                {
                    continue;
                }

                for (int i = 0; i < cardinalDirections.Length; i++)
                {
                    Vector3Int targetCell = currentCell + cardinalDirections[i];
                    if (distances.ContainsKey(targetCell) || !CanMoveBetweenCells(currentCell, targetCell))
                    {
                        continue;
                    }

                    distances[targetCell] = distance + 1;
                    reachableCells.Add(targetCell);
                    openCells.Enqueue(targetCell);
                }
            }

            if (useOutlineMoveRange)
            {
                DrawMoveRangeOutline();
                return;
            }

            if (moveRangeTilemap == null || moveRangeTile == null)
            {
                return;
            }

            foreach (Vector3Int reachableCell in reachableCells)
            {
                moveRangeTilemap.SetTile(reachableCell, moveRangeTile);
            }
        }

        private void ClearMoveRange()
        {
            if (moveRangeTilemap != null)
            {
                moveRangeTilemap.ClearAllTiles();
            }

            for (int i = moveRangeLines.Count - 1; i >= 0; i--)
            {
                if (moveRangeLines[i] != null)
                {
                    Destroy(moveRangeLines[i].gameObject);
                }
            }

            moveRangeLines.Clear();
        }

        private void DrawMoveRangeOutline()
        {
            // 현재 파티 셀도 내부 영역으로 취급해 파티가 서 있는 타일 둘레에는 선을 그리지 않는다.
            HashSet<Vector3Int> outlineCells = new HashSet<Vector3Int>(reachableCells)
            {
                currentPartyCell
            };

            foreach (Vector3Int reachableCell in reachableCells)
            {
                AddBoundaryLineIfNeeded(reachableCell, Vector3Int.up, outlineCells);
                AddBoundaryLineIfNeeded(reachableCell, Vector3Int.right, outlineCells);
                AddBoundaryLineIfNeeded(reachableCell, Vector3Int.down, outlineCells);
                AddBoundaryLineIfNeeded(reachableCell, Vector3Int.left, outlineCells);
            }
        }

        private void AddBoundaryLineIfNeeded(Vector3Int cell, Vector3Int direction, HashSet<Vector3Int> outlineCells)
        {
            Vector3Int neighborCell = cell + direction;
            if (outlineCells.Contains(neighborCell))
            {
                return;
            }

            Vector3[] points = GetCellEdgeWorldPoints(cell, direction);
            LineRenderer line = CreateMoveRangeLine();
            line.SetPosition(0, points[0]);
            line.SetPosition(1, points[1]);
        }

        private LineRenderer CreateMoveRangeLine()
        {
            GameObject lineObject = new GameObject("MoveRangeOutline", typeof(LineRenderer));
            lineObject.transform.SetParent(transform, false);

            LineRenderer line = lineObject.GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = moveRangeLineWidth;
            line.endWidth = moveRangeLineWidth;
            line.startColor = moveRangeLineColor;
            line.endColor = moveRangeLineColor;
            line.sortingLayerName = partySortingLayerName;
            line.sortingOrder = partySortingOrder - 1;
            line.material = moveRangeLineMaterial != null ? moveRangeLineMaterial : new Material(Shader.Find("Sprites/Default"));
            moveRangeLines.Add(line);
            return line;
        }

        private Vector3[] GetCellEdgeWorldPoints(Vector3Int cell, Vector3Int direction)
        {
            Vector3 center = groundTilemap.GetCellCenterWorld(cell);
            Vector3 halfSize = groundTilemap.cellSize * 0.5f;
            center.z += moveRangeLineZOffset;

            Vector3 topLeft = center + new Vector3(-halfSize.x, halfSize.y, 0f);
            Vector3 topRight = center + new Vector3(halfSize.x, halfSize.y, 0f);
            Vector3 bottomLeft = center + new Vector3(-halfSize.x, -halfSize.y, 0f);
            Vector3 bottomRight = center + new Vector3(halfSize.x, -halfSize.y, 0f);

            if (direction == Vector3Int.up)
            {
                return new[] { topLeft, topRight };
            }

            if (direction == Vector3Int.right)
            {
                return new[] { topRight, bottomRight };
            }

            if (direction == Vector3Int.down)
            {
                return new[] { bottomRight, bottomLeft };
            }

            return new[] { bottomLeft, topLeft };
        }

        private bool IsWalkableCell(Vector3Int cell)
        {
            if (groundTilemap == null || !groundTilemap.HasTile(cell))
            {
                return false;
            }

            // Rock 장식 등 ProceduralWorldTilemap이 이동 불가로 지정한 셀을 차단한다.
            ProceduralWorldTilemap world = ProceduralWorldTilemap.Instance;
            if (world != null && !world.IsWalkableCell(new Vector2Int(cell.x, cell.y)))
            {
                return false;
            }

            return true;
        }

        private bool CanMoveBetweenCells(Vector3Int fromCell, Vector3Int toCell)
        {
            if (!IsWalkableCell(toCell))
            {
                return false;
            }

            ProceduralWorldTilemap world = ProceduralWorldTilemap.Instance;
            if (world == null)
            {
                return true;
            }

            return world.CanMoveBetweenCells(
                new Vector2Int(fromCell.x, fromCell.y),
                new Vector2Int(toCell.x, toCell.y));
        }

        private bool TryGetPressedScreenPosition(out Vector2 screenPosition, out int pointerId)
        {
            if (Touchscreen.current != null)
            {
                var touch = Touchscreen.current.primaryTouch;
                if (touch.press.wasPressedThisFrame)
                {
                    screenPosition = touch.position.ReadValue();
                    pointerId = touch.touchId.ReadValue();
                    return true;
                }
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                screenPosition = Mouse.current.position.ReadValue();
                pointerId = -1;
                return true;
            }

            screenPosition = default;
            pointerId = -1;
            return false;
        }

        private Vector3Int GetScreenCell(Vector2 screenPosition)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return Vector3Int.zero;
            }

            Vector3 worldPosition = camera.ScreenToWorldPoint(screenPosition);
            worldPosition.z = 0f;
            return groundTilemap.WorldToCell(worldPosition);
        }

        private bool IsPointerOverUi(int pointerId)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            // 모바일 터치는 fingerId 기준으로 UI 위 입력인지 확인한다.
            return pointerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(pointerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        private void ApplyHostPartyVisual(CoopSessionManager manager)
        {
            CharacterRole hostRole = GetHostRole(manager);
            if (hostRole == CharacterRole.None || hostRole == appliedVisualRole)
            {
                return;
            }

            if (!TryGetVisualConfig(hostRole, out PartyVisualConfig config))
            {
                return;
            }

            EnsurePartyVisual();
            SpriteRenderer spriteRenderer = EnsurePartyRenderer();
            Animator animator = partyVisual.GetComponent<Animator>();

            if (config.FallbackSprite != null)
            {
                spriteRenderer.sprite = config.FallbackSprite;
            }

            if (animator != null)
            {
                // 호스트가 선택한 캐릭터에 맞춰 맵 이동용 애니메이션 컨트롤러를 교체한다.
                animator.runtimeAnimatorController = config.AnimatorController;
                animator.Rebind();
                animator.Update(0f);
            }

            appliedVisualRole = hostRole;
        }

        private CharacterRole GetHostRole(CoopSessionManager manager)
        {
            if (manager == null || manager.Players == null)
            {
                return CharacterRole.None;
            }

            for (int i = 0; i < manager.Players.Count; i++)
            {
                PlayerSlotState player = manager.Players[i];
                if (player.ClientId == NetworkManager.ServerClientId && player.Role != CharacterRole.None)
                {
                    return player.Role;
                }
            }

            for (int i = 0; i < manager.Players.Count; i++)
            {
                if (manager.Players[i].Role != CharacterRole.None)
                {
                    return manager.Players[i].Role;
                }
            }

            return CharacterRole.None;
        }

        private bool TryGetVisualConfig(CharacterRole role, out PartyVisualConfig config)
        {
            if (partyVisuals != null)
            {
                for (int i = 0; i < partyVisuals.Length; i++)
                {
                    if (partyVisuals[i] != null && partyVisuals[i].Role == role)
                    {
                        config = partyVisuals[i];
                        return true;
                    }
                }
            }

            config = null;
            return false;
        }

        private void StartMoveAnimation(Vector3Int targetCell, Vector3 targetPosition)
        {
            StopMoveAnimation();
            UpdateVisualDirection(targetPosition.x - partyVisual.position.x);
            pendingArrivalCell = targetCell;
            hasPendingArrivalNotification = true;

            if (Vector3.Distance(partyVisual.position, targetPosition) <= 0.01f)
            {
                partyVisual.position = targetPosition;
                SetWalking(false);
                NotifyArrivalAfterMove(targetCell);
                PlayQueuedEnemyTurnIfReady();
                return;
            }

            moveCoroutine = StartCoroutine(MovePartyVisual(targetPosition));
        }

        private IEnumerator MovePartyVisual(Vector3 targetPosition)
        {
            Vector3 startPosition = partyVisual.position;
            float elapsed = 0f;
            SetWalking(true);

            while (elapsed < moveAnimationDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / moveAnimationDuration);
                partyVisual.position = Vector3.Lerp(startPosition, targetPosition, t);
                yield return null;
            }

            partyVisual.position = targetPosition;
            SetWalking(false);
            moveCoroutine = null;
            if (hasPendingArrivalNotification)
            {
                NotifyArrivalAfterMove(pendingArrivalCell);
            }

            PlayQueuedEnemyTurnIfReady();
        }

        private void StopMoveAnimation()
        {
            if (moveCoroutine != null)
            {
                StopCoroutine(moveCoroutine);
                moveCoroutine = null;
            }

            hasPendingArrivalNotification = false;
            SetWalking(false);
        }

        private void NotifyArrivalAfterMove(Vector3Int cell)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsHost)
            {
                return;
            }

            hasPendingArrivalNotification = false;
            // 서버는 이 알림을 받은 뒤에 전투/이벤트/적 턴을 처리한다.
            CoopSessionManager.Instance?.NotifyPartyArrivedAtCell(cell);
        }

        private void SetWalking(bool isWalking)
        {
            if (partyVisual == null || !partyVisual.TryGetComponent(out Animator animator) || animator.runtimeAnimatorController == null)
            {
                return;
            }

            animator.SetBool(IsWalkingHash, isWalking);
        }

        private void PlayQueuedEnemyTurnIfReady()
        {
            CoopSessionManager.Instance?.PlayQueuedMapEnemyTurn();
        }

        private void UpdateVisualDirection(float deltaX)
        {
            if (Mathf.Abs(deltaX) <= 0.01f)
            {
                return;
            }

            // 왼쪽으로 이동할 때는 캐릭터 스프라이트를 X축으로 뒤집는다.
            SpriteRenderer spriteRenderer = EnsurePartyRenderer();
            spriteRenderer.flipX = deltaX < 0f;
        }
    }
}
