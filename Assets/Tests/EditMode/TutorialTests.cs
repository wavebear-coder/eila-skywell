using NUnit.Framework;
using ProjectJ.Core.Save;
using ProjectJ.Core.Tutorial;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    public class TutorialTests
    {
        [Test]
        public void Steps_AdvanceOnlyInOrder_UntilDone()
        {
            var state = new TutorialState();
            Assert.IsFalse(state.Active, "nothing before the first spawn");
            int changes = 0;
            state.Changed += () => changes++;
            Assert.IsTrue(state.Begin(true));
            Assert.IsFalse(state.Begin(false), "only once");

            Assert.IsFalse(state.Complete(TutorialStep.Hunt), "not the current step");
            for (var step = TutorialStep.Move; step < TutorialStep.Done; step++)
            {
                Assert.AreEqual(step, state.Current);
                Assert.IsTrue(state.Complete(step));
            }
            Assert.IsFalse(state.Active);
            Assert.IsFalse(state.Complete(TutorialStep.Done));
            Assert.AreEqual(1 + (int)TutorialStep.Done, changes);
        }

        [Test]
        public void Skip_ThenReplay_AndHintsShowOnce()
        {
            var state = new TutorialState();
            state.Begin(true);
            state.Skip();
            Assert.AreEqual(TutorialStep.Done, state.Current);
            Assert.IsFalse(state.HintSeen(TutorialHint.Raid), "skipping the steps keeps the tips");
            state.MarkHint(TutorialHint.Raid);
            Assert.IsTrue(state.HintSeen(TutorialHint.Raid));
            Assert.IsFalse(state.HintSeen(TutorialHint.Pvp));

            state.Replay();
            Assert.AreEqual(TutorialStep.Move, state.Current);
            Assert.IsFalse(state.HintSeen(TutorialHint.Raid));
        }

        [Test]
        public void ExistingCharacter_GetsNothing()
        {
            var state = JsonUtility.FromJson<SaveData>("{\"Version\":5}").Tutorial; // saved before the tutorial
            Assert.IsFalse(state.Started);
            state.Begin(false);
            Assert.IsFalse(state.Active);
            foreach (TutorialHint hint in System.Enum.GetValues(typeof(TutorialHint))) Assert.IsTrue(state.HintSeen(hint), $"{hint}");
        }

        [Test]
        public void SaveRoundTrip_KeepsStepAndHints()
        {
            var data = new SaveData();
            data.Tutorial.Begin(true);
            data.Tutorial.Complete(TutorialStep.Move);
            data.Tutorial.MarkHint(TutorialHint.Pvp);
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)).Tutorial;
            Assert.AreEqual(TutorialStep.Hunt, copy.Current);
            Assert.IsTrue(copy.Active && copy.HintSeen(TutorialHint.Pvp));
        }
    }
}
