using UnityEngine;

/// <summary>投球アニメーションのAnimation Eventを投球制御へ中継します。</summary>
public class PitcherAnimationEventRelay : MonoBehaviour
{
    PitcherController pitcherController;

    public void Bind(PitcherController controller)
    {
        pitcherController = controller;
    }

    /// <summary>投球アニメーションのボールリリース位置にAnimation Eventを追加して呼び出します。</summary>
    public void ReleaseBall()
    {
        pitcherController?.ReleasePitchFromAnimation();
    }
}
