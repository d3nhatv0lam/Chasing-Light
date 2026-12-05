using System;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace ChasingLight.Tests
{
    [TestFixture]
    public class ProfileApiClientTests
    {
        private AuthConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<AuthConfig>();
            _config.BaseUrl = "http://localhost:5013/";
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
                UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void BuildUrl_StripsTrailingSlash()
        {
            Assert.AreEqual("http://localhost:5013/api/v1/profiles/me",
                ProfileApiClient.BuildUrl(_config, "/api/v1/profiles/me"));
        }

        [Test]
        public void GetAvatarMimeType_ValidatesSupportedExtensions()
        {
            Assert.AreEqual("image/png", ProfileApiClient.GetAvatarMimeType("avatar.PNG"));
            Assert.AreEqual("image/jpeg", ProfileApiClient.GetAvatarMimeType("photo.jpg"));
            Assert.AreEqual("image/jpeg", ProfileApiClient.GetAvatarMimeType("photo.jpeg"));
            Assert.AreEqual("image/webp", ProfileApiClient.GetAvatarMimeType("pic.webp"));
            Assert.IsNull(ProfileApiClient.GetAvatarMimeType("anim.gif"));
            Assert.IsNull(ProfileApiClient.GetAvatarMimeType(""));
        }

        [Test]
        public void UpdateDisplayName_ShortName_FailsWithoutNetwork()
        {
            ApiResult<UserProfileResponse> captured = null;
            var routine = ProfileApiClient.UpdateDisplayName(_config, "fake-jwt", " A ", r => captured = r);
            while (routine.MoveNext()) { }

            Assert.IsNotNull(captured);
            Assert.IsFalse(captured.IsSuccess);
        }

        [Test]
        public void UploadAvatar_Exceeding2MB_FailsWithoutNetwork()
        {
            ApiResult<UserProfileResponse> captured = null;
            byte[] oversized = new byte[ProfileApiClient.MaxAvatarBytes + 1];
            var routine = ProfileApiClient.UploadAvatar(_config, "fake-jwt", oversized, "big.png", r => captured = r);
            while (routine.MoveNext()) { }

            Assert.IsNotNull(captured);
            Assert.IsFalse(captured.IsSuccess);
        }

        [Test]
        public void GetMyProfile_MissingJwt_Returns401Failure()
        {
            ApiResult<UserProfileResponse> captured = null;
            var routine = ProfileApiClient.GetMyProfile(_config, "", r => captured = r);
            while (routine.MoveNext()) { }

            Assert.IsNotNull(captured);
            Assert.IsFalse(captured.IsSuccess);
            Assert.AreEqual(401, captured.HttpStatusCode);
        }

        [Test]
        public void ParseJwtAccountFlags_DetectsOAuthAndLinkedEmailProviders()
        {
            string googleOnlyJwt = MakeFakeJwt("{\"app_metadata\":{\"provider\":\"google\",\"providers\":[\"google\"]}}");
            UserSettingsController.ParseJwtAccountFlags(googleOnlyJwt, out bool hasEmail, out bool hasGoogle);
            Assert.IsFalse(hasEmail);
            Assert.IsTrue(hasGoogle);

            string linkedJwt = MakeFakeJwt("{\"app_metadata\":{\"provider\":\"email\",\"providers\":[\"email\",\"google\"]}}");
            UserSettingsController.ParseJwtAccountFlags(linkedJwt, out hasEmail, out hasGoogle);
            Assert.IsTrue(hasEmail);
            Assert.IsTrue(hasGoogle);

            string amrOnlyJwt = MakeFakeJwt("{\"amr\":[{\"method\":\"password\"}]}");
            UserSettingsController.ParseJwtAccountFlags(amrOnlyJwt, out hasEmail, out hasGoogle);
            Assert.IsTrue(hasEmail);
            Assert.IsFalse(hasGoogle);

            string oauthWithPasswordAmrJwt = MakeFakeJwt("{\"app_metadata\":{\"provider\":\"google\",\"providers\":[\"google\"]},\"amr\":[{\"method\":\"password\"}]}");
            UserSettingsController.ParseJwtAccountFlags(oauthWithPasswordAmrJwt, out hasEmail, out hasGoogle);
            Assert.IsTrue(hasEmail);
            Assert.IsTrue(hasGoogle);

            string oauthWithUserMetaPwdJwt = MakeFakeJwt("{\"app_metadata\":{\"provider\":\"google\",\"providers\":[\"google\"]},\"user_metadata\":{\"has_password\":true}}");
            UserSettingsController.ParseJwtAccountFlags(oauthWithUserMetaPwdJwt, out hasEmail, out hasGoogle);
            Assert.IsTrue(hasEmail);
            Assert.IsTrue(hasGoogle);

            UserSettingsController.ParseJwtAccountFlags("not-a-jwt", out hasEmail, out hasGoogle);
            Assert.IsFalse(hasEmail);
            Assert.IsFalse(hasGoogle);
        }

        [Test]
        public void ToEnglishAuthError_TranslatesVietnameseMessagesAndPreservesEnglish()
        {
            Assert.AreEqual("Google sign-in timed out. Please try again.",
                UserSettingsController.ToEnglishAuthError("Hết thời gian chờ (120s). Vui lòng thử lại."));
            Assert.AreEqual("Google returned an error: access_denied",
                UserSettingsController.ToEnglishAuthError("Google trả về lỗi: access_denied"));
            Assert.AreEqual("Invalid credentials.",
                UserSettingsController.ToEnglishAuthError("Invalid credentials."));
            Assert.AreEqual("Account binding failed.",
                UserSettingsController.ToEnglishAuthError(null));
        }

        [Test]
        public void HasSavedGameProgress_DetectsExistingStarsOrRecords()
        {
            Assert.IsFalse(UserSettingsController.HasSavedGameProgress(null));
            Assert.IsFalse(UserSettingsController.HasSavedGameProgress(new UserRecordsSummaryResponse()));
            Assert.IsTrue(UserSettingsController.HasSavedGameProgress(new UserRecordsSummaryResponse { totalStars = 1 }));
            Assert.IsTrue(UserSettingsController.HasSavedGameProgress(new UserRecordsSummaryResponse { completedStagesCount = 1 }));

            var withRecord = new UserRecordsSummaryResponse();
            withRecord.records.Add(new UserRecordDto { stageId = "abc" });
            Assert.IsTrue(UserSettingsController.HasSavedGameProgress(withRecord));
        }

        [Test]
        public void BuildSyncRequestFromProgress_MergesBestCloudAndLocalRecords()
        {
            string stageA = Guid.NewGuid().ToString();
            string stageB = Guid.NewGuid().ToString();

            var cloud = new UserRecordsSummaryResponse();
            cloud.records.Add(new UserRecordDto { stageId = stageA, starsEarned = 2, bestTimeSeconds = 40, bestStepCount = 15 });
            cloud.records.Add(new UserRecordDto { stageId = "not-a-guid", starsEarned = 3, bestTimeSeconds = 10, bestStepCount = 5 });

            var local = new GameSaveData();
            local.stageRecords.Add(new StageRecordItem { stageId = stageA, starsEarned = 3, bestTimeSeconds = 50, bestStepCount = 20 });
            local.stageRecords.Add(new StageRecordItem { stageId = stageB, starsEarned = 1, bestTimeSeconds = 0, bestStepCount = 0 });

            var req = UserSettingsController.BuildSyncRequestFromProgress(cloud, local);

            Assert.AreEqual(2, req.records.Count);
            var recA = req.records.Find(r => r.stageId == stageA);
            var recB = req.records.Find(r => r.stageId == stageB);
            Assert.IsNotNull(recA);
            Assert.AreEqual(3, recA.starsEarned);
            Assert.IsNotNull(recB);
            Assert.AreEqual(1, recB.timeDoneSeconds);
            Assert.AreEqual(1, recB.stepCount);
        }

        private static string MakeFakeJwt(string payloadJson)
        {
            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return $"eyJhbGciOiJIUzI1NiJ9.{b64}.sig";
        }
    }
}
