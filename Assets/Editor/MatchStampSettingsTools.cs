using Framework.Customization;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>スタンプの共通設定を作成する。既存アセットは変更しない。</summary>
    public static class MatchStampSettingsTools
    {
        [MenuItem("Tools/Card Games/Customization Setup/8. Create or Select Stamp Settings")]
        private static void SelectSettings()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            const string folder="Assets/Resources/Customization";
            const string path=folder+"/MatchStampSettings.asset";
            var settings=Resources.Load<MatchStampSettings>(MatchStampSettings.ResourcePath);
            if(settings==null)
            {
                if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
                if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Resources","Customization");
                settings=ScriptableObject.CreateInstance<MatchStampSettings>();
                AssetDatabase.CreateAsset(settings,path);AssetDatabase.SaveAssets();
            }
            Selection.activeObject=settings;EditorGUIUtility.PingObject(settings);
        }
    }
}
