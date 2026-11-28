using ProjectJ.Core.Tutorial;

namespace ProjectJ.UI
{
    /// <summary>Every 튜토리얼 line in one place (one short line each).</summary>
    internal static class TutorialText
    {
        public const string Skip = "건너뛰기\n<size=14>Backspace</size>";
        public const string Next = "확인";

        public static string Step(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return "조이스틱(WASD)으로 움직여 보세요";
                case TutorialStep.Hunt: return "마을 밖 사냥터에서 공격(Space)해 몬스터 1마리를 처치하세요";
                case TutorialStep.AutoCombat: return "자동 버튼으로 AUTO · 평타 · OFF를 바꿔 보세요";
                case TutorialStep.Skill: return "스킬 버튼(1~5)을 한 번 써 보세요";
                case TutorialStep.Potion: return "HP 물약 버튼으로 회복합니다 · 자동 물약은 설정 ▸ 전투";
                case TutorialStep.Equip: return "가방을 열어 더 좋은 장비를 장착하세요";
                case TutorialStep.Quest: return "과제 탭이나 퀘스트 창의 메인 줄로 자동 이동하세요";
                case TutorialStep.Wrap: return "귀환(왼쪽 아래)으로 마을에 가면 NPC가 있고, 나머지는 메뉴 ≡에 있습니다";
                default: return "";
            }
        }

        public static string Hint(TutorialHint hint)
        {
            switch (hint)
            {
                case TutorialHint.Enhance: return "강화 주문서가 생겼습니다 · 메뉴 ▸ 강화에서 장비를 강화하세요";
                case TutorialHint.SkillBook: return "새 스킬은 스킬서가 필요합니다 · 마을의 스킬서 상인에게 가세요";
                case TutorialHint.Raid: return "레이드에 입장할 수 있습니다 · 메뉴 ▸ 레이드";
                case TutorialHint.Pvp: return "PvP 가능 지역입니다 · 다른 플레이어가 공격할 수 있습니다";
                case TutorialHint.PetDungeon: return "펫 던전이 열렸습니다 · 메뉴 ▸ 펫 던전";
                default: return "";
            }
        }
    }
}
