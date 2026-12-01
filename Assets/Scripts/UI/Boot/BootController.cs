using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChasingLight
{
    /// <summary>
    /// Scene khởi động (index 0 trong Build Settings).
    /// Luồng: hiển thị loading → khôi phục session (nếu có) → nạp save → load thẳng
    /// MainMenu (đã đăng nhập) hoặc Login (chưa đăng nhập / session hết hạn).
    /// Chỉ hiển thị; không chứa luật gameplay.
    /// </summary>
    public class BootController : MonoBehaviour
    {
        [Header("Service")]
        [SerializeField] private AuthService _authService;

        [Header("Scenes (phải có trong Build Settings)")]
        [SerializeField] private string _loginSceneName    = "Login";
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        [Header("UI – Loading Bar")]
        [Tooltip("RectTransform của phần fill. Script điều khiển anchorMax.x từ 0 → 1.")]
        [SerializeField] private RectTransform _fill;
        [Tooltip("Icon chạy theo đầu thanh (tuỳ chọn). Anchor được di chuyển theo tiến độ.")]
        [SerializeField] private RectTransform _knob;
        [SerializeField] private TMP_Text _percentText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _tipText;
        [SerializeField] private TMP_Text _versionText;

        [Header("Timing")]
        [Tooltip("Thời gian loading tối thiểu (giây) để tránh chớp màn hình.")]
        [SerializeField] private float _minDuration = 1.5f;
        [Tooltip("Thời gian chờ tối đa khi khôi phục session (giây). Quá hạn → chuyển sang Login.")]
        [SerializeField] private float _sessionTimeout = 8f;
        [Tooltip("Tốc độ thanh chạy (đơn vị: % mỗi giây, 1 = 100%).")]
        [SerializeField] private float _barSpeed = 1.2f;

        [Header("Tips")]
        [SerializeField, TextArea(1, 3)] private string[] _tips =
        {
            "PRO TIP: Watch out for your own shadow – it follows every step you take.",
            "PRO TIP: Switches can open gates far away. Plan your route before moving.",
            "PRO TIP: Ladders let you climb, but gravity never forgets you.",
        };

        private float _shown;      // tiến độ đang hiển thị
        private float _target;     // tiến độ mục tiêu
        private bool  _sessionDone;
        private bool  _restored;
        private string _sessionMessage;

        /// <summary>Thông báo (vd. phiên hết hạn) để Login hiển thị nếu cần.</summary>
        public static string PendingLoginMessage { get; private set; }

        private void Awake()
        {
            if (_authService == null)
                _authService = FindFirstObjectByType<AuthService>();

            if (_versionText != null && string.IsNullOrEmpty(_versionText.text))
                _versionText.text = "V." + Application.version;

            if (_tipText != null && _tips != null && _tips.Length > 0)
                _tipText.text = _tips[Random.Range(0, _tips.Length)];

            ApplyProgress(0f);
        }

        private void Start()
        {
            StartCoroutine(BootRoutine());
        }

        private void Update()
        {
            _shown = Mathf.MoveTowards(_shown, _target, _barSpeed * Time.unscaledDeltaTime);
            ApplyProgress(_shown);
        }

        private IEnumerator BootRoutine()
        {
            float startTime = Time.unscaledTime;
            SetStatus("Loading...");
            _target = 0.1f;

            // ── 1. Khôi phục session ────────────────────────────────────────
            if (_authService != null && _authService.HasSavedSession)
            {
                SetStatus("Restoring session...");
                _authService.TryRestoreSession((ok, msg) =>
                {
                    _restored = ok;
                    _sessionMessage = msg;
                    _sessionDone = true;
                });

                float waited = 0f;
                while (!_sessionDone && waited < _sessionTimeout)
                {
                    waited += Time.unscaledDeltaTime;
                    // Nhích nhẹ trong lúc chờ nhưng không vượt 0.3
                    _target = Mathf.Min(0.3f, 0.1f + waited * 0.05f);
                    yield return null;
                }

                if (!_sessionDone)
                {
                    _restored = false;
                    _sessionMessage = null;
                }
            }

            if (_restored)
            {
                SaveManager.Instance.AutoInitialize();
            }
            else
            {
                PendingLoginMessage = _sessionMessage;
            }

            _target = 0.35f;

            // ── 2. Nạp scene đích bất đồng bộ ───────────────────────────────
            string targetScene = _restored ? _mainMenuSceneName : _loginSceneName;
            SetStatus("Loading...");

            if (!Application.CanStreamedLevelBeLoaded(targetScene))
            {
                Debug.LogError($"[BootController] Scene '{targetScene}' chưa có trong Build Settings.", this);
                yield break;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
            op.allowSceneActivation = false;

            while (op.progress < 0.9f)
            {
                _target = Mathf.Lerp(0.35f, 0.95f, op.progress / 0.9f);
                yield return null;
            }

            _target = 1f;

            // ── 3. Chờ đủ thời gian tối thiểu và thanh chạy tới 100% ────────
            while (Time.unscaledTime - startTime < _minDuration || _shown < 0.999f)
                yield return null;

            yield return new WaitForSecondsRealtime(0.15f);
            op.allowSceneActivation = true;
        }

        private void ApplyProgress(float p)
        {
            p = Mathf.Clamp01(p);

            if (_fill != null)
            {
                var max = _fill.anchorMax;
                max.x = p;
                _fill.anchorMax = max;
            }

            if (_knob != null)
            {
                _knob.anchorMin = new Vector2(p, _knob.anchorMin.y);
                _knob.anchorMax = new Vector2(p, _knob.anchorMax.y);
                _knob.anchoredPosition = new Vector2(0f, _knob.anchoredPosition.y);
            }

            if (_percentText != null)
                _percentText.text = Mathf.RoundToInt(p * 100f) + "%";
        }

        private void SetStatus(string text)
        {
            if (_statusText != null) _statusText.text = text;
        }

        /// <summary>Lấy và xoá thông báo đang chờ (dùng cho Login).</summary>
        public static string ConsumePendingLoginMessage()
        {
            string m = PendingLoginMessage;
            PendingLoginMessage = null;
            return m;
        }
    }
}

