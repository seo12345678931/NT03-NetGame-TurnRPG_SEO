using System.Collections.Generic;
using UnityEngine;

namespace TurnRPG.Network
{
    public class MapNodeGenerator : MonoBehaviour
    {
        private const int NodeLandMargin = 1;

        [Header("Node Map")]
        [SerializeField] private int mapWidth = 56;
        [SerializeField] private int mapHeight = 32;
        [SerializeField] private int randomNodeCount = 16;
        [SerializeField] private int minNodeSpacing = 5;
        [SerializeField] private int extraLinksPerNode = 2;

        [Header("Land Mask")]
        [SerializeField] private Vector2 landCenterNormalized = new Vector2(0.52f, 0.52f);
        [SerializeField] private Vector2 landRadiusNormalized = new Vector2(0.43f, 0.38f);
        [SerializeField] private float landNoiseScale = 0.13f;
        [SerializeField] private float landNoiseStrength = 0.32f;

        [Header("Node Type Weights")]
        [SerializeField] private MapNodeTypeWeights nodeTypeWeights = new MapNodeTypeWeights { Battle = 55, Rest = 10, Upgrade = 15, Event = 20 };

        public MapGenerationSettings Settings => new MapGenerationSettings
        {
            MapWidth = mapWidth,
            MapHeight = mapHeight,
            RandomNodeCount = randomNodeCount,
            MinNodeSpacing = minNodeSpacing,
            ExtraLinksPerNode = extraLinksPerNode,
            LandCenterNormalized = landCenterNormalized,
            LandRadiusNormalized = landRadiusNormalized,
            LandNoiseScale = landNoiseScale,
            LandNoiseStrength = landNoiseStrength,
            NodeTypeWeights = nodeTypeWeights
        };

        public List<MapNodeState> Generate(int seed)
        {
            return Generate(seed, Settings);
        }

        public static List<MapNodeState> Generate(int seed, MapGenerationSettings settings)
        {
            Random.State previousState = Random.state;
            Random.InitState(seed);

            List<MapNodeState> generatedNodes = GenerateInternal(seed, settings);
            Random.state = previousState;
            return generatedNodes;
        }

        private static List<MapNodeState> GenerateInternal(int seed, MapGenerationSettings settings)
        {
            int width = Mathf.Max(5, settings.MapWidth);
            int height = Mathf.Max(4, settings.MapHeight);
            int nextNodeId = 0;
            List<MapNodeState> generatedNodes = new List<MapNodeState>();
            List<Vector2Int> usedPositions = new List<Vector2Int>();

            // 시작 노드는 화면 왼쪽 상단 쪽에서 출발하도록 선호 좌표를 잡는다.
            Vector2Int startPosition = FindNearestLandPosition(new Vector2Int(2, 4), width, height, settings, seed);
            Vector2Int bossPosition = FindNearestLandPosition(new Vector2Int(width - 3, height - 3), width, height, settings, seed);
            AddGeneratedNode(generatedNodes, usedPositions, ref nextNodeId, NodeType.Start, startPosition, height);
            AddRandomEventNodes(generatedNodes, usedPositions, ref nextNodeId, width, height, settings, seed);
            AddGeneratedNode(generatedNodes, usedPositions, ref nextNodeId, NodeType.Boss, bossPosition, height);

            EnsureWeightedMinimumNodeCounts(generatedNodes, settings);
            LinkRandomNodeGraph(generatedNodes, settings.ExtraLinksPerNode);
            return generatedNodes;
        }

        private static void AddRandomEventNodes(List<MapNodeState> generatedNodes, List<Vector2Int> usedPositions, ref int nextNodeId, int width, int height, MapGenerationSettings settings, int seed)
        {
            int targetCount = Mathf.Clamp(settings.RandomNodeCount, 4, width * height);
            int guard = width * height * 8;

            while (generatedNodes.Count < targetCount + 1 && guard-- > 0)
            {
                Vector2Int position = new Vector2Int(Random.Range(2, width - 2), Random.Range(2, height - 2));
                if (!IsInsideMainLandAreaWithMargin(position, width, height, settings, seed, NodeLandMargin)
                    || !CanPlaceNode(position, usedPositions, settings.MinNodeSpacing))
                {
                    continue;
                }

                NodeType nodeType = PickWorldNodeType(settings);
                AddGeneratedNode(generatedNodes, usedPositions, ref nextNodeId, nodeType, position, height);
            }
        }

