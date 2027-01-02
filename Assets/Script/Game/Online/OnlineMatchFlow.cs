using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Customization;
using Framework.Achievements;
using Framework.Match;
using Game.Poker.Abilities;
using Framework.Network.Integrations.Mirror;
using Framework.SceneManagement;
using Game.Cards;
using Game.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Online
{
    /// <summary>常駐通信Manager上で、ゲーム選択後の既存SceneLoaderとロード確認を接続する。</summary>
    [DisallowMultipleComponent]
    public sealed class OnlineMatchFlow : MonoBehaviour
    {
        private FriendNetworkManager network;
        private CharacterCatalog characters;
        private PokerBondCatalog pokerBonds;
        private MatchUseScaling pokerScaling;
        private MatchRewardPolicy pokerRewards;
        private bool enablePokerRewards;
        private string savedFinalId="";
        private FriendMatchSaveResult savedFinal;
        public FriendMatchSaveResult SavedFinal => savedFinal;
        private string titlePath,pokerPath;
        private readonly Dictionary<LobbyGameKind,string> gamePaths=new Dictionary<LobbyGameKind,string>();
        public void SetGameScene(LobbyGameKind game,string path){if(!string.IsNullOrEmpty(path))gamePaths[game]=path;}
        private Func<LobbyPokerRules,LobbyMatchSeat[],IOnlinePokerSession> turnFactory;
        public void ConfigureTurn(Func<LobbyPokerRules,LobbyMatchSeat[],IOnlinePokerSession> factory,MatchRewardPolicy rewards,bool rewardEnabled)
        {turnFactory=factory;pokerRewards=rewards;enablePokerRewards=rewardEnabled;}
        public CharacterCatalog Characters=>characters;
        public static FriendNetworkManager Manager=>global::Mirror.NetworkManager.singleton as FriendNetworkManager;
        public string ScenePath(LobbyGameKind game)=>game==LobbyGameKind.Poker?pokerPath:gamePaths.TryGetValue(game,out var path)?path:"Assets/Scenes/"+game+".unity";
        public bool CanLoadGame(LobbyGameKind game)=>network!=null&&network.dontDestroyOnLoad&&game!=LobbyGameKind.None&&
            Application.CanStreamedLevelBeLoaded(ScenePath(game))&&Application.CanStreamedLevelBeLoaded(titlePath);
        public bool IsTurnVisit(LobbyGameKind game,string scenePath)=>visiting&&network.Room.Game==game&&scenePath==ScenePath(game);
        private bool visiting,loadingTarget,reported,tableReady;
        private int visitId;
        private AsyncOperation fallbackLoad;
        private SceneLoader subscribedLoader;
        private string pendingPath;
        private float retryAt;
        
        public OnlineAppearanceCatalog Appearances { get; private set; }
        public bool KeepConnectionOnDestroy => visiting;
        public bool CanLoadPoker => network!=null && network.dontDestroyOnLoad &&
            !string.IsNullOrEmpty(pokerPath) && pokerPath!=titlePath && Application.CanStreamedLevelBeLoaded(pokerPath)
            && Application.CanStreamedLevelBeLoaded(titlePath);

        public static OnlineMatchFlow For(FriendNetworkManager manager)
            => manager!=null?manager.GetComponent<OnlineMatchFlow>():null;

        public static OnlineMatchFlow Current => For(global::Mirror.NetworkManager.singleton as FriendNetworkManager);

        public static void Configure(FriendNetworkManager manager,CharacterCatalog catalog,string titleScene,string pokerScene)
        {
            var flow=For(manager);
            if(flow==null)flow=manager.gameObject.AddComponent<OnlineMatchFlow>();
            if(flow.network!=null)flow.network.PokerFinished-=flow.OnPokerFinished;
            flow.network=manager;
            manager.PokerFinished+=flow.OnPokerFinished;
            manager.StampValidator=id=>CustomizationService.Valid(CustomizationService.Catalog?.Find(id),CustomizationCategory.Stamp,"");
            var stampSettings=Resources.Load<MatchStampSettings>(MatchStampSettings.ResourcePath);
            manager.StampCooldownSeconds=stampSettings!=null?stampSettings.CooldownSeconds:2.5f;
            flow.characters=catalog;
            flow.titlePath=titleScene;
            flow.pokerPath=pokerScene;
            flow.Appearances=new OnlineAppearanceCatalog(catalog,CustomizationService.Catalog);
            manager.BuildMatchSeats=flow.CreateSeats;
            manager.CreatePokerSession=flow.CreatePokerSession;
        }

        /// <summary>既存ポーカー卓で設定した能力調整・連携カタログをホストの対戦に渡す。</summary>
        public void ConfigurePokerBalance(PokerBondCatalog bonds, MatchUseScaling scaling, MatchRewardPolicy rewards, bool rewardEnabled)
        { pokerBonds = bonds; pokerScaling = scaling; pokerRewards = rewards; enablePokerRewards = rewardEnabled; }

        /// <summary>演出完了を待たず、受信済みのホスト終局結果を本人のセーブへ記録する。</summary>
        private void OnPokerFinished(OnlinePokerSnapshot snapshot)
        {
            if(savedFinalId==snapshot.FinalId)return;
            var seats=network.Room.Seats;
            if(seats==null||seats.Length!=snapshot.Seats.Length||snapshot.Viewer<0||snapshot.Viewer>=seats.Length)return;
            savedFinalId=snapshot.FinalId;
            int humans=seats.Count(s=>!s.Cpu);
            if(humans<2)
            {
                savedFinal=new FriendMatchSaveResult{Message=seats.Any(s=>s.Substituted)?"CPU代打で完走 / 残存プレイヤー1人のため戦績・報酬なし":"CPUとのオンライン練習 / 戦績・報酬なし"};
                return;
            }
            int points=snapshot.Seats[snapshot.Viewer].Points;
            int rank=1+snapshot.Seats.Count(s=>s.Points>points);
            var result=new AchievementOnlineResult {
                VerifiedMatchId=snapshot.FinalId, Game=(AchievementGame)snapshot.Game, CharacterId=seats[snapshot.Viewer].Appearance.CharacterId,
                Rank=rank, SeatCount=seats.Length, FriendMatch=true, Ranked=false, Rematch=snapshot.Rematch,
                FullHumanTable=humans==seats.Length, WonFromLastPlace=snapshot.Comeback, CloseWin=snapshot.CloseWin,
                Rounds=snapshot.Round, RoundWins=snapshot.RoundWins, AbilityUses=snapshot.AbilityUses, BondUses=snapshot.BondUses
            };
            var policy=pokerRewards;bool temporary=policy==null||snapshot.Game==LobbyGameKind.Snack;
            if(temporary)policy=policy!=null?Instantiate(policy):ScriptableObject.CreateInstance<MatchRewardPolicy>();
            if(snapshot.Game==LobbyGameKind.Snack)policy.ReferenceRounds=7;
            try
            {
                int coins=enablePokerRewards?policy.Calculate(rank,seats.Length,snapshot.Round):0;
                savedFinal=AchievementOnline.RecordFriendResult(result,coins);
            }
            catch(Exception e)
            { Debug.LogException(e,this);savedFinal=new FriendMatchSaveResult{Message="オンライン戦績の保存に失敗しました。"}; }
            finally{if(temporary)Destroy(policy);}
        }

        /// <summary>演出用に保存済みの結果を取得。失敗時はリザルト表示で一度だけ再試行する。</summary>
        public FriendMatchSaveResult GetPokerResult(OnlinePokerSnapshot snapshot)
        {
            if(savedFinalId!=snapshot.FinalId||(!savedFinal.Saved&&network.Room.Seats.Count(s=>!s.Cpu)>=2))
            { savedFinalId="";OnPokerFinished(snapshot); }
            return savedFinal;
        }

        private IOnlinePokerSession CreatePokerSession(LobbyPokerRules rules, LobbyMatchSeat[] seats)
        {
            if(network.Room.Game!=LobbyGameKind.Poker)return turnFactory?.Invoke(rules,seats);
            var cpu = seats.Select(s => s.Cpu).ToArray();
            if (!rules.Abilities) return new OnlinePokerMatch(rules, cpu);
            var sets = seats.Select(s =>
            {
                var c = Appearances.FindCharacter(s.Appearance.CharacterId);
                return c != null && c.PokerAbility != null ? c.PokerAbility.CreateSnapshot() :
                    new PokerAbilitySetData(s.Appearance.CharacterId, c != null ? c.DisplayName : s.Name, null);
            }).ToArray();
            var bonds = rules.Bonds ? (pokerBonds != null ? pokerBonds.CreateSnapshot() : PokerBondPresets.Create()) : null;
            return new OnlinePokerAbilityMatch(rules, cpu, sets, bonds, pokerScaling);
        }

        /// <summary>ホストが人間席を固定し、残りを登録キャラクターから補充する。</summary>
        private LobbyMatchSeat[] CreateSeats(LobbyMember[] members)
        {
            var seats=members.Select(m=>new LobbyMatchSeat { Id=m.Id,Name=m.Name,Cpu=false,Appearance=m.Appearance }).ToList();
            var catalog=characters!=null?characters.GetOrderedCharacters():new List<CharacterData>();
            var used=new HashSet<string>(members.Select(m=>m.Appearance.CharacterId));
            var random=new System.Random();
            while(seats.Count<LobbyRoomPolicy.SeatCount(network.Room.Game))
            {
                var candidates=catalog.Where(c=>!used.Contains(c.CharacterId)).ToArray();
                if(candidates.Length==0)candidates=catalog.ToArray();
                if(candidates.Length==0)return null;
                var c=candidates[random.Next(candidates.Length)];
                used.Add(c.CharacterId);
                seats.Add(new LobbyMatchSeat { Id=-1-seats.Count,Name=c.DisplayName,Cpu=true,
                    Appearance=new LobbyAppearance { CharacterId=c.CharacterId,CostumeId="",TitleId="" } });
            }
            return seats.ToArray();
        }

        public bool IsPokerVisit(string scenePath)
            => visiting && network.Room.Game==LobbyGameKind.Poker && scenePath==pokerPath;

        /// <summary>通常ポーカーのAwakeから、オンライン卓の準備結果だけ通知する。</summary>
        public void ReportPokerTable(bool success) => tableReady=success;

        private bool IsLoading => loadingTarget || (subscribedLoader!=null&&subscribedLoader.IsLoading) ||
            (fallbackLoad!=null&&!fallbackLoad.isDone) || (SceneLoader.Instance!=null&&SceneLoader.Instance.IsLoading);

        private void Update()
        {
            if(network==null)return;
            network.Poll();
            var room=network.Room;
            bool wantsMatch=network.Joined && room.Phase>=LobbyRoomPhase.Loading && room.MatchId>0;
            if(!visiting)
            {
                if(!wantsMatch)return;
                visiting=true;visitId=room.MatchId;reported=false;tableReady=false;
                savedFinalId="";savedFinal=default;
                turnFactory=null;
                if(!CanLoadGame(room.Game) || !Load(ScenePath(room.Game)))
                {reported=true;network.ReportMatchLoaded(visitId,false);}
                return;
            }

            if(IsLoading)return;
            if(!wantsMatch || room.MatchId!=visitId)
            {
                if(SceneManager.GetActiveScene().path==titlePath)
                {
                    if(Time.unscaledTime<retryAt)return;
                    retryAt=Time.unscaledTime+.5f;
                    var launcher=FindObjectsByType<OnlineMenuLauncher>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
                        .FirstOrDefault(x=>x.gameObject.scene.path==titlePath);
                    if(launcher==null||!launcher.TryOpen())return;
                    visiting=false;visitId=0;reported=false;tableReady=false;
                    return;
                }
                if(Time.unscaledTime>=retryAt)
                {
                    retryAt=Time.unscaledTime+2f;
                    Load(titlePath);
                }
                return;
            }
            if(reported && room.Phase==LobbyRoomPhase.Playing && SceneManager.GetActiveScene().path!=ScenePath(room.Game))
            {
                if(network.Hosting)network.RequestRoom(LobbyRoomAction.Return);
                else network.Leave("対戦シーンから退出しました。");
                return;
            }
            if(!reported && room.Phase==LobbyRoomPhase.Loading)
            {
                reported=true;
                network.ReportMatchLoaded(visitId,SceneManager.GetActiveScene().path==ScenePath(room.Game) && tableReady);
            }
        }

        /// <summary>既存の非同期ローディングを優先し、未設置時のみUnity標準ロードにする。</summary>
        private bool Load(string path)
        {
            if(IsLoading || string.IsNullOrEmpty(path) || !Application.CanStreamedLevelBeLoaded(path))return false;
            pendingPath=path;loadingTarget=true;
            try
            {
                var loader=SceneLoader.Instance;
                if(loader!=null)
                {
                    subscribedLoader=loader;
                    loader.LoadingCompleted+=Loaded;
                    loader.LoadingFailed+=Failed;
                    if(loader.LoadScene(path))return true;
                    Unsubscribe();return false;
                }
                fallbackLoad=SceneManager.LoadSceneAsync(path);
                if(fallbackLoad==null){loadingTarget=false;return false;}
                fallbackLoad.completed+=_=>{loadingTarget=false;fallbackLoad=null;};
                return true;
            }
            catch(Exception e){Debug.LogException(e,this);Unsubscribe();return false;}
        }

        private void Loaded(string path) { if(path==pendingPath)Unsubscribe(); }
        private void Failed(string path)
        {
            if(path!=pendingPath)return;
            Unsubscribe();
            if(visiting&&!reported&&network.Joined&&network.Room.Phase==LobbyRoomPhase.Loading)
            {reported=true;network.ReportMatchLoaded(visitId,false);}
        }

        private void Unsubscribe()
        {
            if(subscribedLoader!=null)
            {subscribedLoader.LoadingCompleted-=Loaded;subscribedLoader.LoadingFailed-=Failed;}
            subscribedLoader=null;loadingTarget=false;
        }

        private void OnDestroy(){if(network!=null)network.PokerFinished-=OnPokerFinished;Unsubscribe();}
    }

    /// <summary>開局専用のサーバー側配札。後続の対戦ロジックに山札と手札を引き継げる構成。</summary>
    public sealed class OnlinePokerOpeningDeal
    {
        private readonly CardDeck deck;
        private readonly int[][] hands=new int[FriendNetworkManager.PokerSeats][];
        public int RemainingCount=>deck.RemainingCount;

        public OnlinePokerOpeningDeal(bool joker,System.Random random=null)
        {
            deck=new CardDeck(joker,random);deck.Shuffle();
            for(int seat=0;seat<hands.Length;seat++)hands[seat]=new int[5];
            for(int i=0;i<5;i++)
                for(int seat=0;seat<hands.Length;seat++)hands[seat][i]=deck.Draw().Id;
        }

        public int[][] CopyHands()=>hands.Select(h=>(int[])h.Clone()).ToArray();
    }
}
