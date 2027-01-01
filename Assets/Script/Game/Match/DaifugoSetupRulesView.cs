using System;
using Framework.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.Match
{
    /// <summary>共通準備のルールページだけを大富豪用に切り替える。既存の選択・確認画面は共有する。</summary>
    internal static class DaifugoSetupRulesView
    {
        // 配色をまとめ、背景に近い文字色を継承しない。フォント自体は既存UIのものを使用。
        private static readonly Color32 Gold = new Color32(232, 203, 139, 255);
        private static readonly Color32 LightText = new Color32(255, 246, 224, 255);
        private static readonly Color32 MutedText = new Color32(211, 224, 216, 255);
        private static readonly Color32 DarkText = new Color32(30, 53, 42, 255);
        private static readonly Color32 RowBackground = new Color32(35, 65, 52, 255);
        private static readonly Color32 OffBackground = new Color32(21, 42, 34, 255);

        /// <summary>既存のルールパネルの位置とフォントを維持し、見やすい大富豪設定を生成する。</summary>
        public static GameObject Create(GameObject template, MatchSetupData draft, int[] rounds, UnityAction next, UnityAction back)
        {
            var source = (RectTransform)template.transform;
            var root = Rect("DaifugoRulesPanel", source.parent, source.anchorMin, source.anchorMax);
            root.pivot = source.pivot;
            root.offsetMin = source.offsetMin;
            root.offsetMax = source.offsetMax;
            root.localScale = source.localScale;
            root.localRotation = source.localRotation;
            root.SetSiblingIndex(source.GetSiblingIndex() + 1);
            var oldImage = template.GetComponent<Image>();
            if (oldImage != null)
            {
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = oldImage.sprite;
                image.color = oldImage.color;
                image.type = oldImage.type;
            }
            var originalTitle = source.Find("Title");
            var titleStyle = originalTitle != null ? originalTitle.GetComponent<TMP_Text>() : template.GetComponentInChildren<TMP_Text>(true);
            var originalButton = template.GetComponentInChildren<Button>(true);
            var buttonStyle = originalButton != null ? originalButton.GetComponentInChildren<TMP_Text>(true) : titleStyle;
            Label(Rect("Title", root, new Vector2(.05f, .89f), new Vector2(.95f, .99f)),
                "ルール設定 / 大富豪", 44, titleStyle, Gold);
            CreateRoundChoices(root, draft, rounds, titleStyle, buttonStyle);
            Check(root, "Joker", "ジョーカー", 0, 0, titleStyle, () => draft.Joker, v => draft.Joker = v);
            Check(root, "Run", "階段出し", 1, 0, titleStyle, () => draft.DaifugoRun, v => draft.DaifugoRun = v);
            Check(root, "Revolution", "革命", 0, 1, titleStyle, () => draft.DaifugoRevolution, v => draft.DaifugoRevolution = v);
            Check(root, "EightCut", "8切り", 1, 1, titleStyle, () => draft.DaifugoEightCut, v => draft.DaifugoEightCut = v);
            Check(root, "SpadeThree", "スペ3返し", 0, 2, titleStyle, () => draft.DaifugoSpadeThree, v => draft.DaifugoSpadeThree = v);
            Check(root, "SuitLock", "マーク縛り", 1, 2, titleStyle, () => draft.DaifugoSuitLock, v => draft.DaifugoSuitLock = v);
            Check(root, "RankLock", "数字縛り", 0, 3, titleStyle, () => draft.DaifugoRankLock, v => draft.DaifugoRankLock = v);
            Check(root, "ElevenBack", "11バック", 1, 3, titleStyle, () => draft.DaifugoElevenBack, v => draft.DaifugoElevenBack = v);
            Check(root, "SevenGive", "7渡し", 0, 4, titleStyle, () => draft.DaifugoSevenGive, v => draft.DaifugoSevenGive = v);
            Check(root, "TenDiscard", "10捨て", 1, 4, titleStyle, () => draft.DaifugoTenDiscard, v => draft.DaifugoTenDiscard = v);
            Check(root, "Exchange", "階級交換", 0, 5, titleStyle, () => draft.DaifugoExchange, v => draft.DaifugoExchange = v);
            Check(root, "Fall", "都落ち", 1, 5, titleStyle, () => draft.DaifugoFall, v => draft.DaifugoFall = v);
            Check(root, "Abilities", "固有能力（試験）", 0, 6, titleStyle, () => draft.DaifugoAbilities, v => draft.DaifugoAbilities = v);
            Label(Rect("Mode", root, new Vector2(.04f,.12f),new Vector2(.96f,.17f)), "5人対戦　/　プレイヤー1人・CPU4人", 26, titleStyle, MutedText);
            MakeButton(Rect("Back",root,new Vector2(.05f,.035f),new Vector2(.35f,.115f)), "戻る", buttonStyle, back, false);
            MakeButton(Rect("Next",root,new Vector2(.55f,.035f),new Vector2(.95f,.115f)), "キャラクター選択へ", buttonStyle, next, true);
            return root.gameObject;
        }

        /// <summary>ポーカーと同じ局数を直接選べるボタンを生成する。現在の選択値を明示する。</summary>
        private static void CreateRoundChoices(Transform parent, MatchSetupData draft, int[] rounds,
            TMP_Text titleStyle, TMP_Text buttonStyle)
        {
            int[] choices = rounds != null && rounds.Length > 0 ? rounds : new[] { 4, 8, 12, 16, 24 };
            // Inspectorで局数の候補を変更していても、設定済みの局数を失わない。
            var values = new System.Collections.Generic.List<int>();
            foreach (int choice in choices)
            {
                int value = Mathf.Clamp(choice, 1, 100);
                if (!values.Contains(value)) values.Add(value);
            }
            if (!values.Contains(draft.Rounds)) values.Add(draft.Rounds);

            var caption = Label(Rect("RoundsLabel", parent, new Vector2(.08f, .75f), new Vector2(.29f, .84f)),
                "最大局数", 32, titleStyle, LightText);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            var row = Rect("RoundChoices", parent, new Vector2(.30f, .75f), new Vector2(.93f, .84f));
            var backgrounds = new Image[values.Count];
            var labels = new TMP_Text[values.Count];

            // 選択状態のみを反映し、ゲーム設定や局数候補そのものは変更しない。
            void Refresh()
            {
                for (int i = 0; i < values.Count; i++)
                {
                    if (backgrounds[i] == null || labels[i] == null) continue;
                    bool active = values[i] == draft.Rounds;
                    backgrounds[i].color = active ? Gold : RowBackground;
                    labels[i].color = active ? DarkText : LightText;
                    labels[i].fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                }
            }

            for (int i = 0; i < values.Count; i++)
            {
                int value = values[i];
                var cell = Rect("Rounds" + value, row, new Vector2((float)i / values.Count, 0),
                    new Vector2((float)(i + 1) / values.Count, 1));
                cell.offsetMin = new Vector2(3, 0);
                cell.offsetMax = new Vector2(-3, 0);
                labels[i] = MakeButton(cell, value + "局", buttonStyle, () =>
                {
                    draft.Rounds = value;
                    Refresh();
                }, false);
                backgrounds[i] = cell.GetComponent<Image>();
            }
            Refresh();
        }

        /// <summary>行全体でON/OFFを切り替える。状態は色と文字の両方で表示する。</summary>
        private static void Check(Transform parent, string name, string text, int column, int row,
            TMP_Text style, Func<bool> get, Action<bool> set)
        {
            float x = .07f + column * .45f, y = .69f - row * .075f;
            var rect = Rect(name, parent, new Vector2(x, y - .032f), new Vector2(x + .41f, y + .032f));
            var background = rect.gameObject.AddComponent<Image>();
            background.color = RowBackground;
            var toggle = rect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            SetNavigationColors(toggle);

            var label = Label(Rect("Label", rect, new Vector2(.045f, .04f), new Vector2(.64f, .96f)),
                text, 32, style, LightText);
            label.alignment = TextAlignmentOptions.MidlineLeft;

            var badge = Rect("State", rect, new Vector2(.68f, .16f), new Vector2(.955f, .84f));
            var stateBackground = badge.gameObject.AddComponent<Image>();
            stateBackground.raycastTarget = false;
            var stateLabel = Label(Rect("Label", badge, Vector2.zero, Vector2.one), "", 28, style, LightText);
            stateLabel.fontStyle = FontStyles.Bold;

            // Toggle標準の小さなチェックを使わず、明示的なON/OFFを描画する。
            void Refresh(bool enabled)
            {
                stateBackground.color = enabled ? Gold : OffBackground;
                stateLabel.color = enabled ? DarkText : MutedText;
                stateLabel.text = enabled ? "ON" : "OFF";
                label.color = enabled ? LightText : MutedText;
            }

            toggle.SetIsOnWithoutNotify(get());
            Refresh(toggle.isOn);
            toggle.onValueChanged.AddListener(value =>
            {
                set(value);
                Refresh(value);
            });
        }

        /// <summary>ボタンの背景と文字のコントラストを確保する。フォントは既存UIを使用する。</summary>
        private static TMP_Text MakeButton(RectTransform rect, string text, TMP_Text style, UnityAction action, bool primary)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = primary ? Gold : RowBackground;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            SetNavigationColors(button);
            UIButtonSound.Attach(button);
            button.onClick.AddListener(action);
            var label = Label(Rect("Label", rect, new Vector2(.035f, .04f), new Vector2(.965f, .96f)),
                text, 34, style, primary ? DarkText : LightText);
            label.fontStyle = FontStyles.Bold;
            return label;
        }

        /// <summary>マウスホバーとゲームパッドのフォーカスを同じ配色で見分けられるようにする。</summary>
        private static void SetNavigationColors(Selectable selectable)
        {
            selectable.transition = Selectable.Transition.ColorTint;
            var colors = selectable.colors;
            colors.normalColor = new Color(.82f, .82f, .82f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.65f, .65f, .65f, 1f);
            colors.disabledColor = new Color(.5f, .5f, .5f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = .10f;
            selectable.colors = colors;
        }

        /// <summary>色は背景に合わせて明示し、未設定・透明な文字色を引き継がない。</summary>
        private static TMP_Text Label(RectTransform rect, string text, float size, TMP_Text style, Color color)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (style != null && style.font != null) label.font = style.font;
            label.color = color;
            label.text = text;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go = new GameObject(name,typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform; rect.SetParent(parent,false);
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
