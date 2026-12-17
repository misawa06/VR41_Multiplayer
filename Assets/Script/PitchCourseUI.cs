using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using XRMultiplayer;

public class PitchCourseUI : MonoBehaviour
{
    [Header("コースボタン")]
    [SerializeField] Button[] couseButtons;

    [Header("ボタン表示")]
    [SerializeField] TMP_Text[] courseTexts;

    [Header("ピッチャー")]
    [SerializeField] PitcherController pitcherController;

    UnityAction[] courseButtonActions;
    bool previousLeftBox;
    Canvas courseCanvas;
    bool previouslyWaitingForBatter;

    void Start()
    {
        courseCanvas = GetComponent<Canvas>();
        TrackedDeviceGraphicRaycaster trackedRaycaster = GetComponent<TrackedDeviceGraphicRaycaster>();
        if (trackedRaycaster == null)
            trackedRaycaster = gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

        // コースUIは配置角度が変わってもVRコントローラーから選択できるようにします。
        trackedRaycaster.ignoreReversedGraphics = false;

        if (pitcherController == null)
            pitcherController = FindAnyObjectByType<PitcherController>();

        if (pitcherController == null)
            Debug.LogError("シーン内にPitcherControllerが見つかりません。", this);

        if (couseButtons != null)
        {
            courseButtonActions = new UnityAction[couseButtons.Length];

            for (int i = 0; i < couseButtons.Length; i++)
            {
                if (couseButtons[i] == null)
                    continue;

                int index = i;
                courseButtonActions[i] = () =>
                {
                    SoundManager.PlaySfx(SoundEffect.UIConfirm);
                    SelectCourse(index);
                };
                couseButtons[i].onClick.AddListener(courseButtonActions[i]);
            }
        }

        UpdateCourseLabels();
        if (pitcherController != null && pitcherController.GameManager != null)
            previousLeftBox = pitcherController.GameManager.DerbyBatterUsesLeftBox;

        RefreshCourseUI();
    }

    void OnDestroy()
    {
        if (couseButtons == null || courseButtonActions == null)
            return;

        for (int i = 0; i < couseButtons.Length; i++)
        {
            if (couseButtons[i] != null && courseButtonActions[i] != null)
                couseButtons[i].onClick.RemoveListener(courseButtonActions[i]);
        }
    }

    void Update()
    {
        if (pitcherController != null && pitcherController.GameManager != null && previousLeftBox != pitcherController.GameManager.DerbyBatterUsesLeftBox)
        {
            previousLeftBox = pitcherController.GameManager.DerbyBatterUsesLeftBox;
            UpdateCourseLabels();
        }

        RefreshCourseUI();
    }

    void RefreshCourseUI()
    {
        bool canChoose = pitcherController != null && pitcherController.CanLocalSelectCourse;
        if (courseCanvas != null)
            courseCanvas.enabled = pitcherController != null && pitcherController.ShouldShowCourseUI;

        bool waitingForBatter = pitcherController != null && pitcherController.ShouldShowCourseUI &&
            pitcherController.GameManager != null && !pitcherController.GameManager.HasDerbyBatter;
        if (waitingForBatter && !previouslyWaitingForBatter)
            PlayerHudNotification.Instance?.ShowText("バッターの参加を待っています", 5f);
        previouslyWaitingForBatter = waitingForBatter;

        if (couseButtons == null)
            return;

        foreach (Button button in couseButtons)
        {
            if (button != null)
                button.interactable = canChoose;
        }
    }

    void SelectCourse(int index)
    {
        if (pitcherController == null)
            return;

        pitcherController.RequestPitch(index);
    }

    void UpdateCourseLabels()
    {
        if (courseTexts == null)
            return;

        for (int i = 0; i < courseTexts.Length; i++)
        {
            if (courseTexts[i] == null)
                continue;

            int column = i % 3;
            int row = i / 3;
            string height = row switch
            {
                0 => "高め",
                1 => "真ん中",
                2 => "低め",
                _ => string.Empty
            };

            string course;
            if (column == 1)
            {
                course = "中央";
            }
            else
            {
                bool leftBox = pitcherController != null && pitcherController.GameManager != null && pitcherController.GameManager.DerbyBatterUsesLeftBox;
                bool isInside = leftBox ? column == 0 : column == 2;
                course = isInside ? "内角" : "外角";
            }

            courseTexts[i].text = $"{course} ・ {height}";
        }
    }
}
