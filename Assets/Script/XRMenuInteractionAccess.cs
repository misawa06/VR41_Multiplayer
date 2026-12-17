using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRMultiplayer;

/// <summary>タイトル、リザルト、配球UIのコントローラー操作を補助します。</summary>
public class XRMenuInteractionAccess : MonoBehaviour
{
    [Header("A/Bボタンで実行するボタン")]
    [SerializeField, Tooltip("Aボタンで実行するUIボタン")]
    Button primaryButton;
    [SerializeField, Tooltip("Bボタンで実行するUIボタン")]
    Button secondaryButton;

    [Header("UIレイの最大距離")]
    [SerializeField, Min(1f)] float maxUiRayDistance = 20f;

    InputAction primaryAction;
    InputAction secondaryAction;
    UnityAction primaryClickAction;
    UnityAction secondaryClickAction;

    void OnEnable()
    {
        if (primaryButton != null || secondaryButton != null)
        {
            primaryAction = new InputAction("Menu Primary Button", InputActionType.Button,
                "<XRController>{RightHand}/{PrimaryButton}");
            secondaryAction = new InputAction("Menu Secondary Button", InputActionType.Button,
                "<XRController>{RightHand}/{SecondaryButton}");
            primaryAction.Enable();
            secondaryAction.Enable();
        }

        if (primaryButton != null)
        {
            primaryClickAction = PlayConfirmSound;
            primaryButton.onClick.AddListener(primaryClickAction);
        }
        if (secondaryButton != null)
        {
            secondaryClickAction = PlayCancelSound;
            secondaryButton.onClick.AddListener(secondaryClickAction);
        }

        StartCoroutine(ExtendUiRayDistanceWhenReady());
    }

    void OnDisable()
    {
        primaryAction?.Disable();
        secondaryAction?.Disable();
        primaryAction?.Dispose();
        secondaryAction?.Dispose();
        primaryAction = null;
        secondaryAction = null;

        if (primaryButton != null && primaryClickAction != null)
            primaryButton.onClick.RemoveListener(primaryClickAction);
        if (secondaryButton != null && secondaryClickAction != null)
            secondaryButton.onClick.RemoveListener(secondaryClickAction);
        primaryClickAction = null;
        secondaryClickAction = null;
    }

    void Update()
    {
        if (primaryAction != null && primaryAction.WasPressedThisFrame())
            InvokeButton(primaryButton);
        if (secondaryAction != null && secondaryAction.WasPressedThisFrame())
            InvokeButton(secondaryButton);
    }

    IEnumerator ExtendUiRayDistanceWhenReady()
    {
        // XR Originがネットワーク参加後に生成される構成にも対応します。
        while (isActiveAndEnabled)
        {
            XRRayInteractor[] rayInteractors = FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None);
            foreach (XRRayInteractor rayInteractor in rayInteractors)
            {
                if (rayInteractor == null || !rayInteractor.enableUIInteraction)
                    continue;

                if (rayInteractor.maxRaycastDistance < maxUiRayDistance)
                    rayInteractor.maxRaycastDistance = maxUiRayDistance;
            }

            // ネットワーク参加後にXR Originが生成・再生成される場合にも適用します。
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    static void InvokeButton(Button button)
    {
        if (button != null && button.isActiveAndEnabled && button.interactable)
            button.onClick.Invoke();
    }

    static void PlayConfirmSound() => SoundManager.PlaySfx(SoundEffect.UIConfirm);
    static void PlayCancelSound() => SoundManager.PlaySfx(SoundEffect.UICancel);
}
