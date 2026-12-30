using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UtilityTools.Ui;

namespace UtilityTools.Tests
{
    public class UiToolTests
    {
        private static readonly Vector2 Design = new Vector2(1080f, 1920f);
        private GameObject m_Screen;

        [SetUp]
        public void SetUp()
        {
            m_Screen = new GameObject("Screen", typeof(Canvas), typeof(CanvasScaler));
            var scaler = m_Screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Design;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Screen);

        private static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var box = new GameObject(name, typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(parent, false);
            (box.sizeDelta, box.anchoredPosition) = (new Vector2(w, h), new Vector2(x, y));
            return box;
        }

        private List<string> Check(Vector2 size)
        {
            int parts = 0;
            return UiCheck.Measure(m_Screen, size, out _, ref parts);
        }

        [Test]
        public void WhatIsInTheMiddle_OrFarFromIt_IsFine()
        {
            var panel = Box("Panel", m_Screen.transform, 0, 0, 800, 600);
            Box("Icon", panel, 0, 0, 200, 200);
            Box("Badge", m_Screen.transform, -400, 700, 90, 90);
            CollectionAssert.IsEmpty(Check(Design));
        }

        [Test]
        public void ALittleOff_IsFound_WithHowMuchAndWhere()
        {
            var panel = Box("Panel", m_Screen.transform, 0, 0, 800, 600);
            Box("Icon", panel, 14, 0, 200, 200);
            var other = Box("Pill", m_Screen.transform, 0, -600, 400, 100);
            Box("Coin", other, 0, 6, 60, 60);
            var found = Check(Design);
            Assert.AreEqual(2, found.Count, string.Join("\n", found));
            StringAssert.Contains("Icon\": 14 px too far right in \"Panel\"", found[0]);
            StringAssert.Contains("Coin\": 6 px too high in \"Pill\"", found[1]);
        }

        [Test]
        public void IconAndTextAreOnePiece()
        {
            var pill = Box("Pill", m_Screen.transform, 0, 0, 400, 100);
            Box("Coin", pill, -90, 0, 60, 60);
            Box("Number", pill, 40, 0, 180, 60); // together from -120 to 130: 5 off, and centred as one piece
            Assert.AreEqual(1, Check(Design).Count, "5 px of 400 is seen");
            pill.Find("Number").GetComponent<RectTransform>().anchoredPosition = new Vector2(30, 0);
            CollectionAssert.IsEmpty(Check(Design));
            pill.Find("Coin").GetComponent<RectTransform>().anchoredPosition = new Vector2(-90, 8);
            Assert.IsTrue(Check(Design).Any(p => p.Contains("Number\" is 8 px lower than \"Coin\"")));
        }

        [Test]
        public void ATextIsMeasuredByItsLetters_NotItsBox()
        {
            var button = Box("Button", m_Screen.transform, 0, 0, 500, 160);
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(button, false);
            (text.text, text.fontSize, text.alignment, text.font) = ("OPEN", 60, TextAnchor.MiddleCenter, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            text.rectTransform.sizeDelta = new Vector2(500, 160);
            CollectionAssert.IsEmpty(Check(Design));
            text.alignment = TextAnchor.UpperCenter;
            text.rectTransform.sizeDelta = new Vector2(500, 100);
            Assert.IsTrue(Check(Design).Any(p => p.Contains("too high in \"Button\"")), "its box is in the middle, its letters are not");
        }

        [Test]
        public void ATabletCutsWhatThePhoneShows()
        {
            var button = Box("Claim", m_Screen.transform, 0, -700, 400, 140);
            button.gameObject.AddComponent<Button>();
            CollectionAssert.IsEmpty(Check(Design));
            Vector2 tablet = UiCheck.CanvasSize(new Vector2(1536, 2048), Design, CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f);
            Assert.AreEqual(1440f, tablet.y, 0.1f);
            StringAssert.Contains("leaves the screen at the foot", Check(tablet).Single());
        }

        [Test]
        public void ACanvasSavedInAScene_IsNotMovedAside()
        {
            // Unity saves a screen's canvas with its pivot in the corner and puts it right only while the canvas is drawn.
            m_Screen.GetComponent<Canvas>().enabled = false;
            var whole = m_Screen.GetComponent<RectTransform>();
            (whole.pivot, whole.anchorMin, whole.anchorMax, whole.sizeDelta) = (Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            var button = Box("Claim", m_Screen.transform, -100, 0, 400, 140);
            button.gameObject.AddComponent<Button>();
            CollectionAssert.IsEmpty(Check(Design));
            Assert.AreEqual(Vector2.zero, whole.pivot, "only the copy is changed");
        }

        [Test]
        public void AClosedPopupIsOpenedOnTheCopy_AndNothingIsNeverOk()
        {
            var popup = Box("Popup", m_Screen.transform, 0, 0, 800, 600);
            popup.localScale = Vector3.zero;
            Box("Icon", popup, 14, 0, 200, 200);
            Box("Other", popup, 300, 200, 60, 60);
            popup.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            Assert.IsTrue(Check(Design).Any(p => p.Contains("Icon\": 14 px too far right")));
            Assert.AreEqual(Vector3.zero, popup.localScale, "only the copy is opened");

            Object.DestroyImmediate(popup.gameObject);
            int parts = 0;
            UiCheck.Measure(m_Screen, Design, out int seen, ref parts);
            Assert.AreEqual(0, seen);
        }

        [Test]
        public void ASoftShadowDoesNotCount()
        {
            var picture = new Texture2D(100, 100, TextureFormat.RGBA32, false);
            picture.SetPixels32(Enumerable.Range(0, 10000).Select(i => new Color32(255, 200, 0, (byte)(i / 100 >= 20 ? 255 : 60))).ToArray()); // the lowest fifth is shadow
            picture.Apply();
            var sprite = Sprite.Create(picture, new Rect(0, 0, 100, 100), Vector2.one / 2f);
            Rect solid = UiCheck.SolidOf(sprite);
            Assert.AreEqual(0.2f, solid.y, 0.02f);
            Assert.AreEqual(0.8f, solid.height, 0.02f);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(picture);
        }

        [Test]
        public void TheProjectIsLeftAsItWas()
        {
            Box("Panel", m_Screen.transform, 0, 0, 800, 600);
            int before = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Check(Design);
            Assert.AreEqual(before, Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.IsTrue(m_Screen.GetComponent<CanvasScaler>().enabled);
        }

        [Test]
        public void Marks_CheckThemselves() => StringAssert.StartsWith("ok", UiMarkChecks.SelfTest());

        [Test]
        public void Send_LeavesTheNoteTheAgentWaitsFor()
        {
            const string sent = "Logs/Marks/unity.sent", waiting = "Logs/Marks/unity.waiting";
            if (File.Exists(waiting)) Assert.Ignore("an agent is waiting in this project now");
            Assert.IsFalse(UiMarkSend.Send());
            File.WriteAllText(waiting, "1");
            Assert.IsTrue(UiMarkSend.Send());
            StringAssert.Contains("\"time\"", File.ReadAllText(sent));
            File.Delete(waiting);
            File.Delete(sent);
        }
    }
}
