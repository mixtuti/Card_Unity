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

        /// <summary>ポーカーの既存ルール設定を維持したまま、他ゲームと同じ位置に戻る操作を補う。</summary>
        public static void EnsurePokerBack(GameObject template, UnityAction back)
        {
            if (template == null) return;
            foreach (var button in template.GetComponentsInChildren<Button>(true))
            {
                var label = button.GetComponentInChildren<TMP_Text>(true);
                if ((label != null && label.text.Trim() == "戻る") || button.name == "PokerRulesBack")
                {
                    // すでに作成済みなら重複生成せず、未接続の場合だけ接続する。
                    if (button.onClick.GetPersistentEventCount() == 0) button.onClick.AddListener(back);
                    UIButtonSound.Attach(button);
                    return;
                }
            }
            var style = template.GetComponentInChildren<Button>(true)?.GetComponentInChildren<TMP_Text>(true);
            MakeButton(Rect("PokerRulesBack", template.transform, new Vector2(.05f,.035f),
                new Vector2(.35f,.115f)), "戻る", style, back, false);
        }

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
            Check(root, "Abilities", "固有能力", 0, 6, titleStyle, () => draft.DaifugoAbilities, v => draft.DaifugoAbilities = v);
            Check(root, "Bonds", "連携（能力ON時）", 1, 6, titleStyle, () => draft.DaifugoBonds, v => draft.DaifugoBonds = v);
            Check(root, "Spectator", "CPU5人観戦", 0, 7, titleStyle, () => draft.Spectator, v => draft.Spectator = v);
            Label(Rect("Mode", root, new Vector2(.52f,.126f),new Vector2(.93f,.183f)), "OFF：自分＋CPU4人", 26, titleStyle, MutedText);
            MakeButton(Rect("Back",root,new Vector2(.05f,.035f),new Vector2(.35f,.115f)), "戻る", buttonStyle, back, false);
            MakeButton(Rect("Next",root,new Vector2(.55f,.035f),new Vector2(.95f,.115f)), "キャラクター選択へ", buttonStyle, next, true);
            return root.gameObject;
        }

        /// <summary>7並べ専用ルールページ。同じフォントと操作部品を流用する。</summary>
        public static GameObject CreateSeven(GameObject template, MatchSetupData draft, int[] rounds, UnityAction next, UnityAction back)
        {
            var source = (RectTransform)template.transform;
            var root = Rect("SevenRulesPanel", source.parent, source.anchorMin, source.anchorMax);
            root.pivot = source.pivot; root.offsetMin = source.offsetMin; root.offsetMax = source.offsetMax;
            root.localScale = source.localScale; root.localRotation = source.localRotation;
            root.SetSiblingIndex(source.GetSiblingIndex() + 1);
            var oldImage = template.GetComponent<Image>();
            if (oldImage != null)
            {
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = oldImage.sprite; image.color = oldImage.color; image.type = oldImage.type;
            }
            var style = template.GetComponentInChildren<TMP_Text>(true);
            Label(Rect("Title", root, new Vector2(.05f,.89f),new Vector2(.95f,.99f)), "ルール設定 / 7並べ",44,style,Gold);
            CreateRoundChoices(root, draft, rounds, style, style);
            var passRect = Rect("PassLimit",root,new Vector2(.21f,.62f),new Vector2(.79f,.71f));
            TMP_Text pass = null;
            pass = MakeButton(passRect, "パス上限 " + draft.SevenPassLimit + "回", style, () =>
            {
                draft.SevenPassLimit = draft.SevenPassLimit == 1 ? 3 : draft.SevenPassLimit == 3 ? 5 : 1;
                pass.text = "パス上限 " + draft.SevenPassLimit + "回";
            }, true);
            Check(root,"Joker","ジョーカー",0,2,style,()=>draft.Joker,v=>draft.Joker=v);
            Check(root,"Tunnel","A↔Kトンネル",1,2,style,()=>draft.SevenTunnel,v=>draft.SevenTunnel=v);
            Check(root,"Abilities","固有能力",0,3,style,()=>draft.SevenAbilities,v=>draft.SevenAbilities=v);
            Check(root,"Bonds","連携（能力ON時）",1,3,style,()=>draft.SevenBonds,v=>draft.SevenBonds=v);
            Check(root,"Spectator","CPU5人観戦",0,4,style,()=>draft.Spectator,v=>draft.Spectator=v);
            Label(Rect("Mode",root,new Vector2(.52f,.34f),new Vector2(.94f,.43f)),"OFF：自分＋CPU4人",26,style,MutedText);
            Label(Rect("Note",root,new Vector2(.08f,.18f),new Vector2(.92f,.30f)),"上限を超えてパスすると脱落。残り札を場に公開します。",27,style,LightText);
            MakeButton(Rect("Back",root,new Vector2(.05f,.035f),new Vector2(.35f,.115f)),"戻る",style,back,false);
            MakeButton(Rect("Next",root,new Vector2(.55f,.035f),new Vector2(.95f,.115f)),"キャラクター選択へ",style,next,true);
            return root.gameObject;
        }

        /// <summary>BJ専用の通常ルール設定。既存の共通ページを元に生成し、別のゲームの値は変更しない。</summary>
        public static GameObject CreateBlackjack(GameObject template, MatchSetupData draft, int[] rounds, UnityAction next, UnityAction back)
        {
            var source = (RectTransform)template.transform;
            var root = Rect("BlackjackRulesPanel", source.parent, source.anchorMin, source.anchorMax);
            root.pivot = source.pivot; root.offsetMin = source.offsetMin; root.offsetMax = source.offsetMax;
            root.localScale = source.localScale; root.localRotation = source.localRotation;
            root.SetSiblingIndex(source.GetSiblingIndex() + 1);
            var oldImage = template.GetComponent<Image>();
            if (oldImage != null)
            {
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = oldImage.sprite; image.color = oldImage.color; image.type = oldImage.type;
            }
            var style = template.GetComponentInChildren<TMP_Text>(true);
            Label(Rect("Title", root, new Vector2(.05f,.89f),new Vector2(.95f,.99f)), "ルール設定 / ブラックジャック",44,style,Gold);
            CreateRoundChoices(root, draft, rounds, style, style);
            // 初期点はHTML版の60点を既定にする。クリックで用意した候補を循環する。
            TMP_Text initial = null;
            initial = MakeButton(Rect("InitialPoints",root,new Vector2(.07f,.61f),new Vector2(.48f,.71f)),
                "初期点 " + draft.BlackjackInitialPoints + "点",style, () =>
                {
                    draft.BlackjackInitialPoints = draft.BlackjackInitialPoints < 30 ? 30 : draft.BlackjackInitialPoints < 60 ? 60 :
                        draft.BlackjackInitialPoints < 100 ? 100 : 30;
                    initial.text = "初期点 " + draft.BlackjackInitialPoints + "点";
                },true);
            TMP_Text dealer = null;
            string DealerLabel()=>draft.BlackjackRandomDealer?"毎局ランダム":draft.BlackjackFirstDealer<0?"初回ランダム":"初回ディーラー：席 "+(draft.BlackjackFirstDealer+1);
            dealer = MakeButton(Rect("FirstDealer",root,new Vector2(.52f,.61f),new Vector2(.93f,.71f)),
                DealerLabel(),style, () =>
                {
                    // 席1〜5 → 初回ランダム → 毎局ランダム → 席1
                    if(draft.BlackjackRandomDealer){draft.BlackjackRandomDealer=false;draft.BlackjackFirstDealer=0;}
                    else if(draft.BlackjackFirstDealer==4)draft.BlackjackFirstDealer=-1;
                    else if(draft.BlackjackFirstDealer<0)draft.BlackjackRandomDealer=true;
                    else draft.BlackjackFirstDealer++;
                    dealer.text=DealerLabel();
                },true);
            Check(root,"Double","ダブルダウン",0,2,style,()=>draft.BlackjackDouble,v=>draft.BlackjackDouble=v);
            Check(root,"Split","スプリット",1,2,style,()=>draft.BlackjackSplit,v=>draft.BlackjackSplit=v);
            Check(root,"Surrender","サレンダー",0,3,style,()=>draft.BlackjackSurrender,v=>draft.BlackjackSurrender=v);
            Check(root,"Insurance","インシュランス",1,3,style,()=>draft.BlackjackInsurance,v=>draft.BlackjackInsurance=v);
            Check(root,"Abilities","固有能力",0,4,style,()=>draft.BlackjackAbilities,v=>draft.BlackjackAbilities=v);
            Check(root,"Spectator","CPU5人観戦",1,4,style,()=>draft.Spectator,v=>draft.Spectator=v);
            Label(Rect("Note",root,new Vector2(.08f,.16f),new Vector2(.92f,.32f)),
                "5人でディーラーを交代。\n通常札52枚・ディーラーは17以上でスタンド。\n2枚で21なら勝利利益1.5倍。",29,style,LightText);
            MakeButton(Rect("Back",root,new Vector2(.05f,.035f),new Vector2(.35f,.115f)),"戻る",style,back,false);
            MakeButton(Rect("Next",root,new Vector2(.55f,.035f),new Vector2(.95f,.115f)),"キャラクター選択へ",style,next,true);
            return root.gameObject;
        }

        /// <summary>セブンブリッジの通常対戦用。既存ルールパネルの書体・背景を引き継ぐ。</summary>
        public static GameObject CreateBridge(GameObject template, MatchSetupData draft, int[] rounds, UnityAction next, UnityAction back)
        {
            var source = (RectTransform)template.transform;
            var root = Rect("SevenBridgeRulesPanel", source.parent, source.anchorMin, source.anchorMax);
            root.pivot = source.pivot; root.offsetMin = source.offsetMin; root.offsetMax = source.offsetMax;
            root.localScale = source.localScale; root.localRotation = source.localRotation;
            root.SetSiblingIndex(source.GetSiblingIndex() + 1);
            var oldImage = template.GetComponent<Image>();
            if (oldImage != null)
            {
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = oldImage.sprite; image.color = oldImage.color; image.type = oldImage.type;
            }
            var style = template.GetComponentInChildren<TMP_Text>(true);
            Label(Rect("Title",root,new Vector2(.05f,.89f),new Vector2(.95f,.99f)), "ルール設定 / セブンブリッジ",44,style,Gold);
            CreateRoundChoices(root,draft,rounds,style,style);
            Check(root,"Joker","ジョーカー",0,1,style,()=>draft.Joker,v=>draft.Joker=v);
            Check(root,"Spectator","CPU4人観戦",1,1,style,()=>draft.Spectator,v=>draft.Spectator=v);
            Check(root,"BridgeAbilities","固有能力",0,2,style,()=>draft.BridgeAbilities,v=>draft.BridgeAbilities=v);
            Check(root,"BridgeBonds","連携能力",1,2,style,()=>draft.BridgeBonds,v=>draft.BridgeBonds=v);
            Label(Rect("Note",root,new Vector2(.08f,.20f),new Vector2(.92f,.48f)),
                "4人対戦 / 手札7枚\n同数字・同マーク連番は3枚以上、7は単独公開可能。\n公開後は自分・相手の組へ付け札可能。\n手札が0枚になると上がり。",30,style,LightText);
            MakeButton(Rect("Back",root,new Vector2(.05f,.035f),new Vector2(.35f,.115f)),"戻る",style,back,false);
            MakeButton(Rect("Next",root,new Vector2(.55f,.035f),new Vector2(.95f,.115f)),"キャラクター選択へ",style,next,true);
            return root.gameObject;
        }

        public static GameObject CreateSnack(GameObject template, MatchSetupData draft, int[] rounds, UnityAction next, UnityAction back)
        {
            var source = (RectTransform)template.transform;
            var root = Rect("SnackRulesPanel", source.parent, source.anchorMin, source.anchorMax);
            root.pivot = source.pivot; root.offsetMin = source.offsetMin; root.offsetMax = source.offsetMax;
            root.localScale = source.localScale; root.localRotation = source.localRotation;
            root.SetSiblingIndex(source.GetSiblingIndex() + 1);
            var oldImage = template.GetComponent<Image>();
            if (oldImage != null)
            {
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = oldImage.sprite; image.color = oldImage.color; image.type = oldImage.type;
            }
            var style = template.GetComponentInChildren<TMP_Text>(true);
            Label(Rect("Title",root,new Vector2(.05f,.89f),new Vector2(.95f,.99f)), "ルール設定 / おやつ取り合い",44,style,Gold);
            CreateRoundChoices(root,draft,rounds,style,style);
            Check(root,"Spectator","CPU4人観戦",1,1,style,()=>draft.Spectator,v=>draft.Spectator=v);
            Check(root,"SnackAbilities","固有能力",0,1,style,()=>draft.Abilities,v=>draft.Abilities=v);
            Check(root,"SnackBonds","連携（能力ON時）",0,2,style,()=>draft.Bonds,v=>draft.Bonds=v);
            Label(Rect("Note",root,new Vector2(.08f,.20f),new Vector2(.92f,.48f)),
                "4人対戦 / 手札は局数と同じ枚数\n同数字は取り合いで失格。目標に近い札が勝利。\nジョーカーなし / 能力・連携切替対応",30,style,LightText);
            MakeButton(Rect("Back",root,new Vector2(.05f,.035f),new Vector2(.35f,.115f)),"戻る",style,back,false);
            MakeButton(Rect("Next",root,new Vector2(.55f,.035f),new Vector2(.95f,.115f)),"キャラクター選択へ",style,next,true);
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
