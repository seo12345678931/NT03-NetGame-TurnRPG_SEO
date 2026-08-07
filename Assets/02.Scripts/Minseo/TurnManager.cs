using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TurnRPG.Network;
using TurnRPG.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using NetCharacterRole = TurnRPG.Network.CharacterRole;


public enum TurnState { BattleStart, WaitingForPlayerAction, WaitingForTarget, Animating }

[Serializable]
public class BattleDamageTextSettings
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.2f, 0f);
    [SerializeField] private Vector3 floatOffset = new Vector3(0f, 0.8f, 0f);
    [SerializeField] private float fontSize = 4f;
    [SerializeField] private float lifetime = 0.8f;
    [SerializeField] private Color color = new Color(1f, 0.2f, 0.1f, 1f);
    [SerializeField] private string sortingLayerName = "Player";
    [SerializeField] private int sortingOrder = 500;

    public TMP_FontAsset Font => font;
    public Vector3 Offset => offset;
    public Vector3 FloatOffset => floatOffset;
    public float FontSize => fontSize;
    public float Lifetime => lifetime;
    public Color Color => color;
    public string SortingLayerName => sortingLayerName;
    public int SortingOrder => sortingOrder;
}

public class TurnManager : MonoBehaviour
{
    private const int ItemActionIndexBase = -1000;

    private class EnemyPlannedAction
    {
        public int ActionIndex;
        public BattleUnit Target;
        public int DamagePower;
    }

    private static readonly BattleDamageTextSettings DefaultDamageTextSettings = new BattleDamageTextSettings();

    public static BattleDamageTextSettings DamageTextSettings { get; private set; } = DefaultDamageTextSettings;

    public TurnState state = TurnState.BattleStart;

    public GameObject actionPanel;

    [Header("Status Text")]
    [SerializeField] private TMP_Text battleStatusText;
    [SerializeField] private string selectingActionText = "행동 선택 중...";
    [SerializeField] private string waitingActionText = "행동 선택 대기 중...";
    [Header("Inventory Panel")]
    [Tooltip("SwitchButton으로 토글되는 인벤토리 패널. 플레이어 턴이 아닐 때 자동으로 숨김.")]
    public GameObject inventoryPanel;

    [Header("Battle Flow")]
    [SerializeField] private string endingSceneName = "EndingScene";
    public List<BattleUnit> allUnits = new List<BattleUnit>();
    private int currentTurnIndex;
    private BattleUnit activeUnit;
    private readonly Dictionary<BattleUnit, EnemyPlannedAction> enemyPlannedActions = new Dictionary<BattleUnit, EnemyPlannedAction>();

    private int selectedActionType;

    [Header("action/inventoryChangeButton")]
    public GameObject action_inventoryChangeButtons;

    [Header("GameOverPanel")] 
    public GameObject teamLosesPanel;
    
    // -----------------------------------------------------------------------
    // [아이템 시스템] 싱글 전투 전용 구현
    // 멀티플레이어 동기화가 필요하다면 SubmitLocalBattleAction() 참고하여
    // sessionManager.SubmitBattleAction() 쪽에 아이템 액션(actionIndex=-1 등)을
    // 별도로 추가하면 됩니다. (TODO: 멀티플레이어 아이템 동기화)
    // -----------------------------------------------------------------------
    // -----------------------------------------------------------------------
    // [아이템] 개인 인벤토리 기반 (quickItems Inspector 배열 제거)
    // 캐릭터 personalInventory의 0번 소모품 = 1번 키, 1번 = 2번 키 ...
    // -----------------------------------------------------------------------
    private ItemDataSO selectedItem;
    private int selectedItemSlotIndex = -1;
    private bool isItemMode = false;
    [SerializeField] private GameObject itemHealEffectPrefab;
    [SerializeField, Min(0f)] private float itemHealEffectDuration = 1f;

    [Header("Cinemachine & Action")]
    public GameObject actionVCam;

    [Header("Action Timing")]
    public float dashDuration = 0.2f;
    public float dashOffset = 1.5f;
    [SerializeField] private int basicAttackWeight = 1;
    [SerializeField] private float delayBeforeSkill = 0.3f;
    [SerializeField] private float delayAfterSkill = 0.5f;
    [SerializeField] private bool waitForAnimationImpactEvent = true;
    [SerializeField] private float animationImpactFallbackDelay = 1.6f;
    [SerializeField] private float delayAfterHit = 1.0f;
    [SerializeField] private float delayBeforeReturn = 0.2f;
    [SerializeField] private float enemyThinkDelay = 1.0f;

    [Header("Damage Text")]
    [SerializeField] private BattleDamageTextSettings damageTextSettings = new BattleDamageTextSettings();

