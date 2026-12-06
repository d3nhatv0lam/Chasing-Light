using System.Collections.Generic;
using NUnit.Framework;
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
    }
}
