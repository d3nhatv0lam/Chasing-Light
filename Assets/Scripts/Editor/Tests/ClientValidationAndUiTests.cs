using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ChasingLight.Tests
{
    [TestFixture]
    public class ClientValidationAndUiTests
    {
        private readonly List<GameObject> _createdObjects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _createdObjects)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
            _createdObjects.Clear();
        }

        private UIStarRating CreateStarRating(out Image[] icons, Color activeColor, Color inactiveColor)
        {
            var root = new GameObject("TestUIStarRating");
            _createdObjects.Add(root);

            var rating = root.AddComponent<UIStarRating>();
            icons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var child = new GameObject($"Star_{i}");
                child.transform.SetParent(root.transform);
                icons[i] = child.AddComponent<Image>();
            }

            var so = new SerializedObject(rating);
            var iconsProp = so.FindProperty("starIcons");
            iconsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
                iconsProp.GetArrayElementAtIndex(i).objectReferenceValue = icons[i];

            so.FindProperty("starActiveColor").colorValue = activeColor;
            so.FindProperty("starInactiveColor").colorValue = inactiveColor;
            so.ApplyModifiedPropertiesWithoutUndo();

            return rating;
        }

        [Test]
        public void AuthApiClient_NullConfig_FailsWithoutNetwork()
        {
            ApiResult<AuthResponse> signInRes = null;
            var r1 = AuthApiClient.SignIn(null, "a@b.com", "123456", res => signInRes = res);
            while (r1.MoveNext()) { }
            Assert.IsNotNull(signInRes);
            Assert.IsFalse(signInRes.IsSuccess);

            ApiResult<AuthResponse> signUpRes = null;
            var r2 = AuthApiClient.SignUp(null, "a@b.com", "123456", res => signUpRes = res);
            while (r2.MoveNext()) { }
            Assert.IsNotNull(signUpRes);
            Assert.IsFalse(signUpRes.IsSuccess);

            ApiResult<string> forgotRes = null;
            var r3 = AuthApiClient.ForgotPassword(null, "a@b.com", res => forgotRes = res);
            while (r3.MoveNext()) { }
            Assert.IsNotNull(forgotRes);
            Assert.IsFalse(forgotRes.IsSuccess);

            ApiResult<VerifyRecoveryOtpResponse> otpRes = null;
            var r4 = AuthApiClient.VerifyRecoveryOtp(null, "a@b.com", "12345678", res => otpRes = res);
            while (r4.MoveNext()) { }
            Assert.IsNotNull(otpRes);
            Assert.IsFalse(otpRes.IsSuccess);
        }

        [Test]
        public void RecordApiClient_NullConfigOrNullRequest_FailsWithoutNetwork()
        {
            var config = ScriptableObject.CreateInstance<AuthConfig>();
            try
            {
                ApiResult<CompleteStageResponse> completeRes = null;
                var r1 = RecordApiClient.CompleteStage(config, "jwt", null, res => completeRes = res);
                while (r1.MoveNext()) { }
                Assert.IsNotNull(completeRes);
                Assert.IsFalse(completeRes.IsSuccess);

                ApiResult<SyncRecordsResponse> syncRes = null;
                var r2 = RecordApiClient.SyncRecords(config, "jwt", null, res => syncRes = res);
                while (r2.MoveNext()) { }
                Assert.IsNotNull(syncRes);
                Assert.IsFalse(syncRes.IsSuccess);

                ApiResult<UserRecordsSummaryResponse> getRes = null;
                var r3 = RecordApiClient.GetMyRecords(null, "jwt", res => getRes = res);
                while (r3.MoveNext()) { }
                Assert.IsNotNull(getRes);
                Assert.IsFalse(getRes.IsSuccess);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void UIStarRating_SetStarsInstant_SetsCorrectActiveAndInactiveColors()
        {
            Color active = Color.yellow;
            Color inactive = Color.gray;
            var rating = CreateStarRating(out var icons, active, inactive);

            rating.SetStarsInstant(2);

            Assert.AreEqual(active, icons[0].color);
            Assert.AreEqual(active, icons[1].color);
            Assert.AreEqual(inactive, icons[2].color);
            Assert.AreEqual(Vector3.one, icons[0].transform.localScale);
        }

        [Test]
        public void UIStarRating_ZeroAndOverflowStars_HandleBoundariesSafely()
        {
            Color active = Color.white;
            Color inactive = Color.black;
            var rating = CreateStarRating(out var icons, active, inactive);

            rating.SetStarsInstant(0);
            Assert.AreEqual(inactive, icons[0].color);
            Assert.AreEqual(inactive, icons[1].color);
            Assert.AreEqual(inactive, icons[2].color);

            rating.SetStarsInstant(5);
            Assert.AreEqual(active, icons[0].color);
            Assert.AreEqual(active, icons[1].color);
            Assert.AreEqual(active, icons[2].color);
        }

        [Test]
        public void GameRules_FormatStarMilestones_SortsTimedConditionsAndHandlesFallbacks()
        {
            var standard = new List<StateStar>
            {
                new StateStar(false, 0),
                new StateStar(true, 420),
                new StateStar(true, 180)
            };
            CollectionAssert.AreEqual(
                new[] { "Clear", "Within 07:00", "Within 03:00" },
                GameRules.FormatStarMilestones(standard));

            var reversed = new List<StateStar>
            {
                new StateStar(false, 0),
                new StateStar(true, 180),
                new StateStar(true, 420)
            };
            CollectionAssert.AreEqual(
                new[] { "Clear", "Within 07:00", "Within 03:00" },
                GameRules.FormatStarMilestones(reversed));

            var partial = new List<StateStar>
            {
                new StateStar(false, 0),
                new StateStar(true, 95)
            };
            CollectionAssert.AreEqual(
                new[] { "Clear", "Within 01:35", string.Empty },
                GameRules.FormatStarMilestones(partial));

            CollectionAssert.AreEqual(
                new[] { "Clear", string.Empty, string.Empty },
                GameRules.FormatStarMilestones(null));
        }

        [Test]
        public void StageModalsView_ShowVictory_UpdatesMilestoneLabelsColorsAndNullFallback()
        {
            var root = new GameObject("TestStageModalsView");
            _createdObjects.Add(root);

            var overlay = new GameObject("Overlay");
            overlay.transform.SetParent(root.transform);

            var txtTimeGo = new GameObject("TxtTime");
            txtTimeGo.transform.SetParent(root.transform);
            var txtTime = txtTimeGo.AddComponent<TextMeshProUGUI>();

            var txtStepsGo = new GameObject("TxtSteps");
            txtStepsGo.transform.SetParent(root.transform);
            var txtSteps = txtStepsGo.AddComponent<TextMeshProUGUI>();

            var btnNextGo = new GameObject("BtnNext");
            btnNextGo.transform.SetParent(root.transform);
            var btnNext = btnNextGo.AddComponent<Button>();

            var milestonesContainer = new GameObject("StarMilestonesContainer");
            milestonesContainer.transform.SetParent(root.transform);

            var slotRoots = new GameObject[3];
            var slotLabels = new TextMeshProUGUI[3];
            var slotIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                slotRoots[i] = new GameObject($"Milestone_{i + 1}");
                slotRoots[i].transform.SetParent(milestonesContainer.transform);

                var labelGo = new GameObject("Txt_Milestone");
                labelGo.transform.SetParent(slotRoots[i].transform);
                slotLabels[i] = labelGo.AddComponent<TextMeshProUGUI>();

                var iconGo = new GameObject("Icon_Star");
                iconGo.transform.SetParent(slotRoots[i].transform);
                slotIcons[i] = iconGo.AddComponent<Image>();
            }

            var modalsView = root.AddComponent<StageModalsView>();
            Color activeColor = Color.yellow;
            Color inactiveStarColor = Color.gray;
            Color inactiveTextColor = Color.cyan;

            var so = new SerializedObject(modalsView);
            so.FindProperty("overlayDim").objectReferenceValue = overlay;
            so.FindProperty("txtVictoryTime").objectReferenceValue = txtTime;
            so.FindProperty("txtVictorySteps").objectReferenceValue = txtSteps;
            so.FindProperty("btnNextStage").objectReferenceValue = btnNext;
            so.FindProperty("starActiveColor").colorValue = activeColor;
            so.FindProperty("starInactiveColor").colorValue = inactiveStarColor;
            so.FindProperty("milestoneInactiveTextColor").colorValue = inactiveTextColor;
            so.FindProperty("starMilestonesContainer").objectReferenceValue = milestonesContainer;

            var slotsProp = so.FindProperty("starMilestoneSlots");
            slotsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                var slotProp = slotsProp.GetArrayElementAtIndex(i);
                slotProp.FindPropertyRelative("root").objectReferenceValue = slotRoots[i];
                slotProp.FindPropertyRelative("label").objectReferenceValue = slotLabels[i];
                var iconsProp = slotProp.FindPropertyRelative("starIcons");
                iconsProp.arraySize = 1;
                iconsProp.GetArrayElementAtIndex(0).objectReferenceValue = slotIcons[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var conditions = new List<StateStar>
            {
                new StateStar(false, 0),
                new StateStar(true, 420),
                new StateStar(true, 180)
            };

            modalsView.ShowVictory(2, 14, 215, null, Difficulty.Easy, conditions);

            Assert.IsTrue(milestonesContainer.activeSelf);
            Assert.AreEqual("03:35", txtTime.text);
            Assert.AreEqual("14", txtSteps.text);
            Assert.AreEqual("Clear", slotLabels[0].text);
            Assert.AreEqual("Within 07:00", slotLabels[1].text);
            Assert.AreEqual("Within 03:00", slotLabels[2].text);

            Assert.AreEqual(activeColor, slotLabels[0].color);
            Assert.AreEqual(activeColor, slotLabels[1].color);
            Assert.AreEqual(inactiveTextColor, slotLabels[2].color);
            Assert.AreEqual(activeColor, slotIcons[0].color);
            Assert.AreEqual(activeColor, slotIcons[1].color);
            Assert.AreEqual(inactiveStarColor, slotIcons[2].color);

            modalsView.ShowVictory(1, 5, 10, null, Difficulty.Easy, null);
            Assert.IsFalse(milestonesContainer.activeSelf);
        }
    }
}
