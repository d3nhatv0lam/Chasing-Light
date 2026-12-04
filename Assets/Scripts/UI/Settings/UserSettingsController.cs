using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Text;
using ChasingLight.UI.Leaderboard;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ChasingLight
{
    /// <summary>
    /// Quản lý Tab Account trong Scene Settings:
    /// Avatar, Display Name, Change/Set Password, Bind Account và Log Out.
    /// </summary>
    public class UserSettingsController : MonoBehaviour
    {
        public enum AccountType { Guest, EmailPass, OAuth }
        private enum PasswordMode { Display, Change, Set }
        private enum BindAction { None, Email, EmailConfirm, Google }

        [Header("Dependencies")]
        [SerializeField] private AuthService _authService;
        [SerializeField] private AuthConfig _config;
        [SerializeField] private Texture2D _defaultAvatarTexture;
        [SerializeField] private string _loginSceneName = "Login";

        [Header("Avatar")]
        [SerializeField] private RawImage _avatarRawImage;
        [SerializeField] private Button _changeAvatarButton;
        [SerializeField] private Button _deleteAvatarButton;

        [Header("Display Name")]
        [SerializeField] private TMP_InputField _displayNameInput;
        [SerializeField] private Button _changeDisplayNameBtn;
        [SerializeField] private Button _saveDisplayNameBtn;
        [SerializeField] private Button _discardDisplayNameBtn;

        [Header("Password Group")]
        [SerializeField] private GameObject _passwordSection;
        [SerializeField] private GameObject _passwordDisplayPanel;
        [SerializeField] private TMP_InputField _passwordMaskedInput;
        [SerializeField] private Button _changePasswordBtn;

        [SerializeField] private GameObject _changePasswordPanel;
        [SerializeField] private TMP_InputField _currentPasswordInput;
        [SerializeField] private TMP_InputField _newPasswordInput;
        [SerializeField] private TMP_InputField _confirmPasswordInput;
        [SerializeField] private Button _savePasswordBtn;
        [SerializeField] private Button _discardPasswordBtn;

        [SerializeField] private GameObject _setPasswordPanel;
        [SerializeField] private TMP_InputField _setPasswordInput;
        [SerializeField] private Button _setPasswordBtn;

        [Header("Bottom Row")]
        [SerializeField] private Button _logOutButton;
        [SerializeField] private Button _bindButton;

        [Header("Bind Account Dialog")]
        [SerializeField] private GameObject _bindAccountDialog;
        [SerializeField] private UIModalCard _bindModalCard;
        [SerializeField] private GameObject _emailBindGroup;
        [SerializeField] private TMP_InputField _bindEmailInput;
        [SerializeField] private TMP_InputField _bindPasswordInput;
        [SerializeField] private TMP_InputField _bindConfirmPasswordInput;
        [SerializeField] private Button _bindByEmailButton;
        [SerializeField] private GameObject _bindDivider;
        [SerializeField] private Button _bindByGoogleButton;
        [SerializeField] private Button _closeDialogButton;

        [Header("Status Feedback (Optional)")]
        [SerializeField] private TMP_Text _profileStatusText;
        [SerializeField] private TMP_Text _bindStatusText;

        private static readonly Color ErrorColor   = new Color(0.95f, 0.35f, 0.35f, 1f);
        private static readonly Color SuccessColor = new Color(0.42f, 0.88f, 0.56f, 1f);
        private static readonly Color InfoColor    = new Color(0.85f, 0.85f, 0.85f, 1f);

        private AccountType _accountType = AccountType.Guest;
        private bool _hasLinkedOAuth;
        private bool _hasCustomAvatar;
        private bool _passwordSetInSession;
        private bool _isBusy;
        private bool _profileLoaded;
        private BindAction _pendingBind = BindAction.None;
        private bool _awaitingEmailConfirmation;
        private bool _silentConfirmCheck;
        private float _lastConfirmCheckTime;
        private string _pendingBindEmail;
        private string _pendingBindPassword;
        private string _cachedDisplayName = "";
        private string _overrideToken;
        private string _overrideUserId;
        private string _overrideEmail;
        private Texture2D _runtimeAvatarTexture;

        private GoogleOAuthLocalListener _googleBindListener;
        private volatile bool _googleResultReady;
        private string _googleIdToken;
        private string _googleError;

        private AuthConfig EffectiveConfig => _config != null ? _config : (_authService != null ? _authService.Config : null);
        private string ActiveToken  => !string.IsNullOrEmpty(_overrideToken)  ? _overrideToken  : (_authService != null ? _authService.CurrentToken  : "");
        private string ActiveUserId => !string.IsNullOrEmpty(_overrideUserId) ? _overrideUserId : (_authService != null ? _authService.CurrentUserId : "");
        private string ActiveEmail  => !string.IsNullOrEmpty(_overrideEmail)  ? _overrideEmail  : (_authService != null ? _authService.CurrentEmail  : "");

        // ── Lifecycle ─────────────────────────────────────────────────────────

        private void Awake()
        {
            if (_authService == null)
                _authService = FindAnyObjectByType<AuthService>(FindObjectsInactive.Include);

            BindButtons();
        }

        private void OnEnable()
        {
            SubscribeAuthEvents();
            DetermineAccountType();
            RefreshUI();

            if (_accountType != AccountType.Guest && !_profileLoaded)
                FetchProfile();
        }

        private void OnDisable()
        {
            UnsubscribeAuthEvents();
        }

        private void OnDestroy()
        {
            _googleBindListener?.Cancel();
            _googleBindListener?.Dispose();
            _googleBindListener = null;

            if (_runtimeAvatarTexture != null)
            {
                Destroy(_runtimeAvatarTexture);
                _runtimeAvatarTexture = null;
            }
        }

        // ── Setup & State Rules ───────────────────────────────────────────────

        private void BindButtons()
        {
            AddListener(_changeAvatarButton,    OnChangeAvatarClicked);
            AddListener(_deleteAvatarButton,    OnDeleteAvatarClicked);
            AddListener(_changeDisplayNameBtn,  OnChangeDisplayNameClicked);
            AddListener(_saveDisplayNameBtn,    OnSaveDisplayNameClicked);
            AddListener(_discardDisplayNameBtn, OnDiscardDisplayNameClicked);
            AddListener(_changePasswordBtn,     OnOpenChangePasswordClicked);
            AddListener(_savePasswordBtn,       OnSavePasswordClicked);
            AddListener(_discardPasswordBtn,    OnDiscardPasswordClicked);
            AddListener(_setPasswordBtn,        OnSetPasswordClicked);
            AddListener(_logOutButton,          OnLogOutClicked);
            AddListener(_bindButton,            OnOpenBindDialogClicked);
            AddListener(_bindByEmailButton,     OnBindByEmailClicked);
            AddListener(_bindByGoogleButton,    OnBindByGoogleClicked);
            AddListener(_closeDialogButton,     CloseBindDialog);
        }

        private void SubscribeAuthEvents()
        {
            if (_authService == null) return;

            _authService.OnRegisterSuccess += HandleRegisterSuccess;
            _authService.OnRegisterFailed  += HandleBindAuthFailed;
            _authService.OnLoginSuccess    += HandleBindLoginSuccess;
            _authService.OnLoginFailed     += HandleBindLoginFailed;
        }

        private void UnsubscribeAuthEvents()
        {
            if (_authService == null) return;

            _authService.OnRegisterSuccess -= HandleRegisterSuccess;
            _authService.OnRegisterFailed  -= HandleBindAuthFailed;
            _authService.OnLoginSuccess    -= HandleBindLoginSuccess;
            _authService.OnLoginFailed     -= HandleBindLoginFailed;
        }

        private void DetermineAccountType()
        {
            string token = ActiveToken;
            if (string.IsNullOrEmpty(token))
            {
                _accountType = AccountType.Guest;
                _hasLinkedOAuth = false;
                return;
            }

            ParseJwtAccountFlags(token, out bool hasEmailProvider, out bool hasGoogleProvider);
            _hasLinkedOAuth = hasGoogleProvider;

            bool hasSavedPasswordFlag = !string.IsNullOrEmpty(ActiveUserId) &&
                                        PlayerPrefs.GetInt(GetHasPasswordPrefKey(ActiveUserId), 0) == 1;

            if (hasEmailProvider)
                MarkAccountHasPassword(ActiveUserId);

            if (_passwordSetInSession || hasEmailProvider || hasSavedPasswordFlag)
                _accountType = AccountType.EmailPass;
            else if (hasGoogleProvider)
                _accountType = AccountType.OAuth;
            else
                _accountType = AccountType.EmailPass;
        }

        private void RefreshUI()
        {
            switch (_accountType)
            {
                case AccountType.Guest:
                    SetAvatarTexture(_defaultAvatarTexture);
                    SetActive(_changeAvatarButton, false);
                    SetActive(_deleteAvatarButton, false);

                    if (_displayNameInput != null)
                    {
                        _displayNameInput.text = "Guest";
                        _displayNameInput.readOnly = true;
                        _displayNameInput.interactable = false;
                    }
                    SetActive(_changeDisplayNameBtn, false);
                    SetActive(_saveDisplayNameBtn, false);
                    SetActive(_discardDisplayNameBtn, false);

                    if (_passwordSection != null) _passwordSection.SetActive(false);

                    SetActive(_logOutButton, false);
                    SetActive(_bindButton, true);
                    break;

                case AccountType.OAuth:
                    SetActive(_changeAvatarButton, true);
                    SetActive(_deleteAvatarButton, _hasCustomAvatar);
                    SetDisplayNameEditMode(false);

                    if (_passwordSection != null) _passwordSection.SetActive(true);
                    SetPasswordSubPanel(PasswordMode.Set);

                    SetActive(_logOutButton, true);
                    SetActive(_bindButton, false);
                    break;

                case AccountType.EmailPass:
                    SetActive(_changeAvatarButton, true);
                    SetActive(_deleteAvatarButton, _hasCustomAvatar);
                    SetDisplayNameEditMode(false);

                    if (_passwordSection != null) _passwordSection.SetActive(true);
                    SetPasswordSubPanel(PasswordMode.Display);

                    SetActive(_logOutButton, true);
                    SetActive(_bindButton, !_hasLinkedOAuth);
                    break;
            }
        }

        private void SetDisplayNameEditMode(bool isEditing)
        {
            if (_displayNameInput != null)
            {
                _displayNameInput.readOnly = !isEditing;
                _displayNameInput.interactable = isEditing;
            }

            SetActive(_changeDisplayNameBtn, !isEditing);
            SetActive(_saveDisplayNameBtn, isEditing);
            SetActive(_discardDisplayNameBtn, isEditing);
        }

        private void SetPasswordSubPanel(PasswordMode mode)
        {
            if (_passwordDisplayPanel != null) _passwordDisplayPanel.SetActive(mode == PasswordMode.Display);
            if (_changePasswordPanel != null)  _changePasswordPanel.SetActive(mode == PasswordMode.Change);
            if (_setPasswordPanel != null)     _setPasswordPanel.SetActive(mode == PasswordMode.Set);

            if (mode == PasswordMode.Display && _passwordMaskedInput != null)
            {
                _passwordMaskedInput.readOnly = true;
                _passwordMaskedInput.interactable = false;
                _passwordMaskedInput.text = "********";
            }
        }

        // ── Profile Fetch & Avatar ────────────────────────────────────────────

        private void FetchProfile()
        {
            var cfg = EffectiveConfig;
            if (cfg == null || string.IsNullOrEmpty(ActiveToken)) return;

            StartCoroutine(ProfileApiClient.GetMyProfile(cfg, ActiveToken, result =>
            {
                if (!result.IsSuccess || result.Data == null)
                {
                    Debug.LogWarning($"[UserSettingsController] Failed to fetch profile: {result.ErrorMessage}");
                    return;
                }

                _profileLoaded = true;
                var profile = result.Data;

                if (_displayNameInput != null)
                {
                    _displayNameInput.text = !string.IsNullOrWhiteSpace(profile.displayName)
                        ? profile.displayName
                        : ActiveEmail;
                }

                _hasCustomAvatar = !string.IsNullOrWhiteSpace(profile.avatarUrl);
                SetActive(_deleteAvatarButton, _accountType != AccountType.Guest && _hasCustomAvatar);

                if (_hasCustomAvatar)
                    StartCoroutine(LoadAvatarFromUrl(profile.avatarUrl));
                else
                    SetAvatarTexture(_defaultAvatarTexture);
            }));
        }

        private IEnumerator LoadAvatarFromUrl(string url)
        {
            yield return AvatarImageLoader.LoadAvatar(url, sprite =>
            {
                if (sprite != null && sprite != AvatarImageLoader.DefaultPlaceholder)
                    SetAvatarTexture(sprite.texture);
                else
                    SetAvatarTexture(_defaultAvatarTexture);
            });
        }

        private void OnChangeAvatarClicked()
        {
            if (_isBusy || _accountType == AccountType.Guest) return;

            string filePath = OpenImageFileDialog();
            if (string.IsNullOrEmpty(filePath)) return;

            if (!File.Exists(filePath))
            {
                ShowProfileStatus("Selected file was not found.", isError: true);
                return;
            }

            if (ProfileApiClient.GetAvatarMimeType(filePath) == null)
            {
                ShowProfileStatus("Only .png, .jpg, .jpeg, and .webp images are allowed.", isError: true);
                return;
            }

            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length == 0 || bytes.Length > ProfileApiClient.MaxAvatarBytes)
            {
                ShowProfileStatus("Image must be non-empty and at most 2 MB.", isError: true);
                return;
            }

            SetBusy(true);
            ShowProfileStatus("Uploading avatar...", isError: false, isInfo: true);

            StartCoroutine(ProfileApiClient.UploadAvatar(
                EffectiveConfig, ActiveToken, bytes, Path.GetFileName(filePath), result =>
                {
                    SetBusy(false);
                    if (!result.IsSuccess)
                    {
                        ShowProfileStatus(result.ErrorMessage ?? "Failed to upload avatar.", isError: true);
                        return;
                    }

                    _hasCustomAvatar = true;
                    SetActive(_deleteAvatarButton, true);
                    ApplyLocalAvatarBytes(bytes);
                    ShowProfileStatus("Avatar updated!", isError: false);
                }));
        }

        private void OnDeleteAvatarClicked()
        {
            if (_isBusy || _accountType == AccountType.Guest) return;

            SetBusy(true);
            ShowProfileStatus("Removing avatar...", isError: false, isInfo: true);

            StartCoroutine(ProfileApiClient.DeleteAvatar(EffectiveConfig, ActiveToken, result =>
            {
                SetBusy(false);
                if (!result.IsSuccess)
                {
                    ShowProfileStatus(result.ErrorMessage ?? "Failed to remove avatar.", isError: true);
                    return;
                }

                _hasCustomAvatar = false;
                SetActive(_deleteAvatarButton, false);
                SetAvatarTexture(_defaultAvatarTexture);
                ShowProfileStatus("Avatar reset to default.", isError: false);
            }));
        }

        private void ApplyLocalAvatarBytes(byte[] bytes)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes))
            {
                Destroy(tex);
                return;
            }

            if (_runtimeAvatarTexture != null)
                Destroy(_runtimeAvatarTexture);

            _runtimeAvatarTexture = tex;
            SetAvatarTexture(_runtimeAvatarTexture);
        }

        private void SetAvatarTexture(Texture texture)
        {
            if (_avatarRawImage != null)
                _avatarRawImage.texture = texture != null ? texture : _defaultAvatarTexture;
        }

        // ── Display Name ──────────────────────────────────────────────────────

        private void OnChangeDisplayNameClicked()
        {
            if (_isBusy || _accountType == AccountType.Guest || _displayNameInput == null) return;

            _cachedDisplayName = _displayNameInput.text;
            SetDisplayNameEditMode(true);
            _displayNameInput.Select();
            _displayNameInput.ActivateInputField();
        }

        private void OnDiscardDisplayNameClicked()
        {
            if (_displayNameInput != null)
                _displayNameInput.text = _cachedDisplayName;

            SetDisplayNameEditMode(false);
            ClearStatus(_profileStatusText);
        }

        private void OnSaveDisplayNameClicked()
        {
            if (_isBusy || _accountType == AccountType.Guest || _displayNameInput == null) return;

            string newName = _displayNameInput.text?.Trim() ?? "";
            if (newName.Length < 2 || newName.Length > 150)
            {
                ShowProfileStatus("Display name must be 2–150 characters.", isError: true);
                return;
            }

            SetBusy(true);
            ShowProfileStatus("Saving display name...", isError: false, isInfo: true);

            StartCoroutine(ProfileApiClient.UpdateDisplayName(EffectiveConfig, ActiveToken, newName, result =>
            {
                SetBusy(false);
                if (!result.IsSuccess)
                {
                    ShowProfileStatus(result.ErrorMessage ?? "Failed to update display name.", isError: true);
                    return;
                }

                _displayNameInput.text = result.Data?.displayName ?? newName;
                SetDisplayNameEditMode(false);
                ShowProfileStatus("Display name updated!", isError: false);
            }));
        }

        // ── Password (Change & Set) ───────────────────────────────────────────

        private void OnOpenChangePasswordClicked()
        {
            if (_isBusy || _accountType != AccountType.EmailPass) return;

            ClearPasswordInputs();
            SetPasswordSubPanel(PasswordMode.Change);
            ClearStatus(_profileStatusText);
        }

        private void OnDiscardPasswordClicked()
        {
            ClearPasswordInputs();
            SetPasswordSubPanel(PasswordMode.Display);
            ClearStatus(_profileStatusText);
        }

        private void OnSavePasswordClicked()
        {
            if (_isBusy || _accountType != AccountType.EmailPass) return;

            string currentPass = _currentPasswordInput != null ? _currentPasswordInput.text : "";
            string newPass     = _newPasswordInput != null ? _newPasswordInput.text : "";
            string confirmPass = _confirmPasswordInput != null ? _confirmPasswordInput.text : "";

            if (string.IsNullOrEmpty(currentPass))
            {
                ShowProfileStatus("Current password is required.", isError: true);
                return;
            }

            if (newPass.Length < 6)
            {
                ShowProfileStatus("New password must be at least 6 characters.", isError: true);
                return;
            }

            if (newPass != confirmPass)
            {
                ShowProfileStatus("Passwords do not match.", isError: true);
                return;
            }

            SetBusy(true);
            ShowProfileStatus("Updating password...", isError: false, isInfo: true);

            StartCoroutine(ProfileApiClient.ChangePassword(
                EffectiveConfig, ActiveToken, currentPass, newPass, result =>
                {
                    SetBusy(false);
                    if (!result.IsSuccess)
                    {
                        ShowProfileStatus(result.ErrorMessage ?? "Failed to change password.", isError: true);
                        return;
                    }

                    PersistUpdatedSession(result.Data);
                    MarkAccountHasPassword(ActiveUserId);
                    ClearPasswordInputs();
                    SetPasswordSubPanel(PasswordMode.Display);
                    ShowProfileStatus("Password changed successfully!", isError: false);
                }));
        }

        private void OnSetPasswordClicked()
        {
            if (_isBusy || _accountType != AccountType.OAuth) return;

            string newPass = _setPasswordInput != null ? _setPasswordInput.text : "";
            if (newPass.Length < 6)
            {
                ShowProfileStatus("Password must be at least 6 characters.", isError: true);
                return;
            }

            SetBusy(true);
            ShowProfileStatus("Setting password...", isError: false, isInfo: true);

            StartCoroutine(ProfileApiClient.SetPassword(EffectiveConfig, ActiveToken, newPass, result =>
            {
                SetBusy(false);
                if (!result.IsSuccess)
                {
                    ShowProfileStatus(result.ErrorMessage ?? "Failed to set password.", isError: true);
                    return;
                }

                PersistUpdatedSession(result.Data);
                _passwordSetInSession = true;
                MarkAccountHasPassword(ActiveUserId);
                if (_setPasswordInput != null) _setPasswordInput.text = "";

                DetermineAccountType();
                RefreshUI();
                ShowProfileStatus("Password set! You can now log in with email.", isError: false);
            }));
        }

        private void ClearPasswordInputs()
        {
            if (_currentPasswordInput != null) _currentPasswordInput.text = "";
            if (_newPasswordInput != null)     _newPasswordInput.text = "";
            if (_confirmPasswordInput != null) _confirmPasswordInput.text = "";
        }

        private void PersistUpdatedSession(AuthResponse auth)
        {
            if (auth == null || string.IsNullOrEmpty(auth.accessToken)) return;

            _overrideToken = auth.accessToken;
            if (!string.IsNullOrEmpty(auth.userId)) _overrideUserId = auth.userId;
            if (!string.IsNullOrEmpty(auth.email))  _overrideEmail  = auth.email;

            var cfg = EffectiveConfig;
            if (cfg == null) return;

            PlayerPrefs.SetString(cfg.PrefKeyJwt, auth.accessToken);
            if (!string.IsNullOrEmpty(auth.refreshToken))
                PlayerPrefs.SetString(cfg.PrefKeyRefresh, auth.refreshToken);
            if (!string.IsNullOrEmpty(auth.email))
                PlayerPrefs.SetString(cfg.PrefKeyEmail, auth.email);
            if (!string.IsNullOrEmpty(auth.userId))
                PlayerPrefs.SetString(cfg.PrefKeyUserId, auth.userId);
            if (auth.expiresIn > 0)
            {
                string expKey = string.IsNullOrEmpty(cfg.PrefKeyExpiresAt) ? "auth_expires_at" : cfg.PrefKeyExpiresAt;
                long expUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + auth.expiresIn;
                PlayerPrefs.SetString(expKey, expUnix.ToString());
            }
            PlayerPrefs.Save();
        }

        // ── Bind Account & Logout ─────────────────────────────────────────────

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus || !_awaitingEmailConfirmation || _isBusy || _pendingBind != BindAction.None) return;
            if (_bindAccountDialog == null || !_bindAccountDialog.activeInHierarchy) return;
            if (Time.unscaledTime - _lastConfirmCheckTime < 1.5f) return;

            TryVerifyPendingEmailConfirmation(silentIfUnconfirmed: true);
        }

        private void OnOpenBindDialogClicked()
        {
            if (_isBusy || _bindAccountDialog == null) return;

            ResetPendingEmailConfirmation();
            bool isGuest = _accountType == AccountType.Guest;
            if (_emailBindGroup != null) _emailBindGroup.SetActive(isGuest);
            if (_bindDivider != null)    _bindDivider.SetActive(isGuest);

            if (_bindEmailInput != null)           _bindEmailInput.text = "";
            if (_bindPasswordInput != null)        _bindPasswordInput.text = "";
            if (_bindConfirmPasswordInput != null) _bindConfirmPasswordInput.text = "";
            ClearStatus(_bindStatusText);

            _bindAccountDialog.SetActive(true);
            if (_bindModalCard != null) _bindModalCard.PopIn();
        }

        private void CloseBindDialog()
        {
            if (_pendingBind != BindAction.None) return;

            ResetPendingEmailConfirmation();
            if (_bindAccountDialog == null) return;
            if (_bindModalCard != null && _bindAccountDialog.activeInHierarchy)
                _bindModalCard.PopOut(() => _bindAccountDialog.SetActive(false));
            else
                _bindAccountDialog.SetActive(false);
        }

        private void OnBindByEmailClicked()
        {
            if (_isBusy || _pendingBind != BindAction.None || _accountType != AccountType.Guest) return;
            if (_authService == null)
            {
                ShowBindStatus("AuthService is missing in this scene.", isError: true);
                return;
            }

            string email   = _bindEmailInput != null ? _bindEmailInput.text?.Trim() ?? "" : "";
            string pass    = _bindPasswordInput != null ? _bindPasswordInput.text ?? "" : "";
            string confirm = _bindConfirmPasswordInput != null ? _bindConfirmPasswordInput.text ?? "" : "";

            if (!IsValidEmail(email))
            {
                ShowBindStatus("Please enter a valid email address.", isError: true);
                return;
            }

            if (pass.Length < 6)
            {
                ShowBindStatus("Password must be at least 6 characters.", isError: true);
                return;
            }

            if (pass != confirm)
            {
                ShowBindStatus("Passwords do not match.", isError: true);
                return;
            }

            if (_awaitingEmailConfirmation && string.Equals(email, _pendingBindEmail, StringComparison.OrdinalIgnoreCase))
            {
                _pendingBindPassword = pass;
                TryVerifyPendingEmailConfirmation(silentIfUnconfirmed: false);
                return;
            }

            ResetPendingEmailConfirmation();
            _pendingBindEmail = email;
            _pendingBindPassword = pass;
            _pendingBind = BindAction.Email;
            SetBusy(true);
            ShowBindStatus("Binding email account...", isError: false, isInfo: true);
            _authService.Register(email, pass);
        }

        private void OnBindByGoogleClicked()
        {
            if (_isBusy || _pendingBind != BindAction.None) return;

            var cfg = EffectiveConfig;
            if (cfg == null)
            {
                ShowBindStatus("AuthConfig is not assigned.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(cfg.GoogleClientId))
            {
                ShowBindStatus("Google Client ID is not configured in AuthConfig.", isError: true);
                return;
            }

            ResetPendingEmailConfirmation();
            _pendingBind = BindAction.Google;
            SetBusy(true);
            ShowBindStatus("Opening Google sign-in in browser...", isError: false, isInfo: true);
            StartCoroutine(BindGoogleRoutine(cfg));
        }

        private IEnumerator BindGoogleRoutine(AuthConfig cfg)
        {
            _googleBindListener?.Cancel();
            _googleBindListener?.Dispose();

            _googleBindListener = new GoogleOAuthLocalListener(cfg.GoogleClientId, cfg.LocalCallbackPort);
            string nonce = _googleBindListener.Nonce;

            _googleResultReady = false;
            _googleIdToken = null;
            _googleError = null;

            _googleBindListener.StartAndOpenBrowser(
                onComplete: (idToken, error) =>
                {
                    _googleIdToken = idToken;
                    _googleError = error;
                    _googleResultReady = true;
                },
                timeoutSeconds: cfg.OAuthTimeoutSeconds);

            float elapsed = 0f;
            float maxWait = cfg.OAuthTimeoutSeconds + 5f;
            while (!_googleResultReady && elapsed < maxWait)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            _googleBindListener?.Cancel();
            _googleBindListener?.Dispose();
            _googleBindListener = null;

            if (!_googleResultReady)
            {
                FinishGoogleBindError("Google sign-in timed out. Please try again.");
                yield break;
            }

            if (!string.IsNullOrEmpty(_googleError))
            {
                FinishGoogleBindError(ToEnglishAuthError(_googleError));
                yield break;
            }

            if (string.IsNullOrEmpty(_googleIdToken))
            {
                FinishGoogleBindError("Did not receive an ID token from Google.");
                yield break;
            }

            string idTokenValue = _googleIdToken;
            _googleIdToken = null;

            ShowBindStatus("Verifying Google account...", isError: false, isInfo: true);
            ApiResult<AuthResponse> oauthRes = null;
            yield return AuthApiClient.OAuthLogin(cfg, idTokenValue, nonce, r => oauthRes = r);

            if (oauthRes == null || !oauthRes.IsSuccess || oauthRes.Data == null ||
                string.IsNullOrEmpty(oauthRes.Data.accessToken))
            {
                FinishGoogleBindError(ToEnglishAuthError(oauthRes?.ErrorMessage));
                yield break;
            }

            AuthResponse candidateAuth = oauthRes.Data;
            bool wasGuest = _accountType == AccountType.Guest;
            bool isSameCurrentUser = !wasGuest &&
                                     !string.IsNullOrEmpty(ActiveUserId) &&
                                     string.Equals(candidateAuth.userId, ActiveUserId, StringComparison.OrdinalIgnoreCase);

            // Guard against binding into an existing Google account that already holds saved progress.
            if (!isSameCurrentUser)
            {
                ShowBindStatus("Checking Google account progress...", isError: false, isInfo: true);
                ApiResult<UserRecordsSummaryResponse> recordsRes = null;
                yield return RecordApiClient.GetMyRecords(cfg, candidateAuth.accessToken, r => recordsRes = r);

                if (recordsRes == null || !recordsRes.IsSuccess || recordsRes.Data == null)
                {
                    FinishGoogleBindError("Could not verify Google account data. Please try again.");
                    yield break;
                }

                if (HasSavedGameProgress(recordsRes.Data))
                {
                    FinishGoogleBindError("This Google account already has saved progress. Please use another Google account or log in.");
                    yield break;
                }

                // EmailPass -> different empty Google account: snapshot old progress onto the new account
                // so both accounts stay independent while keeping existing progress.
                if (!wasGuest)
                {
                    string oldToken = ActiveToken;
                    ApiResult<UserRecordsSummaryResponse> oldRecordsRes = null;
                    if (!string.IsNullOrEmpty(oldToken))
                    {
                        ShowBindStatus("Copying progress to new Google account...", isError: false, isInfo: true);
                        yield return RecordApiClient.GetMyRecords(cfg, oldToken, r => oldRecordsRes = r);
                    }

                    GameSaveData localOldSave = SaveManager.Instance != null && !SaveManager.Instance.IsGuest
                        ? SaveManager.Instance.CurrentSave
                        : null;

                    if ((oldRecordsRes == null || !oldRecordsRes.IsSuccess) &&
                        (localOldSave?.stageRecords == null || localOldSave.stageRecords.Count == 0))
                    {
                        FinishGoogleBindError("Could not read current account progress. Please try again.");
                        yield break;
                    }

                    var copyReq = BuildSyncRequestFromProgress(oldRecordsRes?.Data, localOldSave);
                    if (copyReq.records.Count > 0)
                    {
                        ApiResult<SyncRecordsResponse> syncRes = null;
                        yield return RecordApiClient.SyncRecords(cfg, candidateAuth.accessToken, copyReq, r => syncRes = r);
                        if (syncRes == null || !syncRes.IsSuccess)
                        {
                            FinishGoogleBindError("Failed to copy progress to the Google account. Please try again.");
                            yield break;
                        }
                    }
                }
            }

            _pendingBind = BindAction.None;
            SetBusy(false);
            CompleteBindTransition(syncGuest: wasGuest, overrideAuth: candidateAuth);
        }

        private void FinishGoogleBindError(string message)
        {
            _pendingBind = BindAction.None;
            SetBusy(false);
            ShowBindStatus(message ?? "Google sign-in failed.", isError: true);
        }

        public static bool HasSavedGameProgress(UserRecordsSummaryResponse summary)
        {
            if (summary == null) return false;
            return summary.totalStars > 0 ||
                   summary.completedStagesCount > 0 ||
                   (summary.records != null && summary.records.Count > 0);
        }

        public static SyncRecordsRequest BuildSyncRequestFromProgress(
            UserRecordsSummaryResponse cloudSummary,
            GameSaveData localSave)
        {
            var bestByStage = new Dictionary<string, SyncRecordItem>(StringComparer.OrdinalIgnoreCase);

            if (cloudSummary?.records != null)
            {
                foreach (var r in cloudSummary.records)
                    AddIfBetterSyncItem(bestByStage, r.stageId, r.starsEarned, r.bestTimeSeconds, r.bestStepCount);
            }

            if (localSave?.stageRecords != null)
            {
                foreach (var r in localSave.stageRecords)
                    AddIfBetterSyncItem(bestByStage, r.stageId, r.starsEarned, r.bestTimeSeconds, r.bestStepCount);
            }

            var req = new SyncRecordsRequest();
            req.records.AddRange(bestByStage.Values);
            return req;
        }

        private static void AddIfBetterSyncItem(
            Dictionary<string, SyncRecordItem> map,
            string stageId,
            int stars,
            int timeSec,
            int steps)
        {
            if (string.IsNullOrEmpty(stageId) || !Guid.TryParse(stageId, out _) || stars <= 0)
                return;

            var candidate = new SyncRecordItem
            {
                stageId         = stageId,
                starsEarned     = Mathf.Clamp(stars, 1, 3),
                timeDoneSeconds = Mathf.Max(1, timeSec),
                stepCount       = Mathf.Max(1, steps)
            };

            if (!map.TryGetValue(stageId, out var existing) || IsBetterSyncItem(candidate, existing))
                map[stageId] = candidate;
        }

        private static bool IsBetterSyncItem(SyncRecordItem a, SyncRecordItem b)
        {
            if (a.starsEarned != b.starsEarned) return a.starsEarned > b.starsEarned;
            if (a.timeDoneSeconds != b.timeDoneSeconds) return a.timeDoneSeconds < b.timeDoneSeconds;
            return a.stepCount < b.stepCount;
        }

        private void HandleRegisterSuccess(string _)
        {
            if (_pendingBind != BindAction.Email) return;

            _pendingBind = BindAction.None;

            if (_authService == null || !_authService.IsLoggedIn)
            {
                StartCoroutine(CheckNewlyRegisteredEmailState());
                return;
            }

            SetBusy(false);
            ResetPendingEmailConfirmation();
            CompleteBindTransition(syncGuest: true);
        }

        // Probe SignIn via AuthApiClient (never mutates AuthService session) to reject existing emails
        // that Supabase obfuscates as 200 OK on signup when Confirm Email is enabled.
        private IEnumerator CheckNewlyRegisteredEmailState()
        {
            var cfg = EffectiveConfig;
            if (cfg == null || string.IsNullOrEmpty(_pendingBindEmail) || string.IsNullOrEmpty(_pendingBindPassword))
            {
                SetBusy(false);
                ResetPendingEmailConfirmation();
                ShowBindStatus("Account binding failed.", isError: true);
                yield break;
            }

            ShowBindStatus("Checking account status...", isError: false, isInfo: true);

            ApiResult<AuthResponse> probe = null;
            yield return AuthApiClient.SignIn(cfg, _pendingBindEmail, _pendingBindPassword, r => probe = r);

            SetBusy(false);

            bool isUnconfirmedNewAccount = probe != null && !probe.IsSuccess &&
                                           !string.IsNullOrEmpty(probe.ErrorMessage) &&
                                           probe.ErrorMessage.IndexOf("confirm", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isUnconfirmedNewAccount)
            {
                _awaitingEmailConfirmation = true;
                ShowBindStatus("Account created! Verify the link in your email, then return here or click Bind.", isError: false);
                yield break;
            }

            ResetPendingEmailConfirmation();

            if (probe != null && (probe.IsSuccess ||
                (!string.IsNullOrEmpty(probe.ErrorMessage) &&
                 probe.ErrorMessage.IndexOf("Invalid login credentials", StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                ShowBindStatus("This email is already registered. Please use another email or log in.", isError: true);
                yield break;
            }

            ShowBindStatus(ToEnglishAuthError(probe?.ErrorMessage), isError: true);
        }

        private void TryVerifyPendingEmailConfirmation(bool silentIfUnconfirmed)
        {
            if (_authService == null || string.IsNullOrEmpty(_pendingBindEmail) || string.IsNullOrEmpty(_pendingBindPassword))
                return;

            _lastConfirmCheckTime = Time.unscaledTime;
            _silentConfirmCheck = silentIfUnconfirmed;
            _pendingBind = BindAction.EmailConfirm;
            SetBusy(true);
            ShowBindStatus("Checking email verification...", isError: false, isInfo: true);
            _authService.Login(_pendingBindEmail, _pendingBindPassword);
        }

        private void HandleBindLoginSuccess(string _)
        {
            if (_pendingBind != BindAction.EmailConfirm) return;

            _pendingBind = BindAction.None;
            ResetPendingEmailConfirmation();
            SetBusy(false);
            CompleteBindTransition(syncGuest: true);
        }

        private void HandleBindLoginFailed(string error)
        {
            if (_pendingBind != BindAction.EmailConfirm) return;

            bool wasSilent = _silentConfirmCheck;
            _silentConfirmCheck = false;
            _pendingBind = BindAction.None;
            SetBusy(false);

            bool unconfirmed = !string.IsNullOrEmpty(error) &&
                               error.IndexOf("confirm", StringComparison.OrdinalIgnoreCase) >= 0;

            if (unconfirmed)
            {
                if (wasSilent)
                    ShowBindStatus("Account created! Verify the link in your email, then return here or click Bind.", isError: false);
                else
                    ShowBindStatus("Email is not verified yet. Please click the link in your email first.", isError: true);
                return;
            }

            ResetPendingEmailConfirmation();
            ShowBindStatus(ToEnglishAuthError(error), isError: true);
        }

        private void ResetPendingEmailConfirmation()
        {
            _awaitingEmailConfirmation = false;
            _silentConfirmCheck = false;
            _pendingBindEmail = null;
            _pendingBindPassword = null;
        }

        private static readonly (string Marker, string English)[] AuthErrorTranslations =
        {
            ("Hết thời gian chờ",         "Google sign-in timed out. Please try again."),
            ("quá thời gian chờ",         "Google sign-in timed out. Please try again."),
            ("Không thể mở local server", "Could not start local OAuth callback server."),
            ("State mismatch",            "OAuth state mismatch. Please try again."),
            ("Không nhận được id_token",  "Did not receive an ID token from Google."),
            ("Lỗi nội bộ",                "Internal error while handling OAuth callback."),
            ("Google Client ID chưa",     "Google Client ID is not configured in AuthConfig.")
        };

        private void HandleBindAuthFailed(string error)
        {
            if (_pendingBind == BindAction.None) return;

            _pendingBind = BindAction.None;
            SetBusy(false);
            ShowBindStatus(ToEnglishAuthError(error), isError: true);
        }

        // Translate Vietnamese messages emitted by shared AuthService/GoogleOAuthLocalListener without modifying them.
        public static string ToEnglishAuthError(string error)
        {
            if (string.IsNullOrWhiteSpace(error))
                return "Account binding failed.";

            const string googleErrPrefix = "Google trả về lỗi:";
            if (error.StartsWith(googleErrPrefix, StringComparison.OrdinalIgnoreCase))
                return "Google returned an error: " + error.Substring(googleErrPrefix.Length).Trim();

            foreach (var entry in AuthErrorTranslations)
            {
                if (error.IndexOf(entry.Marker, StringComparison.OrdinalIgnoreCase) >= 0)
                    return entry.English;
            }

            return error;
        }

        private void CompleteBindTransition(bool syncGuest, AuthResponse overrideAuth = null)
        {
            if (overrideAuth != null)
            {
                PersistUpdatedSession(overrideAuth);
            }
            else
            {
                _overrideToken = null;
                _overrideUserId = null;
                _overrideEmail = null;
            }

            _passwordSetInSession = false;
            _profileLoaded = false;

            string token  = ActiveToken;
            string userId = ActiveUserId;

            if (syncGuest && SaveManager.Instance != null && !string.IsNullOrEmpty(token) && !string.IsNullOrEmpty(userId))
            {
                SaveManager.Instance.SyncGuestProgressToAccount(
                    token,
                    userId,
                    (ok, msg) =>
                    {
                        if (!ok) Debug.LogWarning($"[UserSettingsController] Guest sync warning: {msg}");
                    });
            }
            else if (SaveManager.Instance != null && !string.IsNullOrEmpty(token) && !string.IsNullOrEmpty(userId))
            {
                SaveManager.Instance.FetchAndApplyCloudRecords(
                    token,
                    userId,
                    (ok, msg) =>
                    {
                        if (!ok) Debug.LogWarning($"[UserSettingsController] Cloud fetch warning: {msg}");
                    });
            }

            DetermineAccountType();
            RefreshUI();
            if (_displayNameInput != null && _displayNameInput.text == "Guest")
                _displayNameInput.text = ActiveEmail;

            CloseBindDialog();
            FetchProfile();
            ShowProfileStatus("Account bound successfully!", isError: false);
        }

        private void OnLogOutClicked()
        {
            if (_isBusy) return;

            _overrideToken = null;
            _overrideUserId = null;
            _overrideEmail = null;
            _passwordSetInSession = false;
            _profileLoaded = false;
            _authService?.Logout();

            if (!string.IsNullOrEmpty(_loginSceneName))
                SceneManager.LoadScene(_loginSceneName);
        }

        // ── JWT Claims Parser ─────────────────────────────────────────────────

        [Serializable]
        private class JwtClaimsPayload
        {
            public JwtAppMetadata app_metadata;
            public JwtUserMetadata user_metadata;
            public JwtAmrEntry[] amr;
        }

        [Serializable]
        private class JwtAppMetadata
        {
            public string provider;
            public string[] providers;
        }

        [Serializable]
        private class JwtUserMetadata
        {
            public bool has_password;
        }

        [Serializable]
        private class JwtAmrEntry
        {
            public string method;
        }

        /// <summary>
        /// Đọc danh sách provider/amr/user_metadata từ payload của Supabase JWT để phân biệt Guest / OAuth / EmailPass.
        /// </summary>
        public static void ParseJwtAccountFlags(string jwt, out bool hasEmailProvider, out bool hasGoogleProvider)
        {
            hasEmailProvider = false;
            hasGoogleProvider = false;

            if (string.IsNullOrWhiteSpace(jwt)) return;

            string[] parts = jwt.Split('.');
            if (parts.Length < 2) return;

            try
            {
                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                int mod = payload.Length % 4;
                if (mod == 2) payload += "==";
                else if (mod == 3) payload += "=";

                string json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                var claims = JsonUtility.FromJson<JwtClaimsPayload>(json);
                if (claims == null) return;

                if (claims.app_metadata != null)
                {
                    if (claims.app_metadata.providers != null)
                    {
                        foreach (string p in claims.app_metadata.providers)
                            MarkProviderFlag(p, ref hasEmailProvider, ref hasGoogleProvider);
                    }

                    MarkProviderFlag(claims.app_metadata.provider, ref hasEmailProvider, ref hasGoogleProvider);
                }

                if (claims.user_metadata != null && claims.user_metadata.has_password)
                    hasEmailProvider = true;

                // Always inspect amr (session auth method) because an OAuth user who later set a password
                // may still have only ["google"] in app_metadata.providers when signing in with password.
                if (claims.amr != null)
                {
                    foreach (var entry in claims.amr)
                    {
                        if (entry == null || string.IsNullOrEmpty(entry.method)) continue;
                        if (string.Equals(entry.method, "password", StringComparison.OrdinalIgnoreCase))
                            hasEmailProvider = true;
                        else if (string.Equals(entry.method, "oauth", StringComparison.OrdinalIgnoreCase))
                            hasGoogleProvider = true;
                    }
                }
            }
            catch
            {
                // Fallback an toàn: bỏ qua nếu token không phải JWT chuẩn
            }
        }

        private static string GetHasPasswordPrefKey(string userId) => $"account_has_password_{userId}";

        private static void MarkAccountHasPassword(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return;
            PlayerPrefs.SetInt(GetHasPasswordPrefKey(userId), 1);
            PlayerPrefs.Save();
        }

        private static void MarkProviderFlag(string provider, ref bool hasEmail, ref bool hasGoogle)
        {
            if (string.IsNullOrEmpty(provider)) return;
            if (string.Equals(provider, "email", StringComparison.OrdinalIgnoreCase))  hasEmail = true;
            if (string.Equals(provider, "google", StringComparison.OrdinalIgnoreCase)) hasGoogle = true;
        }

        // ── Native File Picker (Editor + Windows Standalone) ──────────────────

        // shortcut: Windows + Editor file picker only; add platform branch if macOS/Linux builds are added.
        private static string OpenImageFileDialog()
        {
#if UNITY_EDITOR
            return EditorUtility.OpenFilePanel("Select Avatar Image", "", "png,jpg,jpeg,webp");
#elif UNITY_STANDALONE_WIN
            return WindowsOpenFileDialog();
#else
            return null;
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public string lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public string lpstrFile;
            public int nMaxFile;
            public string lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool GetOpenFileName(ref OpenFileName ofn);

        private static string WindowsOpenFileDialog()
        {
            var ofn = new OpenFileName();
            ofn.lStructSize = Marshal.SizeOf(ofn);
            ofn.lpstrFilter = "Image Files (*.png;*.jpg;*.jpeg;*.webp)\0*.png;*.jpg;*.jpeg;*.webp\0\0";
            ofn.lpstrFile = new string(new char[260]);
            ofn.nMaxFile = 260;
            ofn.lpstrTitle = "Select Avatar Image";
            ofn.Flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008; // EXPLORER | FILEMUSTEXIST | PATHMUSTEXIST | NOCHANGEDIR
            return GetOpenFileName(ref ofn) ? ofn.lpstrFile.TrimEnd('\0') : null;
        }
#endif

        // ── UI & Validation Helpers ───────────────────────────────────────────

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            SetInteractable(_changeAvatarButton, !busy);
            SetInteractable(_deleteAvatarButton, !busy);
            SetInteractable(_changeDisplayNameBtn, !busy);
            SetInteractable(_saveDisplayNameBtn, !busy);
            SetInteractable(_discardDisplayNameBtn, !busy);
            SetInteractable(_changePasswordBtn, !busy);
            SetInteractable(_savePasswordBtn, !busy);
            SetInteractable(_discardPasswordBtn, !busy);
            SetInteractable(_setPasswordBtn, !busy);
            SetInteractable(_logOutButton, !busy);
            SetInteractable(_bindButton, !busy);
            SetInteractable(_bindByEmailButton, !busy);
            SetInteractable(_bindByGoogleButton, !busy);
            SetInteractable(_closeDialogButton, !busy && _pendingBind == BindAction.None);
        }

        private void ShowProfileStatus(string msg, bool isError, bool isInfo = false) =>
            SetStatus(_profileStatusText, msg, isError, isInfo);

        private void ShowBindStatus(string msg, bool isError, bool isInfo = false) =>
            SetStatus(_bindStatusText, msg, isError, isInfo);

        private static void SetStatus(TMP_Text label, string msg, bool isError, bool isInfo)
        {
            if (label == null) return;
            label.text = msg ?? "";
            label.color = isInfo ? InfoColor : (isError ? ErrorColor : SuccessColor);
        }

        private static void ClearStatus(TMP_Text label)
        {
            if (label != null) label.text = "";
        }

        private static bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            try
            {
                var addr = new MailAddress(email);
                return string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void AddListener(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn != null) btn.onClick.AddListener(action);
        }

        private static void SetActive(Button btn, bool active)
        {
            if (btn != null) btn.gameObject.SetActive(active);
        }

        private static void SetInteractable(Button btn, bool interactable)
        {
            if (btn != null) btn.interactable = interactable;
        }
    }
}
