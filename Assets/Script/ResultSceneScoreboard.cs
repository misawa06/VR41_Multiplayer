using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XRMultiplayer.MiniGames;

/// <summary>ホームランダービーの勝敗と両者の最高飛距離を表示します。</summary>
public class ResultSceneScoreboard : MonoBehaviour
{
    [SerializeField] TMP_FontAsset japaneseFont;

    void Start()
    {
        bool hasResult = HomeRunDerbyResultData.TryConsume(
            out string result, out string localOutcome, out float firstDistance, out float secondDistance);

        string message;
        if (hasResult)
        {
            string winner = result == "引き分け" ? "引き分け" : result == "先攻の勝ち" ? "先攻" : "後攻";
            message = $"ホームランダービー 結果\nあなたの結果：{localOutcome}\n" +
                      $"勝者：{winner}\n先攻の最高飛距離：{firstDistance:F1} m\n後攻の最高飛距離：{secondDistance:F1} m";
        }
        else
        {
            message = "結果データを読み込めませんでした\nホームランダービーの対戦結果がありません";
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
            return;

        GameObject panelObject = new("Home Run Derby Result Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(transform, false);
        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.77f);
        panelRect.anchorMax = new Vector2(0.5f, 0.77f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(820f, 290f);
        panelRect.anchoredPosition = Vector2.zero;

        Image background = panelObject.GetComponent<Image>();
        background.color = new Color(0.025f, 0.055f, 0.105f, 0.96f);
        background.raycastTarget = false;

        GameObject textObject = new("Result Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(panelObject.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(24f, 18f);
        textRect.offsetMax = new Vector2(-24f, -18f);

        TextMeshProUGUI resultText = textObject.GetComponent<TextMeshProUGUI>();
        resultText.font = japaneseFont;
        resultText.text = message;
        resultText.fontSize = hasResult ? 30f : 28f;
        resultText.alignment = TextAlignmentOptions.Center;
        resultText.color = Color.white;
        resultText.textWrappingMode = TextWrappingModes.Normal;
        resultText.raycastTarget = false;
    }
}
