using System;
using ProjectJ.Core.Tutorial;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>튜토리얼 state of the playing character; the HUD shows the guide and reports what the player did.</summary>
    public sealed partial class PrototypeBootstrap
    {
        [Tooltip("첫 접속 안내 (끄면 HUD에 표시하지 않음)")]
        public bool TutorialEnabled = true;

        public TutorialState Tutorial => SaveState.Tutorial ?? (SaveState.Tutorial = new TutorialState());

        /// <summary>퀘스트 자동 이동 was used successfully.</summary>
        public event Action QuestTravelUsed;

        /// <summary>퀘스트 자동 이동 (<see cref="MoveToQuest"/>); false with a reason when there is nowhere to go.</summary>
        public bool TravelToQuest(out string message)
        {
            bool ok = MoveToQuest(out message);
            if (ok) QuestTravelUsed?.Invoke();
            return ok;
        }
    }
}