        private static void AddGeneratedNode(List<MapNodeState> generatedNodes, List<Vector2Int> usedPositions, ref int nextNodeId, NodeType nodeType, Vector2Int position, int height)
        {
            usedPositions.Add(position);
            generatedNodes.Add(new MapNodeState(nextNodeId++, nodeType, position.x, position.y, height, -1, -1));
        }

        private static bool CanPlaceNode(Vector2Int position, List<Vector2Int> usedPositions, int minNodeSpacing)
        {
            for (int i = 0; i < usedPositions.Count; i++)
            {
                if (Vector2Int.Distance(usedPositions[i], position) < minNodeSpacing)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsInsideMainLandArea(Vector2Int position, int width, int height, MapGenerationSettings settings, int seed)
        {
            Vector2 center = new Vector2(width * settings.LandCenterNormalized.x, height * settings.LandCenterNormalized.y);
            float radiusX = width * settings.LandRadiusNormalized.x;
            float radiusY = height * settings.LandRadiusNormalized.y;
            float normalizedX = (position.x - center.x) / radiusX;
            float normalizedY = (position.y - center.y) / radiusY;
            float ellipseDistance = normalizedX * normalizedX + normalizedY * normalizedY;
            float noiseOffset = GetMapNoiseOffset(seed);
            float noise = Mathf.PerlinNoise((position.x + noiseOffset) * settings.LandNoiseScale, (position.y + noiseOffset) * settings.LandNoiseScale);
            float threshold = 1f + (noise - 0.5f) * settings.LandNoiseStrength;
            return ellipseDistance < threshold * 0.86f;
        }

        private static bool IsInsideMainLandAreaWithMargin(Vector2Int position, int width, int height, MapGenerationSettings settings, int seed, int margin)
        {
            for (int dx = -margin; dx <= margin; dx++)
            {
                for (int dy = -margin; dy <= margin; dy++)
                {
                    Vector2Int checkPosition = new Vector2Int(position.x + dx, position.y + dy);
                    if (checkPosition.x <= 0
                        || checkPosition.x >= width - 1
                        || checkPosition.y <= 0
                        || checkPosition.y >= height - 1
                        || !IsInsideMainLandArea(checkPosition, width, height, settings, seed))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static Vector2Int FindNearestLandPosition(Vector2Int preferredPosition, int width, int height, MapGenerationSettings settings, int seed)
        {
            if (IsInsideMainLandAreaWithMargin(preferredPosition, width, height, settings, seed, NodeLandMargin))
            {
                return preferredPosition;
            }

            Vector2Int bestPosition = preferredPosition;
            float bestDistance = float.MaxValue;

            // 시작/보스가 대륙 밖에 섬처럼 떨어지지 않도록 선호 위치와 가장 가까운 대륙 내부 좌표를 찾는다.
            for (int x = 2; x < width - 2; x++)
            {
                for (int y = 2; y < height - 2; y++)
                {
                    Vector2Int candidate = new Vector2Int(x, y);
                    // 노드는 해안/물 경계에서 최소 한 칸 안쪽에만 배치한다.
                    if (!IsInsideMainLandAreaWithMargin(candidate, width, height, settings, seed, NodeLandMargin))
                    {
                        continue;
                    }

                    float distance = Vector2Int.Distance(preferredPosition, candidate);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestPosition = candidate;
                    }
                }
            }

            return bestPosition;
        }

        private static float GetMapNoiseOffset(int seed)
        {
            return (seed % 10000) * 0.17f;
        }

        private static NodeType PickWorldNodeType(MapGenerationSettings settings)
        {
            return PickWeightedNodeType(settings.NodeTypeWeights);
        }

        private static NodeType PickWeightedNodeType(MapNodeTypeWeights weights)
        {
            int battleWeight = Mathf.Max(0, weights.Battle);
            int restWeight = Mathf.Max(0, weights.Rest);
            int upgradeWeight = Mathf.Max(0, weights.Upgrade);
            int eventWeight = Mathf.Max(0, weights.Event);
            int totalWeight = battleWeight + restWeight + upgradeWeight + eventWeight;

            if (totalWeight <= 0)
            {
                return NodeType.Battle;
            }

            // 각 노드 타입의 가중치를 기준으로 랜덤 노드 타입을 선택한다.
            int roll = Random.Range(0, totalWeight);
            if (roll < battleWeight)
            {
                return NodeType.Battle;
            }

            roll -= battleWeight;
            if (roll < restWeight)
            {
                return NodeType.Rest;
            }

            roll -= restWeight;
            if (roll < upgradeWeight)
            {
                return NodeType.Upgrade;
            }

            return NodeType.Event;
        }

        private static void EnsureWeightedMinimumNodeCounts(List<MapNodeState> generatedNodes, MapGenerationSettings settings)
        {
            int randomNodeCount = CountRandomNodes(generatedNodes);
            if (randomNodeCount <= 0)
            {
                return;
            }

            EnsureMinimumNodeType(generatedNodes, NodeType.Battle, settings.NodeTypeWeights, randomNodeCount);
            EnsureMinimumNodeType(generatedNodes, NodeType.Rest, settings.NodeTypeWeights, randomNodeCount);
            EnsureMinimumNodeType(generatedNodes, NodeType.Upgrade, settings.NodeTypeWeights, randomNodeCount);
            EnsureMinimumNodeType(generatedNodes, NodeType.Event, settings.NodeTypeWeights, randomNodeCount);
        }

        private static int CountRandomNodes(List<MapNodeState> generatedNodes)
        {
            int count = 0;
            for (int i = 0; i < generatedNodes.Count; i++)
            {
                if (generatedNodes[i].Type != NodeType.Start && generatedNodes[i].Type != NodeType.Boss)
                {
                    count++;
                }
            }

            return count;
        }

        private static int GetMinimumNodeCount(int targetWeight, MapNodeTypeWeights weights, int randomNodeCount)
        {
            int clampedWeight = Mathf.Max(0, targetWeight);
            if (clampedWeight <= 0)
            {
                return 0;
            }

            int totalWeight = Mathf.Max(0, weights.Battle)
                              + Mathf.Max(0, weights.Rest)
                              + Mathf.Max(0, weights.Upgrade)
                              + Mathf.Max(0, weights.Event);

            if (totalWeight <= 0)
            {
                return 0;
            }

            return Mathf.Max(1, Mathf.FloorToInt(randomNodeCount * (clampedWeight / (float)totalWeight)));
        }

        private static void EnsureMinimumNodeType(List<MapNodeState> generatedNodes, NodeType targetType, MapNodeTypeWeights weights, int randomNodeCount)
        {
            int minimumCount = GetMinimumNodeCount(GetNodeTypeWeight(targetType, weights), weights, randomNodeCount);
            if (minimumCount <= 0)
            {
                return;
            }

            int currentCount = CountNodesOfType(generatedNodes, targetType);
            while (currentCount < minimumCount)
            {
                int replacementIndex = FindReplacementNodeIndex(generatedNodes, targetType, weights, randomNodeCount);
                if (replacementIndex < 0)
                {
                    return;
                }

                // 가중치상 필요한 최소 개수를 맞추기 위해 여유가 있는 랜덤 노드 타입을 교체한다.
                MapNodeState node = generatedNodes[replacementIndex];
                node.Type = targetType;
                generatedNodes[replacementIndex] = node;
                currentCount++;
            }
        }

        private static int CountNodesOfType(List<MapNodeState> generatedNodes, NodeType nodeType)
        {
            int count = 0;
            for (int i = 0; i < generatedNodes.Count; i++)
            {
                if (generatedNodes[i].Type == nodeType)
                {
                    count++;
                }
            }

            return count;
        }

        private static int FindReplacementNodeIndex(List<MapNodeState> generatedNodes, NodeType targetType, MapNodeTypeWeights weights, int randomNodeCount)
        {
            int bestIndex = -1;
            int bestSurplusCount = 0;

            for (int i = 0; i < generatedNodes.Count; i++)
            {
                NodeType candidateType = generatedNodes[i].Type;
                if (candidateType == NodeType.Start || candidateType == NodeType.Boss || candidateType == targetType)
                {
                    continue;
                }

                int candidateTypeCount = CountNodesOfType(generatedNodes, candidateType);
                int candidateMinimumCount = GetMinimumNodeCount(GetNodeTypeWeight(candidateType, weights), weights, randomNodeCount);
                int surplusCount = candidateTypeCount - candidateMinimumCount;
                if (surplusCount > bestSurplusCount)
                {
                    bestSurplusCount = surplusCount;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private static int GetNodeTypeWeight(NodeType nodeType, MapNodeTypeWeights weights)
        {
            return nodeType switch
            {
                NodeType.Battle => weights.Battle,
                NodeType.Rest => weights.Rest,
                NodeType.Upgrade => weights.Upgrade,
                NodeType.Event => weights.Event,
                _ => 0
            };
        }

        private static void LinkRandomNodeGraph(List<MapNodeState> generatedNodes, int extraLinksPerNode)
        {
            List<int> route = BuildMainRoute(generatedNodes);
            for (int i = 0; i < route.Count - 1; i++)
            {
                LinkNodePair(generatedNodes, route[i], route[i + 1]);
            }

            for (int i = 0; i < generatedNodes.Count; i++)
            {
                List<int> nearestNodeIndices = GetNearestNodeIndices(generatedNodes, i, extraLinksPerNode);
                for (int linkIndex = 0; linkIndex < nearestNodeIndices.Count; linkIndex++)
                {
                    LinkNodePair(generatedNodes, i, nearestNodeIndices[linkIndex]);
                }
            }
        }

        private static List<int> BuildMainRoute(List<MapNodeState> generatedNodes)
        {
            List<int> route = new List<int>();
            int currentIndex = FindNodeIndexByType(generatedNodes, NodeType.Start);
            int bossIndex = FindNodeIndexByType(generatedNodes, NodeType.Boss);

            if (currentIndex < 0 || bossIndex < 0)
            {
                return route;
            }

            route.Add(currentIndex);
            int guard = generatedNodes.Count;
            while (currentIndex != bossIndex && guard-- > 0)
            {
                int nextIndex = FindNextRouteNode(generatedNodes, currentIndex, bossIndex, route);
                if (nextIndex < 0)
                {
                    nextIndex = bossIndex;
                }

                route.Add(nextIndex);
                currentIndex = nextIndex;
            }

            return route;
        }

        private static int FindNextRouteNode(List<MapNodeState> generatedNodes, int currentIndex, int bossIndex, List<int> route)
        {
            MapNodeState currentNode = generatedNodes[currentIndex];
            MapNodeState bossNode = generatedNodes[bossIndex];
            int bestIndex = -1;
            float bestScore = float.MaxValue;

            for (int i = 0; i < generatedNodes.Count; i++)
            {
                if (i == currentIndex || route.Contains(i))
                {
                    continue;
                }

                MapNodeState candidate = generatedNodes[i];
                if (candidate.Type != NodeType.Boss && candidate.Depth < currentNode.Depth)
                {
                    continue;
                }

                float distanceToCurrent = Vector2.Distance(GetNodePosition(currentNode), GetNodePosition(candidate));
                float distanceToBoss = Vector2.Distance(GetNodePosition(candidate), GetNodePosition(bossNode));
                float score = distanceToCurrent + distanceToBoss * 0.6f;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private static List<int> GetNearestNodeIndices(List<MapNodeState> generatedNodes, int fromIndex, int count)
        {
            List<int> result = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int nearestIndex = -1;
                float nearestDistance = float.MaxValue;

                for (int candidateIndex = 0; candidateIndex < generatedNodes.Count; candidateIndex++)
                {
                    if (candidateIndex == fromIndex || result.Contains(candidateIndex))
                    {
                        continue;
                    }

                    float distance = Vector2.Distance(GetNodePosition(generatedNodes[fromIndex]), GetNodePosition(generatedNodes[candidateIndex]));
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearestIndex = candidateIndex;
                    }
                }

                if (nearestIndex >= 0)
                {
                    result.Add(nearestIndex);
                }
            }

            return result;
        }

        private static void LinkNodePair(List<MapNodeState> generatedNodes, int firstIndex, int secondIndex)
        {
            if (firstIndex < 0 || secondIndex < 0 || firstIndex == secondIndex)
            {
                return;
            }

            MapNodeState firstNode = generatedNodes[firstIndex];
            MapNodeState secondNode = generatedNodes[secondIndex];

            if (!firstNode.HasNeighbor(secondNode.NodeId))
            {
                AddNeighbor(ref firstNode, secondNode.NodeId);
            }

            if (!secondNode.HasNeighbor(firstNode.NodeId))
            {
                AddNeighbor(ref secondNode, firstNode.NodeId);
            }

            generatedNodes[firstIndex] = firstNode;
            generatedNodes[secondIndex] = secondNode;
        }

        private static void AddNeighbor(ref MapNodeState node, int neighborNodeId)
        {
            for (int i = 0; i < 6; i++)
            {
                if (node.GetNeighbor(i) < 0)
                {
                    node.SetNeighbor(i, neighborNodeId);
                    return;
                }
            }
        }

        private static int FindNodeIndexByType(List<MapNodeState> generatedNodes, NodeType type)
        {
            for (int i = 0; i < generatedNodes.Count; i++)
            {
                if (generatedNodes[i].Type == type)
                {
                    return i;
                }
            }

            return -1;
        }

        private static Vector2 GetNodePosition(MapNodeState node)
        {
            return new Vector2(node.Depth, node.RowIndex);
        }
    }
}
