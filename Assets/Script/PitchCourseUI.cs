using TMPro;
using UnityEngine.UI;
using UnityEngine;

public class PitchCourseUI : MonoBehaviour
{
    [Header("コース選択ボタン")]
    [SerializeField] Button[] couseButtons;

    [Header("ボタンの文字")]
    [SerializeField] TMP_Text[] courseTexts;

    [Header("投球処理")]
    [SerializeField] PitcherController pitcherController;

    [Header("打者設定")]
    [SerializeField] bool isLeftHandedBatter;

    void Start()
    {
        // ボタンに処理を登録
        for(int i = 0; i < couseButtons.Length; i++)
        {
            int index = i;

            couseButtons[i].onClick.AddListener(
                () => SelectCourse(index));
        }

        UpdateCourseLabels();
    }

    private void SelectCourse(int index)
    {
        if(pitcherController = null)
            return;

        // 選択したコースで投球
        pitcherController.RequestPitch(index);
    }

    private void UpdateCourseLabels()
    {
        for(int i = 0; i < courseTexts.Length; i++)
        {
            int cloumn = i % 3;
            int row = i / 3;


            string height = row switch
            {
                0 => "高め",
                1 => "中央",
                2 => "低め",
                _ => ""
            };

            string course;

            if (cloumn == 1)
                course = "中央";
            else
            {
                bool isInside = 
                    isLeftHandedBatter ? cloumn == 0 : cloumn == 2;
                course = isInside ? "内角" : "外角";
            }

            courseTexts[i].text =
                course == "中央"
                ? $"{course} ・ {height}"
                : $"{course} ・ {height}";
        }
    }
}
