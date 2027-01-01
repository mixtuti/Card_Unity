using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Blackjack
{
    public enum BlackjackEffect
    {
        Rescue, Retry, Swap, Peek, Push, Boost, Boost2, SafeDraw, Refresh2, Stand16, Hit17,
        LossGuard, BustGuard, WideGuard, SmallGuard, BjGuard, BjParry, QilinParry, Judge,
        TruthGuard, SingleBoost, TieWin, RoyalPay, Shield, Anchor, ForceDealer, ForceDealerLate,
        LookHit, OrderHit, ColorHit, DealerLook, SevenHit, InvertCard, Risk, Steal, Press, Veil, Upswap,
        Pact, Chaos, Reset, Scramble
    }
    public enum BlackjackCardPolicy { Any, First, Last }
    /// <summary>役割ごとのルール。数値、条件、回数はInspector上で調整する。</summary>
    [Serializable]
    public sealed class BlackjackAbilityRule
    {
        public string CharacterId, DisplayName, Description;
        public bool Dealer, Manual, Implemented = true, Preview, TwoChoices, HardOnly, FirstOnly;
        public BlackjackEffect Effect;
        public BlackjackCardPolicy OwnPolicy, TargetPolicy;
        public int UsesPerRound = 1, MatchLimit, MinTotal, MaxTotal = 21, MinCards = 2, MaxCards = 52;
        public int Amount = 1, SecondaryAmount = 2, Threshold, TargetMin = 19, TargetMax = 20;
        public int ResourceCost = 2, ResourceMax = 2;
        /// <summary>調整値を試合用に複製し、負値や過大値による資金・進行破損を防ぐ。</summary>
        public BlackjackAbilityRule Copy()
        {
            var copy=(BlackjackAbilityRule)MemberwiseClone();
            copy.UsesPerRound=Math.Max(0,Math.Min(52,UsesPerRound));
            copy.MatchLimit=Math.Max(0,Math.Min(10000,MatchLimit));
            copy.MinCards=Math.Max(2,Math.Min(52,MinCards));
            copy.MaxCards=Math.Max(copy.MinCards,Math.Min(52,MaxCards));
            copy.Amount=Math.Max(0,Math.Min(100000,Amount));
            copy.SecondaryAmount=Math.Max(0,Math.Min(100000,SecondaryAmount));
            copy.Threshold=Math.Max(0,Math.Min(52,Threshold));
            copy.ResourceCost=Math.Max(0,Math.Min(100,ResourceCost));
            copy.ResourceMax=Math.Max(0,Math.Min(100,ResourceMax));
            return copy;
        }
        public static BlackjackAbilityRule[] MergeDefaults(BlackjackAbilityRule[] old)
        {
            var list=Defaults().ToList();
            foreach(var item in old??Array.Empty<BlackjackAbilityRule>())
            {
                if(item==null||string.IsNullOrEmpty(item.CharacterId))continue;
                int i=list.FindIndex(x=>x.CharacterId==item.CharacterId&&x.Dealer==item.Dealer);
                if(i>=0)
                {
                    var next=item.Copy();
                    // v0.2.0で未実装だった8件は更新時に有効化する。
                    // 既存の回数・その他調整値は保持し、旧初期値だった条件のみ新しい条件へ移行。
                    if(!next.Implemented&&list[i].Implemented&&
                        (next.Effect==BlackjackEffect.Scramble||next.Effect==BlackjackEffect.Reset||next.Effect==BlackjackEffect.Chaos))
                    {
                        next.Implemented=true;next.Description=list[i].Description;
                        if(next.MinTotal==0&&next.MaxTotal==21){next.MinTotal=list[i].MinTotal;next.MaxTotal=list[i].MaxTotal;}
                    }
                    list[i]=next;
                }
                else list.Add(item.Copy());
            }
            return list.ToArray();
        }
        public static BlackjackAbilityRule[] Defaults() => new[]
        {
            new BlackjackAbilityRule { CharacterId = "tianlu", DisplayName = "食いしん坊のひと口", Description = "自分が22〜23でバーストする時、最後に引いた札を捨ててスタンド（自動）。", Dealer = false, Manual = false, Effect = BlackjackEffect.Rescue, Implemented = true, MinTotal = 22, MaxTotal = 23, MinCards = 3 },
            new BlackjackAbilityRule { CharacterId = "tianlu", DisplayName = "招財の守り", Description = "ナチュラル・バーストを除き、1点差で負けた最初の相手との勝負を引き分けにする（自動）。", Dealer = true, Manual = false, Effect = BlackjackEffect.Push, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "tubaoshu", DisplayName = "宝珠の交換", Description = "12〜16で選択札1枚を山札先頭と交換。交換先を確認してから実行するか選べる。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, Preview = true },
            new BlackjackAbilityRule { CharacterId = "tubaoshu", DisplayName = "摩尼宝珠の大勝負", Description = "17〜18で次札を確認後、通常単独ハンド1人の収支を2倍にして追加HIT。余力必要・保険別。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, MinTotal = 17, MaxTotal = 18, Amount = 2, Threshold = 17, Preview = true },
            new BlackjackAbilityRule { CharacterId = "zhuangzhuang", DisplayName = "騎士の盾", Description = "18〜20で通常ステイし2点差以内で敗北した時、損失を1点軽減。各局1ハンド、自動。", Dealer = false, Manual = false, Effect = BlackjackEffect.LossGuard, Implemented = true, MinTotal = 18, MaxTotal = 20, Threshold = 2 },
            new BlackjackAbilityRule { CharacterId = "zhuangzhuang", DisplayName = "騎士の防壁", Description = "相手の公開・伏せ札交換、全札再配牌を1回自動で防ぐ。未使用なら通常の1点差負けを最初の1ハンドに限り引き分けにする。", Dealer = true, Manual = false, Effect = BlackjackEffect.Shield, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "bixie", DisplayName = "邪祟の追撃", Description = "最初の2枚がハード12〜16、ディーラーの公開札が10点札またはAの時、任意発動。自分は即ステイし、ディーラーが17〜20点に達した時に追加HITを1回強制。重複不可。山札切れなら解除。", Dealer = false, Manual = true, Effect = BlackjackEffect.ForceDealer, Implemented = true, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true, Threshold = 17 },
            new BlackjackAbilityRule { CharacterId = "bixie", DisplayName = "邪祟の吞噬", Description = "22でバーストした時、最後に引いた札を捨ててスタンド（自動）。", Dealer = true, Manual = false, Effect = BlackjackEffect.Rescue, Implemented = true, MinTotal = 22, MaxTotal = 22, MinCards = 3 },
            new BlackjackAbilityRule { CharacterId = "sibuxiang", DisplayName = "店主の取引", Description = "12〜16で選択札1枚を山札上2枚のうち1枚と交換。残りは底へ。通常21。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = true },
            new BlackjackAbilityRule { CharacterId = "sibuxiang", DisplayName = "店主の裏取引", Description = "伏せ札公開後、変更前の最初の2枚がハード12〜16の時、自分の末尾（最後）の札1枚と、選んだプレイヤーの任意の公開札1枚をすり替える（任意）。交換後の自分の合計は18以下に限る。BLACK JACK・バースト・サレンダーは対象外。交換後は通常のヒット・ステイ。対象ハンドは再開しない。", Dealer = true, Manual = true, Effect = BlackjackEffect.Steal, Implemented = true, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true, Threshold = 18, OwnPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "hetao", DisplayName = "双尾の大挑戦", Description = "初手同色のハード12〜17で勝敗収支2倍。17未満は強制HIT、17以上で即ステイ。ダブル・スプリット・サレンダー不可、支払い余力必須。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, Amount = 2, Threshold = 17, MinTotal = 12, MaxTotal = 17, FirstOnly = true, HardOnly = true },
            new BlackjackAbilityRule { CharacterId = "hetao", DisplayName = "双尾の連携", Description = "17〜18から任意追加HIT。実物2で非BUSTなら比較点+1（上限21）してSTAY。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Hit17, Implemented = true, MinTotal = 17, MaxTotal = 18 },
            new BlackjackAbilityRule { CharacterId = "tuye", DisplayName = "月宮のすり替え", Description = "自分で選んだ手札1枚と、選んだ他プレイヤーの任意の公開札1枚をすり替える（任意）。BLACK JACK・バースト・サレンダーは対象外。確定済みの手は再開せず、変更後は初手限定操作不可。 自分の合計12〜16の時のみ。", Dealer = false, Manual = true, Effect = BlackjackEffect.Steal, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "tuye", DisplayName = "月の裏道", Description = "12〜16で選択札と山札先頭の交換先を確認してから交換できる。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, Preview = true },
            new BlackjackAbilityRule { CharacterId = "fuzai", DisplayName = "豊穣のお守り", Description = "初手ハード12〜16で山札上2枚から1枚選んでHIT、残りは底へ。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.SafeDraw, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = true, FirstOnly = true, HardOnly = true },
            new BlackjackAbilityRule { CharacterId = "fuzai", DisplayName = "福を呼ぶ守り", Description = "手札3枚以上・16〜19で比較点+1、4枚以上・17〜19なら+2して即ステイ。各局1回・任意。", Dealer = true, Manual = true, Effect = BlackjackEffect.Boost2, Implemented = true, MinTotal = 16, MaxTotal = 19, MinCards = 3, Amount = 1, SecondaryAmount = 2, Threshold = 4 },
            new BlackjackAbilityRule { CharacterId = "meimei", DisplayName = "幻狐のすり替え", Description = "12〜16で他Pの末尾公開札と自分の末尾札を交換。対象がいなければ山札先頭と交換。対象保護・再開なし。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Steal, Implemented = true, MinTotal = 12, MaxTotal = 16, OwnPolicy = BlackjackCardPolicy.Last, TargetPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "meimei", DisplayName = "幻術・場の錯乱", Description = "伏せ札公開後、プレイヤーの最後の公開札を1枚ずつ集め、全員が別の札を受け取るようにシャッフル（任意）。BLACK JACK・バースト・サレンダーは対象外。確定済みの手は再開せず、変更後は初手限定操作不可。", Dealer = true, Manual = true, Effect = BlackjackEffect.Scramble, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "lizhi", DisplayName = "奇跡の厄払い", Description = "ディーラーの初手BLACK JACKによる敗北時、賭け点の損失を半分にする（自動）。発動しなければ通常の1点差負けも半減する。保険は別会計。", Dealer = false, Manual = false, Effect = BlackjackEffect.BjGuard, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "lizhi", DisplayName = "花のお守り", Description = "通常ステイ18〜20で2点差以内の敗北が発生した時、最初の1ハンドの損失を1点軽減。各局1回、自動。", Dealer = true, Manual = false, Effect = BlackjackEffect.LossGuard, Implemented = true, MinTotal = 18, MaxTotal = 20, Threshold = 2 },
            new BlackjackAbilityRule { CharacterId = "kingin", DisplayName = "双子の入れ替え", Description = "奇数局は自分の先頭札、偶数局は末尾札を、指定した相手の末尾公開札と交換（任意）。自分の実点11〜17のみ。BJ・BUST・サレンダーは保護。相手の手番は再開しない。", Dealer = false, Manual = true, Effect = BlackjackEffect.Steal, Implemented = true, MinTotal = 11, MaxTotal = 17, OwnPolicy = BlackjackCardPolicy.First, TargetPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "kingin", DisplayName = "兄弟の大混乱", Description = "17〜19で奇数局は赤、偶数局は黒が半数以上の通常対象P1ハンドを同枚数再配牌。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Reset, Implemented = true, MinTotal = 17, MaxTotal = 19 },
            new BlackjackAbilityRule { CharacterId = "xiaoshanque", DisplayName = "花咲く一歩", Description = "18〜20で比較点+1、ハート2枚以上なら+2（上限21）し即ステイ。 各局1回・任意。", Dealer = false, Manual = true, Effect = BlackjackEffect.Boost, Implemented = true, MinTotal = 18, MaxTotal = 20, Amount = 1, SecondaryAmount = 2, Threshold = 2 },
            new BlackjackAbilityRule { CharacterId = "xiaoshanque", DisplayName = "小鳥の用心", Description = "実点16で任意ステイし比較点17にする。強制HITを上書きしない。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Stand16, Implemented = true, MinTotal = 16, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "erliang", DisplayName = "龍猫の勘", Description = "自分だけ次の山札1枚を確認（任意）。札は移動しない。 合計16以下の時のみ。", Dealer = false, Manual = true, Effect = BlackjackEffect.Peek, Implemented = true, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "erliang", DisplayName = "龍猫の守り", Description = "合計17〜19の時、比較点を1加えてスタンド（任意）。", Dealer = true, Manual = true, Effect = BlackjackEffect.Boost, Implemented = true, MinTotal = 17, MaxTotal = 19 },
            new BlackjackAbilityRule { CharacterId = "bajin", DisplayName = "龍吼・大暴れ", Description = "自分の手番に、場のプレイヤーの最後の公開札を1枚ずつ集め、全員が別の札を受け取るようにシャッフル（任意）。ディーラー・BLACK JACK・バースト・サレンダーは対象外。確定済みの手は再開せず、変更後は初手限定操作不可。 自分の合計12〜16のみ。", Dealer = false, Manual = true, Effect = BlackjackEffect.Scramble, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "bajin", DisplayName = "龍吼・全札大混乱", Description = "17〜20で通常対象P1ハンドを選んで同枚数再配牌。防御可能・手番再開なし。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Reset, Implemented = true, MinTotal = 17, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "maomaolei", DisplayName = "転生の引き直し", Description = "バーストした時、最後に引いた札を捨て、山札から1枚引き直す（自動）。引き直しも21超ならバースト。各局1回。", Dealer = false, Manual = false, Effect = BlackjackEffect.Retry, Implemented = true, MinTotal = 22, MaxTotal = 100, MinCards = 3 },
            new BlackjackAbilityRule { CharacterId = "maomaolei", DisplayName = "渣猫の居直り", Description = "22〜23でバーストした時、最後に引いた札を山札の1枚と引き直す（自動）。引き直し後は通常のヒット・ステイルールに従う。各局1回。", Dealer = true, Manual = false, Effect = BlackjackEffect.Retry, Implemented = true, MinTotal = 22, MaxTotal = 23, MinCards = 3 },
            new BlackjackAbilityRule { CharacterId = "liuxing", DisplayName = "星の導き", Description = "12〜16で次札を確認。そのままHITか底送りして次札をHIT。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.LookHit, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "liuxing", DisplayName = "流星の軌道", Description = "D担当局で能力未使用の正常STAYなら星1（最大2）。星2なら先頭札を山札上2枚から選んで引き直し、残りは底へ。星なしでも通常交換可。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, OwnPolicy = BlackjackCardPolicy.First },
            new BlackjackAbilityRule { CharacterId = "qiongqi", DisplayName = "混沌の大博打", Description = "自分を含む公開Pハンドを混ぜ同枚数再配牌。BUST復活・BJ消滅あり。保険別・支払い余力が必要・防御可能・手番再開なし。試合1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Chaos, Implemented = true, MatchLimit = 1 },
            new BlackjackAbilityRule { CharacterId = "qiongqi", DisplayName = "混沌の猛進", Description = "17〜18で最高賭け点の通常対象P（同点席順）の収支2倍を設定し追加HIT。余力・保険別。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, MinTotal = 17, MaxTotal = 18, Amount = 2, Threshold = 17 },
            new BlackjackAbilityRule { CharacterId = "xiezhi", DisplayName = "正義の判定", Description = "通常の勝負でディーラーに1点差で負けた時、引き分けにする（自動）。", Dealer = false, Manual = false, Effect = BlackjackEffect.Push, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "xiezhi", DisplayName = "正義の秤", Description = "通常の勝負で自分の比較点が18〜19、ちょうど2点差で負けた最初の相手との勝負を引き分けにする（自動）。ナチュラル・BUSTは対象外。", Dealer = true, Manual = false, Effect = BlackjackEffect.Judge, Implemented = true, MinTotal = 18, MaxTotal = 19, Threshold = 2 },
            new BlackjackAbilityRule { CharacterId = "panhu", DisplayName = "五色の神光", Description = "3枚以上・18〜20で比較点+1、3マーク以上なら+2（上限21）し即ステイ。 各局1回・任意。", Dealer = false, Manual = true, Effect = BlackjackEffect.Boost2, Implemented = true, MinTotal = 18, MaxTotal = 20, MinCards = 3, Amount = 1, SecondaryAmount = 2, Threshold = 3 },
            new BlackjackAbilityRule { CharacterId = "panhu", DisplayName = "五色の護り", Description = "12〜16・手札の実物マーク3種類以上で次札を確認。そのままHITまたは底送りして次をHIT。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.LookHit, Implemented = true, MinTotal = 12, MaxTotal = 16, Threshold = 3 },
            new BlackjackAbilityRule { CharacterId = "bahe", DisplayName = "黒龍の強制追撃", Description = "自分が3枚以上で18〜20の時、任意発動。即ステイし、ディーラーが20点の時だけ追加HITを1回強制。17〜19・21なら通常どおりステイ可能。重複不可。山札切れなら解除。", Dealer = false, Manual = true, Effect = BlackjackEffect.ForceDealerLate, Implemented = true, MinTotal = 18, MaxTotal = 20, MinCards = 3, Threshold = 20 },
            new BlackjackAbilityRule { CharacterId = "bahe", DisplayName = "黒龍の逆鱗", Description = "公開後、通常対象Pの末尾札を固定席順に循環移動（2対象以上）。防御可能・手番再開なし。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Scramble, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "suanni", DisplayName = "香煙の結界", Description = "シャッフル・再配牌を最初の1回防ぐ。未使用で通常STAY18〜20敗北なら損失1点軽減。各局1ハンド。", Dealer = false, Manual = false, Effect = BlackjackEffect.Anchor, Implemented = true, MinTotal = 18, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "suanni", DisplayName = "香煙の仕切り直し", Description = "最初の2枚がハード12〜16の時、2枚を捨てて山札から2枚引き直す（任意）。21でもナチュラル扱いにはならず、通常のHIT・STAYを続ける。", Dealer = true, Manual = true, Effect = BlackjackEffect.Refresh2, Implemented = true, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true },
            new BlackjackAbilityRule { CharacterId = "huajiao", DisplayName = "香りの転換", Description = "12〜16で末尾札を山札先頭と交換、元札は底へ。同マークで17〜20なら比較点+1で即STAYを選べる。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, OwnPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "huajiao", DisplayName = "香煙の加護", Description = "合計12〜16で自分の末尾札を山札の1枚と交換。元札は捨て札、以後は通常のディーラールール。各局1回、任意。", Dealer = true, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, OwnPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "diting", DisplayName = "地府の看破", Description = "自分の初手が18〜20でディーラーが初手BLACK JACKなら引き分けにする（自動）。未使用なら自分20・ディーラー通常21の敗北を引き分けに。保険は別会計。", Dealer = false, Manual = false, Effect = BlackjackEffect.BjParry, Implemented = true, MinTotal = 18, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "diting", DisplayName = "真実の判定", Description = "通常STAY20対通常21なら最高賭け点の1ハンドを引き分け。19対通常21なら損失半減（端数切り上げ）。各局1回。", Dealer = true, Manual = false, Effect = BlackjackEffect.TruthGuard, Implemented = true, MinTotal = 19, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "qishiqi", DisplayName = "七のひらめき", Description = "実物7を含む14〜17で比較点+3（上限20）、または18〜20なら+1。即ステイ。 各局1回・任意。", Dealer = false, Manual = true, Effect = BlackjackEffect.Boost2, Implemented = true, MinTotal = 14, MaxTotal = 20, MinCards = 2, Amount = 1, SecondaryAmount = 3, Threshold = 17 },
            new BlackjackAbilityRule { CharacterId = "qishiqi", DisplayName = "七の厳選", Description = "12〜16で上2枚から非BUSTの7を優先、なければ最良非BUST、両方BUSTなら低点。7採用後17〜20なら比較点+1を選択可。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.SafeDraw, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = false },
            new BlackjackAbilityRule { CharacterId = "linghuzi", DisplayName = "水晶の禁断契約", Description = "初手2枚を捨てA・J・Q・Kから最大3枚を引き寄せ、A＋絵札なら通常21で即ステイ、勝利利益のみ2倍。契約失敗は賭け点1倍損失、成立後の敗北も1倍。双方支払い余力が必要。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Pact, Implemented = true, FirstOnly = true, Amount = 2, MaxCards = 2 },
            new BlackjackAbilityRule { CharacterId = "linghuzi", DisplayName = "水晶の選択", Description = "12〜16で数字2〜9の札1枚を選び、物理札はそのまま計算値を14−数字（上限10）に変更。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.InvertCard, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "chugou", DisplayName = "小さな踏ん張り", Description = "24点以上でバーストした通常ハンドの損失を1点軽減。各局1ハンド、自動。", Dealer = false, Manual = false, Effect = BlackjackEffect.BustGuard, Implemented = true, MinTotal = 24, MaxTotal = 100 },
            new BlackjackAbilityRule { CharacterId = "chugou", DisplayName = "祈りの守り", Description = "通常ステイ17〜19で2点差以上の敗北となった最初の1ハンドの損失を最大2点軽減。各局1回、自動。", Dealer = true, Manual = false, Effect = BlackjackEffect.WideGuard, Implemented = true, MinTotal = 17, MaxTotal = 19, Threshold = 2, Amount = 2 },
            new BlackjackAbilityRule { CharacterId = "balingjun", DisplayName = "大蛇の連なり", Description = "3枚以上・17〜19で比較点+1、4枚以上なら+2し即ステイ。 各局1回・任意。", Dealer = false, Manual = true, Effect = BlackjackEffect.Boost2, Implemented = true, MinTotal = 17, MaxTotal = 19, MinCards = 3, Amount = 1, SecondaryAmount = 2, Threshold = 4 },
            new BlackjackAbilityRule { CharacterId = "balingjun", DisplayName = "蛇の追い込み", Description = "ディーラーが17〜18の時、ステイ済みの19〜20の通常単独ハンド1つを指定し、山札から1枚強制HIT（任意）。ダブル・スプリット・BJは対象外。相手は再びステイまたはBUST、自分は引かない。", Dealer = true, Manual = true, Effect = BlackjackEffect.Press, Implemented = true, MinTotal = 17, MaxTotal = 18 },
            new BlackjackAbilityRule { CharacterId = "yongye", DisplayName = "夜の先読み", Description = "山札先頭2枚を確認し順序維持または入替え、その手番に必ず1枚HIT。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.OrderHit, Implemented = true, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "yongye", DisplayName = "永夜の反転", Description = "17〜18で次札の色だけを確認し、任意で追加HIT。非BUSTなら即STAY。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.ColorHit, Implemented = true, MinTotal = 17, MaxTotal = 18 },
            new BlackjackAbilityRule { CharacterId = "taotao", DisplayName = "桃の仕切り直し", Description = "12〜16で先頭札を山札上2枚のうち1枚と交換。残りは底へ。勝利利益−1（最低0）。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = true, OwnPolicy = BlackjackCardPolicy.First },
            new BlackjackAbilityRule { CharacterId = "taotao", DisplayName = "桃の恩恵", Description = "17〜19でSTAY時、最少賭け点の通常P1ハンドに限り比較点+2（上限21）。各局1回。", Dealer = true, Manual = false, Effect = BlackjackEffect.SingleBoost, Implemented = true, MinTotal = 17, MaxTotal = 19, Amount = 2 },
            new BlackjackAbilityRule { CharacterId = "taowu", DisplayName = "強者の大勝負", Description = "初手ハード12〜16で17まで強制HITし勝敗2倍。直前のP担当局勝利なら11〜16。余力・初手操作制限あり。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, Amount = 2, Threshold = 17, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true },
            new BlackjackAbilityRule { CharacterId = "taowu", DisplayName = "荒ぶる守り", Description = "直前D担当局の純損益が負なら22〜24BUST時に末尾を山札先頭と交換。再BUSTは確定。試合2回。", Dealer = true, Manual = false, Effect = BlackjackEffect.Retry, Implemented = true, MinTotal = 22, MaxTotal = 24, MinCards = 3, MatchLimit = 2 },
            new BlackjackAbilityRule { CharacterId = "kuloumao", DisplayName = "骨の再生", Description = "22〜24のBUST時に末尾破棄し即STAY。各局1回、試合2回。", Dealer = false, Manual = false, Effect = BlackjackEffect.Rescue, Implemented = true, MinTotal = 22, MaxTotal = 24, MinCards = 3, MatchLimit = 2 },
            new BlackjackAbilityRule { CharacterId = "kuloumao", DisplayName = "冥界の判定", Description = "17〜20のSTAY時、通常同点の最低賭け点1ハンドを勝利扱いにする。各局1回。", Dealer = true, Manual = false, Effect = BlackjackEffect.TieWin, Implemented = true, MinTotal = 17, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "xiangtai", DisplayName = "福を運ぶ翼", Description = "12〜16から通常HITし、実物7で非BUSTなら比較点+1（上限21）して即STAY。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.SevenHit, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "xiangtai", DisplayName = "翼の引き直し", Description = "12〜16で末尾を交換。同ランクを引いた時はさらに1回引き直す。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, OwnPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "dafa", DisplayName = "山神の厳選", Description = "初手ハード12〜16で先頭札を引き直し、実点17以上なら即STAY。16以下なら継続。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true, OwnPolicy = BlackjackCardPolicy.First },
            new BlackjackAbilityRule { CharacterId = "dafa", DisplayName = "厳格な判断", Description = "実点15〜16で任意ステイ。その局の最初の通常敗北ハンドの損失を1点軽減。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Stand16, Implemented = true, MinTotal = 15, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "huangsi", DisplayName = "人心のすり替え", Description = "自分で選んだ手札1枚とディーラーの伏せ札を、伏せ札の中身を確認せずにすり替える（任意）。保険の判定は変わらず、交換後の21は通常の21。自分もバーストする可能性あり。", Dealer = false, Manual = true, Effect = BlackjackEffect.Veil, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "huangsi", DisplayName = "黄家の裏取引", Description = "伏せ札公開時の初手ハード12〜16で先頭札と指定Pの末尾公開札を強制交換。自分18以下の候補のみ。防御可能・手番再開なし。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Steal, Implemented = true, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true, Threshold = 18, OwnPolicy = BlackjackCardPolicy.First, TargetPolicy = BlackjackCardPolicy.Last },
            new BlackjackAbilityRule { CharacterId = "huangwu", DisplayName = "修練の成果", Description = "P担当局の通常STAY18〜20で修練1（最大2）。次の同条件で2個を消費し比較点+2（上限21）で即STAY。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Boost, Implemented = true, MinTotal = 18, MaxTotal = 20, Amount = 2 },
            new BlackjackAbilityRule { CharacterId = "huangwu", DisplayName = "修練の二択", Description = "12〜16で山札上2枚から1枚選びHIT、残りは山札先頭へ公開状態で戻す。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.SafeDraw, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = true },
            new BlackjackAbilityRule { CharacterId = "qiongdachang", DisplayName = "敵味方なき大暴れ", Description = "通常対象P1ハンドとディーラーを選び、同枚数再配牌。防御可能・保険の再判定なし・支払い余力維持・手番再開なし。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Reset, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "qiongdachang", DisplayName = "敵味方なき大博打", Description = "指定P2ハンドの札を混ぜ同枚数再配牌。BJ/BUST含む。防御可能・支払い余力が必要・保険別・手番再開なし。試合1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Chaos, Implemented = true, MatchLimit = 1 },
            new BlackjackAbilityRule { CharacterId = "xielanlan", DisplayName = "小さな防壁", Description = "通常STAY18〜20で敗北時、損失1点軽減。1点差なら2点（損失額まで）。各局1ハンド。", Dealer = false, Manual = false, Effect = BlackjackEffect.Anchor, Implemented = true, MinTotal = 18, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "xielanlan", DisplayName = "小さな勇気", Description = "通常ステイ17で18の通常ハンドとの勝負を引き分け。その他の通常負けなら損失1点を軽減。各局1回、自動。", Dealer = true, Manual = false, Effect = BlackjackEffect.SmallGuard, Implemented = true, MinTotal = 17, MaxTotal = 17 },
            new BlackjackAbilityRule { CharacterId = "putao", DisplayName = "噂の裏取引", Description = "自分で選んだ手札1枚とディーラーの公開札を交換（任意）。伏せ札・保険判定は変更しない。双方の新しい21は通常の21。 自分の合計12〜16のみ。", Dealer = false, Manual = true, Effect = BlackjackEffect.Upswap, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "putao", DisplayName = "果実の裏取引", Description = "初手ハード11〜17で自分の選択札と指定Pの先頭公開札を交換。自分18以下かつ相手の点が増えない場合のみ。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Steal, Implemented = true, MinTotal = 11, MaxTotal = 17, FirstOnly = true, HardOnly = true, Threshold = 18, TargetPolicy = BlackjackCardPolicy.First },
            new BlackjackAbilityRule { CharacterId = "jiazhutao", DisplayName = "涙の再起", Description = "直前のP担当局で敗北していれば22〜24のBUSTを末尾破棄・即STAYで救済。試合2回。", Dealer = false, Manual = false, Effect = BlackjackEffect.Rescue, Implemented = true, MinTotal = 22, MaxTotal = 24, MinCards = 3, MatchLimit = 2 },
            new BlackjackAbilityRule { CharacterId = "jiazhutao", DisplayName = "家族への執念", Description = "17〜18で追加HIT、直前D担当局の純損益が負なら19も可。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Hit17, Implemented = true, MinTotal = 17, MaxTotal = 18 },
            new BlackjackAbilityRule { CharacterId = "dijiang", DisplayName = "心眼の光", Description = "通常プレイ中、手札3枚以上なら次の山札2枚を自分だけ確認。順序変更なし。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Peek, Implemented = true, MinCards = 3, Amount = 2 },
            new BlackjackAbilityRule { CharacterId = "dijiang", DisplayName = "心眼の秤", Description = "公開後16〜19で次札を確認。16ならその札を引くか16で即STAY、17〜19なら追加HITまたはSTAY。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.DealerLook, Implemented = true, MinTotal = 16, MaxTotal = 19 },
            new BlackjackAbilityRule { CharacterId = "hundun", DisplayName = "静かな防壁", Description = "相手からの札交換・全札再配牌・シャッフル（大博打含む）を1回自動で防ぎ、対象となった自分の全ハンドを保護（BUSTは対象外）。未使用なら通常の1点差負けを引き分けにする。", Dealer = false, Manual = false, Effect = BlackjackEffect.Shield, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "hundun", DisplayName = "静かな防壁", Description = "交換・再配牌・シャッフルを最初の1回防ぐ。未使用で通常BUST時に最低賭け点1ハンドへの損失を1点軽減。各局1回。", Dealer = true, Manual = false, Effect = BlackjackEffect.Shield, Implemented = true },
            new BlackjackAbilityRule { CharacterId = "zhanhu", DisplayName = "猛虎の背水陣", Description = "初手ハード12〜16で停止目標17か18を選択し、到達まで強制HIT。17は勝敗2倍、18は勝利2倍・敗北1倍。余力・初手操作制限あり。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, Amount = 2, Threshold = 17, MinTotal = 12, MaxTotal = 16, FirstOnly = true, HardOnly = true },
            new BlackjackAbilityRule { CharacterId = "zhanhu", DisplayName = "戦虎の奮撃", Description = "17〜18で通常単独ハンド1人の収支2倍を設定して追加HIT、直前D担当局の純損益が正なら19も可。余力・保険別。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, MinTotal = 17, MaxTotal = 18, Amount = 2, Threshold = 17 },
            new BlackjackAbilityRule { CharacterId = "shaguaizao", DisplayName = "砂中の発掘", Description = "合計12〜16で山札上2枚から低い非BUST札を優先してHIT、残りは捨て札。各局1回・任意。", Dealer = false, Manual = true, Effect = BlackjackEffect.SafeDraw, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = false },
            new BlackjackAbilityRule { CharacterId = "shaguaizao", DisplayName = "砂嵐の追撃", Description = "17〜18点で通常の単独ハンド1人を指定し、収支を2倍にして追加HIT。両者の支払い余力が必要。各局1回・任意。", Dealer = true, Manual = true, Effect = BlackjackEffect.Risk, Implemented = true, MinTotal = 17, MaxTotal = 18, Amount = 2, Threshold = 17 },
            new BlackjackAbilityRule { CharacterId = "mu", DisplayName = "小さな賽銭箱", Description = "通常P担当局で負けると賽銭1（最大2）。賽銭2以上・12〜16点なら選んだ手札1枚を山札先頭と交換（非ナチュラル）、賽銭を消費。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "mu", DisplayName = "恩返しの神社", Description = "通常STAY17で18の通常ハンドとの勝負を引き分け。他の通常負けなら損失1点を軽減。各局1回・自動。", Dealer = true, Manual = false, Effect = BlackjackEffect.SmallGuard, Implemented = true, MinTotal = 17, MaxTotal = 17 },
            new BlackjackAbilityRule { CharacterId = "yingzhao", DisplayName = "庭園の一杯", Description = "ハード12〜16の初手で山札上2枚から選びHIT。勝利利益から1点消費、残りは底へ。各局1回・任意。", Dealer = false, Manual = true, Effect = BlackjackEffect.SafeDraw, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = true, FirstOnly = true, HardOnly = true },
            new BlackjackAbilityRule { CharacterId = "yingzhao", DisplayName = "園丁の追い風", Description = "17〜18点で追加HIT。実物5以下を引き、非BUSTなら比較点+1（最大21）して即STAY。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Hit17, Implemented = true, MinTotal = 17, MaxTotal = 18 },
            new BlackjackAbilityRule { CharacterId = "fenghuang", DisplayName = "不死鳥の再起", Description = "3枚以上でBUSTした時、末尾を山札先頭と交換。再BUSTは確定。試合2回・自動。", Dealer = false, Manual = false, Effect = BlackjackEffect.Retry, Implemented = true, MinTotal = 22, MaxTotal = 100, MinCards = 3, MatchLimit = 2 },
            new BlackjackAbilityRule { CharacterId = "fenghuang", DisplayName = "百鳥の王の威厳", Description = "通常STAY20で相手の初手BLACK JACKに負ける時、最初の1ハンドへの配当を1.5倍から1倍に軽減。各局1回、自動。", Dealer = true, Manual = false, Effect = BlackjackEffect.RoyalPay, Implemented = true, MinTotal = 20, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "bibi", DisplayName = "片翼の選択", Description = "12〜16点の時、山札上2枚を見て1枚選びHIT。残りは山札の先頭へ。各局1回。", Dealer = false, Manual = true, Effect = BlackjackEffect.SafeDraw, Implemented = true, MinTotal = 12, MaxTotal = 16, TwoChoices = true },
            new BlackjackAbilityRule { CharacterId = "bibi", DisplayName = "片翼の予感", Description = "初手同数字の2枚・合計16以下なら山札上2枚を見て選択HIT。残りは先頭へ。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.OrderHit, Implemented = true, FirstOnly = true, MaxTotal = 16 },
            new BlackjackAbilityRule { CharacterId = "sibuxiang-qilin", DisplayName = "麒麟の瑞光", Description = "初手の同マーク20でディーラーが初手BLACK JACKの場合、引き分け。各局1回、自動。", Dealer = false, Manual = false, Effect = BlackjackEffect.QilinParry, Implemented = true, MinTotal = 20, MaxTotal = 20 },
            new BlackjackAbilityRule { CharacterId = "sibuxiang-qilin", DisplayName = "瑞雲の浄化", Description = "合計12〜16で任意の手札1枚を山札先頭と交換（非ナチュラル）。各局1回。", Dealer = true, Manual = true, Effect = BlackjackEffect.Swap, Implemented = true, MinTotal = 12, MaxTotal = 16 },
        };
    }
}
