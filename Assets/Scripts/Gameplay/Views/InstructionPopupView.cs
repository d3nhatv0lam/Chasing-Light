using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChasingLight
{
    public sealed class InstructionPopupView : MonoBehaviour
    {
        [Header("Instruction Pages")]
        [Tooltip("Kéo thả các ảnh hướng dẫn (Sprite) vào đây theo thứ tự trang.")]
        [SerializeField] private List<Sprite> instructionSprites = new List<Sprite>();

        [Header("UI References")]
        [SerializeField] private Image displayImage;
        [SerializeField] private GameObject emptyPlaceholder;
        [SerializeField] private TextMeshProUGUI txtPageIndicator;
        [SerializeField] private Button btnPrev;
        [SerializeField] private Button btnNext;
        [SerializeField] private Button btnClose;
        [SerializeField] private UIModalCard modalCard;

        public event Action OnCloseRequested;

        private int _currentIndex;

        private void Awake()
        {
            if (btnPrev != null)
                btnPrev.onClick.AddListener(HandlePrevClicked);

            if (btnNext != null)
                btnNext.onClick.AddListener(HandleNextClicked);

            if (btnClose != null)
                btnClose.onClick.AddListener(HandleCloseClicked);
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
            RefreshPage();

            if (modalCard != null)
                modalCard.PopIn();
            else
                gameObject.SetActive(true);
        }

        public void Hide()
        {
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
            if (instructionSprites == null || _currentIndex >= instructionSprites.Count - 1) return;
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
            if (instructionSprites == null || _currentIndex >= instructionSprites.Count - 1) return;
            AudioManager.Instance?.PlayUI(SoundID.UI_Click);
            ShowNextPage();
        }

        private void HandleCloseClicked()
        {
            AudioManager.Instance?.PlayUI(SoundID.UI_Click);
            OnCloseRequested?.Invoke();
        }

        private void RefreshPage()
        {
            int total = instructionSprites != null ? instructionSprites.Count : 0;

            if (total == 0)
            {
                if (displayImage != null)
                {
                    displayImage.sprite = null;
                    displayImage.enabled = false;
                }

                if (emptyPlaceholder != null)
                    emptyPlaceholder.SetActive(true);

                if (txtPageIndicator != null)
                    txtPageIndicator.text = "0 / 0";

                if (btnPrev != null)
                    btnPrev.interactable = false;

                if (btnNext != null)
                    btnNext.interactable = false;

                return;
            }

            _currentIndex = Mathf.Clamp(_currentIndex, 0, total - 1);
            Sprite currentSprite = instructionSprites[_currentIndex];

            if (displayImage != null)
            {
                displayImage.sprite = currentSprite;
                displayImage.enabled = currentSprite != null;
                displayImage.preserveAspect = true;
            }

            if (emptyPlaceholder != null)
                emptyPlaceholder.SetActive(currentSprite == null);

            if (txtPageIndicator != null)
                txtPageIndicator.text = $"{_currentIndex + 1} / {total}";

            if (btnPrev != null)
                btnPrev.interactable = _currentIndex > 0;

            if (btnNext != null)
                btnNext.interactable = _currentIndex < total - 1;
        }
    }
}

