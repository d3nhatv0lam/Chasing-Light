using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ChasingLight
{
    [Serializable]
    public class InstructionPage
    {
        [Tooltip("Video hướng dẫn cho trang này.")]
        public VideoClip video;

        [TextArea(2, 5)]
        [Tooltip("Nội dung text hướng dẫn tương ứng với trang này.")]
        public string description;

        [Tooltip("Ảnh dự phòng nếu trang này không gắn video.")]
        public Sprite fallbackImage;
    }

    public sealed class InstructionPopupView : MonoBehaviour
    {
        [Header("Instruction Pages")]
        [Tooltip("Thêm các trang hướng dẫn gồm Video và Text tương ứng.")]
        [SerializeField] private List<InstructionPage> instructionPages = new List<InstructionPage>();

        [Header("Video Settings")]
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private RawImage videoDisplay;
        [SerializeField] private AspectRatioFitter videoAspectFitter;
        [SerializeField] private bool muteVideo = true;

        [Header("UI References")]
        [SerializeField] private Image fallbackImageDisplay;
        [SerializeField] private GameObject emptyPlaceholder;
        [SerializeField] private TextMeshProUGUI txtDescription;
        [SerializeField] private TextMeshProUGUI txtPageIndicator;
        [SerializeField] private Button btnPrev;
        [SerializeField] private Button btnNext;
        [SerializeField] private Button btnClose;
        [SerializeField] private UIModalCard modalCard;

        public event Action OnCloseRequested;

        private int _currentIndex;
        private RenderTexture _renderTexture;

        private void Awake()
        {
            if (btnPrev != null)
                btnPrev.onClick.AddListener(HandlePrevClicked);

            if (btnNext != null)
                btnNext.onClick.AddListener(HandleNextClicked);

            if (btnClose != null)
                btnClose.onClick.AddListener(HandleCloseClicked);

            ConfigureVideoPlayer();
        }

        private void OnDisable()
        {
            StopVideo();
        }

        private void OnDestroy()
        {
            if (videoPlayer != null)
                videoPlayer.prepareCompleted -= OnVideoPrepared;

            ReleaseRenderTexture();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                ShowPreviousPage();
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                ShowNextPage();
        }

        public void Show()
        {
            _currentIndex = 0;

            if (modalCard != null)
                modalCard.PopIn();
            else
                gameObject.SetActive(true);

            RefreshPage();
        }

        public void Hide()
        {
            StopVideo();

            if (modalCard != null)
                modalCard.PopOut();
            else
                gameObject.SetActive(false);
        }

        public void ShowPreviousPage()
        {
            if (_currentIndex <= 0) return;
            _currentIndex--;
            RefreshPage();
        }

        public void ShowNextPage()
        {
            if (instructionPages == null || _currentIndex >= instructionPages.Count - 1) return;
            _currentIndex++;
            RefreshPage();
        }

        private void HandlePrevClicked()
        {
            if (_currentIndex <= 0) return;
            AudioManager.Instance?.PlayUI(SoundID.UI_Click);
            ShowPreviousPage();
        }

        private void HandleNextClicked()
        {
            if (instructionPages == null || _currentIndex >= instructionPages.Count - 1) return;
            AudioManager.Instance?.PlayUI(SoundID.UI_Click);
            ShowNextPage();
        }

        private void HandleCloseClicked()
        {
            AudioManager.Instance?.PlayUI(SoundID.UI_Click);
            OnCloseRequested?.Invoke();
        }

        private void ConfigureVideoPlayer()
        {
            if (videoPlayer == null)
                videoPlayer = GetComponent<VideoPlayer>();

            if (videoPlayer == null) return;

            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = true;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            videoPlayer.audioOutputMode = muteVideo ? VideoAudioOutputMode.None : VideoAudioOutputMode.Direct;

            videoPlayer.prepareCompleted -= OnVideoPrepared;
            videoPlayer.prepareCompleted += OnVideoPrepared;
        }

        private void RefreshPage()
        {
            int total = instructionPages != null ? instructionPages.Count : 0;

            if (total == 0)
            {
                StopVideo();

                if (fallbackImageDisplay != null)
                {
                    fallbackImageDisplay.sprite = null;
                    fallbackImageDisplay.enabled = false;
                }

                if (emptyPlaceholder != null)
                    emptyPlaceholder.SetActive(true);

                if (txtDescription != null)
                    txtDescription.text = string.Empty;

                if (txtPageIndicator != null)
                    txtPageIndicator.text = "0 / 0";

                if (btnPrev != null)
                    btnPrev.interactable = false;

                if (btnNext != null)
                    btnNext.interactable = false;

                return;
            }

            _currentIndex = Mathf.Clamp(_currentIndex, 0, total - 1);
            InstructionPage page = instructionPages[_currentIndex];

            bool hasVideo = page != null && page.video != null && videoPlayer != null;
            bool hasFallbackImage = !hasVideo && page != null && page.fallbackImage != null;

            if (hasVideo)
            {
                if (fallbackImageDisplay != null)
                    fallbackImageDisplay.enabled = false;

                if (emptyPlaceholder != null)
                    emptyPlaceholder.SetActive(false);

                PlayVideo(page.video);
            }
            else if (hasFallbackImage)
            {
                StopVideo();

                if (fallbackImageDisplay != null)
                {
                    fallbackImageDisplay.sprite = page.fallbackImage;
                    fallbackImageDisplay.enabled = true;
                    fallbackImageDisplay.preserveAspect = true;
                }

                if (emptyPlaceholder != null)
                    emptyPlaceholder.SetActive(false);
            }
            else
            {
                StopVideo();

                if (fallbackImageDisplay != null)
                {
                    fallbackImageDisplay.sprite = null;
                    fallbackImageDisplay.enabled = false;
                }

                if (emptyPlaceholder != null)
                    emptyPlaceholder.SetActive(true);
            }

            if (txtDescription != null)
                txtDescription.text = page != null ? page.description : string.Empty;

            if (txtPageIndicator != null)
                txtPageIndicator.text = $"{_currentIndex + 1} / {total}";

            if (btnPrev != null)
                btnPrev.interactable = _currentIndex > 0;

            if (btnNext != null)
                btnNext.interactable = _currentIndex < total - 1;
        }

        private void PlayVideo(VideoClip clip)
        {
            if (videoPlayer == null || clip == null) return;

            videoPlayer.Stop();

            if (videoDisplay != null)
                videoDisplay.enabled = false;

            int width = clip.width > 0 ? (int)clip.width : 1280;
            int height = clip.height > 0 ? (int)clip.height : 720;

            EnsureRenderTexture(width, height);

            videoPlayer.targetTexture = _renderTexture;
            if (videoDisplay != null)
                videoDisplay.texture = _renderTexture;

            if (videoAspectFitter != null)
                videoAspectFitter.aspectRatio = height > 0 ? (float)width / height : 16f / 9f;

            videoPlayer.clip = clip;
            videoPlayer.Prepare();
        }

        private void OnVideoPrepared(VideoPlayer source)
        {
            if (!gameObject.activeInHierarchy || source.clip == null) return;

            if (videoDisplay != null)
                videoDisplay.enabled = true;

            source.Play();
        }

        private void StopVideo()
        {
            if (videoPlayer != null)
            {
                if (videoPlayer.isPlaying)
                    videoPlayer.Stop();
                videoPlayer.clip = null;
            }

            if (videoDisplay != null)
                videoDisplay.enabled = false;
        }

        private void EnsureRenderTexture(int width, int height)
        {
            if (_renderTexture != null && (_renderTexture.width != width || _renderTexture.height != height))
            {
                if (videoPlayer != null)
                    videoPlayer.targetTexture = null;
                ReleaseRenderTexture();
            }

            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "InstructionVideoRT"
                };
                _renderTexture.Create();
            }
        }

        private void ReleaseRenderTexture()
        {
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }
    }
}
