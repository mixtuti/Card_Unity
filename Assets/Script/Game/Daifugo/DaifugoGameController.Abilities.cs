using System;
using System.Collections;
using System.Linq;
using DG.Tweening;
using Framework.Audio;
using Game.Cards;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Daifugo
{
    public sealed partial class DaifugoGameController
    {
        [Header("固有能力UI（自動生成）")]
        [SerializeField] private Vector2 abilityButtonMin = new Vector2(.025f, .465f);
        [SerializeField] private Vector2 abilityButtonMax = new Vector2(.20f, .535f);
        [SerializeField] private Color abilityPanelColor = new Color32(39, 65, 52, 255);
        [SerializeField] private Color abilityButtonColor = new Color32(221, 188, 116, 255);
        [SerializeField] private Color abilityTextColor = new Color32(250, 239, 210, 255);
        [SerializeField] private Color abilityButtonTextColor = new Color32(40, 55, 45, 255);
        [SerializeField, Min(12)] private float abilityFontSize = 27f;
        private Button abilityButton;
        private TMP_Text abilitySummary;
        private RectTransform abilityOverlay;
        private bool AbilityMenuOpen => abilityOverlay != null && abilityOverlay.gameObject.activeSelf;

        /// <summary>既存の大富豪シーンを再生成せず、現在のCanvasへ能力操作を追加する。</summary>
        private void BuildAbilityInterface()
        {
            if (abilityButton != null || !settings.Abilities || spectatorMode) return;
            var canvas = messageText.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var root = canvas.transform;
            abilityButton = NewAbilityButton(root, "AbilityButton", "能力", abilityButtonMin, abilityButtonMax, OpenAbilityMenu);
            abilitySummary = NewAbilityText(root, "AbilitySummary", "",
                new Vector2(abilityButtonMin.x, abilityButtonMin.y - .095f),
                new Vector2(abilityButtonMax.x, abilityButtonMin.y - .006f), abilityFontSize * .88f);
        }

        /// <summary>旧版Inspectorから追加・更新された48キャラの設定を保存できる。</summary>
        [ContextMenu("Sync Daifugo Ability Rules")]
        private void SyncAbilityRules()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RecordObject(this, "Sync Daifugo Ability Rules");
#endif
            abilityRules = DaifugoAbilityRule.MergeDefaults(abilityRules);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(this);
                if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
#endif
        }

        private void RefreshAbilityButton(bool active)
        {
            if (abilityButton == null) return;
            bool enabled = !spectatorMode && match != null && settings.Abilities && match.AbilityRule(0) != null;
            bool visible = enabled && match.Seats[0].Rank == 0 && IsInteractivePhase;
            abilityButton.gameObject.SetActive(visible);
            abilitySummary.gameObject.SetActive(visible);
            if (!visible) return;
            var rule = match.AbilityRule(0);
            abilitySummary.text = rule.DisplayName + "\n" + match.AbilityStatus(0);
            abilityButton.interactable = active && match.Phase == DaifugoPhase.Playing && !AbilityMenuOpen;
            var label = abilityButton.GetComponentInChildren<TMP_Text>();
            label.text = "能力" + (abilityButton.interactable && match.GetAbilityOptions(0, selected.ToArray()).Count > 0 ? " ●" : "");
        }

        private static RectTransform NewRect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private TMP_Text NewAbilityText(Transform parent, string name, string value, Vector2 min, Vector2 max, float size, bool button = false)
        {
            var rect = NewRect(parent, name, min, max);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = messageText.font;
            label.fontSize = size; label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Max(12, size * .58f); label.fontSizeMax = size;
            label.color = button ? abilityButtonTextColor : abilityTextColor;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.text = value;
            return label;
        }

        private Button NewAbilityButton(Transform parent, string name, string label, Vector2 min, Vector2 max, Action action)
        {
            var rect = NewRect(parent, name, min, max);
            var image = rect.gameObject.AddComponent<Image>(); image.color = abilityButtonColor;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1f, .96f, .78f);
            colors.selectedColor = colors.highlightedColor; colors.disabledColor = new Color(.55f, .55f, .55f, .85f); button.colors = colors;
            NewAbilityText(rect, "Label", label, new Vector2(.03f, .02f), new Vector2(.97f, .98f), abilityFontSize, true);
            button.onClick.AddListener(() => action?.Invoke());
            UIButtonSound.Attach(button);
            return button;
        }

        private RectTransform OpenAbilityOverlay(string heading, string description)
        {
            if (abilityOverlay != null)
            {
                abilityOverlay.gameObject.SetActive(false); Destroy(abilityOverlay.gameObject);
            }
            var canvas = messageText.GetComponentInParent<Canvas>();
            abilityOverlay = NewRect(canvas.transform, "AbilitySelection", Vector2.zero, Vector2.one);
            abilityOverlay.SetAsLastSibling();
            var dim = abilityOverlay.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, .50f);
            var panel = NewRect(abilityOverlay, "Panel", new Vector2(.13f, .28f), new Vector2(.87f, .72f));
            panel.gameObject.AddComponent<Image>().color = abilityPanelColor;
            NewAbilityText(panel, "Title", heading, new Vector2(.03f, .80f), new Vector2(.97f, .98f), abilityFontSize * 1.35f);
            NewAbilityText(panel, "Description", description, new Vector2(.04f, .59f), new Vector2(.96f, .80f), abilityFontSize);
            return panel;
        }

        private void OpenAbilityMenu()
        {
            if (spectatorMode || busy || navigating || match == null || match.Turn != 0 || match.Phase != DaifugoPhase.Playing ||
                AudioSettingsPanel.IsOpen) return;
            var rule = match.AbilityRule(0);
            if (rule == null) return;
            int[] ids = selected.ToArray();
            var options = match.GetAbilityOptions(0, ids);
            HideStatus();
            var panel = OpenAbilityOverlay(rule.DisplayName + "　" + match.AbilityStatus(0), rule.Description);
            Button first = null;
            if (options.Count == 0)
                NewAbilityText(panel, "Guide", "現在は発動できません。出したい札・交換したい札を先に選択してください。",
                    new Vector2(.04f, .19f), new Vector2(.96f, .56f), abilityFontSize);
            int columns = options.Count > 6 ? 4 : options.Count > 1 ? 2 : 1;
            int rows = Mathf.Max(1, Mathf.CeilToInt(options.Count / (float)columns));
            for (int i = 0; i < options.Count; i++)
            {
                var option = options[i];
                string label = option.Label;
                if ((rule.Effect == DaifugoAbilityEffect.Peek || rule.Effect == DaifugoAbilityEffect.PeekCards ||
                    rule.Effect == DaifugoAbilityEffect.SwapTarget || rule.Effect == DaifugoAbilityEffect.Swap ||
                    rule.Effect == DaifugoAbilityEffect.Trick || rule.Effect == DaifugoAbilityEffect.TributeGuard) && option.Target >= 0)
                    label = Name(option.Target) + "：" + label;
                int col = i % columns, row = i / columns;
                float width = .92f / columns, height = .40f / rows;
                var button = NewAbilityButton(panel, "Option" + i, label,
                    new Vector2(.04f + col * width + .004f, .17f + (rows - row - 1) * height + .008f),
                    new Vector2(.04f + (col + 1) * width - .004f, .17f + (rows - row) * height - .008f),
                    () => { CloseAbilityMenu(); StartCoroutine(ResolveSkill(0, ids, option)); });
                if (first == null) first = button;
            }
            var close = NewAbilityButton(panel, "Close", "戻る", new Vector2(.35f, .035f), new Vector2(.65f, .145f), CloseAbilityMenu);
            UpdateButtons();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject((first ?? close).gameObject);
        }

        private void CloseAbilityMenu()
        {
            if (abilityOverlay != null)
            {
                abilityOverlay.gameObject.SetActive(false); Destroy(abilityOverlay.gameObject); abilityOverlay = null;
            }
            UpdateButtons();
            if (EventSystem.current != null && abilityButton != null && abilityButton.interactable)
                EventSystem.current.SetSelectedGameObject(abilityButton.gameObject);
        }

        /// <summary>私的な確認結果は本人の画面でのみ表示する。共通通知には含めない。</summary>
        private void ShowPrivateReport(string report)
        {
            if (string.IsNullOrEmpty(report)) return;
            var panel = OpenAbilityOverlay("自分だけの確認結果", report);
            var close = NewAbilityButton(panel, "Close", "確認", new Vector2(.31f, .17f), new Vector2(.69f, .32f), CloseAbilityMenu);
            UpdateButtons();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(close.gameObject);
        }

        private IEnumerator ResolveSkill(int actor, int[] ids, DaifugoAbilityOption option)
        {
            if (busy || navigating) yield break;
            var before = match.Seats[actor].CopyHand();
            var effect = match.AbilityRule(actor).Effect;
            bool recycle = effect == DaifugoAbilityEffect.Recycle || option.Command == DaifugoAbilityCommand.GemSwap;
            bool exchange = option.Target >= 0 && (effect == DaifugoAbilityEffect.Swap ||
                effect == DaifugoAbilityEffect.Trick || effect == DaifugoAbilityEffect.SwapTarget || effect == DaifugoAbilityEffect.TributeGuard);
            if (!match.TryAbility(actor, ids, option.Command, option.Target)) yield break;
            int[] received = exchange || recycle ? match.Seats[actor].CopyHand().Where(c => !before.Contains(c)).Select(c => c.Id).ToArray() : Array.Empty<int>();
            busy = true; selected.Clear(); UpdateButtons();
            var shown = ids.Select(CardData.FromId).ToArray();
            bool placed = ids.Length > 0 && (match.FieldOwner == actor && ids.All(id => match.Field.Any(c => c.Id == id)) || match.LastFieldCleared);
            messageText.text = Name(actor) + "：" + option.Label;
            if (exchange)
            {
                AnimateOutgoing(actor, option.Target, ids); AnimateOutgoing(option.Target, actor, received);
                Sound(playSound, selectSound);
                if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            }
            if (recycle)
            {
                var hand = HandView(actor);
                if (hand != null)
                    for (int i = 0; i < hand.Count; i++)
                        if (IsHandRevealed(actor) ? ids.Contains(hand.GetCardView(i).Card.Id) : i < ids.Length)
                            hand.SlideExchangeOut(i, fieldHand.transform.position, rankExchangeSeconds, Ease.InCubic);
                Sound(playSound, selectSound);
                if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            }
            if (placed && IsFocusSeat(actor))
            {
                for (int i = 0; i < humanHand.Count; i++)
                    if (IsHandRevealed(actor) ? ids.Contains(humanHand.GetCardView(i).Card.Id) : i < ids.Length)
                        humanHand.SlideExchangeOut(i, fieldHand.transform.position, playSeconds, Ease.InCubic);
                Sound(playSound, selectSound);
                if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
            }
            DrawHands();
            if (exchange)
            {
                AnimateIncoming(actor, option.Target, received); AnimateIncoming(option.Target, actor, ids);
                Sound(dealSound, selectSound);
                if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            }
            if (recycle)
            {
                var hand = HandView(actor);
                if (hand != null)
                    for (int i = 0; i < hand.Count; i++)
                        if (IsHandRevealed(actor) ? received.Contains(hand.GetCardView(i).Card.Id) : i < received.Length)
                            hand.SlideDealCard(i, fieldHand.transform.position, rankExchangeSeconds, Ease.OutCubic);
                Sound(dealSound, selectSound);
                if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            }
            if (placed && match.LastFieldCleared)
            {
                fieldHand.ShowCards(shown, true, false); Canvas.ForceUpdateCanvases(); Fit(fieldHand);
            }
            if (placed && !IsFocusSeat(actor))
            {
                for (int i = 0; i < fieldHand.Count; i++)
                    fieldHand.SlideDealCard(i, SeatView(actor).transform.position, playSeconds, Ease.OutCubic);
                Sound(playSound, selectSound);
                if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
            }
            ApplyStatePalette();
            yield return FinishAction();
        }

        private IEnumerator ResolveReaction(int actor, int[] ids)
        {
            if (!match.React(actor, ids)) yield break;
            busy = true; selected.Clear(); UpdateButtons();
            if (ids.Length > 0)
            {
                Sound(playSound, selectSound);
                if (IsFocusSeat(actor))
                {
                    for (int i = 0; i < humanHand.Count; i++)
                        if (IsHandRevealed(actor) ? ids.Contains(humanHand.GetCardView(i).Card.Id) : i < ids.Length)
                            humanHand.SlideExchangeOut(i, fieldHand.transform.position, playSeconds, Ease.InCubic);
                    if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
                }
            }
            DrawHands();
            if (ids.Length > 0 && !IsFocusSeat(actor))
            {
                for (int i = 0; i < fieldHand.Count; i++)
                    fieldHand.SlideDealCard(i, SeatView(actor).transform.position, playSeconds, Ease.OutCubic);
                if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
            }
            ApplyStatePalette();
            yield return FinishAction();
        }

        private void ShowAbilityPhasePrompt()
        {
            if (match.Phase == DaifugoPhase.Reaction)
                messageText.text = Name(match.Turn) + "：4止め！ 実物の4を選択、または見送る";
            else if (match.Phase == DaifugoPhase.Choosing)
                messageText.text = Name(match.Turn) + "：" + match.ExtraCaption + " / " +
                    (match.ExtraAction == DaifugoExtraAction.Give ? Name(match.ExtraTarget) + " へ " : "") +
                    match.ExtraCount + " 枚選択";
        }
    }
}
