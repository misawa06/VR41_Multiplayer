using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XRMultiplayer;

namespace XRMultiplayer.MiniGames
{
    /// <summary>ホームランダービーの役選択パネルを表示し、選択結果を通知します。</summary>
    public class HomeRunDerbyRoleSelectionUI : MonoBehaviour
    {
        [SerializeField] TMP_FontAsset japaneseFont;

        MiniGameManager manager;

        public void Initialize(MiniGameManager gameManager)
        {
            manager = gameManager;
            BuildPanel();
        }

        void BuildPanel()
        {
            RectTransform canvasRect = GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(760, 500);

            GameObject panel = CreateRect("Background Panel", transform, Vector2.zero, new Vector2(720, 460));
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.06f, 0.09f, 0.14f, 0.97f);

            CreateLabel(panel.transform, "Title Label", "役を選んで参加", new Vector2(0, 145), new Vector2(660, 80), 42);
            CreateRoleButton(panel.transform, "Batter Role Button", "バッター", new Vector2(0, 35), 0);
            CreateRoleButton(panel.transform, "Course Selector Role Button", "コース選択", new Vector2(0, -75), 1);
            CreateRoleButton(panel.transform, "Close Role Selection Button", "閉じる", new Vector2(0, -175), 2);
        }

        void CreateRoleButton(Transform parent, string objectName, string label, Vector2 position, byte role)
        {
            GameObject buttonObject = CreateRect(objectName, parent, position, new Vector2(560, 82));
            Image image = buttonObject.AddComponent<Image>();
            image.color = role == 2 ? new Color(0.25f, 0.29f, 0.34f, 1f) : new Color(0.12f, 0.38f, 0.67f, 1f);
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                SoundManager.PlaySfx(role == 2 ? SoundEffect.UICancel : SoundEffect.UIConfirm);
                if (role != 2 && manager != null)
                    manager.RequestDerbyRole(role);
                Destroy(gameObject);
            });
            CreateLabel(buttonObject.transform, "Button Label", label, Vector2.zero, new Vector2(540, 72), 30);
        }

        GameObject CreateRect(string objectName, Transform parent, Vector2 position, Vector2 size)
        {
            GameObject child = new(objectName, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return child;
        }

        void CreateLabel(Transform parent, string objectName, string label, Vector2 position, Vector2 size, float fontSize)
        {
            GameObject textObject = CreateRect(objectName, parent, position, size);
            TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
            text.text = label;
            text.font = japaneseFont != null ? japaneseFont : TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
        }
    }
}