    [Header("Enemy Intent")]
    [SerializeField] private Vector3 enemyIntentOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField] private float enemyIntentYOffset = -1f;
    [SerializeField] private float enemyIntentIconScale = 0.35f;
    [SerializeField] private Vector3 enemyIntentDamageTextOffset = new Vector3(0f, 0.45f, 0f);
    [SerializeField] private TMP_FontAsset enemyIntentFont;
    [SerializeField] private float enemyIntentDamageFontSize = 2f;
    [SerializeField] private Color enemyIntentDamageTextColor = Color.white;
    [SerializeField] private Color enemyAttackIntentTextColor = Color.red;
    [SerializeField] private Color enemyDefendIntentTextColor = Color.blue;
    [SerializeField] private string enemyIntentSortingLayerName = "Player";
    [SerializeField] private int enemyIntentSortingOrder = 600;
    [SerializeField] private GameObject enemyIntentPrefab;
    [SerializeField] private Sprite enemyAttackIntentIcon;
    [SerializeField] private Sprite enemyDefendIntentIcon;
    [SerializeField] private Sprite enemyBuffIntentIcon;
    [SerializeField] private Sprite enemyDebuffIntentIcon;

    [Header("Target Hover")]
    [SerializeField] private Color targetHoverOutlineColor = Color.yellow;
    [SerializeField] private float targetHoverOutlineThickness = 0.05f;

    [Header("Action Buttons")]
    [SerializeField] private Button attackButton;
    [SerializeField] private Button skill01Button;
    [SerializeField] private Button skill02Button;

    private readonly Dictionary<string, BattleUnit> battleUnitById = new Dictionary<string, BattleUnit>();
    private readonly Dictionary<BattleUnit, GameObject> enemyIntentIndicators = new Dictionary<BattleUnit, GameObject>();
    private readonly Dictionary<BattleUnit, int> enemyForcedActionIndices = new Dictionary<BattleUnit, int>();
    private readonly Dictionary<string, Dictionary<int, int>> playerSkillCooldownAvailableRounds = new Dictionary<string, Dictionary<int, int>>();
    private readonly HashSet<BattleUnit> openingShieldExecutedEnemies = new HashSet<BattleUnit>();
    private Canvas enemyIntentCanvas;
    private BattleUnit hoveredTarget;

    private CoopSessionManager sessionManager;
    private BattleSceneSpawner battleSceneSpawner;
    private BattleUnit localControlledUnit;
    private bool useMultiplayerBattle;
    private bool isExecutingRound;
    private int currentRound;
    private int clearedIntentIndicatorRound = -1;
    private bool hasPersistedBattleHp;
    private bool hasHandledBattleWin;
    private bool actionSelectionLocked;
    private BattleTeamStatusUI battleTeamStatusUI;

    private void Awake()
    {
        // 데미지 텍스트는 전투 전체에서 TurnManager 설정 하나를 공유한다.
        DamageTextSettings = damageTextSettings ?? DefaultDamageTextSettings;
    }

    [Header("Events")]
    public UnityEvent OnBattleWin; //UI 팀원이 드래그해서 넣을 빈칸 추가

    private void Start()
    {
        CacheActionButtons();
        EnsureBattleStatusText();
        SetBattleStatus(waitingActionText);
        
        if (action_inventoryChangeButtons != null)
        {
            action_inventoryChangeButtons.SetActive(true);
        }

        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }
        RefreshActionButtonsInteractable();

        if (inventoryPanel != null)
        {
            inventoryPanel.SetActive(false);
        }
        
        // 모든 플레이어가 쓰러질 때만(allPlayersDead) 나오게 Start에서부터 감추기
        if (teamLosesPanel != null)
        {
            teamLosesPanel.SetActive(false);
        }

        StartCoroutine(InitBattleRoutine());
    }

    private void OnDestroy()
    {
        ClearEnemyIntentIndicators();
        UnsubscribeBattleEvents();
    }

    // 전투 시작 시 공통 유닛 목록과 네트워크 전투 여부를 잡는다.
    private IEnumerator InitBattleRoutine()
    {
        // 씬 Awake 사이클이 끝날 때까지 최소 1프레임 대기
        yield return null;

        sessionManager = CoopSessionManager.Instance;

        // 네트워크 연결 중인 경우 클라이언트가 Phase=Encounter를 동기화 받을 때까지 대기
        // (호스트는 이미 Phase를 직접 설정했으므로 즉시 통과, 클라이언트는 동기화까지 최대 3초 허용)
        if (sessionManager != null
            && NetworkManager.Singleton != null
            && NetworkManager.Singleton.IsListening
            && sessionManager.Phase.Value != SessionPhase.Encounter)
        {
            float waitElapsed = 0f;
            const float maxWait = 3f;
            while (waitElapsed < maxWait && sessionManager.Phase.Value != SessionPhase.Encounter)
            {
                waitElapsed += Time.deltaTime;
                yield return null;
            }

            if (sessionManager.Phase.Value != SessionPhase.Encounter)
            {
                Debug.LogWarning($"[TurnManager] Phase 동기화 타임아웃 ({maxWait}s). 현재 Phase: {sessionManager.Phase.Value}. 싱글 전투로 진행합니다.");
            }
        }

        if (sessionManager != null
            && NetworkManager.Singleton != null
            && NetworkManager.Singleton.IsListening
            && sessionManager.Phase.Value == SessionPhase.Encounter)
        {
            float waitElapsed = 0f;
            const float maxWait = 3f;
            while (waitElapsed < maxWait && !HasActiveEnemyBattleUnit())
            {
                waitElapsed += Time.deltaTime;
                yield return null;
            }

            if (!HasActiveEnemyBattleUnit())
            {
                Debug.LogWarning($"[TurnManager] 적 유닛 생성 대기 타임아웃 ({maxWait}s). 현재 씬 유닛으로 전투를 시작합니다.");
            }
        }

        allUnits.Clear();
        BattleUnit[] foundUnits = FindObjectsByType<BattleUnit>(FindObjectsSortMode.None);
        for (int i = 0; i < foundUnits.Length; i++)
        {
            BattleUnit unit = foundUnits[i];
            if (unit == null || !unit.gameObject.activeInHierarchy)
            {
                continue;
            }

            allUnits.Add(unit);
        }

        allUnits.Sort((a, b) => b.speed.CompareTo(a.speed));
        CacheBattleUnitLookup();
        BindBattleTeamStatusUI();

        useMultiplayerBattle = sessionManager != null
                               && NetworkManager.Singleton != null
                               && NetworkManager.Singleton.IsListening
                               && sessionManager.Phase.Value == SessionPhase.Encounter;

        Debug.Log($"[TurnManager] useMultiplayerBattle={useMultiplayerBattle}, Phase={sessionManager?.Phase.Value}, IsHost={NetworkManager.Singleton?.IsHost}");

        Debug.Log("--- 턴 순서 정렬 완료 ---");
        for (int i = 0; i < allUnits.Count; i++)
        {
            Debug.Log($"{i + 1}등: {allUnits[i].unitName} (속도 {allUnits[i].speed})");
        }

        if (useMultiplayerBattle)
        {
            SubscribeBattleEvents();
            sessionManager.SubmitBattleSceneReady();

            if (NetworkManager.Singleton.IsHost)
            {
                StartCoroutine(BeginFirstMultiplayerRoundRoutine());
            }
        }
        else
        {
            StartPlayerPhase();
        }
    }

    private bool HasActiveEnemyBattleUnit()
    {
        BattleUnit[] foundUnits = FindObjectsByType<BattleUnit>(FindObjectsSortMode.None);
        for (int i = 0; i < foundUnits.Length; i++)
        {
            BattleUnit unit = foundUnits[i];
            if (unit != null && unit.gameObject.activeInHierarchy && !unit.isPlayer)
            {
                return true;
            }
        }

        return false;
    }

    private void StartPlayerPhase()
    {
        StartCoroutine(StartPlayerPhaseRoutine());
        return;
    }

    private IEnumerator StartPlayerPhaseRoutine()
    {
        if (!useMultiplayerBattle)
        {
            currentRound++;
        }

        currentTurnIndex = 0;
        ClearExpiredRoundEffects(currentRound);
        openingShieldExecutedEnemies.Clear();
        PlanEnemyActions();
        RefreshEnemyIntentIndicators();
        yield return StartCoroutine(ExecuteOpeningEnemyShieldActionsRoutine());
        RefreshEnemyIntentIndicators();
        Debug.Log("============= 플레이어 턴 시작 =============");
        StartNextTurn();
    }

    public void StartNextTurn()
    {
        if (useMultiplayerBattle)
        {
            return;
        }

        if (allUnits.Count == 0)
        {
            Debug.LogError("[TurnManager] allUnits가 비어있습니다. 씬에 BattleUnit 오브젝트가 없거나 아직 스폰되지 않았습니다.");
            return;
        }

        if (CheckBattleEnd())
        {
            return;
        }

        List<BattleUnit> alivePlayers = allUnits
            .Where(unit => unit != null && unit.isPlayer && unit.currentHp > 0)
            .ToList();

        if (currentTurnIndex >= alivePlayers.Count)
        {
            StartCoroutine(EnemyPhaseRoutine());
            return;
        }

        activeUnit = alivePlayers[currentTurnIndex];
        currentTurnIndex++;
        actionSelectionLocked = false;

        if (!ProcessTurnStartStatuses(activeUnit))
        {
            StartNextTurn();
            return;
        }

        Debug.Log($"\n>>> [{activeUnit.unitName}] 턴. 행동 선택 대기 <<<");

        state = TurnState.WaitingForPlayerAction;
        BindInventoryPanelToActiveUnit();
        if (actionPanel != null)
        {
            actionPanel.SetActive(true);
        }

        SetBattleStatus(selectingActionText);

        // 인벤토리 패널은 항상 숨기고 액션 패널을 기본으로 표시, 행동/인벤 선택버튼은 항상 표시
        if (inventoryPanel != null) inventoryPanel.SetActive(false);
        if (actionPanel != null)    actionPanel.SetActive(true);
        if (action_inventoryChangeButtons != null) action_inventoryChangeButtons.SetActive(true);
        RefreshActionButtonsInteractable();
    }

    private bool ProcessTurnStartStatuses(BattleUnit unit)
    {
        if (unit == null || unit.currentHp <= 0)
        {
            return false;
        }

        bool isStunned = false;

        for (int i = unit.activeStatuses.Count - 1; i >= 0; i--)
        {
            SimpleStatus status = unit.activeStatuses[i];

            if (status.type == StatusType.Poison)
            {
                unit.TakeDamage(status.value, true);
            }
            else if (status.type == StatusType.Stun)
            {
                isStunned = true;
            }

            status.duration--;

            if (status.duration <= 0)
            {
                unit.activeStatuses.RemoveAt(i);
            }
        }

        if (unit.currentHp <= 0)
        {
            return false;
        }

        if (isStunned)
        {
            Debug.Log($"{unit.unitName} 기절 턴 스킵");
            return false;
        }

        return true;
    }

    private IEnumerator ExecuteOpeningEnemyShieldActionsRoutine()
    {
        List<KeyValuePair<BattleUnit, EnemyPlannedAction>> shieldActions = enemyPlannedActions
            .Where(pair => pair.Key != null
                           && pair.Key.currentHp > 0
                           && pair.Value != null
                           && pair.Value.Target != null
                           && IsEnemyShieldAction(pair.Key, pair.Value.ActionIndex))
            .ToList();

        for (int i = 0; i < shieldActions.Count; i++)
        {
            BattleUnit enemyUnit = shieldActions[i].Key;
            EnemyPlannedAction plannedAction = shieldActions[i].Value;
            if (enemyUnit == null || enemyUnit.currentHp <= 0 || plannedAction.Target == null)
            {
                continue;
            }

            openingShieldExecutedEnemies.Add(enemyUnit);
            Debug.Log($"[TurnManager] 선제 쉴드 실행: {enemyUnit.unitName} -> {GetEnemyActionName(enemyUnit, plannedAction.ActionIndex)}");
            yield return StartCoroutine(PlayActionRoutine(enemyUnit, plannedAction.Target, plannedAction.ActionIndex, false));

            if (CheckBattleEnd())
            {
                yield break;
            }
        }
    }

    private IEnumerator EnemyPhaseRoutine()
    {
        state = TurnState.Animating;
        SetBattleStatus(waitingActionText);
        ClearEnemyIntentIndicators();
        ClearExpiredRoundEffects(currentRound);

        if (actionPanel != null)    actionPanel.SetActive(false);
        if (inventoryPanel != null) inventoryPanel.SetActive(false);

        Debug.Log("============= 적 턴 시작 =============");

        List<BattleUnit> aliveEnemies = allUnits
            .Where(unit => unit != null && !unit.isPlayer && unit.currentHp > 0)
            .ToList();

        for (int i = 0; i < aliveEnemies.Count; i++)
        {
            activeUnit = aliveEnemies[i];

            if (!ProcessTurnStartStatuses(activeUnit))
            {
                continue;
            }

            if (!enemyPlannedActions.TryGetValue(activeUnit, out EnemyPlannedAction plannedAction)
                || plannedAction == null
                || plannedAction.Target == null
                || plannedAction.Target.currentHp <= 0)
            {
                plannedAction = BuildEnemyPlannedAction(activeUnit);
            }

            if (plannedAction == null || plannedAction.Target == null)
            {
                continue;
            }

            Debug.Log($"몬스터 [{activeUnit.unitName}] 행동 실행: {GetEnemyActionName(activeUnit, plannedAction.ActionIndex)} -> {plannedAction.Target.unitName}");
            if (openingShieldExecutedEnemies.Contains(activeUnit) && IsEnemyShieldAction(activeUnit, plannedAction.ActionIndex))
            {
                continue;
            }

            SetBattleStatus(GetActingStatusText(activeUnit));
            yield return new WaitForSeconds(enemyThinkDelay);
            yield return StartCoroutine(PlayActionRoutine(activeUnit, plannedAction.Target, plannedAction.ActionIndex, false));

            if (CheckBattleEnd())
            {
                yield break;
            }
        }

        enemyPlannedActions.Clear();
        openingShieldExecutedEnemies.Clear();

        if (!CheckBattleEnd())
        {
            StartPlayerPhase();
        }
    }

    private void Update()
    {
        UpdateTargetHoverOutline();

        // --- 1번 키: 퀵아이템 슬롯 0 선택 (플레이어 행동 대기 중일 때만) ---
        if (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame && state == TurnState.WaitingForPlayerAction)
        {
            TrySelectQuickItem(0);
        }

        // --- 마우스 좌클릭 / 터치: 대상 선택 (스킬/공격 or 아이템 모드) ---
        if (state == TurnState.WaitingForTarget && TryGetPressedScreenPosition(out Vector2 pressPos))
        {
            BattleUnit clickedTarget = FindPointerBattleUnit(pressPos);
            if (clickedTarget == null)
            {
                return;
            }

            // 아이템 사용 모드
            if (isItemMode)
            {
                if (!CanUseItemOnTarget(selectedItem, clickedTarget))
                {
                    Debug.Log($"[Item] {clickedTarget.unitName}에게 {selectedItem.itemName}을(를) 사용할 수 없습니다.");
                    return;
                }

                // 싱글 전투에서만 동작
                // TODO: 멀티플레이어 아이템 동기화 필요 시 SubmitLocalBattleAction() 참고하여 확장
                if (useMultiplayerBattle)
                {
                    SubmitLocalItemAction(clickedTarget);
                }
                else
                {
                    StartCoroutine(PlayItemUseRoutine(activeUnit, clickedTarget, selectedItemSlotIndex, true));
                }
                return;
            }

            // 일반 스킬/공격 모드
            if (clickedTarget == activeUnit)
            {
                return;
            }

            if (useMultiplayerBattle)
            {
                SubmitLocalBattleAction(clickedTarget);
            }
            else
            {
                StartCoroutine(PlayLegacyActionRoutine(clickedTarget));
            }
        }
    }

    private void UpdateTargetHoverOutline()
    {
        BattleUnit nextHoverTarget = null;
        if (state == TurnState.WaitingForTarget && !isItemMode && activeUnit != null && activeUnit.isPlayer)
        {
            if (TryGetPointerPosition(out Vector2 pointerPos))
            {
                BattleUnit pointerTarget = FindPointerBattleUnit(pointerPos);
                if (pointerTarget != null && CanSelectTarget(activeUnit, pointerTarget, selectedActionType))
                {
                    nextHoverTarget = pointerTarget;
                }
            }
        }

        if (hoveredTarget == nextHoverTarget)
        {
            return;
        }

        SetTargetOutline(hoveredTarget, false);
        hoveredTarget = nextHoverTarget;
        SetTargetOutline(hoveredTarget, true);
        battleTeamStatusUI?.SetHoveredUnit(hoveredTarget, targetHoverOutlineColor, targetHoverOutlineThickness);
    }

    private bool TryGetPressedScreenPosition(out Vector2 screenPosition)
    {
        if (Touchscreen.current != null)
        {
            var touch = Touchscreen.current.primaryTouch;
            if (touch.press.wasPressedThisFrame)
            {
                screenPosition = touch.position.ReadValue();
                return true;
            }
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return true;
        }

        screenPosition = default;
        return false;
    }

    private bool TryGetPointerPosition(out Vector2 screenPosition)
    {
        if (Touchscreen.current != null && Touchscreen.current.touches.Count > 0)
        {
            var touch = Touchscreen.current.primaryTouch;
            if (touch.press.isPressed)
            {
                // 모바일에서는 손가락을 누르고 있는 동안 현재 터치 위치의 타겟을 표시한다.
                screenPosition = touch.position.ReadValue();
                return true;
            }
        }

        if (Mouse.current != null)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return true;
        }

        screenPosition = default;
        return false;
    }

    private BattleUnit FindPointerBattleUnit(Vector2 screenPosition)
    {
        if (Camera.main == null)
        {
            return null;
        }

        Vector2 worldPos = Camera.main.ScreenToWorldPoint(screenPosition);
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPos);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null)
            {
                continue;
            }

            BattleUnit unit = hit.GetComponentInParent<BattleUnit>();
            if (unit != null)
            {
                return unit;
            }
        }

        return null;
    }

    private void SetTargetOutline(BattleUnit target, bool visible)
    {
        if (target == null)
        {
            return;
        }

        BattleTargetHoverOutline outline = target.GetComponent<BattleTargetHoverOutline>();
        if (outline == null && visible)
        {
            outline = target.gameObject.AddComponent<BattleTargetHoverOutline>();
        }

        if (outline == null)
        {
            return;
        }

        outline.Configure(targetHoverOutlineColor, targetHoverOutlineThickness);
        outline.SetHighlighted(visible);
    }

    public void OnAttackButton() { SelectAction(0); }
    public void OnSkill01Button() { SelectAction(1); }
    public void OnSkill02Button() { SelectAction(2); }


    /// <summary>
    /// InventoryUIPanel의 슬롯 버튜에서 호출합니다.
    /// 현재 플레이어 턴에 해당 슬롯의 소모품을 선택하고 대상 지정 모드로 진입합니다.
    /// </summary>
    public void SelectItemFromInventory(int slotIndex)
    {
        if (state != TurnState.WaitingForPlayerAction || actionSelectionLocked) return;
        TrySelectQuickItem(slotIndex);
    }


    private void SelectAction(int actionIndex)
    {
        if (state != TurnState.WaitingForPlayerAction)
        {
            return;
        }

        if (actionSelectionLocked)
        {
            return;
        }

        if (IsPlayerSkillOnCooldown(activeUnit, actionIndex, out int remainingCooldown))
        {
            Debug.Log($"[Battle] 스킬 쿨다운 중 - {GetPlayerSkill(activeUnit, actionIndex)?.skillName}, 남은 라운드: {remainingCooldown}");
            SetBattleStatus($"쿨다운 {remainingCooldown}라운드 남음");
            RefreshActionButtonsInteractable();
            return;
        }

        isItemMode = false;
        selectedItem = null;
        selectedItemSlotIndex = -1;
        selectedActionType = actionIndex;
        actionSelectionLocked = true;
        RefreshActionButtonsInteractable();
        // 행동을 고른 뒤에는 아이템 UI로 다시 선택 상태가 바뀌지 않도록 전환 UI를 닫는다.
        if (inventoryPanel != null)
        {
            inventoryPanel.SetActive(false);
        }

        if (action_inventoryChangeButtons != null)
        {
            action_inventoryChangeButtons.SetActive(false);
        }

        if (CanExecuteActionWithoutTarget(activeUnit, actionIndex, out BattleUnit autoTarget))
        {
            if (actionPanel != null)
            {
                actionPanel.SetActive(false);
            }

            if (useMultiplayerBattle)
            {
                SubmitLocalBattleAction(autoTarget);
            }
            else
            {
                StartCoroutine(PlayLegacyActionRoutine(autoTarget));
            }

            return;
        }

        state = TurnState.WaitingForTarget;
        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }

        Debug.Log(useMultiplayerBattle
            ? "행동 선택 완료. 네트워크 타겟 선택 대기"
            : "행동 선택 완료. 타겟 선택 대기");
        SetBattleStatus("대상 선택 중...");
    }

    // -----------------------------------------------------------------------
    // 아이템 사용 관련 메서드 (싱글 전투 전용)
    // TODO: 멀티플레이어 동기화 필요 시 이 블록을 참고하여 네트워크 액션으로 확장
    // -----------------------------------------------------------------------

    /// <summary>
    /// 현재 활성 유닛의 개인 인벤토리에서 slotIndex번 소모품을 선택하여
    /// 대상 지정 모드로 진입합니다. (1번 키 → slotIndex 0)
    /// </summary>
    private void TrySelectQuickItem(int slotIndex)
    {
        if (actionSelectionLocked || activeUnit == null || !activeUnit.isPlayer)
        {
            return;
        }

        CharacterRuntimeData runtimeData = GetCharacterRuntimeData(activeUnit);
        if (runtimeData == null)
        {
            Debug.Log($"[Item] {activeUnit.unitName}의 런타임 데이터를 찾을 수 없습니다.");
            return;
        }

        var consumables = runtimeData.personalInventory?.items;
        if (consumables == null || slotIndex >= consumables.Count || consumables[slotIndex] == null)
        {
            Debug.Log($"[Item] 개인 인벤토리 슬롯 {slotIndex}에 아이템이 없습니다.");
            return;
        }

        ItemRuntimeData itemRuntime = consumables[slotIndex];
        if (itemRuntime.originData == null || !itemRuntime.originData.canUseInBattle)
        {
            Debug.Log($"[Item] {itemRuntime.itemName}은(는) 전투 중 사용할 수 없습니다.");
            return;
        }

        selectedItem = itemRuntime.originData;
        selectedItemSlotIndex = slotIndex;
        isItemMode = true;
        actionSelectionLocked = true;
        state = TurnState.WaitingForTarget;
        RefreshActionButtonsInteractable();

        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }

        if (action_inventoryChangeButtons != null)
        {
            action_inventoryChangeButtons.SetActive(false);
        }
        
        Debug.Log($"[Item] {itemRuntime.itemName} 선택. 대상 캐릭터를 클릭하세요.");
    }

    /// <summary>
    /// 선택된 아이템을 대상에게 적용하고 턴을 종료합니다.
    /// 효과 적용과 소비는 InventoryManager에 위임합니다.
    /// </summary>
    private IEnumerator PlayItemUseRoutine(BattleUnit actor, BattleUnit target, int itemSlotIndex, bool advanceTurnAfter)
    {
        state = TurnState.Animating;

        ItemRuntimeData itemRuntime = GetPersonalItemAtSlot(actor, itemSlotIndex);
        if (itemRuntime == null || itemRuntime.originData == null)
        {
            Debug.LogWarning($"[Item] 슬롯 {itemSlotIndex}에서 사용할 아이템을 찾을 수 없습니다.");
            ResetItemSelection();
            yield break;
        }
        
        if (action_inventoryChangeButtons != null)
        {
            action_inventoryChangeButtons.SetActive(false);
        }

        selectedItem = itemRuntime.originData;

        Debug.Log($"[Item] {actor.unitName}이(가) {target.unitName}에게 {selectedItem.itemName} 사용!");

        yield return new WaitForSeconds(0.3f);

        CharacterRuntimeData ownerRuntime = GetCharacterRuntimeData(actor);
        if (selectedItem.effectType == ItemEffectType.Heal)
        {
            SpawnItemHealEffect(target);
        }

        if (InventoryManager.Inst != null && ownerRuntime != null)
        {
            if (selectedItem.targetType == ItemUseTargetType.AllEnemies)
            {
                // 적 전체 공격 아이템은 클릭한 적을 기준으로 상대 진영 전체에 적용하고 소비는 한 번만 처리한다.
                InventoryManager.Inst.UsePersonalItem(selectedItem.itemId, ownerRuntime, GetAliveOpposingTargets(actor));
            }
            else
            {
                // 개인 인벤토리에서 효과 적용 + 소비
                InventoryManager.Inst.UsePersonalItem(selectedItem.itemId, ownerRuntime, target);
            }
        }
        else
        {
            // fallback (테스트 씬 등)
            if (selectedItem.targetType == ItemUseTargetType.AllEnemies)
            {
                List<BattleUnit> targets = GetAliveOpposingTargets(actor);
                for (int i = 0; i < targets.Count; i++)
                {
                    // fallback에서도 아이템 피해는 방어력을 무시하는 고정 피해로 처리한다.
                    targets[i].TakeDamage(selectedItem.baseValue, false, true);
                }
            }
            else
            {
                target.Heal(selectedItem.baseValue);
            }
            Debug.LogWarning("[TurnManager] InventoryManager 또는 ownerRuntime 없음 - fallback Heal 적용");
        }

        yield return new WaitForSeconds(0.5f);

        ResetItemSelection();

        if (CheckBattleEnd())
        {
            yield break;
        }

        if (advanceTurnAfter)
        {
            RefreshEnemyIntentIndicators();
            StartNextTurn();
        }
        else
        {
            SetBattleStatus(waitingActionText);
        }
    }

    private void SpawnItemHealEffect(BattleUnit target)
    {
        if (target == null || itemHealEffectPrefab == null)
        {
            return;
        }

        Vector3 fxPos = new Vector3(target.transform.position.x, target.transform.position.y, target.transform.position.z - 1f);
        GameObject fx = Instantiate(itemHealEffectPrefab, fxPos, Quaternion.identity);
        if (itemHealEffectDuration > 0f)
        {
            Destroy(fx, itemHealEffectDuration);
        }
    }

    /// <summary>
    /// BattleUnit에 해당하는 CharacterRuntimeData를 파티 데이터에서 찾아 반환합니다.
    /// </summary>
    private CharacterRuntimeData GetCharacterRuntimeData(BattleUnit unit)
    {
        // ApplyRuntimeData로 직접 설정된 참조가 있으면 우선 사용
        if (unit.characterRuntimeData != null)
            return unit.characterRuntimeData;

        // 파티 데이터에서 characterId로 탐색 (fallback)
        if (!unit.isPlayer || unit.characterData == null) return null;
        if (GameRuntime.Inst?.partyData == null) return null;

        foreach (CharacterRuntimeData member in GameRuntime.Inst.partyData.members)
        {
            if (member.characterId == unit.characterData.characterId)
                return member;
        }

        return null;
    }

    private ItemRuntimeData GetPersonalItemAtSlot(BattleUnit unit, int slotIndex)
    {
        CharacterRuntimeData runtimeData = GetCharacterRuntimeData(unit);
        IReadOnlyList<ItemRuntimeData> items = runtimeData?.personalInventory?.items;
        if (items == null || slotIndex < 0 || slotIndex >= items.Count)
        {
            return null;
        }

        return items[slotIndex];
    }

    private void ResetItemSelection()
    {
        selectedItem = null;
        selectedItemSlotIndex = -1;
        isItemMode = false;
    }

    private static int EncodeItemActionIndex(int slotIndex)
    {
        return ItemActionIndexBase - Mathf.Max(0, slotIndex);
    }

    private static bool TryDecodeItemActionIndex(int actionIndex, out int slotIndex)
    {
        if (actionIndex > ItemActionIndexBase)
        {
            slotIndex = -1;
            return false;
        }

        slotIndex = ItemActionIndexBase - actionIndex;
        return true;
    }

    private void BindInventoryPanelToActiveUnit()
    {
        if (inventoryPanel == null || activeUnit == null)
        {
            return;
        }

        InventoryUIPanel panel = inventoryPanel.GetComponent<InventoryUIPanel>();
        if (panel == null)
        {
            return;
        }

        panel.SetActiveCharacter(GetCharacterRuntimeData(activeUnit));
    }

    // 아이템 효과/소비는 InventoryManager.UsePersonalItem()에서 처리합니다.

    private List<BattleUnit> GetAliveOpposingTargets(BattleUnit actor)
    {
        if (actor == null)
        {
            return new List<BattleUnit>();
        }

        // 전체 공격 아이템은 현재 행동자의 반대 진영 생존 유닛만 대상으로 삼는다.
        return allUnits
            .Where(unit => unit != null && unit.currentHp > 0 && unit.isPlayer != actor.isPlayer)
            .ToList();
    }

    /// <summary>
    /// 아이템의 targetType에 따라 대상이 유효한지 확인합니다.
    /// </summary>
    private bool CanUseItemOnTarget(ItemDataSO item, BattleUnit target)
    {
        if (item == null || target == null || target.currentHp <= 0)
        {
            return false;
        }

        switch (item.targetType)
        {
            case ItemUseTargetType.SingleAlly:
                return target.isPlayer; // 아군에게만 사용 가능

            case ItemUseTargetType.SingleEnemy:
                return !target.isPlayer;

            case ItemUseTargetType.AllEnemies:
                return !target.isPlayer;

            case ItemUseTargetType.AllParty:
                return target.isPlayer;

            case ItemUseTargetType.Self:
                return target == activeUnit;

            case ItemUseTargetType.None:
            default:
                return true;
        }
    }

    private void SubscribeBattleEvents()
    {
        if (sessionManager == null)
        {
            return;
        }

        sessionManager.BattleRoundStarted -= HandleBattleRoundStarted;
        sessionManager.BattleActionExecutionRequested -= HandleBattleActionExecutionRequested;
        sessionManager.BattleEnemyIntentSynced -= HandleBattleEnemyIntentSynced;
        sessionManager.BattleRoundStarted += HandleBattleRoundStarted;
        sessionManager.BattleActionExecutionRequested += HandleBattleActionExecutionRequested;
        sessionManager.BattleEnemyIntentSynced += HandleBattleEnemyIntentSynced;
    }

    private IEnumerator BeginFirstMultiplayerRoundRoutine()
    {
        float elapsed = 0f;
        const float timeout = 6f;
        // 모든 클라이언트가 GameScene에서 유닛 바인딩과 전투 이벤트 구독을 끝낸 뒤 1라운드를 시작한다.
        while (elapsed < timeout && !sessionManager.HaveAllConnectedClientsReadiedBattleScene())
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        sessionManager.StartBattleRoundPlanning(1);
    }

    private void UnsubscribeBattleEvents()
    {
        if (sessionManager == null)
        {
            return;
        }

        sessionManager.BattleRoundStarted -= HandleBattleRoundStarted;
        sessionManager.BattleActionExecutionRequested -= HandleBattleActionExecutionRequested;
        sessionManager.BattleEnemyIntentSynced -= HandleBattleEnemyIntentSynced;
    }

    private void HandleBattleRoundStarted(int round)
    {
        if (!useMultiplayerBattle)
        {
            return;
        }

        currentRound = round;
        localControlledUnit = FindLocalControlledUnit();
        activeUnit = localControlledUnit;
        actionSelectionLocked = false;
        ClearExpiredRoundEffects(currentRound);

        // 호스트만 적 행동을 계획하고 클라이언트에 브로드캐스트한다.
        // 클라이언트가 독립적으로 Random을 돌리면 결과가 달라지므로 금지.
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
        {
            PlanEnemyActions();
            BroadcastEnemyIntentsToClients(round);
        }
        else
        {
            // 클라이언트는 호스트 RPC 수신 전까지 비워 둔다.
            enemyPlannedActions.Clear();
        }

        RefreshEnemyIntentIndicators();

        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }

        if (localControlledUnit != null && localControlledUnit.currentHp > 0)
        {
            state = TurnState.WaitingForPlayerAction;
            BindInventoryPanelToActiveUnit();
            if (actionPanel != null)
            {
                actionPanel.SetActive(true);
            }

            if (action_inventoryChangeButtons != null)
            {
                action_inventoryChangeButtons.SetActive(true);
            }

            RefreshActionButtonsInteractable();
            SetBattleStatus(selectingActionText);
            Debug.Log($"[Battle] 라운드 {round} 행동 선택 시작 - LocalUnit: {localControlledUnit.unitName}");
        }
        else
        {
            state = TurnState.Animating;
            RefreshActionButtonsInteractable();
            SetBattleStatus(waitingActionText);
            Debug.Log($"[Battle] 라운드 {round} 행동 대기 - 조작 가능한 유닛이 없습니다.");
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
        {
            StartCoroutine(WaitForAllSelectionsRoutine(round));
        }
    }

    /// <summary>
    /// 호스트가 계획한 모든 적 행동을 RPC로 클라이언트에 전송한다.
    /// </summary>
    private void BroadcastEnemyIntentsToClients(int round)
    {
        if (sessionManager == null) return;

        foreach (KeyValuePair<BattleUnit, EnemyPlannedAction> pair in enemyPlannedActions)
        {
            BattleUnit enemyUnit = pair.Key;
            EnemyPlannedAction plan = pair.Value;
            if (enemyUnit == null || plan == null || plan.Target == null) continue;

            sessionManager.BroadcastEnemyIntent(
                round,
                enemyUnit.battleUnitId,
                plan.ActionIndex,
                plan.Target.battleUnitId,
                plan.DamagePower);
        }

        Debug.Log($"[Battle] 라운드 {round} 적 행동 예측 {enemyPlannedActions.Count}건 브로드캐스트 완료");
    }

    /// <summary>
    /// 클라이언트에서 호스트로부터 적 행동 예측 데이터를 수신해 enemyPlannedActions에 반영한다.
    /// </summary>
    private void HandleBattleEnemyIntentSynced(int round, string enemyUnitId, int actionIndex, string targetUnitId, int damagePower)
    {
        if (!useMultiplayerBattle || round != currentRound) return;

        // 호스트는 이미 자신이 계획했으므로 수신 무시
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost) return;

        if (!battleUnitById.TryGetValue(enemyUnitId, out BattleUnit enemyUnit) || enemyUnit == null)
        {
            Debug.LogWarning($"[Battle] 적 행동 예측 수신 실패 - enemyUnitId '{enemyUnitId}'를 찾을 수 없습니다.");
            return;
        }

        if (!battleUnitById.TryGetValue(targetUnitId, out BattleUnit targetUnit) || targetUnit == null)
        {
            Debug.LogWarning($"[Battle] 적 행동 예측 수신 실패 - targetUnitId '{targetUnitId}'를 찾을 수 없습니다.");
            return;
        }

        enemyPlannedActions[enemyUnit] = new EnemyPlannedAction
        {
            ActionIndex = actionIndex,
            Target = targetUnit,
            DamagePower = Mathf.Max(0, damagePower)
        };

        Debug.Log($"[Battle] 적 행동 예측 수신 - {enemyUnit.unitName}: {GetEnemyActionName(enemyUnit, actionIndex)} -> {targetUnit.unitName}, Damage: {damagePower}");
        RefreshEnemyIntentIndicators();
    }

    private void HandleBattleActionExecutionRequested(int round, string actorUnitId, int actionIndex, string targetUnitId, string randomHitTargetIds)
    {
        if (!useMultiplayerBattle)
        {
            return;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
        {
            return;
        }

        if (round != currentRound)
        {
            currentRound = round;
        }

        ClearEnemyIntentIndicatorsForRound(round);
        StartCoroutine(PlayBattleActionByIdRoutine(actorUnitId, actionIndex, targetUnitId, randomHitTargetIds));
    }

    private IEnumerator WaitForAllSelectionsRoutine(int round)
    {
        while (useMultiplayerBattle && currentRound == round && !AreAllPlayerSelectionsSubmitted())
        {
            yield return null;
        }

        if (!useMultiplayerBattle || currentRound != round || isExecutingRound)
        {
            yield break;
        }

        yield return StartCoroutine(ExecuteMultiplayerRoundRoutine(round));
    }

    // 살아 있는 플레이어가 모두 행동을 제출해야 라운드를 진행한다.
    private bool AreAllPlayerSelectionsSubmitted()
    {
        if (sessionManager == null)
        {
            return false;
        }

        BattleUnit[] alivePlayers = allUnits.Where(unit => unit != null && unit.isPlayer && unit.currentHp > 0).ToArray();
        for (int i = 0; i < alivePlayers.Length; i++)
        {
            if (!TryGetNetworkRoleForUnit(alivePlayers[i], out NetCharacterRole role))
            {
                return false;
            }

            if (!sessionManager.TryGetSubmittedBattleAction(role, out _))
            {
                return false;
            }
        }

        return true;
    }

    private IEnumerator ExecuteMultiplayerRoundRoutine(int round)
    {
        isExecutingRound = true;
        state = TurnState.Animating;
        ClearEnemyIntentIndicatorsForRound(round);

        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }

        List<BattleActionCommand> roundCommands = BuildRoundCommands();
        for (int i = 0; i < roundCommands.Count; i++)
        {
            BattleActionCommand command = roundCommands[i];
            if (string.IsNullOrWhiteSpace(command.ActorUnitId) || string.IsNullOrWhiteSpace(command.TargetUnitId))
            {
                continue;
            }

            string randomHitTargetIds = BuildRandomHitTargetSequence(command.ActorUnitId, command.ActionIndex);
            sessionManager.BroadcastBattleActionExecution(round, command.ActorUnitId, command.ActionIndex, command.TargetUnitId, randomHitTargetIds);
            yield return StartCoroutine(PlayBattleActionByIdRoutine(command.ActorUnitId, command.ActionIndex, command.TargetUnitId, randomHitTargetIds));

            if (CheckBattleEnd())
            {
                isExecutingRound = false;
                yield break;
            }
        }

        isExecutingRound = false;
        enemyPlannedActions.Clear();

        if (!CheckBattleEnd() && NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
        {
            sessionManager.StartBattleRoundPlanning(round + 1);
        }
    }

    private void ClearEnemyIntentIndicatorsForRound(int round)
    {
        if (clearedIntentIndicatorRound == round)
        {
            return;
        }

        clearedIntentIndicatorRound = round;
        ClearEnemyIntentIndicators();
    }

    private List<BattleActionCommand> BuildRoundCommands()
    {
        List<BattleActionCommand> commands = new List<BattleActionCommand>();

        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit == null || unit.currentHp <= 0)
            {
                continue;
            }

            if (unit.isPlayer)
            {
                if (!TryGetNetworkRoleForUnit(unit, out NetCharacterRole role))
                {
                    continue;
                }

                if (sessionManager.TryGetSubmittedBattleAction(role, out BattleActionCommand command))
                {
                    commands.Add(command);
                }
            }
            else if (TryBuildEnemyCommand(unit, out BattleActionCommand enemyCommand))
            {
                commands.Add(enemyCommand);
            }
        }

        commands.Sort((a, b) => GetBattleActionPriority(a).CompareTo(GetBattleActionPriority(b)));
        return commands;
    }

    private int GetBattleActionPriority(BattleActionCommand command)
    {
        if (!string.IsNullOrWhiteSpace(command.ActorUnitId)
            && battleUnitById.TryGetValue(command.ActorUnitId, out BattleUnit actor)
            && IsDefendAction(actor, command.ActionIndex))
        {
            return -1;
        }

        return 0;
    }

    private void PlanEnemyActions()
    {
        enemyPlannedActions.Clear();

        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit enemyUnit = allUnits[i];
            if (enemyUnit == null || enemyUnit.isPlayer || enemyUnit.currentHp <= 0)
            {
                continue;
            }

            EnemyPlannedAction plannedAction = BuildEnemyPlannedAction(enemyUnit);
            if (plannedAction == null)
            {
                continue;
            }

            enemyPlannedActions[enemyUnit] = plannedAction;
            Debug.Log($"[EnemyIntent] {enemyUnit.unitName}: {GetEnemyActionName(enemyUnit, plannedAction.ActionIndex)} -> {plannedAction.Target.unitName}, Damage: {plannedAction.DamagePower}");
        }
    }

    private EnemyPlannedAction BuildEnemyPlannedAction(BattleUnit enemyUnit)
    {
        if (enemyUnit == null || enemyUnit.currentHp <= 0)
        {
            return null;
        }

        int actionIndex;
        if (enemyForcedActionIndices.TryGetValue(enemyUnit, out int forcedActionIndex))
        {
            actionIndex = forcedActionIndex;
            enemyForcedActionIndices.Remove(enemyUnit);
        }
        else
        {
            actionIndex = SelectRandomEnemyActionIndex(enemyUnit);
        }

        BattleUnit target = SelectRandomEnemyTarget(enemyUnit, actionIndex);
        if (target == null)
        {
            return null;
        }

        return new EnemyPlannedAction
        {
            ActionIndex = actionIndex,
            Target = target,
            DamagePower = RollEnemyPlannedDamagePower(enemyUnit, actionIndex)
        };
    }

    private int SelectRandomEnemyActionIndex(BattleUnit enemyUnit)
    {
        int totalWeight = Mathf.Max(0, basicAttackWeight);
        List<EnemyActionDataSO> actions = enemyUnit != null && enemyUnit.enemyData != null
            ? enemyUnit.enemyData.actions
            : null;

        if (actions != null)
        {
            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i] == null)
                {
                    continue;
                }

                if (!CanSelectEnemyAction(enemyUnit, actions[i]))
                {
                    continue;
                }

                totalWeight += Mathf.Max(0, actions[i].weight);
            }
        }

        if (totalWeight <= 0)
        {
            return 0;
        }

        int roll = UnityEngine.Random.Range(0, totalWeight);
        int cursor = Mathf.Max(0, basicAttackWeight);
        if (roll < cursor)
        {
            return 0;
        }

        if (actions == null)
        {
            return 0;
        }

        for (int i = 0; i < actions.Count; i++)
        {
            EnemyActionDataSO action = actions[i];
            if (action == null)
            {
                continue;
            }

            if (!CanSelectEnemyAction(enemyUnit, action))
            {
                continue;
            }

            cursor += Mathf.Max(0, action.weight);
            if (roll < cursor)
            {
                return i + 1;
            }
        }

        return 0;
    }

    private bool CanSelectEnemyAction(BattleUnit enemyUnit, EnemyActionDataSO action)
    {
        if (enemyUnit == null || action == null)
        {
            return false;
        }

        if (action.effectType == EnemyActionEffectType.Summon)
        {
            return !HasAliveEnemyOtherThan(enemyUnit);
        }

        return true;
    }

    private bool HasAliveEnemyOtherThan(BattleUnit sourceEnemy)
    {
        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit != null && unit != sourceEnemy && !unit.isPlayer && unit.currentHp > 0)
            {
                return true;
            }
        }

        return false;
    }

    private BattleUnit SelectRandomEnemyTarget(BattleUnit enemyUnit, int actionIndex)
    {
        EnemyActionDataSO action = GetEnemySkillAction(enemyUnit, actionIndex);

        // targetType=Self 이거나, Defend/Buff 계열 intentType이면 자기 자신을 대상으로 한다.
        // Defend 스킬이 플레이어를 타겟으로 잡으면 player.protector=enemy 가 설정되어
        // 다른 적의 공격이 Defend를 쓴 적에게 리다이렉트되는 버그가 발생한다.
        if (action != null)
        {
            if (action.targetType == EnemyActionTargetType.Self
                || action.intentType == EnemyIntentType.Defend
                || action.intentType == EnemyIntentType.Buff
                || action.effectType == EnemyActionEffectType.Summon
                || action.effectType == EnemyActionEffectType.Charge)
            {
                return enemyUnit;
            }
        }

        List<BattleUnit> candidates = allUnits
            .Where(unit => unit != null && unit.isPlayer && unit.currentHp > 0)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        if (action != null && action.targetType == EnemyActionTargetType.AllPlayers)
        {
            return candidates[0];
        }

        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    private EnemyActionDataSO GetEnemySkillAction(BattleUnit enemyUnit, int actionIndex)
    {
        int skillIndex = actionIndex - 1;
        if (skillIndex < 0 || enemyUnit == null || enemyUnit.enemyData == null || enemyUnit.enemyData.actions == null)
        {
            return null;
        }

        if (skillIndex >= enemyUnit.enemyData.actions.Count)
        {
            return null;
        }

        return enemyUnit.enemyData.actions[skillIndex];
    }

    private int GetEnemyActionIndex(BattleUnit enemyUnit, EnemyActionDataSO actionData)
    {
        if (enemyUnit == null || enemyUnit.enemyData == null || enemyUnit.enemyData.actions == null || actionData == null)
        {
            return -1;
        }

        for (int i = 0; i < enemyUnit.enemyData.actions.Count; i++)
        {
            if (enemyUnit.enemyData.actions[i] == actionData)
            {
                return i + 1;
            }
        }

        return -1;
    }

    private string GetEnemyActionName(BattleUnit enemyUnit, int actionIndex)
    {
        if (actionIndex == 0)
        {
            return "Attack";
        }

        EnemyActionDataSO action = GetEnemySkillAction(enemyUnit, actionIndex);
        if (action == null || string.IsNullOrWhiteSpace(action.actionName))
        {
            return $"Skill_{actionIndex:00}";
        }

        return action.actionName;
    }

    public bool TryGetEnemyPlannedAction(BattleUnit enemyUnit, out int actionIndex, out EnemyActionDataSO actionData, out BattleUnit target)
    {
        actionIndex = 0;
        actionData = null;
        target = null;

        if (enemyUnit == null || !enemyPlannedActions.TryGetValue(enemyUnit, out EnemyPlannedAction plannedAction) || plannedAction == null)
        {
            return false;
        }

        actionIndex = plannedAction.ActionIndex;
        actionData = GetEnemySkillAction(enemyUnit, actionIndex);
        target = plannedAction.Target;
        return true;
    }

    private void RefreshEnemyIntentIndicators()
    {
        ClearEnemyIntentIndicators();

        foreach (KeyValuePair<BattleUnit, EnemyPlannedAction> pair in enemyPlannedActions)
        {
            BattleUnit enemyUnit = pair.Key;
            EnemyPlannedAction plannedAction = pair.Value;
            if (enemyUnit == null
                || enemyUnit.currentHp <= 0
                || plannedAction == null
                || plannedAction.Target == null
                || (openingShieldExecutedEnemies.Contains(enemyUnit) && IsEnemyShieldAction(enemyUnit, plannedAction.ActionIndex)))
            {
                continue;
            }

            GameObject indicator = CreateEnemyIntentIndicator(enemyUnit, plannedAction);
            if (indicator != null)
            {
                enemyIntentIndicators[enemyUnit] = indicator;
            }
        }
    }

    private GameObject CreateEnemyIntentIndicator(BattleUnit enemyUnit, EnemyPlannedAction plannedAction)
    {
        EnemyActionDataSO actionData = GetEnemySkillAction(enemyUnit, plannedAction.ActionIndex);
        if (enemyIntentPrefab != null)
        {
            return CreateEnemyIntentIndicatorFromPrefab(enemyUnit, plannedAction, actionData);
        }

        GameObject root = new GameObject($"EnemyIntent_{enemyUnit.unitName}");
        root.transform.SetParent(enemyUnit.transform, false);
        root.transform.localPosition = enemyIntentOffset + new Vector3(0f, enemyIntentYOffset, 0f);

        Sprite intentIcon = ResolveEnemyIntentIcon(plannedAction.ActionIndex, actionData);
        if (intentIcon != null)
        {
            GameObject iconObject = new GameObject("Icon", typeof(SpriteRenderer));
            iconObject.transform.SetParent(root.transform, false);
            iconObject.transform.localPosition = Vector3.zero;
            iconObject.transform.localScale = Vector3.one * Mathf.Max(0.01f, enemyIntentIconScale);

            SpriteRenderer iconRenderer = iconObject.GetComponent<SpriteRenderer>();
            iconRenderer.sprite = intentIcon;
            iconRenderer.flipX = true;
            iconRenderer.sortingLayerName = enemyIntentSortingLayerName;
            iconRenderer.sortingOrder = enemyIntentSortingOrder;
        }
        else
        {
            // 기본 공격이거나 아이콘이 비어 있는 액션도 의도가 보이도록 텍스트로 대체한다.
            GameObject fallbackObject = new GameObject("FallbackText", typeof(TextMeshPro));
            fallbackObject.transform.SetParent(root.transform, false);
            fallbackObject.transform.localPosition = Vector3.zero;

            TextMeshPro fallbackText = fallbackObject.GetComponent<TextMeshPro>();
            fallbackText.text = ResolveEnemyIntentFallbackText(plannedAction.ActionIndex, actionData);
            fallbackText.alignment = TextAlignmentOptions.Center;
            fallbackText.fontSize = enemyIntentDamageFontSize;
            fallbackText.color = ResolveEnemyIntentTextColor(plannedAction.ActionIndex, actionData);
            if (enemyIntentFont != null)
            {
                fallbackText.font = enemyIntentFont;
            }

            Renderer fallbackRenderer = fallbackText.GetComponent<Renderer>();
            fallbackRenderer.sortingLayerName = enemyIntentSortingLayerName;
            fallbackRenderer.sortingOrder = enemyIntentSortingOrder;
        }

        if (IsEnemyDamageIntent(plannedAction.ActionIndex, actionData))
        {
            GameObject textObject = new GameObject("Damage", typeof(TextMeshPro));
            textObject.transform.SetParent(root.transform, false);
            textObject.transform.localPosition = enemyIntentDamageTextOffset;

            TextMeshPro damageText = textObject.GetComponent<TextMeshPro>();
            damageText.text = plannedAction.DamagePower.ToString();
            damageText.alignment = TextAlignmentOptions.Center;
            damageText.fontSize = enemyIntentDamageFontSize;
            damageText.color = ResolveEnemyIntentTextColor(plannedAction.ActionIndex, actionData);
            if (enemyIntentFont != null)
            {
                damageText.font = enemyIntentFont;
            }

            Renderer textRenderer = damageText.GetComponent<Renderer>();
            textRenderer.sortingLayerName = enemyIntentSortingLayerName;
            textRenderer.sortingOrder = enemyIntentSortingOrder + 1;
        }

        return root;
    }

    private GameObject CreateEnemyIntentIndicatorFromPrefab(BattleUnit enemyUnit, EnemyPlannedAction plannedAction, EnemyActionDataSO actionData)
    {
        bool isUiPrefab = enemyIntentPrefab.GetComponent<RectTransform>() != null;
        Transform parent = isUiPrefab ? ResolveEnemyIntentCanvas()?.transform : enemyUnit.transform;
        GameObject root = Instantiate(enemyIntentPrefab, parent);
        root.name = $"EnemyIntent_{enemyUnit.unitName}";

        Vector3 intentOffset = enemyIntentOffset + new Vector3(0f, enemyIntentYOffset, 0f);
        if (!isUiPrefab)
        {
            root.transform.localPosition = intentOffset;
        }

        EnemyIntentIndicatorView view = root.GetComponentInChildren<EnemyIntentIndicatorView>(true);
        if (view != null)
        {
            Sprite intentIcon = ResolveEnemyIntentIcon(plannedAction.ActionIndex, actionData);
            string fallbackLabel = ResolveEnemyIntentFallbackText(plannedAction.ActionIndex, actionData);
            bool showDamage = IsEnemyDamageIntent(plannedAction.ActionIndex, actionData);
            int damageValue = plannedAction.DamagePower;
            Color textColor = ResolveEnemyIntentTextColor(plannedAction.ActionIndex, actionData);
            view.SetIntent(intentIcon, fallbackLabel, showDamage, damageValue, textColor);
            view.BindToTarget(enemyUnit.transform, intentOffset, isUiPrefab ? enemyIntentCanvas : null, Camera.main);
        }

        return root;
    }

    private Canvas ResolveEnemyIntentCanvas()
    {
        if (enemyIntentCanvas != null)
        {
            return enemyIntentCanvas;
        }

        // 다른 UI 패널이 꺼져도 intent가 같이 사라지지 않도록 전용 Canvas를 사용한다.
        GameObject canvasObject = new GameObject("EnemyIntentCanvas", typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        enemyIntentCanvas = canvasObject.GetComponent<Canvas>();
        enemyIntentCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        enemyIntentCanvas.overrideSorting = true;
        enemyIntentCanvas.sortingOrder = enemyIntentSortingOrder;
        return enemyIntentCanvas;
    }

    private Sprite ResolveEnemyIntentIcon(int actionIndex, EnemyActionDataSO actionData)
    {
        // 스킬별 아이콘 대신 행동 타입별 공통 아이콘을 사용한다.
        if (actionIndex == 0 || actionData == null)
        {
            return enemyAttackIntentIcon;
        }

        return actionData.intentType switch
        {
            EnemyIntentType.Defend => enemyDefendIntentIcon,
            EnemyIntentType.Buff => enemyBuffIntentIcon,
            EnemyIntentType.Debuff => enemyDebuffIntentIcon,
            EnemyIntentType.Attack => enemyAttackIntentIcon,
            EnemyIntentType.StatusAttack => enemyAttackIntentIcon,
            EnemyIntentType.Special => enemyAttackIntentIcon,
            _ => enemyAttackIntentIcon
        };
    }

    private Color ResolveEnemyIntentTextColor(int actionIndex, EnemyActionDataSO actionData)
    {
        // 공격계는 빨강, 방어는 파랑, 나머지는 기본 색을 유지한다.
        if (actionIndex == 0 || actionData == null)
        {
            return enemyAttackIntentTextColor;
        }

        return actionData.intentType switch
        {
            EnemyIntentType.Defend => enemyDefendIntentTextColor,
            EnemyIntentType.Attack => enemyAttackIntentTextColor,
            EnemyIntentType.StatusAttack => enemyAttackIntentTextColor,
            EnemyIntentType.Special => enemyAttackIntentTextColor,
            _ => enemyIntentDamageTextColor
        };
    }

    private bool IsEnemyDamageIntent(int actionIndex, EnemyActionDataSO actionData)
    {
        if (actionIndex == 0)
        {
            return true;
        }

        if (actionData == null)
        {
            return false;
        }

        return actionData.effectType == EnemyActionEffectType.Damage
               && (actionData.intentType == EnemyIntentType.Attack
                   || actionData.intentType == EnemyIntentType.StatusAttack
                   || actionData.intentType == EnemyIntentType.Special);
    }

    private int RollEnemyPlannedDamagePower(BattleUnit enemyUnit, int actionIndex)
    {
        EnemyActionDataSO actionData = GetEnemySkillAction(enemyUnit, actionIndex);
        if (!IsEnemyDamageIntent(actionIndex, actionData))
        {
            return 0;
        }

        int basePower = actionIndex == 0
            ? CalculateBasicAttackPower(enemyUnit)
            : CalculateEnemyActionPower(enemyUnit, actionData);
        float variance = UnityEngine.Random.Range(0.9f, 1.1f);
        // 적 intent 데미지는 매턴 계획 시점에 한 번만 랜덤 배율을 적용한다.
        return Mathf.Max(0, Mathf.RoundToInt(basePower * variance));
    }

    private bool TryGetPlannedEnemyDamagePower(BattleUnit enemyUnit, int actionIndex, out int damagePower)
    {
        damagePower = 0;
        if (enemyUnit == null || enemyUnit.isPlayer)
        {
            return false;
        }

        EnemyActionDataSO actionData = GetEnemySkillAction(enemyUnit, actionIndex);
        if (!IsEnemyDamageIntent(actionIndex, actionData))
        {
            return false;
        }

        if (!enemyPlannedActions.TryGetValue(enemyUnit, out EnemyPlannedAction plannedAction)
            || plannedAction == null
            || plannedAction.ActionIndex != actionIndex)
        {
            return false;
        }

        damagePower = Mathf.Max(0, plannedAction.DamagePower);
        return true;
    }

    private string ResolveEnemyIntentFallbackText(int actionIndex, EnemyActionDataSO actionData)
    {
        if (actionIndex == 0)
        {
            return "공격";
        }

        if (actionData == null)
        {
            return "?";
        }

        return actionData.intentType switch
        {
            EnemyIntentType.Defend => "방어",
            EnemyIntentType.Buff => "강화",
            EnemyIntentType.Debuff => "약화",
            EnemyIntentType.StatusAttack => "상태",
            EnemyIntentType.Special => "특수",
            _ => "공격"
        };
    }

    private void ClearEnemyIntentIndicators()
    {
        foreach (KeyValuePair<BattleUnit, GameObject> pair in enemyIntentIndicators)
        {
            if (pair.Value != null)
            {
                Destroy(pair.Value);
            }
        }

        enemyIntentIndicators.Clear();
    }

    private void ClearExpiredRoundEffects(int round)
    {
        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit != null)
            {
                unit.ClearShieldProtectionIfExpired(round);
                unit.ClearTimedBattleBuffsIfExpired(round);
            }
        }
    }

    private void ClearPlayerProtectors()
    {
        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit != null && unit.isPlayer)
            {
                unit.ClearShieldProtection();
            }
        }
    }

    private void ClearEnemyProtectors()
    {
        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit != null && !unit.isPlayer)
            {
                unit.ClearShieldProtection();
            }
        }
    }

    private bool TryBuildEnemyCommand(BattleUnit enemyUnit, out BattleActionCommand command)
    {
        command = default;
        bool shouldResyncIntent = false;

        if (!enemyPlannedActions.TryGetValue(enemyUnit, out EnemyPlannedAction plannedAction)
            || plannedAction == null
            || plannedAction.Target == null
            || plannedAction.Target.currentHp <= 0)
        {
            plannedAction = BuildEnemyPlannedAction(enemyUnit);
            if (plannedAction != null)
            {
                enemyPlannedActions[enemyUnit] = plannedAction;
                shouldResyncIntent = true;
            }
        }

        if (plannedAction == null || plannedAction.Target == null)
        {
            return false;
        }

        if (shouldResyncIntent && useMultiplayerBattle && sessionManager != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
        {
            // 실행 직전에 타겟이 바뀐 경우 호스트 기준 의도를 다시 맞춘다.
            sessionManager.BroadcastEnemyIntent(currentRound, enemyUnit.battleUnitId, plannedAction.ActionIndex, plannedAction.Target.battleUnitId, plannedAction.DamagePower);
            RefreshEnemyIntentIndicators();
            Debug.Log($"[Battle] 적 행동 재동기화 - {enemyUnit.unitName}: {GetEnemyActionName(enemyUnit, plannedAction.ActionIndex)} -> {plannedAction.Target.unitName}");
        }

        command = new BattleActionCommand(NetCharacterRole.None, enemyUnit.battleUnitId, plannedAction.ActionIndex, plannedAction.Target.battleUnitId);
        return true;
    }

    private void SubmitLocalBattleAction(BattleUnit target)
    {
        if (sessionManager == null || activeUnit == null || activeUnit.currentHp <= 0)
        {
            Debug.LogWarning($"[Battle] 행동 제출 실패 - 기본 상태가 올바르지 않습니다. Session: {sessionManager != null}, ActiveUnit: {(activeUnit != null ? activeUnit.unitName : "null")}");
            return;
        }

        if (!CanSelectTarget(activeUnit, target, selectedActionType))
        {
            Debug.LogWarning($"[Battle] 행동 제출 실패 - 선택할 수 없는 대상입니다. Actor: {activeUnit.unitName}, Target: {(target != null ? target.unitName : "null")}, Action: {selectedActionType}");
            return;
        }

        if (!TryGetLocalNetworkRole(out NetCharacterRole role))
        {
            Debug.LogWarning("[Battle] 행동 제출 실패 - 로컬 플레이어의 네트워크 역할을 찾지 못했습니다.");
            return;
        }

        if (!sessionManager.SubmitBattleAction(currentRound, role, activeUnit.battleUnitId, selectedActionType, target.battleUnitId))
        {
            Debug.LogWarning($"[Battle] 행동 제출 실패 - 세션 매니저가 제출을 거절했습니다. Round: {currentRound}, Role: {role}, ActorId: {activeUnit.battleUnitId}, TargetId: {target.battleUnitId}");
            return;
        }

        state = TurnState.Animating;
        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }
        
        if (action_inventoryChangeButtons != null)
        {
            action_inventoryChangeButtons.SetActive(false);
        }

        Debug.Log($"[Battle] 행동 제출 완료 - Actor: {activeUnit.unitName}, Action: {selectedActionType}, Target: {target.unitName}");
    }

    private void SubmitLocalItemAction(BattleUnit target)
    {
        if (sessionManager == null || activeUnit == null || activeUnit.currentHp <= 0 || selectedItemSlotIndex < 0)
        {
            Debug.LogWarning($"[Battle] 아이템 행동 제출 실패 - 기본 상태가 올바르지 않습니다. Session: {sessionManager != null}, ActiveUnit: {(activeUnit != null ? activeUnit.unitName : "null")}, Slot: {selectedItemSlotIndex}");
            return;
        }

        if (!TryGetLocalNetworkRole(out NetCharacterRole role))
        {
            Debug.LogWarning("[Battle] 아이템 행동 제출 실패 - 로컬 플레이어의 네트워크 역할을 찾지 못했습니다.");
            return;
        }

        int itemActionIndex = EncodeItemActionIndex(selectedItemSlotIndex);
        if (!sessionManager.SubmitBattleAction(currentRound, role, activeUnit.battleUnitId, itemActionIndex, target.battleUnitId))
        {
            Debug.LogWarning($"[Battle] 아이템 행동 제출 실패 - 세션 매니저가 제출을 거절했습니다. Round: {currentRound}, Role: {role}, ActorId: {activeUnit.battleUnitId}, TargetId: {target.battleUnitId}");
            return;
        }

        state = TurnState.Animating;
        if (actionPanel != null)
        {
            actionPanel.SetActive(false);
        }

        if (inventoryPanel != null)
        {
            inventoryPanel.SetActive(false);
        }

        Debug.Log($"[Battle] 아이템 행동 제출 완료 - Actor: {activeUnit.unitName}, Slot: {selectedItemSlotIndex}, Target: {target.unitName}");
        ResetItemSelection();
    }

    private bool TryGetLocalNetworkRole(out NetCharacterRole role)
    {
        role = NetCharacterRole.None;

        if (sessionManager == null || NetworkManager.Singleton == null)
        {
            Debug.LogWarning($"[Battle] 네트워크 역할 확인 실패 - Session: {sessionManager != null}, NetworkManager: {NetworkManager.Singleton != null}");
            return false;
        }

        role = sessionManager.GetPlayer(NetworkManager.Singleton.LocalClientId).Role;
        if (role == NetCharacterRole.None)
        {
            Debug.LogWarning($"[Battle] 네트워크 역할 확인 실패 - LocalClientId {NetworkManager.Singleton.LocalClientId}의 Role이 None입니다.");
        }
        return role != NetCharacterRole.None;
    }

    private BattleUnit FindLocalControlledUnit()
    {
        if (!TryGetLocalNetworkRole(out NetCharacterRole localRole))
        {
            return null;
        }

        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (!IsSameRole(unit, localRole))
            {
                continue;
            }

            return unit;
        }

        return null;
    }

    private bool TryGetNetworkRoleForUnit(BattleUnit unit, out NetCharacterRole role)
    {
        role = NetCharacterRole.None;

        if (unit == null || !unit.isPlayer || unit.characterData == null)
        {
            return false;
        }

        return Enum.TryParse(unit.characterData.role.ToString(), out role);
    }

    private bool IsSameRole(BattleUnit unit, NetCharacterRole role)
    {
        return TryGetNetworkRoleForUnit(unit, out NetCharacterRole unitRole) && unitRole == role;
    }

    private void CacheBattleUnitLookup()
    {
        battleUnitById.Clear();

        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit == null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(unit.battleUnitId))
            {
                unit.battleUnitId = $"unit_{i}";
            }

            battleUnitById[unit.battleUnitId] = unit;
        }
    }

    private void BindBattleTeamStatusUI()
    {
        battleTeamStatusUI = FindFirstObjectByType<BattleTeamStatusUI>();
        if (battleTeamStatusUI == null)
        {
            battleTeamStatusUI = gameObject.AddComponent<BattleTeamStatusUI>();
        }

        // GameScene의 PlayerTeam/EnemyTeam 슬롯을 현재 전투 유닛 수에 맞춰 표시한다.
        battleTeamStatusUI.BindUnits(allUnits);
    }

    private IEnumerator PlayLegacyActionRoutine(BattleUnit target)
    {
        yield return StartCoroutine(PlayActionRoutine(activeUnit, target, selectedActionType, true));
    }

    private IEnumerator PlayBattleActionByIdRoutine(string actorUnitId, int actionIndex, string targetUnitId, string randomHitTargetIds = "")
    {
        if (!battleUnitById.TryGetValue(actorUnitId, out BattleUnit actor) || actor == null || actor.currentHp <= 0)
        {
            yield break;
        }

        if (!battleUnitById.TryGetValue(targetUnitId, out BattleUnit target) || target == null || target.currentHp <= 0)
        {
            target = FindFallbackTarget(actor);
            if (target == null)
            {
                yield break;
            }
        }

        if (TryDecodeItemActionIndex(actionIndex, out int itemSlotIndex))
        {
            yield return StartCoroutine(PlayItemUseRoutine(actor, target, itemSlotIndex, false));
        }
        else
        {
            yield return StartCoroutine(PlayActionRoutine(actor, target, actionIndex, false, ParseRandomHitTargetIds(randomHitTargetIds)));
        }
    }

    // 실제 연출/판정은 모든 클라이언트가 같은 입력을 받아 동일하게 재생한다.
    private IEnumerator PlayActionRoutine(BattleUnit actor, BattleUnit target, int actionIndex, bool advanceTurnAfter, List<string> syncedRandomHitTargetIds = null)
    {
        state = TurnState.Animating;
        SetBattleStatus(GetActingStatusText(actor));
        StartPlayerSkillCooldown(actor, actionIndex);
        RefreshActionButtonsInteractable();

        bool targetsAllPlayers = IsEnemyAllPlayersAction(actor, actionIndex);
        ResolveActionDataPreview(actor, actionIndex, out SkillEffectType previewEffectType);
        bool canRedirectToProtector = previewEffectType != SkillEffectType.Shield
                                      && previewEffectType != SkillEffectType.Heal
                                      && previewEffectType != SkillEffectType.Buff;

        // 보호자 리다이렉트: protector가 같은 진영(isPlayer 동일)일 때만 허용한다.
        // 적이 Defend 스킬로 플레이어의 protector에 자신을 설정했을 경우
        // 다른 적의 공격이 그 적에게 리다이렉트되는 것을 방지한다.
        if (canRedirectToProtector
            && !targetsAllPlayers
            && target.protector != null
            && target.protector.currentHp > 0
            && target.protector.isPlayer == target.isPlayer)  // 같은 진영의 보호자만 허용
        {
            Debug.Log($"보호 발동. 원래 타겟: {target.unitName} -> 변경된 타겟: {target.protector.unitName}");
            target = target.protector;
        }

        Vector3 originalPos = actor.transform.position;
        Vector3 actionTargetPosition = GetActionTargetPosition(actor, target, actionIndex);

        bool moveToActionTarget = ShouldMoveToActionTarget(actor, target, actionIndex);
        if (moveToActionTarget)
        {
            Vector3 attackPos = actionTargetPosition;
            if (!targetsAllPlayers)
            {
                float direction = actor.transform.position.x < actionTargetPosition.x ? -1f : 1f;
                attackPos += new Vector3(dashOffset * direction, 0f, 0f);
            }

            yield return StartCoroutine(MoveCharacterRoutine(actor, actor.transform, attackPos, dashDuration));
        }

        bool useActionCamera = ShouldUseActionCamera(actor);
        if (useActionCamera && actionVCam != null)
        {
            float centerX = (actor.transform.position.x + actionTargetPosition.x) * 0.5f;
            float centerY = ((actor.transform.position.y + actionTargetPosition.y) * 0.5f) + 0.5f;
            actionVCam.transform.position = new Vector3(centerX, centerY, actionVCam.transform.position.z);
            actionVCam.SetActive(true);
        }

        yield return new WaitForSeconds(delayBeforeSkill);

        int impactEventCount = 0;
        Action handleImpact = () => impactEventCount++;
        if (waitForAnimationImpactEvent && actor.visual != null)
        {
            actor.visual.ActionImpact += handleImpact;
        }

        ResolveActionData(actor, actionIndex, out SkillEffectType effectType, out int power, out float powerRatio, out StatusType appliedStatus, out int statusDur, out int statusVal, out GameObject skillEffectPrefab, out float skillEffectDuration, out int hitCount, out bool randomTargetEachHit);
        EnemyActionDataSO enemyActionData = GetEnemySkillAction(actor, actionIndex);

        int consumedImpactEvents = 0;

        // 스킬 이펙트 생성 (이펙트 프리팹이 지정된 경우)
        if (false && skillEffectPrefab != null)
        {
            // Z를 타겟보다 낮게(앞으로) 설정해서 캐릭터 스프라이트 위에 덮어씌워지게 렌더링
            Vector3 fxPos = new Vector3(actionTargetPosition.x, actionTargetPosition.y, target.transform.position.z - 1f);
            GameObject fx = Instantiate(skillEffectPrefab, fxPos, Quaternion.identity);
            if (skillEffectDuration > 0f)
            {
                Destroy(fx, skillEffectDuration);
            }
        }

        Dictionary<BattleUnit, bool> targetAliveBeforeAction = new Dictionary<BattleUnit, bool>();
        int resolvedHitCount = Mathf.Max(1, hitCount);
        int syncedRandomHitIndex = 0;
        for (int hitIndex = 0; hitIndex < resolvedHitCount; hitIndex++)
        {
            yield return StartCoroutine(WaitForAnimationImpactRoutine(actor.visual, () => impactEventCount > consumedImpactEvents));
            consumedImpactEvents = Mathf.Max(consumedImpactEvents + 1, impactEventCount);

            if (TryExecuteEnemyUtilityAction(actor, enemyActionData))
            {
                break;
            }

            BattleUnit hitTarget = ResolveHitTarget(actor, target, actionIndex, randomTargetEachHit, syncedRandomHitTargetIds, ref syncedRandomHitIndex);
            if (hitTarget == null)
            {
                break;
            }

            Vector3 hitTargetPosition = GetActionTargetPosition(actor, hitTarget, actionIndex);
            if (skillEffectPrefab != null && !targetsAllPlayers)
            {
                Vector3 fxPos = new Vector3(hitTargetPosition.x, hitTargetPosition.y, hitTarget.transform.position.z - 1f);
                GameObject fx = Instantiate(skillEffectPrefab, fxPos, Quaternion.identity);
                if (skillEffectDuration > 0f)
                {
                    Destroy(fx, skillEffectDuration);
                }
            }

            List<BattleUnit> effectTargets = GetActionEffectTargets(actor, hitTarget, actionIndex);
            if (skillEffectPrefab != null && targetsAllPlayers)
            {
                for (int i = 0; i < effectTargets.Count; i++)
                {
                    BattleUnit effectTarget = effectTargets[i];
                    if (effectTarget == null)
                    {
                        continue;
                    }

                    Vector3 fxPos = new Vector3(effectTarget.transform.position.x, effectTarget.transform.position.y, effectTarget.transform.position.z - 1f);
                    GameObject fx = Instantiate(skillEffectPrefab, fxPos, Quaternion.identity);
                    if (skillEffectDuration > 0f)
                    {
                        Destroy(fx, skillEffectDuration);
                    }
                }
            }

            for (int i = 0; i < effectTargets.Count; i++)
            {
                BattleUnit effectTarget = effectTargets[i];
                if (effectTarget != null && !targetAliveBeforeAction.ContainsKey(effectTarget))
                {
                    targetAliveBeforeAction.Add(effectTarget, effectTarget.currentHp > 0);
                }
            }

            for (int i = 0; i < effectTargets.Count; i++)
            {
                ApplyResolvedActionEffect(actor, effectTargets[i], effectType, power, powerRatio, appliedStatus, statusDur, statusVal, targetsAllPlayers);
            }

        }

        if (waitForAnimationImpactEvent && actor.visual != null)
        {
            actor.visual.ActionImpact -= handleImpact;
        }

        foreach (KeyValuePair<BattleUnit, bool> targetState in targetAliveBeforeAction)
        {
            TryGrantKillExperience(actor, targetState.Key, targetState.Value);
        }

        yield return new WaitForSeconds(delayAfterHit);

        if (useActionCamera && actionVCam != null)
        {
            actionVCam.SetActive(false);
        }

        yield return new WaitForSeconds(delayBeforeReturn);

        if (moveToActionTarget)
        {
            yield return StartCoroutine(MoveCharacterRoutine(actor, actor.transform, originalPos, dashDuration));
        }

        if (CheckBattleEnd())
        {
            yield break;
        }

        if (advanceTurnAfter)
        {
            RefreshEnemyIntentIndicators();
            StartNextTurn();
        }
        else
        {
            SetBattleStatus(waitingActionText);
        }
    }

    private bool TryExecuteEnemyUtilityAction(BattleUnit actor, EnemyActionDataSO actionData)
    {
        if (actor == null || actor.isPlayer || actionData == null)
        {
            return false;
        }

        if (actionData.effectType == EnemyActionEffectType.Summon)
        {
            ExecuteEnemySummonAction(actor, actionData);
            return true;
        }

        if (actionData.effectType == EnemyActionEffectType.Charge)
        {
            ExecuteEnemyChargeAction(actor, actionData);
            return true;
        }

        return false;
    }

    private void ExecuteEnemySummonAction(BattleUnit actor, EnemyActionDataSO actionData)
    {
        if (HasAliveEnemyOtherThan(actor))
        {
            Debug.Log($"[TurnManager] 소환 취소 - {actor.unitName} 외 살아있는 적이 남아 있습니다.");
            return;
        }

        if (actionData.summonPool == null || actionData.summonPool.Length == 0 || actionData.summonCount <= 0)
        {
            Debug.LogWarning($"[TurnManager] 소환 액션 설정이 비어 있습니다. Action: {actionData.actionName}");
            return;
        }

        if (battleSceneSpawner == null)
        {
            battleSceneSpawner = FindFirstObjectByType<BattleSceneSpawner>();
        }

        if (battleSceneSpawner == null)
        {
            Debug.LogWarning("[TurnManager] BattleSceneSpawner를 찾지 못해 소환할 수 없습니다.");
            return;
        }

        for (int i = 0; i < actionData.summonCount; i++)
        {
            EnemyDataSO summonData = PickRandomSummonEnemy(actionData.summonPool);
            if (summonData == null)
            {
                continue;
            }

            if (!battleSceneSpawner.TrySpawnRuntimeEnemy(summonData, out BattleUnit summonedUnit) || summonedUnit == null)
            {
                continue;
            }

            if (!allUnits.Contains(summonedUnit))
            {
                allUnits.Add(summonedUnit);
            }

            battleUnitById[summonedUnit.battleUnitId] = summonedUnit;
            Debug.Log($"[TurnManager] {actor.unitName} 소환: {summonedUnit.unitName}");
        }

        allUnits.Sort((a, b) => b.speed.CompareTo(a.speed));
        battleTeamStatusUI?.BindUnits(allUnits);
    }

    private EnemyDataSO PickRandomSummonEnemy(EnemyDataSO[] summonPool)
    {
        List<EnemyDataSO> candidates = summonPool
            .Where(enemy => enemy != null)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    private void ExecuteEnemyChargeAction(BattleUnit actor, EnemyActionDataSO actionData)
    {
        if (actionData.chargedAction == null)
        {
            Debug.LogWarning($"[TurnManager] 차지 액션의 chargedAction이 비어 있습니다. Action: {actionData.actionName}");
            return;
        }

        int chargedActionIndex = GetEnemyActionIndex(actor, actionData.chargedAction);
        if (chargedActionIndex < 0)
        {
            Debug.LogWarning($"[TurnManager] chargedAction은 같은 EnemyDataSO.actions 목록에 있어야 합니다. Action: {actionData.chargedAction.actionName}");
            return;
        }

        enemyForcedActionIndices[actor] = chargedActionIndex;
        actor.suppressHurtAnimation = true;
        actor.visual?.HoldCurrentPose();
        Debug.Log($"[TurnManager] {actor.unitName} 차지 완료. 다음 행동 예약: {GetEnemyActionName(actor, chargedActionIndex)}");
    }

    private IEnumerator WaitForAnimationImpactRoutine(CharacterVisual visual, Func<bool> hasReceivedImpactEvent)
    {
        if (!waitForAnimationImpactEvent || visual == null)
        {
            yield return new WaitForSeconds(delayAfterSkill);
            yield break;
        }

        float elapsed = 0f;
        float fallbackDelay = Mathf.Max(0.01f, animationImpactFallbackDelay);
        while (!hasReceivedImpactEvent() && elapsed < fallbackDelay)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private bool IsEnemyAllPlayersAction(BattleUnit actor, int actionIndex)
    {
        EnemyActionDataSO enemyAction = GetEnemySkillAction(actor, actionIndex);
        return actor != null
               && !actor.isPlayer
               && enemyAction != null
               && enemyAction.targetType == EnemyActionTargetType.AllPlayers;
    }

    private bool ShouldMoveToActionTarget(BattleUnit actor, BattleUnit target, int actionIndex)
    {
        if (actor == null || target == null || !actor.isMelee || actor == target)
        {
            return false;
        }

        EnemyActionDataSO enemyAction = GetEnemySkillAction(actor, actionIndex);
        return actor.isPlayer || enemyAction == null || !enemyAction.isRangedAction;
    }

    private bool ShouldUseActionCamera(BattleUnit actor)
    {
        // 원거리 캐릭터는 제자리 공격 연출을 유지하고 ActionCam 전환을 생략한다.
        return actor != null && actor.isMelee;
    }

    private void CacheActionButtons()
    {
        if (actionPanel == null)
        {
            return;
        }

        // GameScene ActionButton의 기존 OnClick 연결을 기준으로 실제 버튼 참조를 자동 확보한다.
        Button[] buttons = actionPanel.GetComponentsInChildren<Button>(true);
        attackButton ??= FindActionButton(buttons, nameof(OnAttackButton));
        skill01Button ??= FindActionButton(buttons, nameof(OnSkill01Button));
        skill02Button ??= FindActionButton(buttons, nameof(OnSkill02Button));
    }

    private Button FindActionButton(Button[] buttons, string methodName)
    {
        if (buttons == null || string.IsNullOrEmpty(methodName))
        {
            return null;
        }

        for (int buttonIndex = 0; buttonIndex < buttons.Length; buttonIndex++)
        {
            Button button = buttons[buttonIndex];
            if (button == null)
            {
                continue;
            }

            int eventCount = button.onClick.GetPersistentEventCount();
            for (int eventIndex = 0; eventIndex < eventCount; eventIndex++)
            {
                if (button.onClick.GetPersistentMethodName(eventIndex) == methodName)
                {
                    return button;
                }
            }
        }

        return null;
    }

    private void RefreshActionButtonsInteractable()
    {
        CacheActionButtons();

        bool canSelectAction = state == TurnState.WaitingForPlayerAction && activeUnit != null && activeUnit.isPlayer && activeUnit.currentHp > 0;
        if (!canSelectAction)
        {
            // 행동을 고른 뒤 대상 선택/연출 중에는 다른 행동 버튼을 다시 누르지 못하게 잠근다.
            bool keepButtonsUsableForEntryFallback = useMultiplayerBattle && activeUnit == null && state != TurnState.WaitingForTarget && state != TurnState.Animating;
            SetButtonInteractable(attackButton, keepButtonsUsableForEntryFallback);
            SetButtonInteractable(skill01Button, keepButtonsUsableForEntryFallback);
            SetButtonInteractable(skill02Button, keepButtonsUsableForEntryFallback);
            return;
        }

        SetButtonInteractable(attackButton, !actionSelectionLocked);
        SetButtonInteractable(skill01Button, !actionSelectionLocked && CanUsePlayerSkillButton(activeUnit, 1));
        SetButtonInteractable(skill02Button, !actionSelectionLocked && CanUsePlayerSkillButton(activeUnit, 2));
    }

    private void SetButtonInteractable(Button button, bool interactable)
    {
        if (button != null)
        {
            button.interactable = interactable;
        }
    }

    private bool CanUsePlayerSkillButton(BattleUnit actor, int actionIndex)
    {
        return GetPlayerSkill(actor, actionIndex) != null && !IsPlayerSkillOnCooldown(actor, actionIndex, out _);
    }

    private bool IsPlayerSkillOnCooldown(BattleUnit actor, int actionIndex, out int remainingRound)
    {
        remainingRound = 0;
        if (actor == null || !actor.isPlayer || actionIndex <= 0)
        {
            return false;
        }

        string key = GetCooldownUnitKey(actor);
        if (!playerSkillCooldownAvailableRounds.TryGetValue(key, out Dictionary<int, int> cooldowns)
            || !cooldowns.TryGetValue(actionIndex, out int availableRound))
        {
            return false;
        }

        remainingRound = Mathf.Max(0, availableRound - currentRound);
        return remainingRound > 0;
    }

    private void StartPlayerSkillCooldown(BattleUnit actor, int actionIndex)
    {
        SkillDataSO skill = GetPlayerSkill(actor, actionIndex);
        if (actor == null || !actor.isPlayer || skill == null || skill.cooldown <= 0)
        {
            return;
        }

        string key = GetCooldownUnitKey(actor);
        if (!playerSkillCooldownAvailableRounds.TryGetValue(key, out Dictionary<int, int> cooldowns))
        {
            cooldowns = new Dictionary<int, int>();
            playerSkillCooldownAvailableRounds[key] = cooldowns;
        }

        int availableRound = currentRound + skill.cooldown + 1;
        int previousRound = cooldowns.TryGetValue(actionIndex, out int storedRound) ? storedRound : 0;
        cooldowns[actionIndex] = Mathf.Max(previousRound, availableRound);
        Debug.Log($"[Battle] 스킬 쿨다운 시작 - {actor.unitName}/{skill.skillName}: {skill.cooldown}라운드");
    }

    private string GetCooldownUnitKey(BattleUnit actor)
    {
        if (actor == null)
        {
            return string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(actor.battleUnitId))
        {
            return actor.battleUnitId;
        }

        return actor.GetInstanceID().ToString();
    }

    private Vector3 GetActionTargetPosition(BattleUnit actor, BattleUnit target, int actionIndex)
    {
        if (!IsEnemyAllPlayersAction(actor, actionIndex))
        {
            return target.transform.position;
        }

        List<BattleUnit> playerUnits = allUnits
            .Where(unit => unit != null && unit.isPlayer && unit.gameObject.activeInHierarchy)
            .ToList();

        if (playerUnits.Count == 0)
        {
            return target.transform.position;
        }

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < playerUnits.Count; i++)
        {
            sum += playerUnits[i].transform.position;
        }

        return sum / playerUnits.Count;
    }

    private List<BattleUnit> GetActionEffectTargets(BattleUnit actor, BattleUnit target, int actionIndex)
    {
        if (IsPlayerAllAlliesAction(actor, actionIndex))
        {
            return allUnits
                .Where(unit => unit != null && unit.isPlayer == actor.isPlayer && unit.currentHp > 0)
                .ToList();
        }

        if (IsEnemyTeamShieldAction(actor, actionIndex))
        {
            return allUnits
                .Where(unit => unit != null && unit.isPlayer == actor.isPlayer && unit.currentHp > 0)
                .ToList();
        }

        if (!IsEnemyAllPlayersAction(actor, actionIndex))
        {
            return new List<BattleUnit> { target };
        }

        return allUnits
            .Where(unit => unit != null && unit.isPlayer && unit.currentHp > 0)
            .ToList();
    }

    private bool IsPlayerAllAlliesAction(BattleUnit actor, int actionIndex)
    {
        return actor != null
               && actor.isPlayer
               && GetPlayerSkillTargetType(actor, actionIndex) == SkillTargetType.AllAllies;
    }

    private bool IsEnemyTeamShieldAction(BattleUnit actor, int actionIndex)
    {
        EnemyActionDataSO enemyAction = GetEnemySkillAction(actor, actionIndex);
        return actor != null
               && !actor.isPlayer
               && enemyAction != null
               && (enemyAction.effectType == EnemyActionEffectType.Shield || enemyAction.intentType == EnemyIntentType.Defend)
               && enemyAction.targetType == EnemyActionTargetType.Self;
    }

    private bool IsDefendAction(BattleUnit actor, int actionIndex)
    {
        if (actor == null)
        {
            return false;
        }

        if (actor.isPlayer)
        {
            SkillDataSO skill = GetPlayerSkill(actor, actionIndex);
            // 플레이어/적 구분 없이 Shield 계열은 라운드에서 먼저 처리한다.
            return skill != null && skill.effectType == SkillEffectType.Shield;
        }

        return IsEnemyShieldAction(actor, actionIndex);
    }

    private bool IsEnemyShieldAction(BattleUnit actor, int actionIndex)
    {
        EnemyActionDataSO enemyAction = GetEnemySkillAction(actor, actionIndex);
        return actor != null
               && !actor.isPlayer
               && enemyAction != null
               && (enemyAction.effectType == EnemyActionEffectType.Shield || enemyAction.intentType == EnemyIntentType.Defend);
    }

    private BattleUnit ResolveHitTarget(BattleUnit actor, BattleUnit originalTarget, int actionIndex, bool randomTargetEachHit, List<string> syncedRandomHitTargetIds, ref int syncedRandomHitIndex)
    {
        if (!randomTargetEachHit)
        {
            if (originalTarget != null && originalTarget.currentHp > 0)
            {
                return originalTarget;
            }

            return FindFallbackTarget(actor);
        }

        if (syncedRandomHitTargetIds != null && syncedRandomHitIndex < syncedRandomHitTargetIds.Count)
        {
            string targetId = syncedRandomHitTargetIds[syncedRandomHitIndex];
            syncedRandomHitIndex++;
            if (!string.IsNullOrWhiteSpace(targetId)
                && battleUnitById.TryGetValue(targetId, out BattleUnit syncedTarget)
                && syncedTarget != null
                && syncedTarget.currentHp > 0)
            {
                return syncedTarget;
            }
        }

        List<BattleUnit> candidates = allUnits
            .Where(unit => unit != null && unit.isPlayer != actor.isPlayer && unit.currentHp > 0)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    private string BuildRandomHitTargetSequence(string actorUnitId, int actionIndex)
    {
        if (string.IsNullOrWhiteSpace(actorUnitId) || !battleUnitById.TryGetValue(actorUnitId, out BattleUnit actor))
        {
            return string.Empty;
        }

        SkillDataSO skill = GetPlayerSkill(actor, actionIndex);
        if (skill == null || !skill.randomTargetEachHit)
        {
            return string.Empty;
        }

        List<BattleUnit> candidates = allUnits
            .Where(unit => unit != null && unit.isPlayer != actor.isPlayer && unit.currentHp > 0 && !string.IsNullOrWhiteSpace(unit.battleUnitId))
            .ToList();
        if (candidates.Count == 0)
        {
            return string.Empty;
        }

        List<string> targetIds = new List<string>();
        int hitCount = Mathf.Max(1, skill.hitCount);
        for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
        {
            // 랜덤 타겟은 Host가 한 번 확정해서 모든 클라이언트에 같은 순서로 전달한다.
            BattleUnit target = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            targetIds.Add(target.battleUnitId);
        }

        return string.Join("|", targetIds);
    }

    private List<string> ParseRandomHitTargetIds(string randomHitTargetIds)
    {
        if (string.IsNullOrWhiteSpace(randomHitTargetIds))
        {
            return null;
        }

        string[] parts = randomHitTargetIds.Split('|');
        List<string> targetIds = new List<string>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(parts[i]))
            {
                targetIds.Add(parts[i]);
            }
        }

        return targetIds.Count > 0 ? targetIds : null;
    }

    private void ApplyResolvedActionEffect(BattleUnit actor, BattleUnit target, SkillEffectType effectType, int power, float powerRatio, StatusType appliedStatus, int statusDur, int statusVal, bool ignoreProtector)
    {
        if (actor == null || target == null || target.currentHp <= 0)
        {
            return;
        }

        BattleUnit resolvedTarget = target;

        if (effectType == SkillEffectType.Shield || effectType == SkillEffectType.Heal || effectType == SkillEffectType.Buff)
        {
            // 회복/보호/강화 계열은 같은 진영에게만 적용한다.
            // 다른 진영이 대상이면(데이터 실수 등) actor 자신을 대상으로 보정한다.
            if (resolvedTarget.isPlayer != actor.isPlayer)
            {
                Debug.LogWarning($"[TurnManager] {actor.unitName}의 {effectType} 스킬 대상({resolvedTarget.unitName})이 다른 진영입니다. actor 자신으로 보정합니다.");
                resolvedTarget = actor;
            }
        }
        else
        {
            // 데미지/디버프 계열: 보호자 리다이렉트 적용 (같은 진영 보호자만)
            if (!ignoreProtector
                && resolvedTarget.protector != null
                && resolvedTarget.protector.currentHp > 0
                && resolvedTarget.protector.isPlayer == resolvedTarget.isPlayer)
            {
                resolvedTarget = resolvedTarget.protector;
            }
        }

        if (effectType == SkillEffectType.Damage)
        {
            resolvedTarget.TakeDamage(power, ignoreProtector);
        }
        else if (effectType == SkillEffectType.Heal)
        {
            int healPower = actor.isPlayer && powerRatio > 0f
                ? CalculatePercentHealPower(resolvedTarget, powerRatio)
                : power;
            resolvedTarget.Heal(healPower);
        }
        else if (effectType == SkillEffectType.Shield)
        {
            resolvedTarget.ApplyShield(actor, power, GetShieldExpireRound());
        }
        else if (effectType == SkillEffectType.Buff)
        {
            if (actor.isPlayer && powerRatio > 0f)
            {
                resolvedTarget.ApplyBattleBuffPercent(powerRatio, GetBuffExpireRound());
            }
            else
            {
                resolvedTarget.ApplyBattleBuff(power, GetBuffExpireRound());
            }
        }

        if (appliedStatus != StatusType.None)
        {
            resolvedTarget.AddStatus(appliedStatus, statusDur, statusVal);
        }
    }

    private void TryGrantKillExperience(BattleUnit actor, BattleUnit target, bool targetWasAlive)
    {
        // 레벨/경험치 시스템을 제거했으므로 처치 시 별도 성장 보상을 지급하지 않는다.
        if (actor == null || target == null || !actor.isPlayer || target.isPlayer || !targetWasAlive || target.currentHp > 0)
        {
            return;
        }

        if (actor.isPlayer && !target.isPlayer)
        {
            GameRuntime.Inst.defeatedEnemyCount++;
        }
    }

    private void ResolveActionData(BattleUnit actor, int actionIndex, out SkillEffectType effectType, out int power, out float powerRatio, out StatusType appliedStatus, out int statusDur, out int statusVal, out GameObject effectPrefab, out float effectDuration, out int hitCount, out bool randomTargetEachHit)
    {
        effectType = SkillEffectType.Damage;
        power = CalculateBasicAttackPower(actor);
        powerRatio = 0f;
        appliedStatus = StatusType.None;
        statusDur = 0;
        statusVal = 0;
        effectPrefab = null;
        effectDuration = 0f;
        hitCount = 1;
        randomTargetEachHit = false;

        if (actor.isPlayer)
        {
            if (actionIndex == 0)
            {
                actor.visual.PlayAttack();
                return;
            }

            if (actionIndex == 1 && actor.characterData != null && actor.characterData.skills.Count > 0)
            {
                actor.visual.PlaySkill_01();
                SkillDataSO skill = actor.characterData.skills[0];
                effectType = skill.effectType;
                power = CalculatePlayerSkillPower(actor, skill);
                powerRatio = skill.power;
                appliedStatus = skill.statusType;
                statusDur = skill.statusDuration;
                statusVal = skill.statusValue;
                effectPrefab = skill.effectPrefab;
                effectDuration = skill.effectDuration;
                hitCount = skill.hitCount;
                randomTargetEachHit = skill.randomTargetEachHit;
                return;
            }

            if (actionIndex == 2 && actor.characterData != null && actor.characterData.skills.Count > 1)
            {
                actor.visual.PlaySkill_02();
                SkillDataSO skill = actor.characterData.skills[1];
                effectType = skill.effectType;
                power = CalculatePlayerSkillPower(actor, skill);
                powerRatio = skill.power;
                appliedStatus = skill.statusType;
                statusDur = skill.statusDuration;
                statusVal = skill.statusValue;
                effectPrefab = skill.effectPrefab;
                effectDuration = skill.effectDuration;
                hitCount = skill.hitCount;
                randomTargetEachHit = skill.randomTargetEachHit;
            }

            return;
        }

        if (actionIndex == 0)
        {
            actor.suppressHurtAnimation = false;
            actor.visual.PlayAttack();
            if (TryGetPlannedEnemyDamagePower(actor, actionIndex, out int plannedBasicPower))
            {
                power = plannedBasicPower;
            }

            return;
        }

        EnemyActionDataSO enemyAction = GetEnemySkillAction(actor, actionIndex);
        if (enemyAction == null)
        {
            actor.suppressHurtAnimation = false;
            return;
        }

        if (enemyAction.effectType != EnemyActionEffectType.Charge)
        {
            actor.suppressHurtAnimation = false;
        }

        if (actionIndex == 1)
        {
            actor.visual.PlaySkill_01();
        }
        else if (actionIndex == 2)
        {
            actor.visual.PlaySkill_02();
        }
        else
        {
            actor.visual.PlaySkill_03();
        }

        power = CalculateEnemyActionPower(actor, enemyAction);
        if (TryGetPlannedEnemyDamagePower(actor, actionIndex, out int plannedSkillPower))
        {
            power = plannedSkillPower;
        }
        effectPrefab = enemyAction.effectPrefab;
        effectDuration = enemyAction.effectDuration;
        appliedStatus = enemyAction.statusType;
        statusDur = enemyAction.statusDuration;
        statusVal = enemyAction.statusValue;

        switch (enemyAction.effectType)
        {
            case EnemyActionEffectType.Shield:
                effectType = SkillEffectType.Shield;
                break;
            case EnemyActionEffectType.Buff:
                effectType = SkillEffectType.Buff;
                break;
            case EnemyActionEffectType.Debuff:
                effectType = SkillEffectType.Damage;
                power = 0;
                break;
            case EnemyActionEffectType.Summon:
            case EnemyActionEffectType.Charge:
                effectType = SkillEffectType.Buff;
                power = 0;
                break;
            case EnemyActionEffectType.Damage:
            default:
                if (enemyAction.intentType == EnemyIntentType.Debuff)
                {
                    effectType = SkillEffectType.Damage;
                    power = 0;
                }
                else if (enemyAction.intentType == EnemyIntentType.Defend)
                {
                    effectType = SkillEffectType.Shield;
                }
                else if (enemyAction.intentType == EnemyIntentType.Buff)
                {
                    effectType = SkillEffectType.Buff;
                }
                break;
        }
    }

    private int CalculateBasicAttackPower(BattleUnit actor)
    {
        if (actor == null)
        {
            return 0;
        }

        // 기본 공격은 캐릭터의 현재 공격력만 사용한다. CharacterDataSO.basicAttackPower는 전투 계산에서 제외한다.
        return Mathf.Max(0, actor.attackPower);
    }

    private int CalculatePlayerSkillPower(BattleUnit actor, SkillDataSO skill)
    {
        if (actor == null || skill == null)
        {
            return 0;
        }

        if (skill.effectType == SkillEffectType.Damage || skill.effectType == SkillEffectType.Debuff)
        {
            return Mathf.Max(0, Mathf.RoundToInt(actor.attackPower * skill.power));
        }

        if (skill.effectType == SkillEffectType.Shield)
        {
            return CalculateShieldDefenseBonus(actor, skill.power);
        }

        if (skill.effectType == SkillEffectType.Heal || skill.effectType == SkillEffectType.Buff)
        {
            // Heal/Buff는 대상 기준 비율로 계산하므로 실제 적용 시점에 다시 계산한다.
            return 0;
        }

        return Mathf.Max(0, Mathf.RoundToInt(skill.power));
    }

    private int CalculateEnemyActionPower(BattleUnit actor, EnemyActionDataSO enemyAction)
    {
        if (actor == null || enemyAction == null)
        {
            return 0;
        }

        if (enemyAction.effectType == EnemyActionEffectType.Shield || enemyAction.intentType == EnemyIntentType.Defend)
        {
            return CalculateShieldDefenseBonus(actor, enemyAction.power);
        }

        if (enemyAction.effectType != EnemyActionEffectType.Damage)
        {
            return Mathf.Max(0, Mathf.RoundToInt(enemyAction.power));
        }

        switch (enemyAction.intentType)
        {
            case EnemyIntentType.Attack:
            case EnemyIntentType.StatusAttack:
            case EnemyIntentType.Special:
                return Mathf.Max(0, Mathf.RoundToInt(actor.attackPower * enemyAction.power));
            case EnemyIntentType.Defend:
            case EnemyIntentType.Buff:
            case EnemyIntentType.Debuff:
            default:
                return Mathf.Max(0, Mathf.RoundToInt(enemyAction.power));
        }
    }

    private int CalculateShieldDefenseBonus(BattleUnit actor, float multiplier)
    {
        if (actor == null)
        {
            return 0;
        }

        return Mathf.Max(0, Mathf.RoundToInt(actor.defensePower * Mathf.Max(0f, multiplier - 1f)));
    }

    private int CalculatePercentHealPower(BattleUnit target, float ratio)
    {
        if (target == null)
        {
            return 0;
        }

        // SkillDataSO의 Heal power는 0.3 = 최대 체력의 30% 회복으로 해석한다.
        return Mathf.Max(0, Mathf.RoundToInt(target.maxHp * Mathf.Max(0f, ratio)));
    }

    private int GetShieldExpireRound()
    {
        // Defend는 현재 라운드가 끝날 때까지만 유지한다.
        return Mathf.Max(0, currentRound);
    }

    private int GetBuffExpireRound()
    {
        // Buff는 현재 라운드와 다음 라운드까지 유지한다.
        return Mathf.Max(0, currentRound) + 1;
    }

    private IEnumerator EnemyAutoTurnRoutine()
    {
        Debug.Log($"몬스터 [{activeUnit.unitName}] 생각 중...");
        SetBattleStatus(GetActingStatusText(activeUnit));
        yield return new WaitForSeconds(enemyThinkDelay);

        BattleUnit targetPlayer = allUnits.FirstOrDefault(unit => unit.isPlayer && unit.currentHp > 0);
        if (targetPlayer == null)
        {
            StartNextTurn();
            yield break;
        }

        if (activeUnit.enemyData != null && activeUnit.enemyData.actions != null && activeUnit.enemyData.actions.Count > 0)
        {
            selectedActionType = UnityEngine.Random.Range(0, activeUnit.enemyData.actions.Count);
        }
        else
        {
            selectedActionType = 0;
        }
    }

    private bool CanSelectTarget(BattleUnit actor, BattleUnit target, int actionIndex)
    {
        if (actor == null || target == null || target.currentHp <= 0)
        {
            return false;
        }

        ResolveActionDataPreview(actor, actionIndex, out SkillEffectType effectType);

        if (effectType == SkillEffectType.Heal || effectType == SkillEffectType.Shield || effectType == SkillEffectType.Buff)
        {
            return actor.isPlayer == target.isPlayer;
        }

        if (actor == target)
        {
            return false;
        }

        return actor.isPlayer != target.isPlayer;
    }

    private bool CanExecuteActionWithoutTarget(BattleUnit actor, int actionIndex, out BattleUnit autoTarget)
    {
        autoTarget = null;

        if (actor == null || !actor.isPlayer || actionIndex == 0)
        {
            return false;
        }

        SkillTargetType targetType = GetPlayerSkillTargetType(actor, actionIndex);
        if (targetType == SkillTargetType.Self || targetType == SkillTargetType.AllAllies)
        {
            autoTarget = actor;
            return true;
        }

        SkillDataSO skill = GetPlayerSkill(actor, actionIndex);
        if (skill != null && skill.randomTargetEachHit)
        {
            autoTarget = FindFallbackTarget(actor);
            return autoTarget != null;
        }

        return false;
    }

    private SkillTargetType GetPlayerSkillTargetType(BattleUnit actor, int actionIndex)
    {
        SkillDataSO skill = GetPlayerSkill(actor, actionIndex);
        return skill != null ? skill.targetType : SkillTargetType.SingleEnemy;
    }

    private SkillDataSO GetPlayerSkill(BattleUnit actor, int actionIndex)
    {
        if (actor == null || !actor.isPlayer || actor.characterData == null)
        {
            return null;
        }

        int skillIndex = actionIndex - 1;
        if (skillIndex < 0 || skillIndex >= actor.characterData.skills.Count)
        {
            return null;
        }

        return actor.characterData.skills[skillIndex];
    }

    private void ResolveActionDataPreview(BattleUnit actor, int actionIndex, out SkillEffectType effectType)
    {
        effectType = SkillEffectType.Damage;

        if (actor == null || !actor.isPlayer || actor.characterData == null || actionIndex == 0)
        {
            return;
        }

        int skillIndex = actionIndex - 1;
        if (skillIndex < 0 || skillIndex >= actor.characterData.skills.Count)
        {
            return;
        }

        effectType = actor.characterData.skills[skillIndex].effectType;
    }

    private BattleUnit FindFallbackTarget(BattleUnit actor)
    {
        if (actor == null)
        {
            return null;
        }

        return allUnits.FirstOrDefault(unit => unit != null && unit.isPlayer != actor.isPlayer && unit.currentHp > 0);
    }

    private void EnsureBattleStatusText()
    {
        if (battleStatusText != null)
        {
            battleStatusText.gameObject.SetActive(true);
            return;
        }

        TMP_Text[] texts = TMP_Text.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].name == "Status Text")
            {
                battleStatusText = texts[i];
                battleStatusText.gameObject.SetActive(true);
                return;
            }
        }
    }

    private void SetBattleStatus(string message)
    {
        if (battleStatusText == null)
        {
            EnsureBattleStatusText();
        }

        if (battleStatusText == null)
        {
            return;
        }

        battleStatusText.text = message;
    }

    private string GetActingStatusText(BattleUnit actor)
    {
        if (actor == null)
        {
            return waitingActionText;
        }

        string actorName = actor.isPlayer ? ResolvePlayerDisplayName(actor) : actor.unitName;
        if (string.IsNullOrWhiteSpace(actorName))
        {
            actorName = actor.isPlayer ? "플레이어" : "적";
        }

        return actor.isPlayer
            ? $"{actorName}이 행동중..."
            : $"{actorName}이 행동중";
    }

    private string ResolvePlayerDisplayName(BattleUnit actor)
    {
        if (!useMultiplayerBattle || sessionManager == null || !TryGetNetworkRoleForUnit(actor, out NetCharacterRole role))
        {
            return actor != null ? actor.unitName : string.Empty;
        }

        for (int i = 0; i < sessionManager.Players.Count; i++)
        {
            PlayerSlotState player = sessionManager.Players[i];
            if (player.Role == role)
            {
                return player.DisplayName.ToString();
            }
        }

        return actor.unitName;
    }

    private bool CheckBattleEnd()
    {
        bool allPlayersDead = allUnits.Where(unit => unit != null && unit.isPlayer).All(unit => unit.currentHp <= 0);
        bool allEnemiesDead = allUnits.Where(unit => unit != null && !unit.isPlayer).All(unit => unit.currentHp <= 0);

        if (allEnemiesDead)
        {
            ClearEnemyIntentIndicators();
            Debug.Log("[Battle] 모든 적이 쓰러졌습니다.");
            PersistPlayerHpToRuntime();
            if (!hasHandledBattleWin)
            {
                hasHandledBattleWin = true;
                GrantEnemyGoldDrops();
                GameRuntime.Inst.clearedBattleCount++;

                if (IsBossEncounterVictory())
                {
                    CompleteBossEncounterVictory();
                    return true;
                }

                if (useMultiplayerBattle && NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost && sessionManager != null && RewardSystemCore.Inst != null)
                {
                    // 멀티 보상 후보는 서버가 한 번만 뽑아 모든 클라이언트에 동기화한다.
                    sessionManager.RewardSelection?.PrepareEncounterRewards(RewardSystemCore.Inst.currentRewardPool);
                }

                // 전투 승리 후 바로 맵으로 돌아가지 않고 보상 선택 UI에서 복귀를 처리한다.
                OnBattleWin?.Invoke();
            }

            return true;
        }

        if (allPlayersDead)
        {
            ClearEnemyIntentIndicators();
            Debug.Log("[Battle] 모든 플레이어가 쓰러졌습니다.");
            teamLosesPanel.SetActive(true);
            PersistPlayerHpToRuntime();
            return true;
        }

        return false;
    }

    private void GrantEnemyGoldDrops()
    {
        if (GameRuntime.Inst == null)
        {
            return;
        }

        if (GameRuntime.Inst.currencyData == null)
        {
            GameRuntime.Inst.currencyData = new CurrencyRuntimeData();
        }

        int totalGold = 0;
        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit == null || unit.isPlayer || unit.enemyData == null)
            {
                continue;
            }

            totalGold += Mathf.Max(0, unit.enemyData.goldDropAmount);
        }

        if (totalGold <= 0)
        {
            return;
        }

        if (useMultiplayerBattle)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost && sessionManager != null)
            {
                // 멀티에서는 호스트가 지급량을 확정하고 각 클라이언트의 개인 골드에 같은 금액을 더한다.
                sessionManager.DispatchEncounterGoldDrop(totalGold);
            }

            return;
        }

        // 싱글에서는 로컬 지갑에 바로 지급한다.
        GameRuntime.Inst.currencyData.AddGold(totalGold);
        Debug.Log($"[Battle] 적 처치 골드 지급: +{totalGold}");
    }

    private bool IsBossEncounterVictory()
    {
        if (GameRuntime.Inst != null && GameRuntime.Inst.currentEncounterIsBoss)
        {
            return true;
        }

        return sessionManager != null && sessionManager.IsSpawned && sessionManager.ActiveEncounterIsBoss;
    }

    private void CompleteBossEncounterVictory()
    {
        if (useMultiplayerBattle && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && sessionManager != null && sessionManager.IsSpawned)
        {
            if (NetworkManager.Singleton.IsHost)
            {
                sessionManager.ResolveBossEncounterVictory();
            }

            return;
        }

        if (GameRuntime.Inst != null)
        {
            GameRuntime.Inst.MarkEncounterVictory();
        }

        // 보스 전투 단독 종료도 검은 화면 페이드아웃 뒤에 결과 씬으로 이동한다.
        SceneFadeController.LoadSceneWithFade(string.IsNullOrWhiteSpace(endingSceneName) ? "EndingScene" : endingSceneName, LoadSceneMode.Single);
    }

    private void PersistPlayerHpToRuntime()
    {
        if (hasPersistedBattleHp)
        {
            return;
        }

        if (GameRuntime.Inst == null || GameRuntime.Inst.partyData == null || GameRuntime.Inst.partyData.members == null)
        {
            Debug.LogWarning("[Battle] 전투 후 체력을 저장할 파티 런타임 데이터가 없습니다.");
            return;
        }

        for (int i = 0; i < allUnits.Count; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit == null || !unit.isPlayer)
            {
                continue;
            }

            CharacterRuntimeData runtimeData = FindRuntimeDataForUnit(unit);
            if (runtimeData == null)
            {
                Debug.LogWarning($"[Battle] 체력을 저장할 런타임 캐릭터를 찾지 못했습니다. Unit: {unit.unitName}, Id: {unit.battleUnitId}");
                continue;
            }

            // 전투 씬의 현재 체력을 런타임 파티 데이터에 저장해 맵 복귀 후 UI에 반영한다.
            runtimeData.currentHp = Mathf.Clamp(unit.currentHp, 0, runtimeData.maxHp);
            Debug.Log($"[Battle] 전투 후 체력 저장 - {runtimeData.characterName}: {runtimeData.currentHp}/{runtimeData.maxHp}");
        }

        hasPersistedBattleHp = true;
    }

    private CharacterRuntimeData FindRuntimeDataForUnit(BattleUnit unit)
    {
        if (unit == null || GameRuntime.Inst == null || GameRuntime.Inst.partyData == null)
        {
            return null;
        }

        List<CharacterRuntimeData> members = GameRuntime.Inst.partyData.members;
        string characterId = unit.characterData != null ? unit.characterData.characterId : string.Empty;
        bool hasRole = unit.characterData != null;
        CharacterRole role = hasRole ? unit.characterData.role : default;

        for (int i = 0; i < members.Count; i++)
        {
            CharacterRuntimeData member = members[i];
            if (member == null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(characterId) && member.characterId == characterId)
            {
                return member;
            }

            if (hasRole && member.role == role)
            {
                return member;
            }
        }

        return null;
    }

    private IEnumerator MoveCharacterRoutine(BattleUnit movingUnit, Transform charTransform, Vector3 targetPos, float duration)
    {
        float time = 0f;
        Vector3 startPos = charTransform.position;

        movingUnit.visual.SetWalking(true);

        while (time < duration)
        {
            time += Time.deltaTime;
            float t = time / duration;
            charTransform.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }

        charTransform.position = targetPos;
        movingUnit.visual.SetWalking(false);
    }
}
