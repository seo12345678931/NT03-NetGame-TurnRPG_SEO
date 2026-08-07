using System.Collections.Generic;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.Network
{
    public class NodeMapView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform mapRoot;
        [SerializeField] private RectTransform lineRoot;
        [SerializeField] private RectTransform nodeRoot;

        [Header("Layout")]
        [SerializeField] private Vector2 mapPadding = new Vector2(90f, 70f);
        [SerializeField] private Vector2 nodeSize = new Vector2(74f, 74f);
        [SerializeField] private float lineThickness = 5f;

        [Header("Colors")]
        [SerializeField] private Color availableColor = new Color(0.95f, 0.72f, 0.22f);
        [SerializeField] private Color currentColor = new Color(0.25f, 0.85f, 1f);
        [SerializeField] private Color clearedColor = new Color(0.45f, 0.6f, 0.45f);
        [SerializeField] private Color lockedColor = new Color(0.25f, 0.25f, 0.28f);
        [SerializeField] private Color bossColor = new Color(0.85f, 0.22f, 0.25f);
        [SerializeField] private Color lineColor = new Color(0.75f, 0.75f, 0.75f, 0.65f);
        [SerializeField] private Color activeLineColor = new Color(1f, 0.82f, 0.32f, 0.95f);
        [SerializeField] private Color eventColor = new Color(0f, 0f, 0f);

        private readonly Dictionary<int, RectTransform> nodeRects = new Dictionary<int, RectTransform>();
        private Coroutine rebuildCoroutine;

        private void Awake()
        {
            if (mapRoot == null)
            {
                mapRoot = transform as RectTransform;
            }

            EnsureRoots();
        }

        private void OnEnable()
        {
            Subscribe();
            RequestRebuild();
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (rebuildCoroutine != null)
            {
                StopCoroutine(rebuildCoroutine);
                rebuildCoroutine = null;
            }
        }

        public void RequestRebuild()
        {
            if (!isActiveAndEnabled || rebuildCoroutine != null)
            {
                return;
            }

            rebuildCoroutine = StartCoroutine(RebuildNextFrame());
        }

        private IEnumerator RebuildNextFrame()
        {
            // NetworkList 변경 이벤트가 한 프레임에 여러 번 오므로 Canvas 갱신 뒤 한 번만 다시 그린다.
            yield return null;
            rebuildCoroutine = null;
            Rebuild();
        }

        private void Rebuild()
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || mapRoot == null || lineRoot == null || nodeRoot == null)
            {
                return;
            }

            ClearChildren(lineRoot);
            ClearChildren(nodeRoot);
            nodeRects.Clear();

            if (manager.MapNodes == null || manager.MapNodes.Count == 0)
            {
                return;
            }

            Dictionary<int, MapNodeState> nodesById = CacheNodes(manager);
            int maxDepth = GetMaxDepth(manager);

            // 노드 버튼을 먼저 배치한 뒤, 저장된 위치를 기준으로 연결선을 그린다.
            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                CreateNode(manager.MapNodes[i], maxDepth);
            }

            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                DrawConnections(manager.MapNodes[i], nodesById, manager.CurrentNodeId.Value);
            }
        }

        private void Subscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.MapStateChanged += RequestRebuild;
        }

        private void Unsubscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.MapStateChanged -= RequestRebuild;
        }

        private void EnsureRoots()
        {
            if (mapRoot == null)
            {
                return;
            }

            if (lineRoot == null)
            {
                lineRoot = CreateLayer("Lines");
            }

            if (nodeRoot == null)
            {
                nodeRoot = CreateLayer("Nodes");
            }
        }

        private RectTransform CreateLayer(string layerName)
        {
            GameObject layerObject = new GameObject(layerName, typeof(RectTransform));
            RectTransform rectTransform = layerObject.GetComponent<RectTransform>();
            rectTransform.SetParent(mapRoot, false);
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            return rectTransform;
        }

        private Dictionary<int, MapNodeState> CacheNodes(CoopSessionManager manager)
        {
            Dictionary<int, MapNodeState> nodesById = new Dictionary<int, MapNodeState>();
            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                nodesById[manager.MapNodes[i].NodeId] = manager.MapNodes[i];
            }

            return nodesById;
        }

        private int GetMaxDepth(CoopSessionManager manager)
        {
            int maxDepth = 0;
            for (int i = 0; i < manager.MapNodes.Count; i++)
            {
                maxDepth = Mathf.Max(maxDepth, manager.MapNodes[i].Depth);
            }

            return maxDepth;
        }

        private void CreateNode(MapNodeState node, int maxDepth)
        {
            GameObject nodeObject = new GameObject($"Node_{node.NodeId}_{node.Type}", typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rectTransform = nodeObject.GetComponent<RectTransform>();
            rectTransform.SetParent(nodeRoot, false);
            rectTransform.sizeDelta = nodeSize;
            rectTransform.anchoredPosition = CalculateNodePosition(node, maxDepth);

            Image image = nodeObject.GetComponent<Image>();
            image.color = GetNodeColor(node);

            Button button = nodeObject.GetComponent<Button>();
            button.interactable = CanSelectNode(node);
            int nodeId = node.NodeId;
            button.onClick.AddListener(() => CoopSessionManager.Instance.MoveToNode(nodeId));

            Text label = CreateNodeLabel(rectTransform);
            label.text = GetNodeLabel(node);

            nodeRects[node.NodeId] = rectTransform;
        }

        private Text CreateNodeLabel(RectTransform parent)
        {
            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.SetParent(parent, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            Text label = labelObject.GetComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.fontSize = 18;
            label.fontStyle = FontStyle.Bold;
            label.raycastTarget = false;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return label;
        }

        private void DrawConnections(MapNodeState node, Dictionary<int, MapNodeState> nodesById, int currentNodeId)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null)
            {
                return;
            }

            for (int i = 0; i < 6; i++)
            {
                int neighborNodeId = node.GetNeighbor(i);
                if (neighborNodeId > node.NodeId)
                {
                    DrawConnection(node, neighborNodeId, nodesById, currentNodeId);
                }
            }
        }

        private void DrawConnection(MapNodeState fromNode, int toNodeId, Dictionary<int, MapNodeState> nodesById, int currentNodeId)
        {
            if (toNodeId < 0 || !nodesById.ContainsKey(toNodeId) || !nodeRects.ContainsKey(fromNode.NodeId) || !nodeRects.ContainsKey(toNodeId))
            {
                return;
            }

            GameObject lineObject = new GameObject($"Line_{fromNode.NodeId}_{toNodeId}", typeof(RectTransform), typeof(CanvasRenderer), typeof(NodeMapLineGraphic));
            RectTransform lineRect = lineObject.GetComponent<RectTransform>();
            lineRect.SetParent(lineRoot, false);
            lineRect.anchorMin = Vector2.zero;
            lineRect.anchorMax = Vector2.one;
            lineRect.offsetMin = Vector2.zero;
            lineRect.offsetMax = Vector2.zero;

            NodeMapLineGraphic line = lineObject.GetComponent<NodeMapLineGraphic>();
            Color color = fromNode.NodeId == currentNodeId ? activeLineColor : lineColor;
            line.SetLine(nodeRects[fromNode.NodeId].anchoredPosition, nodeRects[toNodeId].anchoredPosition, color, lineThickness);
        }

        private Vector2 CalculateNodePosition(MapNodeState node, int maxDepth)
        {
            Rect rect = mapRoot.rect;
            float usableWidth = Mathf.Max(1f, rect.width - mapPadding.x * 2f);
            float usableHeight = Mathf.Max(1f, rect.height - mapPadding.y * 2f);
            float x = -rect.width * 0.5f + mapPadding.x + usableWidth * (node.Depth / (float)Mathf.Max(1, maxDepth));
            float y = -usableHeight * 0.5f + usableHeight * (node.RowIndex / (float)Mathf.Max(1, node.NodesInDepth - 1));

            // 홀수 행을 살짝 오른쪽으로 밀어 헥스 타일처럼 인접 이동 맵을 표현한다.
            if (node.RowIndex % 2 != 0)
            {
                x += usableWidth / Mathf.Max(2f, maxDepth * 2f);
            }

            return new Vector2(x, y);
        }

        private bool CanSelectNode(MapNodeState node)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            return manager != null && manager.CanLocalHostSelectNode(node.NodeId);
        }

        private Color GetNodeColor(MapNodeState node)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager != null && node.NodeId == manager.CurrentNodeId.Value)
            {
                return currentColor;
            }

            if (node.Type == NodeType.Boss)
            {
                return bossColor;
            }

            if (node.Type == NodeType.Event)
            {
                return eventColor;
            }

            if (node.IsCleared)
            {
                return clearedColor;
            }

            return CanSelectNode(node) ? availableColor : lockedColor;
        }

        private string GetNodeLabel(MapNodeState node)
        {
            return node.Type switch
            {
                NodeType.Start => "시작",
                NodeType.Battle => "전투",
                NodeType.Rest => "휴식",
                NodeType.Upgrade => "강화",
                NodeType.Event => "이벤트",
                NodeType.Boss => "보스",
                _ => "?"
            };
        }

        private void ClearChildren(RectTransform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                child.SetParent(null, false);
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }
    }
}
