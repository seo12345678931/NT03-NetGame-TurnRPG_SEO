using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.UI
{
    public class BattleTeamStatusUI : MonoBehaviour
    {
        private const int MaxTeamSlotCount = 3;

        [Serializable]
        private class TeamSlot
        {
            public GameObject root;
            public TextMeshProUGUI[] texts;
            public TextMeshProUGUI nameText;
            public TextMeshProUGUI hpText;
            public TextMeshProUGUI attackText;
            public TextMeshProUGUI defenseText;
            public TextMeshProUGUI speedText;
            public GameObject statusRoot;
            public Slider hpSlider;
            public Image hpFillImage;
            public Image Icon;
            public Outline[] hoverOutlines;
        }

        [SerializeField] private string playerTeamGroupName = "PlayerTeam_Group";
        [SerializeField] private string enemyTeamGroupName = "EnemyTeam_Group";

        private readonly TeamSlot[] playerSlots = new TeamSlot[MaxTeamSlotCount];
        private readonly TeamSlot[] enemySlots = new TeamSlot[MaxTeamSlotCount];
        private readonly List<BattleUnit> playerUnits = new List<BattleUnit>();
        private readonly List<BattleUnit> enemyUnits = new List<BattleUnit>();

        private void OnEnable()
        {
            BattleUnit.HpChanged += HandleUnitHpChanged;
            BattleUnit.StatsChanged += HandleUnitStatsChanged;
        }

        private void OnDisable()
        {
            BattleUnit.HpChanged -= HandleUnitHpChanged;
            BattleUnit.StatsChanged -= HandleUnitStatsChanged;
        }

        public void BindUnits(IEnumerable<BattleUnit> units)
        {
            CacheSlotsIfNeeded();
            playerUnits.Clear();
            enemyUnits.Clear();

            if (units != null)
            {
                foreach (BattleUnit unit in units)
                {
                    if (unit == null)
                    {
                        continue;
                    }

                    if (unit.isPlayer)
                    {
                        playerUnits.Add(unit);
                    }
                    else
                    {
                        enemyUnits.Add(unit);
                    }
                }
            }

            // 실제 전투 유닛 수만큼 Team_1~3 슬롯을 표시한다.
            RefreshTeam(playerSlots, playerUnits);
            RefreshTeam(enemySlots, enemyUnits);
        }

        public void SetHoveredUnit(BattleUnit hoveredUnit, Color outlineColor, float outlineThickness)
        {
            CacheSlotsIfNeeded();
            ApplyHoveredUnit(playerSlots, playerUnits, hoveredUnit, outlineColor, outlineThickness);
            ApplyHoveredUnit(enemySlots, enemyUnits, hoveredUnit, outlineColor, outlineThickness);
        }

        private void HandleUnitHpChanged(BattleUnit unit)
        {
            if (unit == null)
            {
                return;
            }

            if (unit.isPlayer)
            {
                RefreshTeam(playerSlots, playerUnits);
            }
            else
            {
                RefreshTeam(enemySlots, enemyUnits);
            }
        }

        private void HandleUnitStatsChanged(BattleUnit unit)
        {
            HandleUnitHpChanged(unit);
        }

        private void CacheSlotsIfNeeded()
        {
            if (playerSlots[0] != null || enemySlots[0] != null)
            {
                return;
            }

            Transform playerGroup = FindTransformByName(playerTeamGroupName);
            Transform enemyGroup = FindTransformByName(enemyTeamGroupName);
            CacheTeamSlots(playerGroup, playerSlots, "Usericon");
            CacheTeamSlots(enemyGroup, enemySlots, "Enemyicon");
        }

        private void CacheTeamSlots(Transform group, TeamSlot[] targetSlots, string iconObjectName)
        {
            if (group == null)
            {
                return;
            }

            for (int i = 0; i < MaxTeamSlotCount; i++)
            {
                Transform slotTransform = FindDirectChild(group, $"Team_{i + 1}");
                if (slotTransform == null)
                {
                    continue;
                }

                targetSlots[i] = new TeamSlot
                {
                    root = slotTransform.gameObject,
                    texts = slotTransform.GetComponentsInChildren<TextMeshProUGUI>(true),
                    nameText = FindNameText(slotTransform),
                    hpText = FindHpText(slotTransform),
                    attackText = FindStatusNumText(slotTransform, "Damage", "Attack"),
                    defenseText = FindStatusNumText(slotTransform, "Armor", "Defense"),
                    speedText = FindStatusNumText(slotTransform, "Speed"),
                    statusRoot = FindDirectChild(slotTransform, "Status")?.gameObject,
                    hpSlider = slotTransform.GetComponentInChildren<Slider>(true),
                    hpFillImage = FindHpFillImage(slotTransform),
                    Icon = FindIconImage(slotTransform, iconObjectName),
                    hoverOutlines = EnsureHoverOutlines(slotTransform)
                };
            }
        }

        private void ApplyHoveredUnit(TeamSlot[] slots, List<BattleUnit> units, BattleUnit hoveredUnit, Color outlineColor, float outlineThickness)
        {
            for (int i = 0; i < MaxTeamSlotCount; i++)
            {
                TeamSlot slot = slots[i];
                if (slot == null)
                {
                    continue;
                }

                bool highlighted = hoveredUnit != null && i < units.Count && units[i] == hoveredUnit;
                SetSlotOutline(slot, highlighted, outlineColor, outlineThickness);
            }
        }

        private void SetSlotOutline(TeamSlot slot, bool highlighted, Color outlineColor, float outlineThickness)
        {
            if (slot.hoverOutlines == null)
            {
                return;
            }

            Vector2 effectDistance = Vector2.one * Mathf.Max(1f, outlineThickness * 50f);
            for (int i = 0; i < slot.hoverOutlines.Length; i++)
            {
                Outline outline = slot.hoverOutlines[i];
                if (outline == null)
                {
                    continue;
                }

                outline.effectColor = outlineColor;
                outline.effectDistance = effectDistance;
                outline.enabled = highlighted;
            }
        }

        private void RefreshTeam(TeamSlot[] slots, List<BattleUnit> units)
        {
            for (int i = 0; i < MaxTeamSlotCount; i++)
            {
                TeamSlot slot = slots[i];
                if (slot == null || slot.root == null)
                {
                    continue;
                }

                BattleUnit unit = i < units.Count ? units[i] : null;
                bool hasUnit = unit != null;
                if (slot.root.activeSelf != hasUnit)
                {
                    slot.root.SetActive(hasUnit);
                }

                if (hasUnit)
                {
                    ApplyUnit(slot, unit);
                }
                else
                {
                    SetStatusRootActive(slot, false);
                }
            }
        }

        private void ApplyUnit(TeamSlot slot, BattleUnit unit)
        {
            string displayName = string.IsNullOrWhiteSpace(unit.unitName) ? unit.name : unit.unitName;
            string hpText = $"{Mathf.Max(0, unit.currentHp)}/{Mathf.Max(0, unit.maxHp)}";

            if (slot.nameText != null)
            {
                slot.nameText.text = displayName;
            }
            else if (slot.texts != null && slot.texts.Length > 0)
            {
                slot.texts[0].text = $"{displayName}  {hpText}";
            }

            if (slot.hpText != null)
            {
                slot.hpText.text = hpText;
            }
            else if (slot.texts != null && slot.texts.Length > 1)
            {
                slot.texts[1].text = hpText;
            }

            ApplyStatus(slot, unit);
            
            if (slot.Icon != null)
            {
                Sprite iconSprite = null;

                if (unit.characterData != null)
                {
                    iconSprite = unit.characterData.characterIconSprite;
                }
                else if (unit.characterRuntimeData != null && unit.characterRuntimeData.originData != null)
                {
                    iconSprite = unit.characterRuntimeData.originData.characterIconSprite;
                }
                else if (unit.enemyData != null)
                {
                    iconSprite = unit.enemyData.enemyIconSprite;
                }

                slot.Icon.sprite = iconSprite;
                slot.Icon.enabled = iconSprite != null;
                slot.Icon.preserveAspect = true;
            }

            SetHpFill(slot, unit.maxHp > 0 ? (float)unit.currentHp / unit.maxHp : 0f);
        }

        private void ApplyStatus(TeamSlot slot, BattleUnit unit)
        {
            SetStatusRootActive(slot, true);

            // Team_1~3의 Status 하위 Num 텍스트에 전투 유닛의 현재 스탯을 표시한다.
            SetText(slot.attackText, unit.attackPower);
            SetText(slot.defenseText, unit.defensePower);
            SetText(slot.speedText, unit.speed);
        }

        private void SetStatusRootActive(TeamSlot slot, bool active)
        {
            if (slot.statusRoot != null && slot.statusRoot.activeSelf != active)
            {
                slot.statusRoot.SetActive(active);
            }
        }

        private void SetText(TextMeshProUGUI text, int value)
        {
            if (text != null)
            {
                text.text = value.ToString();
            }
        }

        private void SetHpFill(TeamSlot slot, float normalizedValue)
        {
            float clampedValue = Mathf.Clamp01(normalizedValue);

            if (slot.hpSlider != null)
            {
                slot.hpSlider.normalizedValue = clampedValue;
            }

            if (slot.hpFillImage == null)
            {
                return;
            }

            // HealthBar/Fill 이미지 타입에 맞춰 체력바를 갱신한다.
            if (slot.hpFillImage.type == Image.Type.Filled)
            {
                slot.hpFillImage.fillAmount = clampedValue;
            }
            else
            {
                Vector3 scale = slot.hpFillImage.rectTransform.localScale;
                slot.hpFillImage.rectTransform.localScale = new Vector3(clampedValue, scale.y, scale.z);
            }
        }

        private Transform FindTransformByName(string objectName)
        {
            Transform[] transforms = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform candidate = transforms[i];
                if (candidate == null || candidate.hideFlags != HideFlags.None || !candidate.gameObject.scene.IsValid())
                {
                    continue;
                }

                if (candidate.name == objectName)
                {
                    return candidate;
                }
            }

            return null;
        }

        private Transform FindDirectChild(Transform parent, string childName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }

        private TextMeshProUGUI FindTextByName(Transform root, string textName)
        {
            TextMeshProUGUI[] texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].name == textName)
                {
                    return texts[i];
                }
            }

            return null;
        }

        private TextMeshProUGUI FindNameText(Transform slotTransform)
        {
            string[] nameCandidates = { "Name", "NameText", "UnitName", "CharacterName", "Text (TMP)" };
            for (int i = 0; i < nameCandidates.Length; i++)
            {
                TextMeshProUGUI text = FindTextByName(slotTransform, nameCandidates[i]);
                if (text != null && !IsUnderChild(text.transform, "Status") && !IsUnderChild(text.transform, "HealthBar"))
                {
                    return text;
                }
            }

            TextMeshProUGUI[] texts = slotTransform.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TextMeshProUGUI text = texts[i];
                if (text != null && !IsUnderChild(text.transform, "Status") && !IsUnderChild(text.transform, "HealthBar"))
                {
                    return text;
                }
            }

            return null;
        }

        private TextMeshProUGUI FindHpText(Transform slotTransform)
        {
            string[] hpCandidates = { "HP", "Hp", "Health", "HPText", "HpText", "HealthText", "HP_Text", "Hp_Text", "Health Text" };
            for (int i = 0; i < hpCandidates.Length; i++)
            {
                TextMeshProUGUI hpText = FindTextByName(slotTransform, hpCandidates[i]);
                if (hpText != null)
                {
                    return hpText;
                }
            }

            Transform healthBar = FindChildByName(slotTransform, "HealthBar");
            if (healthBar != null)
            {
                // 체력 전용 텍스트를 HealthBar/Num으로 분리한 경우를 자동 연결한다.
                return FindTextByName(healthBar, "Num");
            }

            return null;
        }

        private TextMeshProUGUI FindStatusNumText(Transform slotTransform, params string[] statusNames)
        {
            Transform statusRoot = FindDirectChild(slotTransform, "Status");
            if (statusRoot == null)
            {
                return null;
            }

            for (int i = 0; i < statusNames.Length; i++)
            {
                Transform statusItem = FindDirectChild(statusRoot, statusNames[i]);
                if (statusItem == null)
                {
                    continue;
                }

                TextMeshProUGUI numText = FindTextByName(statusItem, "Num");
                if (numText != null)
                {
                    return numText;
                }
            }

            return null;
        }

        private Transform FindChildByName(Transform parent, string childName)
        {
            if (parent == null)
            {
                return null;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindChildByName(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private bool IsUnderChild(Transform target, string childName)
        {
            while (target != null)
            {
                if (target.name == childName)
                {
                    return true;
                }

                target = target.parent;
            }

            return false;
        }

        private Image FindHpFillImage(Transform slotTransform)
        {
            Image[] images = slotTransform.GetComponentsInChildren<Image>(true);
            Image healthBarImage = null;
            for (int i = 0; i < images.Length; i++)
            {
                Image image = images[i];
                if (image == null)
                {
                    continue;
                }

                if (image.name == "Fill")
                {
                    return image;
                }

                if (healthBarImage == null && image.transform.parent != null && image.transform.parent.name == "HealthBar")
                {
                    healthBarImage = image;
                }
            }

            return healthBarImage;
        }
        
        private Image FindIconImage(Transform slotTransform, string iconObjectName)
        {
            Image[] images = slotTransform.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null && images[i].name == iconObjectName)
                {
                    return images[i];
                }
            }

            return null;
        }

        private Outline[] EnsureHoverOutlines(Transform slotTransform)
        {
            List<Outline> outlines = new List<Outline>();
            Graphic[] graphics = slotTransform.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic graphic = graphics[i];
                if (graphic == null)
                {
                    continue;
                }

                Outline outline = graphic.GetComponent<Outline>();
                if (outline == null)
                {
                    outline = graphic.gameObject.AddComponent<Outline>();
                }

                outline.enabled = false;
                outlines.Add(outline);
            }

            return outlines.ToArray();
        }
    }
}
