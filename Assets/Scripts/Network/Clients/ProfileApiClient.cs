using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace ChasingLight
{
    /// <summary>
    /// REST API Client cho hồ sơ người chơi (/api/v1/profiles/*) và đổi/đặt mật khẩu (/api/v1/auth/*).
    /// </summary>
    public static class ProfileApiClient
    {
        public const int MaxAvatarBytes = 2 * 1024 * 1024;

        private const string ProfilesMePath     = "/api/v1/profiles/me";
        private const string AvatarPath         = "/api/v1/profiles/me/avatar";
        private const string ChangePasswordPath = "/api/v1/auth/change-password";
        private const string SetPasswordPath    = "/api/v1/auth/set-password";

        [Serializable]
        private class UpdateDisplayNameRequest
        {
            public string displayName;
        }

        [Serializable]
        private class ChangePasswordRequest
        {
            public string currentPassword;
            public string newPassword;
        }

        [Serializable]
        private class SetPasswordRequest
        {
            public string newPassword;
        }

        // ── Profile ───────────────────────────────────────────────────────────

        public static IEnumerator GetMyProfile(
            AuthConfig config,
            string jwt,
            Action<ApiResult<UserProfileResponse>> onComplete)
        {
            if (!ValidateAuthRequest(config, jwt, onComplete)) yield break;
            yield return BaseApiClient.Get(config, BuildUrl(config, ProfilesMePath), onComplete, jwt);
        }

        public static IEnumerator UpdateDisplayName(
            AuthConfig config,
            string jwt,
            string displayName,
            Action<ApiResult<UserProfileResponse>> onComplete)
        {
            if (!ValidateAuthRequest(config, jwt, onComplete)) yield break;

            string trimmed = displayName?.Trim() ?? "";
            if (trimmed.Length < 2 || trimmed.Length > 150)
            {
                onComplete?.Invoke(ApiResult<UserProfileResponse>.Failure(
                    "Display name must be between 2 and 150 characters."));
                yield break;
            }

            string jsonBody = JsonUtility.ToJson(new UpdateDisplayNameRequest { displayName = trimmed });
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

            using var req = new UnityWebRequest(BuildUrl(config, ProfilesMePath), "PATCH")
            {
                uploadHandler   = new UploadHandlerRaw(bodyRaw),
                downloadHandler = new DownloadHandlerBuffer()
            };

            yield return SendAndHandle(req, config, jwt, isJsonBody: true, onComplete);
        }

        public static IEnumerator UploadAvatar(
            AuthConfig config,
            string jwt,
            byte[] imageBytes,
            string fileName,
            Action<ApiResult<UserProfileResponse>> onComplete)
        {
            if (!ValidateAuthRequest(config, jwt, onComplete)) yield break;

            if (imageBytes == null || imageBytes.Length == 0)
            {
                onComplete?.Invoke(ApiResult<UserProfileResponse>.Failure("Avatar file cannot be empty."));
                yield break;
            }

            if (imageBytes.Length > MaxAvatarBytes)
            {
                onComplete?.Invoke(ApiResult<UserProfileResponse>.Failure("Avatar file must not exceed 2 MB."));
                yield break;
            }

            string safeFileName = string.IsNullOrWhiteSpace(fileName) ? "avatar.png" : Path.GetFileName(fileName);
            string mimeType = GetAvatarMimeType(safeFileName);
            if (mimeType == null)
            {
                onComplete?.Invoke(ApiResult<UserProfileResponse>.Failure(
                    "Only .png, .jpg, .jpeg, and .webp images are allowed."));
                yield break;
            }

            var form = new List<IMultipartFormSection>
            {
                new MultipartFormFileSection("file", imageBytes, safeFileName, mimeType)
            };

            using var req = UnityWebRequest.Post(BuildUrl(config, AvatarPath), form);
            yield return SendAndHandle(req, config, jwt, isJsonBody: false, onComplete);
        }

        public static IEnumerator DeleteAvatar(
            AuthConfig config,
            string jwt,
            Action<ApiResult<UserProfileResponse>> onComplete)
        {
            if (!ValidateAuthRequest(config, jwt, onComplete)) yield break;

            using var req = UnityWebRequest.Delete(BuildUrl(config, AvatarPath));
            req.downloadHandler = new DownloadHandlerBuffer();
            yield return SendAndHandle(req, config, jwt, isJsonBody: false, onComplete);
        }

        // ── Account Password ──────────────────────────────────────────────────

        public static IEnumerator ChangePassword(
            AuthConfig config,
            string jwt,
            string currentPassword,
            string newPassword,
            Action<ApiResult<AuthResponse>> onComplete)
        {
            if (!ValidateAuthRequest(config, jwt, onComplete)) yield break;

            string jsonBody = JsonUtility.ToJson(new ChangePasswordRequest
            {
                currentPassword = currentPassword ?? "",
                newPassword     = newPassword ?? ""
            });

            yield return BaseApiClient.Post(config, BuildUrl(config, ChangePasswordPath), jsonBody, onComplete, jwt);
        }

        public static IEnumerator SetPassword(
            AuthConfig config,
            string jwt,
            string newPassword,
            Action<ApiResult<AuthResponse>> onComplete)
        {
            if (!ValidateAuthRequest(config, jwt, onComplete)) yield break;

            string jsonBody = JsonUtility.ToJson(new SetPasswordRequest
            {
                newPassword = newPassword ?? ""
            });

            yield return BaseApiClient.Post(config, BuildUrl(config, SetPasswordPath), jsonBody, onComplete, jwt);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        public static string BuildUrl(AuthConfig config, string path) =>
            config.BaseUrl.TrimEnd('/') + path;

        public static string GetAvatarMimeType(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;

            switch (Path.GetExtension(fileName).ToLowerInvariant())
            {
                case ".png":  return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".webp": return "image/webp";
                default:      return null;
            }
        }

        private static bool ValidateAuthRequest<T>(
            AuthConfig config,
            string jwt,
            Action<ApiResult<T>> onComplete)
        {
            if (config == null)
            {
                onComplete?.Invoke(ApiResult<T>.Failure("AuthConfig is not assigned."));
                return false;
            }

            if (string.IsNullOrEmpty(jwt))
            {
                onComplete?.Invoke(ApiResult<T>.Failure("Authentication token is missing.", 401));
                return false;
            }

            return true;
        }

        private static IEnumerator SendAndHandle<T>(
            UnityWebRequest req,
            AuthConfig config,
            string jwt,
            bool isJsonBody,
            Action<ApiResult<T>> onComplete)
        {
            req.timeout = config.TimeoutSeconds;

            if (isJsonBody)
                req.SetRequestHeader("Content-Type", "application/json");

            req.SetRequestHeader("Accept", "application/json");
            req.SetRequestHeader("Authorization", $"Bearer {jwt}");

            if (!string.IsNullOrEmpty(config.ApiKey))
                req.SetRequestHeader("apikey", config.ApiKey);

            yield return req.SendWebRequest();

            int statusCode = (int)req.responseCode;
            string raw = req.downloadHandler?.text ?? "";

            if (req.result == UnityWebRequest.Result.ConnectionError ||
                req.result == UnityWebRequest.Result.DataProcessingError)
            {
                onComplete?.Invoke(ApiResult<T>.Failure($"Connection error: {req.error}", statusCode));
                yield break;
            }

            if (statusCode < 200 || statusCode >= 300)
            {
                onComplete?.Invoke(ApiResult<T>.Failure(TryParseError(raw, statusCode), statusCode));
                yield break;
            }

            try
            {
                T data = JsonUtility.FromJson<T>(raw);
                onComplete?.Invoke(ApiResult<T>.Success(data, statusCode));
            }
            catch (Exception ex)
            {
                onComplete?.Invoke(ApiResult<T>.Failure($"JSON parse error: {ex.Message} (Payload: {raw})", statusCode));
            }
        }

        private static string TryParseError(string raw, int code)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return $"HTTP Error {code}";

            try
            {
                var err = JsonUtility.FromJson<ApiErrorResponse>(raw);
                if (!string.IsNullOrEmpty(err?.message)) return err.message;
                if (!string.IsNullOrEmpty(err?.error))   return err.error;
            }
            catch { /* ignore */ }

            return $"HTTP Error {code}: {raw}";
        }
    }
}
