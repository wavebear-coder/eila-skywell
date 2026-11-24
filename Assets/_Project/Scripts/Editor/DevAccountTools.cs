using ProjectJ.Core.Account;
using ProjectJ.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectJ.EditorTools
{
    /// <summary>
    /// 개발자 전용 계정 도구 (no in-game button): restores characters in 삭제 대기 on this machine's offline saves
    /// (persistentDataPath/servers). Phase 7 moves this to a server-side GM tool.
    /// </summary>
    public static class DevAccountTools
    {
        [MenuItem("ProjectJ/개발자: 삭제 대기 캐릭터 복구", priority = 60)]
        public static void RestorePendingFromMenu()
        {
            int restored = RestoreAllPending(new AccountService());
            EditorUtility.DisplayDialog("삭제 대기 캐릭터 복구", restored > 0 ? $"{restored}명을 복구했습니다." : "삭제 대기 중인 캐릭터가 없습니다.", "확인");
        }

        /// <summary>Restores every character waiting for deletion on every server. Returns how many.</summary>
        public static int RestoreAllPending(AccountService service)
        {
            int restored = 0;
            foreach (var server in GameServers.All)
            {
                var account = service.LoadAccount(server.Id);
                foreach (var c in account.Characters.ToArray())
                {
                    if (!c.PendingDelete || !service.RestoreCharacter(server.Id, c.Id)) continue;
                    restored++;
                    Debug.Log($"[ProjectJ] 복구: {server.Name} · {c.Name} (Lv.{c.Level})");
                }
            }
            return restored;
        }
    }
}
