using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TurnRPG.Network
{
    public enum CharacterRole
    {
        None = 0,
        Tanker = 1,
        Dealer = 2,
        Supporter = 3
    }

    public enum SessionPhase
    {
        Lobby = 0,
        LoadingMap = 1,
        Map = 2,
        Encounter = 3,
        Completed = 4,
        Failed = 5,
        Event = 6
    }

    public enum NodeType
    {
        Start = 0,
        Battle = 1,
        Rest = 2,
        Upgrade = 3,
        Boss = 4,
        Event = 5
    }

    [Serializable]
    public struct EncounterState : INetworkSerializable, IEquatable<EncounterState>
    {
        public int PackedCell;
        public bool IsActive;

        public EncounterState(int packedCell, bool isActive)
        {
            PackedCell = packedCell;
            IsActive = isActive;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PackedCell);
            serializer.SerializeValue(ref IsActive);
        }

        public bool Equals(EncounterState other)
        {
            return PackedCell == other.PackedCell && IsActive == other.IsActive;
        }
    }

    [Serializable]
    public struct PlayerSlotState : INetworkSerializable, IEquatable<PlayerSlotState>
    {
        public ulong ClientId;
        public FixedString64Bytes DisplayName;
        public CharacterRole Role;
        public bool IsReady;

        public PlayerSlotState(ulong clientId, string displayName = "")
        {
            ClientId = clientId;
            DisplayName = new FixedString64Bytes(displayName ?? string.Empty);
            Role = CharacterRole.None;
            IsReady = false;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref Role);
            serializer.SerializeValue(ref IsReady);
        }

        public bool Equals(PlayerSlotState other)
        {
            return ClientId == other.ClientId && DisplayName.Equals(other.DisplayName) && Role == other.Role && IsReady == other.IsReady;
        }
    }

    [Serializable]
    public struct BattleActionCommand
    {
        public CharacterRole Role;
        public string ActorUnitId;
        public int ActionIndex;
        public string TargetUnitId;

        public BattleActionCommand(CharacterRole role, string actorUnitId, int actionIndex, string targetUnitId)
        {
            Role = role;
            ActorUnitId = actorUnitId ?? string.Empty;
            ActionIndex = actionIndex;
            TargetUnitId = targetUnitId ?? string.Empty;
        }
    }

    [Serializable]
    public struct RewardChoicesState : INetworkSerializable, IEquatable<RewardChoicesState>
    {
        public bool IsActive;
        public int RewardRound;
        public int ChoiceCount;
        public FixedString64Bytes RewardId0;
        public FixedString64Bytes RewardId1;
        public FixedString64Bytes RewardId2;
        public ulong SelectedClient0;
        public ulong SelectedClient1;
        public ulong SelectedClient2;

        public const ulong NoSelection = ulong.MaxValue;

        public static RewardChoicesState Empty => new RewardChoicesState
        {
            IsActive = false,
            RewardRound = 0,
            ChoiceCount = 0,
            RewardId0 = default,
            RewardId1 = default,
            RewardId2 = default,
            SelectedClient0 = NoSelection,
            SelectedClient1 = NoSelection,
            SelectedClient2 = NoSelection
        };

        public string GetRewardId(int index)
        {
            return index switch
            {
                0 => RewardId0.ToString(),
                1 => RewardId1.ToString(),
                2 => RewardId2.ToString(),
                _ => string.Empty
            };
        }

        public ulong GetSelectedClient(int index)
        {
            return index switch
            {
                0 => SelectedClient0,
                1 => SelectedClient1,
                2 => SelectedClient2,
                _ => NoSelection
            };
        }

        public void SetSelectedClient(int index, ulong clientId)
        {
            switch (index)
            {
                case 0:
                    SelectedClient0 = clientId;
                    break;
                case 1:
                    SelectedClient1 = clientId;
                    break;
                case 2:
                    SelectedClient2 = clientId;
                    break;
            }
        }

        public bool HasClientSelected(ulong clientId)
        {
            return SelectedClient0 == clientId || SelectedClient1 == clientId || SelectedClient2 == clientId;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref IsActive);
            serializer.SerializeValue(ref RewardRound);
            serializer.SerializeValue(ref ChoiceCount);
            serializer.SerializeValue(ref RewardId0);
            serializer.SerializeValue(ref RewardId1);
            serializer.SerializeValue(ref RewardId2);
            serializer.SerializeValue(ref SelectedClient0);
            serializer.SerializeValue(ref SelectedClient1);
            serializer.SerializeValue(ref SelectedClient2);
        }

        public bool Equals(RewardChoicesState other)
        {
            return IsActive == other.IsActive
                   && RewardRound == other.RewardRound
                   && ChoiceCount == other.ChoiceCount
                   && RewardId0.Equals(other.RewardId0)
                   && RewardId1.Equals(other.RewardId1)
                   && RewardId2.Equals(other.RewardId2)
                   && SelectedClient0 == other.SelectedClient0
                   && SelectedClient1 == other.SelectedClient1
                   && SelectedClient2 == other.SelectedClient2;
        }
    }

    /// <summary>
    /// 전투 보상 후보 동기화와 선택 제출만 전담한다.
    /// </summary>
    public sealed class NetworkRewardSelectionController
    {
        private readonly CoopSessionManager sessionManager;
        private readonly NetworkVariable<RewardChoicesState> rewardChoices;

        public NetworkRewardSelectionController(CoopSessionManager sessionManager, NetworkVariable<RewardChoicesState> rewardChoices)
        {
            this.sessionManager = sessionManager;
            this.rewardChoices = rewardChoices;
        }

        public RewardChoicesState CurrentState => rewardChoices != null ? rewardChoices.Value : RewardChoicesState.Empty;

        public event Action RewardChoicesChanged;
        public event Action<int, string, CharacterRole> RewardGranted;

        public void PrepareEncounterRewards(RewardPoolSO rewardPool)
        {
            if (!sessionManager.IsServer || CurrentState.IsActive)
            {
                return;
            }

            if (rewardPool == null || RewardSystemCore.Inst == null)
            {
                Debug.LogWarning("[CoopSession] 보상 준비 실패 - 보상 풀이 없습니다.");
                return;
            }

            System.Random random = new System.Random(sessionManager.BuildRewardSeed());
            List<RewardDataSO> rewards = RewardSystemCore.Inst.RollAndGetRewardsWithRandom(random);
            RewardChoicesState state = RewardChoicesState.Empty;
            state.IsActive = true;
            state.RewardRound = sessionManager.CurrentBattleRound;
            state.ChoiceCount = Mathf.Min(3, rewards.Count);

            for (int i = 0; i < state.ChoiceCount; i++)
            {
                string rewardId = sessionManager.GetRewardIdentifier(rewards[i]);
                switch (i)
                {
                    case 0:
                        state.RewardId0 = new FixedString64Bytes(rewardId);
                        break;
                    case 1:
                        state.RewardId1 = new FixedString64Bytes(rewardId);
                        break;
                    case 2:
                        state.RewardId2 = new FixedString64Bytes(rewardId);
                        break;
                }
            }

            rewardChoices.Value = state;
            Debug.Log($"[CoopSession] 전투 보상 후보 동기화 - Count: {state.ChoiceCount}, Reward0: {state.GetRewardId(0)}, Reward1: {state.GetRewardId(1)}, Reward2: {state.GetRewardId(2)}");
        }

        public bool SelectEncounterReward(int rewardIndex, CharacterRole role)
        {
            if (!sessionManager.CanSendRewardRpc("보상 선택"))
            {
                return false;
            }

            if (sessionManager.IsServer)
            {
                return HandleSelectionRequest(sessionManager.NetworkManager.LocalClientId, rewardIndex, role);
            }

            sessionManager.RequestSelectEncounterReward(rewardIndex, role);
            return true;
        }

        public bool HandleSelectionRequest(ulong clientId, int rewardIndex, CharacterRole role)
        {
            if (!sessionManager.IsServer || sessionManager.Phase.Value != SessionPhase.Encounter)
            {
                Debug.LogWarning($"[CoopSession] 보상 선택 거절 - 서버 상태 불일치. IsServer: {sessionManager.IsServer}, Phase: {sessionManager.Phase.Value}, ClientId: {clientId}");
                return false;
            }

            RewardChoicesState state = CurrentState;
            if (!state.IsActive || rewardIndex < 0 || rewardIndex >= state.ChoiceCount)
            {
                Debug.LogWarning($"[CoopSession] 보상 선택 거절 - 보상 후보가 유효하지 않습니다. Index: {rewardIndex}, Count: {state.ChoiceCount}, Active: {state.IsActive}");
                return false;
            }

            int playerIndex = sessionManager.FindPlayerSlotIndex(clientId);
            if (playerIndex < 0)
            {
                Debug.LogWarning($"[CoopSession] 보상 선택 거절 - 플레이어 슬롯을 찾지 못했습니다. ClientId: {clientId}");
                return false;
            }

            PlayerSlotState player = sessionManager.Players[playerIndex];
            if (player.Role != role || role == CharacterRole.None)
            {
                Debug.LogWarning($"[CoopSession] 보상 선택 거절 - Role 불일치. ClientId: {clientId}, PlayerRole: {player.Role}, SubmittedRole: {role}");
                return false;
            }

            if (state.HasClientSelected(clientId))
            {
                Debug.LogWarning($"[CoopSession] 보상 선택 거절 - 이미 선택한 플레이어입니다. ClientId: {clientId}");
                return false;
            }

            if (state.GetSelectedClient(rewardIndex) != RewardChoicesState.NoSelection)
            {
                Debug.LogWarning($"[CoopSession] 보상 선택 거절 - 이미 선택된 보상입니다. Index: {rewardIndex}, SelectedClient: {state.GetSelectedClient(rewardIndex)}");
                return false;
            }

            string rewardId = state.GetRewardId(rewardIndex);
            state.SetSelectedClient(rewardIndex, clientId);
            rewardChoices.Value = state;
            sessionManager.DispatchEncounterReward(clientId, rewardIndex, rewardId, role);
            Debug.Log($"[CoopSession] 보상 선택 완료 - ClientId: {clientId}, Role: {role}, Index: {rewardIndex}, RewardId: {rewardId}");

            if (AreAllRewardSelectionsSubmitted(state))
            {
                sessionManager.CompleteEncounterVictoryFromRewards();
            }

            return true;
        }

        public void HandleRewardChoicesChanged(RewardChoicesState previousValue, RewardChoicesState newValue)
        {
            RewardChoicesChanged?.Invoke();
        }

        public void HandleRewardGranted(int rewardIndex, string rewardId, CharacterRole role)
        {
            RewardGranted?.Invoke(rewardIndex, rewardId, role);
        }

        public void ResetState()
        {
            rewardChoices.Value = RewardChoicesState.Empty;
        }

        private bool AreAllRewardSelectionsSubmitted(RewardChoicesState state)
        {
            int requiredSelections = 0;
            for (int i = 0; i < sessionManager.Players.Count; i++)
            {
                PlayerSlotState player = sessionManager.Players[i];
                if (player.Role != CharacterRole.None)
                {
                    requiredSelections++;
                }
            }

            int selectedCount = 0;
            for (int i = 0; i < state.ChoiceCount; i++)
            {
                if (state.GetSelectedClient(i) != RewardChoicesState.NoSelection)
                {
                    selectedCount++;
                }
            }

            return requiredSelections > 0 && selectedCount >= requiredSelections;
        }
    }

    [Serializable]
    public struct MapNodeState : INetworkSerializable, IEquatable<MapNodeState>
    {
        public int NodeId;
        public NodeType Type;
        public int Depth;
        public int RowIndex;
        public int NodesInDepth;
        public int LeftNextNodeId;
        public int RightNextNodeId;
        public int NeighborNodeId0;
        public int NeighborNodeId1;
        public int NeighborNodeId2;
        public int NeighborNodeId3;
        public int NeighborNodeId4;
        public int NeighborNodeId5;
        public bool IsCleared;

        public MapNodeState(int nodeId, NodeType type, int depth, int rowIndex, int nodesInDepth, int leftNextNodeId, int rightNextNodeId)
        {
            NodeId = nodeId;
            Type = type;
            Depth = depth;
            RowIndex = rowIndex;
            NodesInDepth = nodesInDepth;
            LeftNextNodeId = leftNextNodeId;
            RightNextNodeId = rightNextNodeId;
            NeighborNodeId0 = leftNextNodeId;
            NeighborNodeId1 = rightNextNodeId;
            NeighborNodeId2 = -1;
            NeighborNodeId3 = -1;
            NeighborNodeId4 = -1;
            NeighborNodeId5 = -1;
            IsCleared = false;
        }

        public void SetNeighbor(int index, int nodeId)
        {
            switch (index)
            {
                case 0:
                    NeighborNodeId0 = nodeId;
                    LeftNextNodeId = nodeId;
                    break;
                case 1:
                    NeighborNodeId1 = nodeId;
                    RightNextNodeId = nodeId;
                    break;
                case 2:
                    NeighborNodeId2 = nodeId;
                    break;
                case 3:
                    NeighborNodeId3 = nodeId;
                    break;
                case 4:
                    NeighborNodeId4 = nodeId;
                    break;
                case 5:
                    NeighborNodeId5 = nodeId;
                    break;
            }
        }

        public int GetNeighbor(int index)
        {
            return index switch
            {
                0 => NeighborNodeId0,
                1 => NeighborNodeId1,
                2 => NeighborNodeId2,
                3 => NeighborNodeId3,
                4 => NeighborNodeId4,
                5 => NeighborNodeId5,
                _ => -1
            };
        }

        public bool HasNeighbor(int nodeId)
        {
            for (int i = 0; i < 6; i++)
            {
                if (GetNeighbor(i) == nodeId)
                {
                    return true;
                }
            }

            return false;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref NodeId);
            serializer.SerializeValue(ref Type);
            serializer.SerializeValue(ref Depth);
            serializer.SerializeValue(ref RowIndex);
            serializer.SerializeValue(ref NodesInDepth);
            serializer.SerializeValue(ref LeftNextNodeId);
            serializer.SerializeValue(ref RightNextNodeId);
            serializer.SerializeValue(ref NeighborNodeId0);
            serializer.SerializeValue(ref NeighborNodeId1);
            serializer.SerializeValue(ref NeighborNodeId2);
            serializer.SerializeValue(ref NeighborNodeId3);
            serializer.SerializeValue(ref NeighborNodeId4);
            serializer.SerializeValue(ref NeighborNodeId5);
            serializer.SerializeValue(ref IsCleared);
        }

        public bool Equals(MapNodeState other)
        {
            return NodeId == other.NodeId
                   && Type == other.Type
                   && Depth == other.Depth
                   && RowIndex == other.RowIndex
                   && NodesInDepth == other.NodesInDepth
                   && LeftNextNodeId == other.LeftNextNodeId
                   && RightNextNodeId == other.RightNextNodeId
                   && NeighborNodeId0 == other.NeighborNodeId0
                   && NeighborNodeId1 == other.NeighborNodeId1
                   && NeighborNodeId2 == other.NeighborNodeId2
                   && NeighborNodeId3 == other.NeighborNodeId3
                   && NeighborNodeId4 == other.NeighborNodeId4
                   && NeighborNodeId5 == other.NeighborNodeId5
                   && IsCleared == other.IsCleared;
        }
    }
}
