#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Customization;
using Game.Characters;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>選択したアイコンから衣装データを一括作成。画像のImport設定や既存アセットを変更しない。</summary>
    public sealed class CostumeIconRegistrationWindow : EditorWindow
    {
        private const string Menu="Tools/Card Games/Costume/";
        private const string Folder="Assets/Data/Customization/Costumes";
        private const string CatalogPath="Assets/Resources/Customization/CustomizationCatalog.asset";

        [Serializable]
        private sealed class Entry
        {
            public string CharacterId="",DisplayName="";
            public Sprite Normal,Happy,Sad,Cutin,Blackened,BlackenedCutin,GoldTwin,SilverTwin;
            public bool Expanded;
        }

        [SerializeField] private CharacterCatalog characters;
        [SerializeField] private string theme="季節衣装";
        [SerializeField] private CustomizationRarity rarity=CustomizationRarity.Rare;
        [SerializeField] private bool initiallyOwned=false, gacha=true, ticket=true;
        [SerializeField] private bool tintBlackened=true;
        [SerializeField] private bool useOriginalCrop=false;
        [SerializeField] private List<Entry> rows=new List<Entry>();
        private Vector2 scroll;
        private string message="";

        [MenuItem(Menu+"1. Register Costume Icons")]
        public static void Open()
        {
            var window=GetWindow<CostumeIconRegistrationWindow>("衣装アイコン登録");
            if(window.characters==null)window.characters=AssetDatabase.LoadAssetAtPath<CharacterCatalog>("Assets/Data/Characters/Profiles/CharacterCatalog.asset");
            window.minSize=new Vector2(540,450);
            window.Show();
        }

        private void OnGUI()
        {
            if(rows==null)rows=new List<Entry>();
            characters=(CharacterCatalog)EditorGUILayout.ObjectField("CharacterCatalog",characters,typeof(CharacterCatalog),false);
            EditorGUILayout.HelpBox("ProjectでSpriteを複数選択して追加。各行のキャラクターを確認して登録してください。通常画像のみでも使用できます。",MessageType.Info);
            theme=EditorGUILayout.TextField("テーマ",theme);
            rarity=(CustomizationRarity)EditorGUILayout.EnumPopup("レアリティ",rarity);
            initiallyOwned=EditorGUILayout.Toggle("初期所持",initiallyOwned);
            gacha=EditorGUILayout.Toggle("ガチャ対象",gacha);
            ticket=EditorGUILayout.Toggle("選択権対象",ticket);
            tintBlackened=EditorGUILayout.Toggle("黒化画像がなければ衣装を暗くする",tintBlackened);
            useOriginalCrop=EditorGUILayout.Toggle("通常アイコンの拡大・位置を引き継ぐ",useOriginalCrop);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Projectで選択中の画像を追加")) AddSelection();
                if(GUILayout.Button("空行を追加",GUILayout.Width(100)))rows.Add(new Entry());
                if(GUILayout.Button("一覧クリア",GUILayout.Width(100)))rows.Clear();
            }

            var available=characters!=null?characters.GetOrderedCharacters():new List<CharacterData>();
            string[] names=new[]{"（キャラを選択）"}.Concat(available.Select(c=>c.DisplayName+" / "+c.CharacterId)).ToArray();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        row.Normal=(Sprite)EditorGUILayout.ObjectField(row.Normal,typeof(Sprite),false,GUILayout.Width(78),GUILayout.Height(78));
                        using(new EditorGUILayout.VerticalScope())
                        {
                            int selected=available.FindIndex(c=>c.CharacterId==row.CharacterId)+1;
                            int index=EditorGUILayout.Popup("対象",Mathf.Max(0,selected),names);
                            row.CharacterId=index>0?available[index-1].CharacterId:"";
                            row.DisplayName=EditorGUILayout.TextField("衣装名",row.DisplayName);
                            row.Expanded=EditorGUILayout.Foldout(row.Expanded,"差分画像（任意）",true);
                        }
                        if(GUILayout.Button("削除",GUILayout.Width(55))){rows.RemoveAt(i--);continue;}
                    }
                    if(row.Expanded)
                    {
                        row.Happy=SpriteField("勝利",row.Happy);
                        row.Sad=SpriteField("敗北",row.Sad);
                        row.Cutin=SpriteField("カットイン",row.Cutin);
                        row.Blackened=SpriteField("黒化",row.Blackened);
                        row.BlackenedCutin=SpriteField("黒化カットイン",row.BlackenedCutin);
                        if(row.CharacterId=="kingin")
                        {
                            row.GoldTwin=SpriteField("金角",row.GoldTwin);
                            row.SilverTwin=SpriteField("银角",row.SilverTwin);
                        }
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            int ready=rows.Count(r=>r.Normal!=null&&available.Any(c=>c.CharacterId==r.CharacterId));
            EditorGUILayout.LabelField("登録可能 "+ready+" / "+rows.Count,EditorStyles.boldLabel);
            using(new EditorGUI.DisabledScope(ready==0||EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("確認して衣装を登録",GUILayout.Height(34)))Register(available);
            if(!string.IsNullOrEmpty(message))EditorGUILayout.HelpBox(message,MessageType.Info);
        }

        private static Sprite SpriteField(string name,Sprite value)=>(Sprite)EditorGUILayout.ObjectField(name,value,typeof(Sprite),false);

        /// <summary>SpriteまたはSpriteインポート済みTextureの全サブSpriteを候補へ追加。</summary>
        private void AddSelection()
        {
            var available=characters!=null?characters.GetOrderedCharacters():new List<CharacterData>();
            var sprites=new List<Sprite>();
            int ignored=0;
            foreach(var asset in Selection.objects)
            {
                if(asset is Sprite sprite) sprites.Add(sprite);
                else if(asset is Texture2D)
                {
                    var sub=AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(asset)).OfType<Sprite>().ToArray();
                    sprites.AddRange(sub);
                    if(sub.Length==0)ignored++;
                }
                else ignored++;
            }
            int before=rows.Count;
            foreach(var sprite in sprites.Distinct())
            {
                if(rows.Any(r=>r.Normal==sprite))continue;
                // 表示名が含まれる場合、またはIDがファイル名の区切りトークンと一致した場合だけ候補を補完。
                string name=sprite.name;
                var tokens=System.Text.RegularExpressions.Regex.Split(name,"[^A-Za-z0-9]+");
                var matches=available.Where(c=>(!string.IsNullOrEmpty(c.DisplayName)&&c.DisplayName.Length>=2&&name.IndexOf(c.DisplayName,StringComparison.OrdinalIgnoreCase)>=0)||
                    tokens.Any(t=>string.Equals(t,c.CharacterId,StringComparison.OrdinalIgnoreCase))).ToArray();
                rows.Add(new Entry{Normal=sprite,DisplayName=name,CharacterId=matches.Length==1?matches[0].CharacterId:""});
            }
            message=(rows.Count-before)+"件追加。未対応 "+ignored+"件。Texture TypeがSpriteか確認し、各行のキャラを確認してください。";
        }

        private void Register(List<CharacterData> available)
        {
            if(!EditorUtility.DisplayDialog("衣装登録","対象キャラと通常Spriteが指定された行だけを登録します。既存の衣装は上書きしません。","登録","キャンセル"))return;
            var catalog=Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
            if(catalog==null)
            {
                EnsureFolder("Assets/Resources/Customization");catalog=ScriptableObject.CreateInstance<CustomizationCatalog>();
                AssetDatabase.CreateAsset(catalog,CatalogPath);
            }
            EnsureFolder(Folder+"/Appearances");EnsureFolder(Folder+"/Items");
            var items=new List<CustomizationItemData>(catalog.Items??Array.Empty<CustomizationItemData>());
            var all=AssetDatabase.FindAssets("t:CustomizationItemData")
                .Select(g=>AssetDatabase.LoadAssetAtPath<CustomizationItemData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(x=>x!=null).Concat(items.Where(x=>x!=null)).Distinct().ToList();
            int added=0,skipped=0;
            Undo.RecordObject(catalog,"Register Costume Icons");
            foreach(var row in rows)
            {
                var character=available.Find(c=>c.CharacterId==row.CharacterId);
                if(character==null||row.Normal==null||!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(row.Normal,out string guid,out long localId)||string.IsNullOrEmpty(guid))
                {skipped++;continue;}
                string id="costume.sprite."+guid+"."+localId+"."+character.CharacterId;
                // 旧方式で登録した同じ通常アイコンの衣装も重複登録しない。
                var known=all.Where(x=>x.Id==id||(x.Category==CustomizationCategory.Costume&&x.Appearance!=null&&
                    x.Appearance.CharacterId==character.CharacterId&&x.Appearance.NormalIcon==row.Normal)).ToArray();
                if(known.Length>1){skipped++;Debug.LogWarning("衣装の重複候補: "+id);continue;}
                var item=known.FirstOrDefault();
                if(item!=null&&(string.IsNullOrWhiteSpace(item.Id)||item.Category!=CustomizationCategory.Costume||item.Appearance==null||item.Appearance.CharacterId!=character.CharacterId||item.Appearance.NormalIcon!=row.Normal||
                    items.Any(x=>x!=null&&x!=item&&x.Id==item.Id)))
                {skipped++;Debug.LogWarning("衣装ID競合: "+id);continue;}
                if(item==null)
                {
                    string safe=string.Concat(id.Select(c=>char.IsLetterOrDigit(c)||c=='.'||c=='_'||c=='-'?c:'_'));
                    var appearance=character.Appearance!=null?Instantiate(character.Appearance):ScriptableObject.CreateInstance<CharacterAppearanceData>();
                    appearance.name=safe;appearance.hideFlags=HideFlags.None;appearance.CharacterId=character.CharacterId;
                    // 通常キャラのカラー・SE・黒化色は引き継ぎ、差分素材は衣装用だけを登録。
                    appearance.NormalIcon=row.Normal;appearance.HappyIcon=row.Happy;appearance.SadIcon=row.Sad;appearance.CutinPortrait=row.Cutin;
                    appearance.BlackenedIcon=row.Blackened;appearance.BlackenedCutinPortrait=row.BlackenedCutin;
                    if(!useOriginalCrop){appearance.IconScale=1;appearance.IconOffset=Vector2.zero;}
                    AssetDatabase.CreateAsset(appearance,AssetDatabase.GenerateUniqueAssetPath(Folder+"/Appearances/"+safe+".asset"));
                    item=ScriptableObject.CreateInstance<CustomizationItemData>();item.Id=id;item.Category=CustomizationCategory.Costume;
                    item.DisplayName=string.IsNullOrWhiteSpace(row.DisplayName)?row.Normal.name:row.DisplayName.Trim();
                    item.Theme=theme??"";item.Rarity=rarity;item.InitiallyOwned=initiallyOwned;item.GachaEligible=gacha;item.TicketEligible=ticket;
                    item.Appearance=appearance;item.Preview=row.Normal;item.RelatedCharacterId=character.CharacterId;
                    item.TintCostumeWhenBlackened=tintBlackened;
                    if(character.CharacterId=="kingin"){item.GoldTwinIcon=row.GoldTwin;item.SilverTwinIcon=row.SilverTwin;}
                    item.AcquisitionHint=initiallyOwned?"初期所持":gacha&&ticket?"ガチャ・選択権":gacha?"ガチャ":ticket?"選択権":"実績・その他";
                    AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(Folder+"/Items/"+safe+".asset"));
                    all.Add(item);
                }
                if(items.Contains(item)){skipped++;continue;}
                items.Add(item);added++;
            }
            catalog.Items=items.ToArray();EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
            message="衣装 "+added+"件を追加 / "+skipped+"件は登録済み・未設定・競合でスキップ。";
            Debug.Log(message,catalog);Selection.activeObject=catalog;
        }

        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            int slash=path.LastIndexOf('/');
            EnsureFolder(path.Substring(0,slash));AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
        }

        [MenuItem(Menu+"2. Test Costume Logic (No Save)")]
        public static void Test()=>Framework.Customization.CostumeSelfTest.Run();
    }
}
#endif
