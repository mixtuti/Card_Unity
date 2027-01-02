#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Framework.Customization;
using UnityEditor;
using UnityEngine;
namespace Game.EditorTools
{
    /// <summary>特別配布称号の登録と署名コード発行。秘密鍵はAssets外に保存する。</summary>
    public sealed class SpecialTitleEditor : EditorWindow
    {
        private int selected;
        private string privatePath = "";
        private string issued = "";
        [MenuItem("Tools/Card Games/Customization Setup/Developer/Special Title Codes")]
        private static void Open() => GetWindow<SpecialTitleEditor>("特別配布称号");
        private static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash=path.LastIndexOf('/'); Ensure(path.Substring(0,slash)); AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
        }
        private static void Generate()
        {
            var catalog=CustomizationService.Catalog;
            if(catalog==null) throw new InvalidOperationException("カタログを先に作成してください。");
            string[] names={"鹿人店の設計者","神獣たちの絵師","鹿人店の音楽家","世界を彩る者","バグを追う神獣","鹿人店の開拓者","神獣たちの支援者","招かれし神獣","鹿人店の古参","語り継がれる名"};
            const string folder="Assets/Data/Customization/SpecialTitles"; Ensure(folder);
            var items=new List<CustomizationItemData>(catalog.Items??Array.Empty<CustomizationItemData>());
            for(int i=0;i<names.Length;i++)
            {
                string id="title.special."+(i+1).ToString("D2");
                if(items.Any(x=>x!=null&&x.Id==id)) continue;
                var item=AssetDatabase.LoadAssetAtPath<CustomizationItemData>(folder+"/"+id+".asset");
                if(item==null)
                {
                    item=CreateInstance<CustomizationItemData>(); item.Id=id; item.DisplayName=names[i]; item.Theme="特別";
                    item.Category=CustomizationCategory.Title; item.Rarity=CustomizationRarity.Legendary;
                    item.AcquisitionHint="特別配布"; item.TitleColor=new Color32(235,205,145,255);
                    AssetDatabase.CreateAsset(item,folder+"/"+id+".asset");
                }
                items.Add(item);
            }
            Undo.RecordObject(catalog,"Special titles"); catalog.Items=items.ToArray(); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("秘密鍵はプロジェクト外に保管し、配布しないでください。コードはローカル用で、他のセーブへの転用を防げません。",MessageType.Warning);
            try
            {
                if(GUILayout.Button("特別配布称号を登録")) Generate();
                var key=Resources.Load<SpecialTitleKey>(SpecialTitleCodes.KeyPath);
                if(key==null && GUILayout.Button("署名鍵を新規作成")) CreateKey();
                if(GUILayout.Button("秘密鍵ファイルを選択")) privatePath=EditorUtility.OpenFilePanel("秘密鍵を選択","","xml");
                EditorGUILayout.LabelField("秘密鍵",string.IsNullOrEmpty(privatePath)?"未選択":Path.GetFileName(privatePath));
                var items=(CustomizationService.Catalog?.Items??Array.Empty<CustomizationItemData>()).Where(SpecialTitleCodes.IsSpecial).ToArray();
                if(items.Length==0) return;
                selected=EditorGUILayout.Popup("称号",Mathf.Clamp(selected,0,items.Length-1),items.Select(x=>x.DisplayName).ToArray());
                if(GUILayout.Button("配布コードを発行")) Issue(items[selected]);
                if(GUILayout.Button("ローカルセーブへ直接付与")) { if(EditorUtility.DisplayDialog("付与",items[selected].DisplayName,"付与","取消")) Debug.Log(CustomizationService.TryGrant(items[selected].Id)); }
                EditorGUILayout.TextArea(issued,GUILayout.MinHeight(90));
                if(GUILayout.Button("コードをコピー")) EditorGUIUtility.systemCopyBuffer=issued;
            }
            catch(Exception e) { EditorGUILayout.HelpBox(e.Message,MessageType.Error); }
        }
        private void CreateKey()
        {
            if(Resources.Load<SpecialTitleKey>(SpecialTitleCodes.KeyPath)!=null) return;
            string path=EditorUtility.SaveFilePanel("秘密鍵をプロジェクト外に保存","","special-title-private","xml");
            if(string.IsNullOrEmpty(path)) return;
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if(Path.GetFullPath(path).StartsWith(root,StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("プロジェクト外を指定してください。");
            using(var rsa=RSA.Create())
            {
                rsa.KeySize=2048;
                using(var stream=new FileStream(path,FileMode.CreateNew)) using(var writer=new StreamWriter(stream)) writer.Write(rsa.ToXmlString(true));
                var p=rsa.ExportParameters(false); var key=CreateInstance<SpecialTitleKey>();
                key.Modulus=Convert.ToBase64String(p.Modulus); key.Exponent=Convert.ToBase64String(p.Exponent);
                Ensure("Assets/Resources/Customization"); AssetDatabase.CreateAsset(key,"Assets/Resources/Customization/SpecialTitleKey.asset"); AssetDatabase.SaveAssets();
                privatePath=path;
            }
        }
        private void Issue(CustomizationItemData item)
        {
            var key=Resources.Load<SpecialTitleKey>(SpecialTitleCodes.KeyPath);
            if(key==null || !File.Exists(privatePath)) throw new InvalidOperationException("公開鍵と秘密鍵を用意してください。");
            using(var rsa=RSA.Create())
            {
                rsa.FromXmlString(File.ReadAllText(privatePath));
                var payload=Encoding.UTF8.GetBytes("LD1|"+item.Id+"|"+Guid.NewGuid().ToString("N"));
                var code="LD1."+Convert.ToBase64String(payload)+"."+Convert.ToBase64String(rsa.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
                if(!SpecialTitleCodes.TryVerify(code,key,out var id)||id!=item.Id) throw new InvalidOperationException("公開鍵と秘密鍵が一致しません。");
                issued=code;
            }
        }
    }
}
#endif
