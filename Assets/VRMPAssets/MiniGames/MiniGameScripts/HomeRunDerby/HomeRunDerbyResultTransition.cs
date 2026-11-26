using System.Collections;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using XRMultiplayer;

namespace XRMultiplayer.MiniGames
{
    public static class HomeRunDerbyResultData
    {
        static bool s_HasResult;
        static string s_Result;
        static string s_LocalOutcome;
        static float s_FirstDistance;
        static float s_SecondDistance;

        public static void Store(string result, float firstDistance, float secondDistance, ulong firstClientId, ulong secondClientId)
        {
            s_Result = result;
            s_FirstDistance = Mathf.Max(0f, firstDistance);
            s_SecondDistance = Mathf.Max(0f, secondDistance);
            ulong localClientId = XRINetworkPlayer.LocalPlayer != null
                ? XRINetworkPlayer.LocalPlayer.OwnerClientId
                : NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                    ? NetworkManager.Singleton.LocalClientId
                    : ulong.MaxValue;
            if (result == "引き分け" && (localClientId == firstClientId || localClientId == secondClientId))
                s_LocalOutcome = "引き分け";
            else if (localClientId == firstClientId)
                s_LocalOutcome = firstDistance > secondDistance ? "勝ち" : "負け";
            else if (localClientId == secondClientId)
                s_LocalOutcome = secondDistance > firstDistance ? "勝ち" : "負け";
            else
                s_LocalOutcome = "観戦";

            s_HasResult = true;
        }

        public static bool TryConsume(out string result, out string localOutcome, out float firstDistance, out float secondDistance)
        {
            result = s_Result;
            localOutcome = s_LocalOutcome;
            firstDistance = s_FirstDistance;
            secondDistance = s_SecondDistance;
            bool hasResult = s_HasResult;
            s_HasResult = false;
            return hasResult;
        }
    }

    /// <summary>ネットワークオブジェクト破棄後も結果画面への遷移を続けます。</summary>
    public class HomeRunDerbyResultTransition : MonoBehaviour
    {
        static bool s_IsTransitioning;

        public static void Begin(string result, float firstDistance, float secondDistance, ulong firstClientId, ulong secondClientId)
        {
            if (s_IsTransitioning)
                return;

            s_IsTransitioning = true;
            HomeRunDerbyResultData.Store(result, firstDistance, secondDistance, firstClientId, secondClientId);

            GameObject runnerObject = new("Home Run Derby Result Transition");
            DontDestroyOnLoad(runnerObject);
            HomeRunDerbyResultTransition runner = runnerObject.AddComponent<HomeRunDerbyResultTransition>();
            runner.StartCoroutine(runner.LeaveAndLoadResultScene());
        }

        IEnumerator LeaveAndLoadResultScene()
        {
            // 各クライアントが結果表示を準備する時間を取り、すぐにSession退出を始めないようにします。
            yield return new WaitForSecondsRealtime(2f);

            XRINetworkGameManager connectionManager = XRINetworkGameManager.Instance;
            if (connectionManager != null)
            {
                Task disconnectTask = connectionManager.DisconnectAsync();
                while (!disconnectTask.IsCompleted)
                    yield return null;

                if (disconnectTask.IsFaulted)
                    Debug.LogException(disconnectTask.Exception);
            }

            // NetworkObject側のCoroutine終了を待ってから、永続オブジェクトでScene遷移します。
            yield return null;
            AsyncOperation sceneLoad = SceneManager.LoadSceneAsync("ResultScene", LoadSceneMode.Single);
            if (sceneLoad == null)
            {
                Debug.LogError("ResultSceneを読み込めません。Build Settingsへの登録を確認してください。");
                s_IsTransitioning = false;
                Destroy(gameObject);
                yield break;
            }

            while (!sceneLoad.isDone)
                yield return null;

            s_IsTransitioning = false;
            Destroy(gameObject);
        }
    }
}
