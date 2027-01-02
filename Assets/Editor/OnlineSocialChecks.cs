using System;
using Framework.Achievements;
using Framework.Network.Integrations.Mirror;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通信戦績・報酬の二重保存とスタンプID検証を確認する。実際のES3は変更しない。</summary>
    public static class OnlineSocialChecks
    {
        [MenuItem("Tools/Card Games/Online/7. Test Social Records (No Save)")]
        public static void Run()
        {
            OnlineFriendSelfTest.Run();
            if(!FriendNetworkManager.ValidStampId("stamp.test")||FriendNetworkManager.ValidStampId("")||
                FriendNetworkManager.ValidStampId("bad\ntext")||FriendNetworkManager.ValidStampId(new string('x',257)))
                throw new InvalidOperationException("Online Social Check: FAIL / スタンプID検証");
            Debug.Log("Online Social Check: PASS (No Save)");
        }
    }
}
