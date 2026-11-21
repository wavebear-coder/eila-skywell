using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using ProjectJ.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>Item icons, item description text and the 0.7 s hold-to-describe gesture.</summary>
    public class ItemTooltipTests
    {
        private GameObject _canvasGo;

        [SetUp]
        public void SetUp()
        {
            _canvasGo = new GameObject("TestCanvas", typeof(Canvas));
            _canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown()
        {
            TooltipView.Hide();
            Object.Destroy(_canvasGo);
        }

        private (LongPressTooltip hold, Button button, int[] clicks) MakeCell(string text)
        {
            var go = new GameObject("Cell", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_canvasGo.transform, false);
            var clicks = new int[1];
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(() => clicks[0]++);
            var hold = LongPressTooltip.Attach(go, () => text);
            return (hold, button, clicks);
        }

        private static PointerEventData Pointer() => new PointerEventData(EventSystem.current) { position = new Vector2(400f, 300f) };

        private static void Click(Button b)
        {
            // Same path the EventSystem uses: disabled components don't receive the event.
            ExecuteEvents.Execute(b.gameObject, Pointer(), ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator Hold_ShowsDescriptionAfter0_7Seconds_StaysAfterRelease_ClosesOnNextTap()
        {
            Assert.AreEqual(0.7f, LongPressTooltip.HoldSeconds, 1e-6);
            var (hold, _, _) = MakeCell("설명 테스트");
            hold.OnPointerDown(Pointer());
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(TooltipView.IsShowing, "not before 0.7 s");
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.IsTrue(TooltipView.IsShowing);
            Assert.AreEqual("설명 테스트", TooltipView.Text);
            hold.OnPointerUp(Pointer());
            yield return null;
            Assert.IsTrue(TooltipView.IsShowing, "lifting the finger keeps the description");
            Assert.IsNotNull(TooltipView.Blocker);
            ExecuteEvents.Execute(TooltipView.Blocker, Pointer(), ExecuteEvents.pointerDownHandler);
            Assert.IsFalse(TooltipView.IsShowing, "the next tap anywhere closes it");
        }

        [UnityTest]
        public IEnumerator ShortTap_StillClicks_ButAHoldDoesNot()
        {
            var (hold, button, clicks) = MakeCell("x");

            hold.OnPointerDown(Pointer());
            yield return null;
            hold.OnPointerUp(Pointer());
            Click(button);
            Assert.AreEqual(1, clicks[0], "a quick tap is a normal click");
            Assert.IsFalse(TooltipView.IsShowing);

            hold.OnPointerDown(Pointer());
            yield return new WaitForSecondsRealtime(LongPressTooltip.HoldSeconds + 0.15f);
            Assert.IsTrue(TooltipView.IsShowing);
            hold.OnPointerUp(Pointer());
            Click(button);
            Assert.AreEqual(1, clicks[0], "releasing a hold doesn't use / select the item");
            yield return null;
            yield return null;
            Assert.IsTrue(button.enabled, "button works again on the next tap");
            Click(button);
            Assert.AreEqual(2, clicks[0]);
        }

        [UnityTest]
        public IEnumerator DraggingAway_CancelsTheHold()
        {
            var (hold, _, _) = MakeCell("x");
            hold.OnPointerDown(Pointer());
            var drag = Pointer();
            drag.position += new Vector2(0f, LongPressTooltip.MoveTolerance + 20f);
            hold.OnDrag(drag);
            yield return new WaitForSecondsRealtime(LongPressTooltip.HoldSeconds + 0.15f);
            Assert.IsFalse(TooltipView.IsShowing, "scrolling a list must not pop descriptions");
        }

        [Test]
        public void EveryItemKind_HasAnIcon()
        {
            var textures = new HashSet<Texture>();
            foreach (ItemSlotType t in System.Enum.GetValues(typeof(ItemSlotType)))
            {
                var s = ItemIcons.Equipment(t);
                Assert.IsNotNull(s, t.ToString());
                textures.Add(s.texture);
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(ItemSlotType)).Length, textures.Count, "one distinct picture per equipment type");
            foreach (var def in ConsumableCatalog.All) Assert.IsNotNull(ItemIcons.Consumable(def), def.Id);
            Assert.AreNotSame(ItemIcons.Potion(ConsumableKind.HealHp), ItemIcons.Potion(ConsumableKind.Strength));
            Assert.IsNotNull(ItemIcons.SkillBook);
        }

        [Test]
        public void Descriptions_CoverConsumablesEquipmentAndSkillBooks()
        {
            var g3 = ConsumableCatalog.Find(ConsumableCatalog.BuffId(ConsumableKind.Defense, 3));
            string t3 = ItemTooltips.Consumable(g3);
            StringAssert.Contains(g3.Name, t3);
            StringAssert.Contains(g3.Describe(), t3);
            StringAssert.Contains("상점가", t3);
            StringAssert.Contains("레이드 보상", ItemTooltips.Consumable(ConsumableCatalog.Find(ConsumableCatalog.BuffId(ConsumableKind.Defense, 1))));

            var item = new ItemInstance
            {
                Uid = 1, TemplateId = "t", Name = "시험검", SlotType = ItemSlotType.Weapon, ItemLevel = 4, Grade = ItemGrade.Rare,
                MainStat = ItemStat.Attack, MainValue = 12f, Enhance = 2,
            };
            item.Options.Add(new ItemOption(ItemStat.Crit, 3f));
            string eq = ItemTooltips.Equipment(item);
            StringAssert.Contains("시험검", eq);
            StringAssert.Contains("무기", eq);
            StringAssert.Contains(ItemStats.Format(ItemStat.Crit, 3f), eq);
            Assert.IsNull(ItemTooltips.Equipment(null), "empty slot → no tooltip");

            var skill = ScriptableObject.CreateInstance<SkillData>();
            skill.DisplayName = "시험 베기";
            skill.UnlockLevel = 3;
            string book = ItemTooltips.SkillBook(skill, "검사");
            StringAssert.Contains("시험 베기", book);
            StringAssert.Contains("Lv.3", book);
            StringAssert.Contains(TownServices.SkillBookPrice(skill).ToString("N0"), book);
            Object.Destroy(skill);
        }
    }
}
